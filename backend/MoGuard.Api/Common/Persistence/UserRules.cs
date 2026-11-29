namespace MoGuard.Api.Common.Persistence;

public static class UserRules
{
    public const long DemoGrant = 100_000_000; // BR-29
    static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static DateOnly TodayVn(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime);

    public static int AgeYears(DateOnly dateOfBirth, DateTimeOffset now)
    {
        var today = TodayVn(now);
        var age = today.Year - dateOfBirth.Year;
        return dateOfBirth > today.AddYears(-age) ? age - 1 : age;
    }

    // Default thresholds by age group (Risk Engine Spec 4.3, BR-26).
    public static (long Unusual, long Guardian) DefaultThresholds(int ageYears) => ageYears switch
    {
        < 25 => (1_000_000, 5_000_000),
        < 55 => (5_000_000, 20_000_000),
        _ => (2_000_000, 10_000_000),
    };

    // Plain row creation shared by register and the seed, so both set the same defaults.
    public static void AddUser(AppDbContext db, User user, DateTimeOffset now, ProtectionSetting? settings = null)
    {
        db.Users.Add(user);
        var (unusual, guardian) = DefaultThresholds(AgeYears(user.DateOfBirth, now));
        db.ProtectionSettings.Add(settings ?? new ProtectionSetting
        {
            UserId = user.Id, ThresholdUnusual = unusual, ThresholdGuardian = guardian, IsSeed = user.IsSeed,
        });
    }

    public static Transaction Credit(Guid userId, string phone, string type, long amount, DateTimeOffset at, bool isSeed) => new()
    {
        Type = type, RecipientType = "WALLET", RecipientUserId = userId, RecipientKey = $"W:{phone}",
        Amount = amount, Status = "COMPLETED", CompletedAt = at, CompletedVia = null, IsSeed = isSeed,
    };
}
