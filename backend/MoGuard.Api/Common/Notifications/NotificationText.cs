using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;

namespace MoGuard.Api.Common.Notifications;

// Builds title and body of the 17 fixed templates (Overview section 10) from template_code and payload.
// Plain text, no links, never asks for OTP or password (BR-35). Request-based templates read the transaction details
// (recipient, reasons, time) at render time, so the payload only needs ids.
// N01-N04, N10, N12, N13, N16 are not written by any feature yet (Phases 6, 7, 8); their payload fields are fixed here:
//   N01/N02: amount, recipientName, bankCode?, isNew, reason? (N01) / signals[] (N02)   N03: clean (bool)
//   N10: protectedName, changeType, autoApplyAt   N12: from, to   N16: protectedName, changeType, reason (GUARDIAN|TIMEOUT)
public static class NotificationText
{
    static readonly TimeSpan Vn = TimeSpan.FromHours(7);

    public static async Task<(string Title, string Body)> RenderAsync(AppDbContext db, Notification n, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(n.Payload);
        var p = doc.RootElement;
        switch (n.TemplateCode)
        {
            case "N01":
                return ("Lưu ý trước khi chuyển tiền", Lines(
                    "Giao dịch này khác với thói quen chuyển tiền của bạn.",
                    $"• {Vnd(Long(p, "amount"))} đến {Str(p, "recipientName")}" + (Bool(p, "isNew") ? " (người nhận mới)" : ""),
                    Str(p, "reason") is { Length: > 0 } r ? $"Lý do: {r}" : null,
                    "Nếu có ai đang hối thúc bạn chuyển tiền, hãy dừng lại và kiểm tra."));
            case "N02":
                return ("Đoạn hội thoại có dấu hiệu lừa đảo", Lines(
                    [.. Strs(p, "signals").Select(s => "• " + s),
                     "Cơ quan nhà nước không yêu cầu chuyển tiền vào tài khoản cá nhân."]));
            case "N03":
                return ("Kết quả kiểm tra đoạn chat", Bool(p, "clean")
                    ? Lines("Không phát hiện dấu hiệu lừa đảo rõ ràng trong nội dung bạn gửi.",
                            "Kết quả cuối cùng sẽ được đánh giá khi bạn nhập số tiền và người nhận.")
                    : "Đoạn chat có dấu hiệu đáng ngờ. Hãy xem kỹ trước khi chuyển tiền.");
            case "N04":
                return ("Trả lời nhanh để tiếp tục", "Bạn chuyển tiền này để làm gì? Mất khoảng 15 giây. Bạn có thể hủy bất cứ lúc nào.");
            case "N05":
                var tx5 = await Tx(db, p, "transactionId", ct);
                return ("Giao dịch đang chờ người thân xác nhận", Lines(
                    $"Theo thiết lập bảo vệ bạn đã chọn, giao dịch {Vnd(tx5?.Amount)} cần 1 người thân duyệt.",
                    $"Đã gửi đến: {string.Join(", ", Strs(p, "guardians"))}.",
                    $"Chờ tối đa đến {Hm(Date(p, "waitUntil"))}. Người thân có thể gọi cho bạn để hỏi thêm."));
            case "N06":
                var c6 = await Request(db, p, ct);
                var who = Str(p, "protectedName");
                var reasons = c6?.Reasons ?? [];
                return ($"{who} cần bạn xác nhận giao dịch", Lines(
                    [$"Số tiền: {Vnd(Long(p, "amount"))}",
                     $"Người nhận: {c6?.Recipient}",
                     .. reasons.Length > 0 ? (string[])["Lý do cần xác nhận:", .. reasons.Select(r => "• " + r)] : [],
                     .. c6?.AiSummary is { Length: > 0 } sum ? (string[])["Tóm tắt từ MoGuard AI:", sum] : [],
                     .. c6?.AiHold == true ? (string[])["Giao dịch đang được tạm giữ: chỉ đi được khi bạn duyệt."] : [],
                     $"Hãy GỌI cho {who} để hỏi rõ trước khi quyết định.",
                     $"Hết hạn: {Hm(Date(p, "waitUntil"))}"]));
            case "N07":
                var by = Str(p, "guardianName");
                return Str(p, "decision") == "APPROVED"
                    ? ($"{by} đã xác nhận giao dịch", "Bấm [Chuyển tiền] trong 15 phút để hoàn tất.")
                    : ($"{by} đã từ chối giao dịch này", "Giao dịch đã được hủy. Nếu vẫn muốn chuyển, bạn có thể tạo giao dịch mới.");
            case "N08":
                var tx8 = await Tx(db, p, "transactionId", ct);
                if (Bool(p, "aiHold")) // BR-39: no self-confirm for a held transfer
                    return ("Chưa có người thân phản hồi", Lines(
                        $"Không ai phản hồi trong thời gian chờ. Giao dịch {Vnd(tx8?.Amount)} đang bị tạm giữ nên chỉ đi được khi người thân duyệt.",
                        $"Bạn có thể gửi lại yêu cầu cho người thân hoặc hủy giao dịch. Giao dịch hết hạn lúc {HmDay(Date(p, "selfConfirmDeadline"))}."));
                return ("Chưa có người thân phản hồi", Lines(
                    $"Không ai phản hồi trong thời gian chờ. Nếu vẫn muốn chuyển {Vnd(tx8?.Amount)}, bạn có thể tự xác nhận hoặc gửi lại yêu cầu cho người thân.",
                    $"Người thân sẽ được thông báo nếu bạn tự xác nhận. Giao dịch hết hạn lúc {HmDay(Date(p, "selfConfirmDeadline"))}."));
            case "N09":
                var c9 = await Request(db, p, ct);
                var u9 = Str(p, "protectedName");
                return ($"{u9} đã tự xác nhận giao dịch {Vnd(Long(p, "amount"))}", Lines(
                    $"Đến {c9?.Recipient} lúc {Hm(c9?.CompletedAt)}.",
                    $"Nếu thấy bất thường, hãy liên hệ {u9} ngay."));
            case "N10":
                var u10 = Str(p, "protectedName");
                return ($"{u10} muốn {ChangeVerb(Str(p, "changeType"))}", Lines(
                    "Kẻ gian thường yêu cầu nạn nhân giảm hoặc tắt tính năng bảo vệ. " + $"Hãy gọi cho {u10} trước khi đồng ý.",
                    $"Nếu không ai phản hồi, thay đổi có hiệu lực lúc {HmDay(Date(p, "autoApplyAt"))}."));
            case "N11":
                var u11 = Str(p, "protectedName");
                return ($"{u11} mời bạn làm người thân bảo vệ", Lines(
                    $"Khi {u11} có giao dịch rủi ro cao, bạn sẽ nhận yêu cầu xác nhận kèm thông tin giao dịch.",
                    $"Bạn không thể tự chuyển tiền hay xem số dư của {u11}."));
            case "N12":
                return ("Mức bảo vệ tháng này đã được cập nhật", Lines(
                    $"Dựa trên thói quen tháng qua, AI điều chỉnh mức cần người thân xác nhận từ {Vnd(Long(p, "from"))} {(Long(p, "to") >= Long(p, "from") ? "lên" : "xuống")} {Vnd(Long(p, "to"))}.",
                    "Bạn có thể xem lại trong Cài đặt > Chuyển tiền an toàn."));
            case "N13":
                return ("Chưa kiểm tra được đầy đủ giao dịch này",
                    "Hệ thống đánh giá rủi ro đang phản hồi chậm. Vui lòng kiểm tra kỹ người nhận trước khi chuyển.");
            case "N14":
                var c14 = await Request(db, p, ct);
                var u14 = Str(p, "protectedName");
                return ("Giao dịch bạn đã duyệt đã hoàn tất", Lines(
                    $"{u14} đã chuyển {Vnd(Long(p, "amount"))} đến {c14?.Recipient} lúc {Hm(c14?.CompletedAt)}.",
                    $"Nếu thấy bất thường, hãy liên hệ {u14} ngay."));
            case "N15":
                var c15 = await Request(db, p, ct);
                return ("Yêu cầu xác nhận đã được rút lại", Lines(
                    $"{Str(p, "protectedName")} đã hủy hoặc thay đổi giao dịch {Vnd(Long(p, "amount"))} đến {c15?.Recipient}.",
                    "Bạn không cần làm gì thêm với yêu cầu này."));
            case "N16":
                var u16 = Str(p, "protectedName");
                if (Bool(p, "self"))
                    return ("Thay đổi cài đặt bảo vệ của bạn đã có hiệu lực", Lines(
                        $"Thay đổi: {ChangeVerb(Str(p, "changeType"))}.",
                        "Lý do có hiệu lực: " + (Str(p, "reason") == "TIMEOUT" ? "không ai phản hồi trong 48 giờ." : "người thân đã đồng ý.")));
                return ($"Thay đổi cài đặt bảo vệ của {u16} đã có hiệu lực", Lines(
                    $"Thay đổi: {ChangeVerb(Str(p, "changeType"))}.",
                    "Lý do có hiệu lực: " + (Str(p, "reason") == "TIMEOUT" ? "không ai phản hồi trong 48 giờ." : "người thân đã đồng ý."),
                    $"Nếu bạn không biết về thay đổi này, hãy liên hệ {u16} ngay."));
            case "N17":
                var left = Strs(p, "remainingGuardians").ToList();
                var paused = Bool(p, "safeModePaused");
                return ($"{Str(p, "guardianName")} đã thôi làm người thân bảo vệ của bạn", paused
                    ? "Chế độ Chuyển tiền an toàn đang tạm dừng. Hãy mời thêm người thân để bật lại."
                    : $"Bạn vẫn còn {left.Count} người thân: {string.Join(", ", left)}.");
            default:
                return ("Thông báo", "");
        }
    }

