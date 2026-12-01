using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Common.Persistence;

// Loads the demo data of data/seed/moguard-seed.json (format: data/seed-schema.md): 7 personas with their
// precomputed thresholds, guardian links, the bank directory, 180 days of history and context memories.
// No Risk Engine call (DEC-32). Runs only when SEED_ON_START=true and no seed user exists yet.
public static class SeedData
{
    const string PersonaPin = "111111";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    record SeedFile(List<SeedPersona> Personas, List<SeedLink> GuardianLinks, List<SeedBankAccount> BankDirectory,
        List<SeedTransaction> Transactions, List<SeedMemory> ContextMemories);
    record SeedPersona(string Code, string FullName, string Phone, int AgeYears, int AccountAgeDays, SeedProtection Protection);
    record SeedProtection(string SafeMode, int WaitMinutes, long ThresholdUnusual, long ThresholdGuardian,
        string ThresholdSource, long? UsualAmountAnswer, bool InitialSetupDone);
    record SeedLink(string Protected, string Guardian, string? RelationLabel);
    record SeedBankAccount(string BankCode, string AccountNumber, string HolderName, string Category, string? ScenarioTag);
    record SeedTransaction(string Type, string? Sender, string RecipientKey, long Amount, string? Note, long OffsetSeconds);
    record SeedMemory(string Persona, string RecipientKey, string Purpose, string Relation, bool IsRecurring, string ScenarioType);

    static SeedFile Read()
    {
        using var s = typeof(SeedData).Assembly.GetManifestResourceStream("moguard-seed.json")
            ?? throw new InvalidOperationException("moguard-seed.json is not embedded.");
        return JsonSerializer.Deserialize<SeedFile>(s, Json) ?? throw new InvalidOperationException("moguard-seed.json is empty.");
    }

