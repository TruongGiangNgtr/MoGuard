using System.Globalization;
using System.Text;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.RiskEngine;

// Stand-in until the real engine is deployed. Follows Risk Engine Spec 5.2 to 5.5 for the base decision
// (familiarity, compared amount, matrix, BASE collapse) with the thresholds sent in the request.
// Not implemented here: chat upgrade R1, auxiliary signals other than RISKY_NOTE, so R2 never applies.
public class MockRiskEngineClient : IRiskEngineClient
{
    static readonly string[] RiskyPhrases =
    [
        "tam giu", "phong toa", "dieu tra", "nop phat", "ho so vu an", "tai khoan an toan", "xac minh tai khoan",
        "nhiem vu", "hoa hong", "nap tien kich hoat", "phi kich hoat", "phi giai ngan",
        "loi nhuan", "dau tu", "san giao dich", "cam ket lai",
        "phi rut tien", "phi bao hiem khoan vay", "phi nhan qua", "nhan thuong",
    ];

    public Task<ScoreResponse> ScoreAsync(ScoreRequest r, CancellationToken ct = default)
    {
        var tx = r.Transaction;
        var toThem = r.History.Where(h => h.RecipientKey == tx.RecipientKey).ToList();
        var prior = toThem.Where(h => h.CompletedAt < tx.CreatedAt.AddHours(-24)).OrderBy(h => h.CompletedAt).ToList();
        var familiarity = prior.Count >= 3 && (prior[^1].CompletedAt - prior[0].CompletedAt).TotalDays >= 30 ? "FAMILIAR"
            : prior.Count >= 1 ? "PREVIOUS" : "NEW";

        var recent24h = toThem.Where(h => h.CompletedAt >= tx.CreatedAt.AddHours(-24)).Sum(h => h.Amount);
        var compared = familiarity == "NEW" ? recent24h + tx.Amount : tx.Amount;
        var signals = new List<ScoreSignal>();
        string decision;
        var rules = new List<string> { "BR-03", "BR-04" };

        if (familiarity == "FAMILIAR")
        {
            var amounts = toThem.Select(h => h.Amount).Order().ToList();
            var p05 = Math.Max(2 * Median(amounts), amounts[(int)Math.Ceiling(0.9 * amounts.Count) - 1]);
            decision = tx.Amount >= p05 ? "WARN" : "ALLOW";
            if (decision == "WARN") signals.Add(new("FAMILIAR_ABOVE_USUAL", "Số tiền lớn hơn mức bạn thường chuyển cho người này"));
        }
        else
        {
            var (defUnusual, defGuardian) = UserRules.DefaultThresholds(r.User.AgeYears);
            var unusual = r.Settings.ThresholdUnusual ?? defUnusual;
            var guardian = r.Settings.ThresholdGuardian ?? defGuardian;
            if (familiarity == "NEW") signals.Add(new("NEW_RECIPIENT", "Lần đầu chuyển cho tài khoản này"));
            if (compared >= guardian) signals.Add(new("AMOUNT_ABOVE_GUARDIAN", "Số tiền vượt mức cần người thân xác nhận"));
            else if (compared >= unusual) signals.Add(new("AMOUNT_ABOVE_UNUSUAL", "Số tiền lớn hơn mức thường ngày của bạn"));
            if (familiarity == "NEW" && recent24h > 0 && (compared >= unusual && tx.Amount < unusual || compared >= guardian && tx.Amount < guardian))
                signals.Add(new("CUMULATIVE_24H", "Tổng các lần chuyển trong 24 giờ vượt mức thường ngày"));
            decision = compared < unusual ? "ALLOW" : compared < guardian || familiarity == "PREVIOUS" ? "AI_VERIFY" : "GUARDIAN_REQUIRED";
        }
        if (Normalize(tx.Note ?? "") is var note && RiskyPhrases.Any(note.Contains))
            signals.Add(new("RISKY_NOTE", "Nội dung chuyển khoản có cụm từ đáng ngờ"));

        if (r.Mode == "BASE" && decision is not ("ALLOW" or "WARN")) { decision = "WARN"; rules.Add("BR-01"); }
        string[] order = ["NEW_RECIPIENT", "AMOUNT_ABOVE_GUARDIAN", "AMOUNT_ABOVE_UNUSUAL", "FAMILIAR_ABOVE_USUAL", "CUMULATIVE_24H", "RISKY_NOTE"];
        var reasons = decision == "ALLOW" ? [] : signals.OrderBy(s => Array.IndexOf(order, s.Code)).Select(s => s.Detail).Take(2).ToList();
        return Task.FromResult(new ScoreResponse(decision, familiarity, compared, false, signals, rules, reasons, "mock-0.1"));
    }