    record ReqContext(string Recipient, string[] Reasons, DateTimeOffset? CompletedAt, string? AiSummary = null, bool AiHold = false);

    // Recipient, reasons and completion time of the request's transaction. The account is masked (BR-34).
    static async Task<ReqContext?> Request(AppDbContext db, JsonElement p, CancellationToken ct)
    {
        if (!p.TryGetProperty("requestId", out var rid) || !rid.TryGetGuid(out var id)) return null;
        var tx = await (from r in db.GuardianRequests join t in db.Transactions on r.TransactionId equals t.Id
                        where r.Id == id select new { t.Id, t.RecipientKey, t.CompletedAt }).FirstOrDefaultAsync(ct);
        if (tx is null) return null;
        var rec = await db.FindByKeyAsync(tx.RecipientKey, ct);
        var a = await db.Assessments.Where(x => x.TransactionId == tx.Id).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        var where = rec is null ? "" : rec.Type == "BANK" ? $" · {rec.BankCode} {rec.MaskedAccount}"
            : rec.Phone is { Length: >= 4 } ph ? $" · •••• {ph[^4..]}" : "";
        var line = (rec?.DisplayName ?? "") + where + (a?.Familiarity == "NEW" ? " (lần đầu chuyển)" : "");
        var req = await db.GuardianRequests.Where(r => r.Id == id).Select(r => new { r.AiSummarySnapshot, r.AiHold }).FirstAsync(ct);
        var summary = req.AiSummarySnapshot is null ? null : JsonDocument.Parse(req.AiSummarySnapshot).RootElement.GetProperty("summary").GetString();
        return new ReqContext(line, JsonSerializer.Deserialize<string[]>(a?.Reasons ?? "[]") ?? [], tx.CompletedAt, summary, req.AiHold);
    }

