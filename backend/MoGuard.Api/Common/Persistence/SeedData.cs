using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Common.Persistence;

// Placeholder seed until Trien delivers data/ (docs/04-dev-plan.md Phase 1): the 7 personas of Data Model 8.1
// with an opening balance but no 6-month history, plus the demo scenario accounts of Data Model 9.
// Runs only when SEED_ON_START=true and no seed user exists yet.
public static class SeedData
{
    const string PersonaPin = "111111";
    const long OpeningBalance = 50_000_000;

    // code, name, age, phone, years since account opened, safe mode
    static readonly (string Code, string Name, int Age, string Phone, int Years, string SafeMode)[] Personas =
    [
        ("LAN", "Nguyễn Thị Lan", 62, "0900000001", 3, "ON"),
        ("KHANG", "Trần Minh Khang", 36, "0900000002", 5, "OFF"),
        ("HOA", "Trần Thu Hoa", 33, "0900000003", 4, "OFF"),
        ("BAO", "Lê Quốc Bảo", 20, "0900000004", 1, "ON"),
        ("THU", "Phạm Thị Thu", 48, "0900000005", 4, "OFF"),
        ("AN", "Đỗ Minh An", 21, "0900000006", 2, "ON"),
        ("TU", "Võ Thanh Tú", 27, "0900000007", 3, "OFF"),
    ];

    // protected persona, guardian persona, relation label
    static readonly (string Protected, string Guardian, string Label)[] Links =
    [
        ("LAN", "KHANG", "Con trai"), ("LAN", "HOA", "Con gái"), ("BAO", "THU", "Mẹ"), ("AN", "HOA", "Chị họ"),
    ];

    static readonly (string Tag, string Bank, string Number, string Holder, string Category)[] Accounts =
    [
        ("SCAM-POLICE", "VCB", "999901236789", "TRAN VAN BINH", "INDIVIDUAL"),
        ("SCAM-JOB", "TCB", "999902458812", "NGUYEN THI MAI", "INDIVIDUAL"),
        ("SCAM-INVEST", "MB", "999903771045", "LE HOANG PHUC", "INDIVIDUAL"),
        ("SCAM-SHIPPER", "ACB", "999904120397", "PHAM VAN TOAN", "INDIVIDUAL"),
        ("LANDLORD-NEW", "BIDV", "999905634218", "HOANG THI NGOC", "LANDLORD"),
        ("SUPPLIER-NEW", "VPB", "999906987150", "CONG TY TNHH THOI TRANG SAO MOC", "SUPPLIER"),
        ("UTILITY-POWER", "VTB", "999907000111", "CONG TY DIEN LUC DEMO", "UTILITY"),
        ("UTILITY-WATER", "VTB", "999907000222", "CONG TY CAP NUOC DEMO", "UTILITY"),
    ];

    public static async Task RunAsync(AppDbContext db, IClock clock, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.IsSeed, ct)) return;
        var now = clock.UtcNow;
        var pinHash = BCrypt.Net.BCrypt.HashPassword(PersonaPin); // same PIN for all personas (BR-29)
        var ids = new Dictionary<string, Guid>();

        foreach (var p in Personas)
        {
            var user = new User
            {
                Phone = p.Phone, FullName = p.Name, PinHash = pinHash, PersonaCode = p.Code, IsSeed = true,
                DateOfBirth = DateOnly.FromDateTime(now.UtcDateTime.AddYears(-p.Age).AddDays(-100)),
                AccountOpenedAt = now.AddYears(-p.Years),
            };
            ids[p.Code] = user.Id;
            var (unusual, guardian) = UserRules.DefaultThresholds(p.Age);
            UserRules.AddUser(db, user, now, new ProtectionSetting
            {
                UserId = user.Id, SafeMode = p.SafeMode, ThresholdUnusual = unusual, ThresholdGuardian = guardian,
                InitialSetupDone = p.SafeMode == "ON", IsSeed = true,
            });
            db.Transactions.Add(UserRules.Credit(user.Id, user.Phone, "INCOME", OpeningBalance, now.AddDays(-30), isSeed: true));
        }
        foreach (var l in Links)
            db.GuardianLinks.Add(new GuardianLink
            {
                ProtectedUserId = ids[l.Protected], GuardianUserId = ids[l.Guardian], RelationLabel = l.Label,
                Status = "ACTIVE", RespondedAt = now.AddDays(-60), IsSeed = true,
            });
        foreach (var a in Accounts)
            db.BankDirectoryAccounts.Add(new BankDirectoryAccount
            {
                BankCode = a.Bank, AccountNumber = a.Number, HolderName = a.Holder, Category = a.Category, ScenarioTag = a.Tag,
            });
        await db.SaveChangesAsync(ct);
    }
}