    public static async Task RunAsync(AppDbContext db, IClock clock, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.IsSeed, ct)) return;
        await LoadAsync(db, clock.UtcNow, resetting: false, ct);
    }

    // Data Model 7: removes everything that touches a persona, then loads the seed again from now. One database transaction.
    // Judge accounts stay; only what they did with a persona goes, so both balances stay right (BR-36).
    public static async Task<(int Transactions, int Notifications)> ResetAsync(AppDbContext db, IClock clock, CancellationToken ct = default)
    {
        await using var dbTx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var p = await db.Users.Where(u => u.PersonaCode != null).Select(u => u.Id).ToListAsync(ct);
        var txs = await db.Transactions.Where(t => (t.SenderUserId != null && p.Contains(t.SenderUserId.Value))
            || (t.RecipientUserId != null && p.Contains(t.RecipientUserId.Value))).ToListAsync(ct);
        var txIds = txs.Select(t => t.Id).ToList();

        var requests = await db.GuardianRequests.Where(r => txIds.Contains(r.TransactionId) || p.Contains(r.ProtectedUserId)).ToListAsync(ct);
        var requestIds = requests.Select(r => r.Id).ToList();
        db.GuardianRequestTargets.RemoveRange(await db.GuardianRequestTargets.Where(t => requestIds.Contains(t.RequestId) || p.Contains(t.GuardianUserId)).ToListAsync(ct));
        db.GuardianRequests.RemoveRange(requests);
        db.Assessments.RemoveRange(await db.Assessments.Where(a => txIds.Contains(a.TransactionId)).ToListAsync(ct));
        db.Verifications.RemoveRange(await db.Verifications.Where(v => txIds.Contains(v.TransactionId) || p.Contains(v.UserId)).ToListAsync(ct));
        db.ContextMemories.RemoveRange(await db.ContextMemories.Where(m => p.Contains(m.UserId) || (m.SourceTransactionId != null && txIds.Contains(m.SourceTransactionId.Value))).ToListAsync(ct));
        await db.SaveChangesAsync(ct); // children first: the foreign keys point at transactions and requests

        var sessions = await db.TransferSessions.Where(s => p.Contains(s.UserId)).Select(s => s.Id).ToListAsync(ct);
        db.ChatChecks.RemoveRange(await db.ChatChecks.Where(c => p.Contains(c.UserId) || sessions.Contains(c.SessionId)).ToListAsync(ct));
        db.Transactions.RemoveRange(txs);
        await db.SaveChangesAsync(ct);
        db.TransferSessions.RemoveRange(await db.TransferSessions.Where(s => p.Contains(s.UserId)).ToListAsync(ct));
        db.ProtectionChangeRequests.RemoveRange(await db.ProtectionChangeRequests.Where(r => p.Contains(r.UserId)).ToListAsync(ct));
        var notes = await db.Notifications.Where(n => p.Contains(n.RecipientUserId)).ToListAsync(ct);
        db.Notifications.RemoveRange(notes);
        db.GuardianLinks.RemoveRange(await db.GuardianLinks.Where(l => p.Contains(l.ProtectedUserId) || p.Contains(l.GuardianUserId)).ToListAsync(ct));
        db.ThresholdHistory.RemoveRange(await db.ThresholdHistory.Where(h => p.Contains(h.UserId)).ToListAsync(ct));
        await db.SaveChangesAsync(ct);

        await LoadAsync(db, clock.UtcNow, resetting: true, ct);
        var deleted = (txs.Count(t => !t.IsSeed), notes.Count);
        db.Log(null, "DEMO_RESET", "SYSTEM", null, new { transactions = deleted.Item1, notifications = deleted.Item2 });
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return deleted;
    }

    // First load creates users, their settings and the bank directory; a reset reuses them and only puts the settings back.
    static async Task LoadAsync(AppDbContext db, DateTimeOffset now, bool resetting, CancellationToken ct)
    {
        var seed = Read();
        var pinHash = BCrypt.Net.BCrypt.HashPassword(PersonaPin); // same PIN for all personas (BR-29)
        var users = new Dictionary<string, User>();

        foreach (var p in seed.Personas)
        {
            var pr = p.Protection;
            User user;
            if (resetting)
            {
                user = await db.Users.FirstAsync(u => u.PersonaCode == p.Code, ct);
                var s = await db.ProtectionSettings.FirstAsync(x => x.UserId == user.Id, ct);
                s.SafeMode = pr.SafeMode; s.WaitMinutes = pr.WaitMinutes; s.ThresholdUnusual = pr.ThresholdUnusual; s.ThresholdGuardian = pr.ThresholdGuardian;
                s.ThresholdSource = pr.ThresholdSource; s.UsualAmountAnswer = pr.UsualAmountAnswer; s.InitialSetupDone = pr.InitialSetupDone;
                s.SafeModeSuggested = false; s.ThresholdsRecalculatedAt = now; s.UpdatedAt = now;
            }
            else
            {
                user = new User
                {
                    Phone = p.Phone, FullName = p.FullName, PinHash = pinHash, PersonaCode = p.Code, IsSeed = true,
                    DateOfBirth = DateOnly.FromDateTime(now.UtcDateTime.AddYears(-p.AgeYears).AddDays(-100)),
                    AccountOpenedAt = now.AddDays(-p.AccountAgeDays),
                };
                UserRules.AddUser(db, user, now, new ProtectionSetting
                {
                    UserId = user.Id, SafeMode = pr.SafeMode, WaitMinutes = pr.WaitMinutes, ThresholdUnusual = pr.ThresholdUnusual,
                    ThresholdGuardian = pr.ThresholdGuardian, ThresholdSource = pr.ThresholdSource, UsualAmountAnswer = pr.UsualAmountAnswer,
                    InitialSetupDone = pr.InitialSetupDone, ThresholdsRecalculatedAt = now, UpdatedAt = now, IsSeed = true,
                });
            }
            users[p.Code] = user;
            // Base for the 20% rise cap (BR-24).
            db.ThresholdHistory.Add(new ThresholdHistory
            {
                UserId = user.Id, ThresholdUnusual = pr.ThresholdUnusual, ThresholdGuardian = pr.ThresholdGuardian,
                Source = pr.SafeMode == "ON" ? "SETUP_AI" : "MONTHLY_AI", IsSeed = true,
            });
        }
        foreach (var l in seed.GuardianLinks)
            db.GuardianLinks.Add(new GuardianLink
            {
                ProtectedUserId = users[l.Protected].Id, GuardianUserId = users[l.Guardian].Id, RelationLabel = l.RelationLabel,
                Status = "ACTIVE", RespondedAt = now.AddDays(-60), IsSeed = true,
            });

        var banks = new Dictionary<string, BankDirectoryAccount>();
        foreach (var a in seed.BankDirectory)
        {
            var key = $"B:{a.BankCode}:{a.AccountNumber}";
            // A database loaded from an older seed may lack some accounts: keep the ones it has, add the rest.
            if (resetting && await db.BankDirectoryAccounts.FirstOrDefaultAsync(b => b.BankCode == a.BankCode && b.AccountNumber == a.AccountNumber, ct) is { } known)
            {
                known.HolderName = a.HolderName; known.Category = a.Category; known.ScenarioTag = a.ScenarioTag;
                banks[key] = known;
                continue;
            }
            var bank = new BankDirectoryAccount
            {
                BankCode = a.BankCode, AccountNumber = a.AccountNumber, HolderName = a.HolderName, Category = a.Category,
                ScenarioTag = a.ScenarioTag,
            };
            banks[key] = bank;
            db.BankDirectoryAccounts.Add(bank);
        }
        var byWallet = users.Values.ToDictionary(u => $"W:{u.Phone}");

        foreach (var t in seed.Transactions)
        {
            var at = now.AddSeconds(-t.OffsetSeconds);
            var tx = new Transaction
            {
                Type = t.Type, RecipientKey = t.RecipientKey, Amount = t.Amount, Note = t.Note, Status = "COMPLETED",
                CompletedAt = at, CreatedAt = at, IsSeed = true,
            };
            if (t.Type == "TRANSFER") { tx.SenderUserId = users[t.Sender!].Id; tx.CompletedVia = "PIN"; }
            if (byWallet.TryGetValue(t.RecipientKey, out var to)) { tx.RecipientType = "WALLET"; tx.RecipientUserId = to.Id; }
            else { tx.RecipientType = "BANK"; tx.RecipientBankAccountId = banks[t.RecipientKey].Id; }
            db.Transactions.Add(tx);
        }
        foreach (var m in seed.ContextMemories)
            db.ContextMemories.Add(new ContextMemory
            {
                UserId = users[m.Persona].Id, RecipientKey = m.RecipientKey, Purpose = m.Purpose, Relation = m.Relation,
                IsRecurring = m.IsRecurring, ScenarioType = m.ScenarioType, IsSeed = true,
            });
        await db.SaveChangesAsync(ct);
    }
}