    static Task<Transaction?> Tx(AppDbContext db, JsonElement p, string key, CancellationToken ct) =>
        p.TryGetProperty(key, out var v) && v.TryGetGuid(out var id) ? db.Transactions.FirstOrDefaultAsync(t => t.Id == id, ct) : Task.FromResult<Transaction?>(null);

    static string ChangeVerb(string type) => type switch
    {
        "DISABLE_SAFE_MODE" => "TẮT chế độ Chuyển tiền an toàn",
        "REMOVE_GUARDIAN" => "xóa một người thân bảo vệ",
        "RAISE_THRESHOLD" => "nâng ngưỡng cần người thân xác nhận",
        "SHORTEN_WAIT" => "rút ngắn khoảng chờ người thân",
        _ => "giảm mức bảo vệ",
    };

    static string Lines(params string?[] lines) => string.Join("\n", lines.Where(l => l is not null));

    // 50000000 -> 50.000.000đ
    static string Vnd(long? v) => v is null ? "" : v.Value.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.') + "đ";

    static string Hm(DateTimeOffset? t) => t?.ToOffset(Vn).ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
    static string HmDay(DateTimeOffset? t) => t?.ToOffset(Vn).ToString("HH:mm, dd/MM", CultureInfo.InvariantCulture) ?? "";

    static string Str(JsonElement p, string k) => p.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static long? Long(JsonElement p, string k) => p.TryGetProperty(k, out var v) && v.TryGetInt64(out var l) ? l : null;
    static bool Bool(JsonElement p, string k) => p.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    static DateTimeOffset? Date(JsonElement p, string k) => p.TryGetProperty(k, out var v) && v.TryGetDateTimeOffset(out var d) ? d : null;
    static IEnumerable<string> Strs(JsonElement p, string k) =>
        p.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(e => e.GetString() ?? "") : [];
}
