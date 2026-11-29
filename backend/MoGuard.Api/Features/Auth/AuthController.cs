using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using Npgsql;

namespace MoGuard.Api.Features.Auth;

public record RegisterRequest(
    [RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số, bắt đầu bằng 0.")] string Phone,
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Họ tên không được để trống.")] string FullName,
    DateOnly DateOfBirth,
    [RegularExpression(@"^\d{6}$", ErrorMessage = "PIN gồm đúng 6 chữ số.")] string Pin);

public record LoginRequest(string Phone, string Pin);

public record AuthUser(Guid Id, string Phone, string FullName, long Balance);

public record AuthResponse(string Token, AuthUser User);

[ApiController]
public class AuthController(AppDbContext db, IConfiguration config, IClock clock) : ControllerBase
{
    // Compared against when the phone is unknown, so unknown phone and wrong PIN take similar time.
    static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("000000");

    // API Contract 3.2
    [HttpPost("/v1/auth/register")]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken ct)
    {
        var now = clock.UtcNow;
        if (UserRules.AgeYears(req.DateOfBirth, now) < 18)
            throw new ApiException("UNDER_AGE", 422, "Bạn cần đủ 18 tuổi để đăng ký.");
        if (await db.Users.AnyAsync(u => u.Phone == req.Phone, ct))
            throw new ApiException("PHONE_ALREADY_REGISTERED", 409, "Số điện thoại này đã được đăng ký.");

        var user = new User
        {
            Phone = req.Phone, FullName = req.FullName.Trim(), DateOfBirth = req.DateOfBirth,
            PinHash = BCrypt.Net.BCrypt.HashPassword(req.Pin), AccountOpenedAt = now,
        };
        UserRules.AddUser(db, user, now);
        db.Transactions.Add(UserRules.Credit(user.Id, user.Phone, "GRANT", UserRules.DemoGrant, now, isSeed: false));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            throw new ApiException("PHONE_ALREADY_REGISTERED", 409, "Số điện thoại này đã được đăng ký."); // lost a race
        }
        return StatusCode(201, new AuthResponse(config.IssueToken(user.Id, now),
            new AuthUser(user.Id, user.Phone, user.FullName, UserRules.DemoGrant)));
    }

    [HttpPost("/v1/auth/login")]
    public async Task<IActionResult> Login(LoginRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Phone == req.Phone, ct);
        var ok = BCrypt.Net.BCrypt.Verify(req.Pin, user?.PinHash ?? DummyHash);
        if (user is null || !ok)
            throw new ApiException("INVALID_CREDENTIALS", 401, "Sai số điện thoại hoặc PIN.");
        return Ok(new AuthResponse(config.IssueToken(user.Id, clock.UtcNow),
            new AuthUser(user.Id, user.Phone, user.FullName, await db.BalanceAsync(user.Id, ct))));
    }
}
