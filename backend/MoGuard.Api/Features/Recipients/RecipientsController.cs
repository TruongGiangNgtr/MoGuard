using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Features.Recipients;

public record QrDecodeRequest(string Payload);

[ApiController]
[Authorize]
public class RecipientsController(AppDbContext db) : ControllerBase
{
    // Codes from Data Model section 4; names are display text only.
    static readonly (string Code, string Name)[] Banks =
    [
        ("VCB", "Vietcombank"), ("TCB", "Techcombank"), ("BIDV", "BIDV"), ("VTB", "VietinBank"),
        ("ACB", "ACB"), ("MB", "MB Bank"), ("VPB", "VPBank"), ("TPB", "TPBank"),
    ];

    [HttpGet("/v1/banks")]
    public IActionResult GetBanks() => Ok(Banks.Select(b => new { code = b.Code, name = b.Name }));

    // API Contract 3.3. Never returns category or scenario_tag.
    [HttpGet("/v1/recipients/lookup")]
    public async Task<IActionResult> Lookup(string? type, string? bankCode, string? accountNumber, string? phone, CancellationToken ct) =>
        Ok(new
        {
            recipient = type switch
            {
                "BANK" when bankCode is not null && accountNumber is not null => await FindBank(bankCode, accountNumber, ct),
                "WALLET" when phone is not null => await FindWallet(phone, ct),
                _ => throw Invalid("Cần type=BANK kèm bankCode và accountNumber, hoặc type=WALLET kèm phone."),
            },
        });

    // Payload: GQR|1|B|<bank>|<account>|<amount>|<note> or GQR|1|W|<phone>|<amount>|<note> (Data Model section 9).
    // Note is the last field and may itself contain '|'.
    [HttpPost("/v1/qr/decode")]
    public async Task<IActionResult> QrDecode(QrDecodeRequest req, CancellationToken ct)
    {
        var p = req.Payload.Split('|', 7);
        if (p.Length < 4 || p[0] != "GQR" || p[1] != "1") throw Invalid("Mã QR không đúng định dạng.");
        Dictionary<string, object?> recipient; string amount, note;
        if (p[2] == "B" && p.Length == 7) { recipient = await FindBank(p[3], p[4], ct); (amount, note) = (p[5], p[6]); }
        else if (p[2] == "W" && p.Length >= 6)
        {
            recipient = await FindWallet(p[3], ct);
            (amount, note) = (p[4], string.Join('|', p[5..]));
        }
        else throw Invalid("Mã QR không đúng định dạng.");

        long? amountValue = null;
        if (amount != "")
        {
            if (!long.TryParse(amount, out var a) || a <= 0) throw Invalid("Số tiền trong mã QR không hợp lệ.");
            amountValue = a;
        }
        return Ok(new { recipient, amount = amountValue, note = note == "" ? null : note });
    }

    async Task<Dictionary<string, object?>> FindBank(string bankCode, string accountNumber, CancellationToken ct)
    {
        if (!Banks.Any(b => b.Code == bankCode)) throw Invalid("Mã ngân hàng không hợp lệ.");
        var holder = await db.BankDirectoryAccounts
            .Where(b => b.BankCode == bankCode && b.AccountNumber == accountNumber)
            .Select(b => b.HolderName).FirstOrDefaultAsync(ct) ?? throw NotFound();
        return new()
        {
            ["recipientType"] = "BANK", ["recipientKey"] = $"B:{bankCode}:{accountNumber}", ["displayName"] = holder,
            ["bankCode"] = bankCode, ["maskedAccount"] = "•••• " + accountNumber[^Math.Min(4, accountNumber.Length)..],
        };
    }

    async Task<Dictionary<string, object?>> FindWallet(string phone, CancellationToken ct)
    {
        var name = await db.Users.Where(u => u.Phone == phone).Select(u => u.FullName).FirstOrDefaultAsync(ct)
            ?? throw NotFound();
        return new()
        {
            ["recipientType"] = "WALLET", ["recipientKey"] = $"W:{phone}", ["displayName"] = name, ["phone"] = phone,
        };
    }

    static ApiException Invalid(string message) => new("VALIDATION_ERROR", 400, message);
    static ApiException NotFound() => new("RECIPIENT_NOT_FOUND", 404, "Không tìm thấy người nhận.");
}
