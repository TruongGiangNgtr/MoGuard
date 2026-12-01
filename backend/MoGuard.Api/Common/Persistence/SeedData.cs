using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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
        var seed = Read();
        var now = clock.UtcNow;
        var pinHash = BCrypt.Net.BCrypt.HashPassword(PersonaPin); // same PIN for all personas (BR-29)
        var users = new Dictionary<string, User>();

        foreach (var p in seed.Personas)
        {
            var user = new User
            {
                Phone = p.Phone, FullName = p.FullName, PinHash = pinHash, PersonaCode = p.Code, IsSeed = true,
                DateOfBirth = DateOnly.FromDateTime(now.UtcDateTime.AddYears(-p.AgeYears).AddDays(-100)),
                AccountOpenedAt = now.AddDays(-p.AccountAgeDays),
            };
            users[p.Code] = user;
            var pr = p.Protection;
            UserRules.AddUser(db, user, now, new ProtectionSetting
            {
                UserId = user.Id, SafeMode = pr.SafeMode, WaitMinutes = pr.WaitMinutes, ThresholdUnusual = pr.ThresholdUnusual,
                ThresholdGuardian = pr.ThresholdGuardian, ThresholdSource = pr.ThresholdSource, UsualAmountAnswer = pr.UsualAmountAnswer,
                InitialSetupDone = pr.InitialSetupDone, ThresholdsRecalculatedAt = now, UpdatedAt = now, IsSeed = true,
            });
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
            var bank = new BankDirectoryAccount
            {
                BankCode = a.BankCode, AccountNumber = a.AccountNumber, HolderName = a.HolderName, Category = a.Category,
                ScenarioTag = a.ScenarioTag,
            };
            banks[$"B:{a.BankCode}:{a.AccountNumber}"] = bank;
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