    // Risk Engine Spec 3, 4.1 to 4.3: personal P90 and 3 x P95, blended with the default level by w = n / (n + 20).
    public Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest r, CancellationToken ct = default)
    {
        var amounts = r.History.Where(h => !h.MarkedScam).Select(h => (double)h.Amount).Order().ToList();
        var (defUnusual, defGuardian) = r.UsualAmountAnswer is { } a ? (2 * a, 6 * a) : UserRules.DefaultThresholds(r.User.AgeYears);
        if (amounts.Count == 0)
            return Task.FromResult(new ThresholdsResponse(defUnusual, defGuardian, "DEFAULT", 0, 0));

        var w = amounts.Count / (amounts.Count + 20.0);
        var unusual = RoundUp100k(w * Percentile(amounts, 0.90) + (1 - w) * defUnusual);
        var guardian = RoundUp100k(w * 3 * Percentile(amounts, 0.95) + (1 - w) * defGuardian);
        if (guardian <= unusual) guardian = unusual + 100_000;
        return Task.FromResult(new ThresholdsResponse(unusual, guardian, "AI", amounts.Count, Math.Round(w, 2)));
    }

    // The mock reads no chat and no story: it reports no signals and an UNCERTAIN verdict (BR-38 shape).
    public Task<ChatAnalyzeResponse> AnalyzeChatAsync(ChatAnalyzeRequest r, CancellationToken ct = default) =>
        Task.FromResult(new ChatAnalyzeResponse(false, [], "Chưa phát hiện dấu hiệu lừa đảo rõ ràng."));

    public Task<VerifyPromptsResponse> VerifyPromptsAsync(VerifyPromptsRequest r, CancellationToken ct = default) =>
        Task.FromResult(new VerifyPromptsResponse([new("G1", "Bạn quen người nhận này như thế nào, và vì sao cần chuyển khoản này?")]));

    public Task<VerifyAnalyzeResponse> VerifyAnalyzeAsync(VerifyAnalyzeRequest r, CancellationToken ct = default)
    {
        var guardian = r.Score.Decision == "GUARDIAN_REQUIRED";
        return Task.FromResult(new VerifyAnalyzeResponse("UNCERTAIN", "NONE", [], "", guardian ? "GUARDIAN_REQUIRED" : "WARN",
            false, r.Score.RedWarning, [], new(r.Purpose, "UNKNOWN", false, "NONE"), ["BR-37"], "mock-0.1"));
    }

    // No measurement without the real engine: every number is null, never a fake 0 (API Contract 5.6).
    public Task<System.Text.Json.JsonElement> EvaluationAsync(CancellationToken ct = default) =>
        Task.FromResult(System.Text.Json.JsonDocument.Parse("{\"generatedAt\":null,\"testCases\":0,\"recall\":null,\"recallExtended\":null,\"precision\":null,\"interruptionRate\":null,\"bankSimInterruptionRate\":null,\"confusionMatrix\":null,\"aiVerdict\":null}").RootElement);

    // Linear interpolation, like numpy.percentile (Spec 3).
    static double Percentile(List<double> sorted, double p)
    {
        var pos = p * (sorted.Count - 1);
        var lo = (int)Math.Floor(pos);
        return sorted[lo] + (pos - lo) * (sorted[Math.Min(lo + 1, sorted.Count - 1)] - sorted[lo]);
    }

    static long RoundUp100k(double x) => (long)(Math.Ceiling(Math.Round(x, 6) / 100_000) * 100_000);

    static long Median(List<long> sorted) =>
        sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;

    // Lowercase, strip Vietnamese diacritics, collapse spaces (Spec 5.7).
    static string Normalize(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
