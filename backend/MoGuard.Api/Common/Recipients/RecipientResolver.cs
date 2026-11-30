using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Common.Recipients;

// A resolved recipient. Never carries category or scenario_tag (Data Model principle 3).
public record Recipient(string Type, string Key, string DisplayName, Guid? UserId, Guid? BankAccountId, string? BankCode, string? MaskedAccount, string? Phone)
{
    // Shape shared by lookup, QR decode and transaction detail (API Contract 3.3).
    public Dictionary<string, object?> ToView() => Type == "BANK"
        ? new() { ["recipientType"] = Type, ["recipientKey"] = Key, ["displayName"] = DisplayName, ["bankCode"] = BankCode, ["maskedAccount"] = MaskedAccount }
        : new() { ["recipientType"] = Type, ["recipientKey"] = Key, ["displayName"] = DisplayName, ["phone"] = Phone };
}

public static class RecipientResolver
{
    public static async Task<Recipient?> FindBankAsync(this AppDbContext db, string bankCode, string accountNumber, CancellationToken ct = default)
    {
        var b = await db.BankDirectoryAccounts.Where(x => x.BankCode == bankCode && x.AccountNumber == accountNumber)
            .Select(x => new { x.Id, x.HolderName }).FirstOrDefaultAsync(ct);
        return b is null ? null : new Recipient("BANK", $"B:{bankCode}:{accountNumber}", b.HolderName, null, b.Id, bankCode,
            "•••• " + accountNumber[^Math.Min(4, accountNumber.Length)..], null);
    }

    public static async Task<Recipient?> FindWalletAsync(this AppDbContext db, string phone, CancellationToken ct = default)
    {
        var u = await db.Users.Where(x => x.Phone == phone).Select(x => new { x.Id, x.FullName }).FirstOrDefaultAsync(ct);
        return u is null ? null : new Recipient("WALLET", $"W:{phone}", u.FullName, u.Id, null, null, null, phone);
    }

    // recipientKey is W:<phone> or B:<bank_code>:<account_number> (Data Model 3.7).
    public static Task<Recipient?> FindByKeyAsync(this AppDbContext db, string key, CancellationToken ct = default)
    {
        var p = key.Split(':');
        return p switch
        {
            ["W", var phone] => db.FindWalletAsync(phone, ct),
            ["B", var bank, var account] => db.FindBankAsync(bank, account, ct),
            _ => Task.FromResult<Recipient?>(null),
        };
    }
}
