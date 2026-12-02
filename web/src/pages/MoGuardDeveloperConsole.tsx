import { useRef, useState } from "react";
import { Link } from "react-router-dom";
import { Eye, EyeOff, ShieldCheck } from "lucide-react";
import { useQueryClient } from "@tanstack/react-query";
import { useConsoleEvaluation } from "@/hooks/useConsole";
import { useConfig } from "@/hooks/useConfig";
import { resetDemoData, percent, type ResetResult } from "@/lib/consoleApi";
import { ApiError, errorMessage } from "@/lib/api";
import { formatVnDateTime } from "@/lib/format";
export default function MoGuardDeveloperConsole() {
  const q = useConsoleEvaluation();
  const config = useConfig();
  const client = useQueryClient();
  const [key, setKey] = useState("");
  const [visible, setVisible] = useState(false);
  const [confirm, setConfirm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState<ResetResult | null>(null);
  const lock = useRef(false);
  const d = q.data;
  const base = import.meta.env.VITE_API_BASE_URL?.trim().replace(/\/+$/, "");
  const swagger = base && /^https?:\/\//.test(base) ? base + "/swagger" : null;
  async function reset() {
    if (lock.current || !key.trim()) return;
    lock.current = true;
    setBusy(true);
    setError("");
    setResult(null);
    try {
      const r = await resetDemoData(key);
      setKey("");
      setVisible(false);
      setConfirm(false);
      setResult(r);
      await client.invalidateQueries();
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 403
          ? "Mã quản trị không đúng"
          : errorMessage(e),
      );
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  const connection = (state: {
    isError: boolean;
    isSuccess: boolean;
    isFetching: boolean;
  }) =>
    state.isError
      ? "Lỗi kết nối"
      : state.isFetching
        ? "Đang kiểm tra"
        : state.isSuccess
          ? "Đã nhận phản hồi"
          : "Chưa có phản hồi";
  return (
    <main className="min-h-dvh bg-[#F8FAFC] text-slate-900">
      <header className="flex flex-wrap items-center justify-between gap-4 border-b bg-white px-6 py-5">
        <h1 className="flex items-center gap-3 text-xl font-extrabold text-blue-900">
          <ShieldCheck />
          MoGuard · Developer Console
        </h1>
        <div className="flex flex-wrap gap-3">
          <Link className="mg-button mg-primary pressable" to="/">
            Mở ví giả lập
          </Link>
          {swagger && (
            <a
              className="mg-button mg-secondary pressable"
              href={swagger}
              target="_blank"
              rel="noopener noreferrer"
            >
              Tài liệu API (Swagger UI) ↗
            </a>
          )}
        </div>
      </header>
      <div className="mx-auto max-w-[1440px] space-y-6 p-4 md:p-8">
        <div className="flex flex-wrap justify-between gap-3 text-sm">
          <p>
            Backend /config: {connection(config)} · /evaluation: {connection(q)}
          </p>
          <button
            className="mg-button mg-secondary pressable"
            disabled={q.isFetching || config.isFetching}
            onClick={() => {
              void q.refetch();
              void config.refetch();
            }}
          >
            Làm mới dữ liệu
          </button>
        </div>
        {q.isError && (
          <p
            role="alert"
            className="rounded-xl bg-orange-50 p-4 text-orange-900"
          >
            Chưa lấy được số liệu đánh giá. {errorMessage(q.error)}
          </p>
        )}
        {q.isPending && (
          <div role="status" className="grid grid-cols-2 gap-4 lg:grid-cols-4">
            {[0, 1, 2, 3].map((i) => (
              <div key={i} className="mg-pulse h-32 rounded-2xl bg-slate-200" />
            ))}
            <span className="sr-only">Đang tải số liệu</span>
          </div>
        )}
        {d && (
          <>
            <section
              data-testid="console-metrics"
              className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4"
            >
              {[
                [
                  "Số kịch bản kiểm thử",
                  d.testCases?.toLocaleString("vi-VN") ?? "Chưa có dữ liệu",
                ],
                ["Recall (Bắt đúng lừa đảo)", percent(d.recall)],
                ["Precision (Độ chính xác can thiệp)", percent(d.precision)],
                ["Tỉ lệ làm phiền", percent(d.interruptionRate)],
                ["Tỉ lệ can thiệp mạnh", percent(d.strongInterventionRate)],
                [
                  "Tỉ lệ làm phiền (BankSim)",
                  percent(d.bankSimInterruptionRate),
                ],
                [
                  "Tỉ lệ can thiệp mạnh (BankSim)",
                  percent(d.bankSimStrongInterventionRate),
                ],
              ].map(([title, value]) => (
                <article
                  key={title}
                  className="rounded-2xl border border-blue-100 bg-white p-6 shadow-sm"
                >
                  <h2 className="text-sm text-slate-600">{title}</h2>
                  <p className="mt-4 text-3xl font-extrabold text-blue-900 tnum">
                    {value}
                  </p>
                </article>
              ))}
            </section>
            <section className="rounded-2xl border bg-white p-5">
              <h2 className="text-xl font-bold">Confusion Matrix</h2>
              <p className="mb-4 text-sm text-slate-500 tnum">
                Cập nhật: {formatVnDateTime(d.generatedAt)}
              </p>
              {d.confusionMatrix ? (
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[650px] border-separate border-spacing-2 text-center tnum">
                    <thead>
                      <tr>
                        <th scope="col">Thực tế / Kết quả</th>
                        {d.confusionMatrix.labels.map((label) => (
                          <th scope="col" key={label} className="p-3 text-xs">
                            {label}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {(["scam", "legit"] as const).map((row) => {
                        const values = d.confusionMatrix[row];
                        const total = values.reduce((a, b) => a + b, 0);
                        return (
                          <tr key={row}>
                            <th scope="row">
                              {row === "scam" ? "Lừa đảo" : "Hợp lệ"}
                              <p className="text-xs font-normal">
                                Tổng {total}
                              </p>
                            </th>
                            {d.confusionMatrix.labels.map((label, i) => {
                              const n = values[i];
                              const ratio = total > 0 ? n / total : 0;
                              return (
                                <td
                                  key={label}
                                  className={`rounded-xl border p-5 ${ratio > 0.5 ? "bg-blue-700 text-white" : ratio > 0.2 ? "bg-blue-100 text-blue-900" : "bg-blue-50 text-blue-900"}`}
                                >
                                  <strong className="block text-2xl">
                                    {n ?? "—"}
                                  </strong>
                                  <span>
                                    {total > 0 && n !== undefined
                                      ? (ratio * 100).toFixed(1) + "%"
                                      : "—"}
                                  </span>
                                </td>
                              );
                            })}
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              ) : (
                <p>Backend chưa cung cấp ma trận.</p>
              )}
            </section>
            {d.aiVerdict && (
              <section className="rounded-2xl border bg-white p-5">
                <h2 className="text-xl font-bold">
                  Kết luận AI: có và không có hồ sơ hành vi
                </h2>
                <p className="tnum">{d.aiVerdict.storyCases} câu chuyện</p>
                <div className="overflow-x-auto">
                  <table className="w-full text-left tnum">
                    <thead>
                      <tr>
                        <th>Chỉ số</th>
                        <th>Có hồ sơ</th>
                        <th>Không có hồ sơ</th>
                      </tr>
                    </thead>
                    <tbody>
                      {Object.keys(d.aiVerdict.withProfile).map((k) => (
                        <tr key={k}>
                          <th className="py-2 font-normal">{k}</th>
                          <td>{percent(d.aiVerdict!.withProfile[k])}</td>
                          <td>{percent(d.aiVerdict!.withoutProfile[k])}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            )}
          </>
        )}
        <section className="max-w-2xl space-y-4 rounded-2xl border bg-white p-6">
          <h2 className="text-xl font-bold">Quản trị dữ liệu demo</h2>
          <p className="text-sm text-slate-600">
            Khôi phục dữ liệu persona về trạng thái seed. Giao dịch phát sinh và
            thông báo sẽ bị xóa theo quy tắc backend.
          </p>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (key.trim()) setConfirm(true);
            }}
            className="space-y-3"
          >
            <label className="transfer-label">
              Mã quản trị (Admin Key)
              <div className="flex gap-2">
                <input
                  data-testid="console-admin-key"
                  type={visible ? "text" : "password"}
                  autoComplete="off"
                  className="transfer-input flex-1"
                  value={key}
                  disabled={busy}
                  onChange={(e) => {
                    setKey(e.target.value);
                    setConfirm(false);
                  }}
                />
                <button
                  type="button"
                  className="mg-icon-button pressable"
                  aria-label={visible ? "Ẩn mã quản trị" : "Hiện mã quản trị"}
                  onClick={() => setVisible(!visible)}
                >
                  {visible ? <EyeOff /> : <Eye />}
                </button>
              </div>
            </label>
            <button
              className="mg-button mg-primary pressable"
              data-testid="console-reset"
              disabled={busy || !key.trim()}
            >
              Khôi phục dữ liệu demo
            </button>
          </form>
          {confirm && (
            <div
              role="alertdialog"
              aria-label="Xác nhận khôi phục dữ liệu demo"
              className="space-y-3 rounded-xl bg-orange-50 p-4"
            >
              <p>Bạn muốn xóa dữ liệu phát sinh và khôi phục toàn bộ demo?</p>
              <button
                className="mg-button mg-primary pressable"
                disabled={busy}
                data-testid="console-reset-confirm"
                onClick={() => void reset()}
              >
                {busy ? "Đang khôi phục…" : "Xác nhận khôi phục"}
              </button>
              <button
                className="mg-button mg-secondary pressable ml-2"
                disabled={busy}
                onClick={() => setConfirm(false)}
              >
                Hủy
              </button>
            </div>
          )}
          {error && (
            <p role="alert" className="text-red-800">
              {error}
            </p>
          )}
          {result && (
            <p
              role="status"
              className="rounded-xl bg-green-100 p-4 text-green-900 tnum"
            >
              Đã khôi phục lúc {formatVnDateTime(result.resetAt)}. Đã dọn{" "}
              {result.deleted.transactions} giao dịch và{" "}
              {result.deleted.notifications} thông báo.
            </p>
          )}
        </section>
      </div>
    </main>
  );
}
