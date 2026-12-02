import { useRef, useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate } from "react-router-dom";
import { Eye, EyeOff, ShieldCheck, Terminal, ArrowRight } from "lucide-react";
import { useAuth } from "@/hooks/useAuth";
import { errorMessage } from "@/lib/api";
import { personas, DEMO_PIN } from "@/lib/personas";
import { adultBirthDate } from "@/lib/validation";
import { MobileShell } from "@/components";
export default function AuthPage({ register = false }: { register?: boolean }) {
  const auth = useAuth();
  const navigate = useNavigate();
  const [phone, setPhone] = useState("");
  const [pin, setPin] = useState("");
  const [show, setShow] = useState(false);
  const [expanded, setExpanded] = useState(false);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);
  if (auth.token) return <Navigate to="/" replace />;
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (inFlight.current) return;
    const data = new FormData(event.currentTarget);
    setError("");
    if (!/^0\d{9}$/.test(phone) || !/^\d{6}$/.test(pin)) {
      setError(
        "Số điện thoại phải có 10 chữ số bắt đầu bằng 0; PIN gồm 6 chữ số.",
      );
      return;
    }
    const dateOfBirth = String(data.get("dateOfBirth") ?? "");
    const fullName = String(data.get("fullName") ?? "").trim();
    if (register) {
      if (!fullName) {
        setError("Vui lòng nhập họ tên.");
        return;
      }
      if (!adultBirthDate(dateOfBirth)) {
        setError(
          "Bạn phải đủ 18 tuổi để đăng ký ví. Vui lòng kiểm tra ngày sinh.",
        );
        return;
      }
      if (pin !== data.get("confirmPin")) {
        setError("Mã PIN xác nhận chưa khớp.");
        return;
      }
    }
    inFlight.current = true;
    setBusy(true);
    try {
      if (register) await auth.register({ phone, pin, dateOfBirth, fullName });
      else await auth.login({ phone, pin });
      navigate("/", { replace: true });
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }
  return (
    <MobileShell className="auth-shell">
      <div className="relative flex min-h-dvh flex-col gap-7 px-5 py-7 md:min-h-[844px]">
        <header className="flex items-center justify-between gap-2">
          <Link to="/login" className="pressable flex items-center gap-2">
            <ShieldCheck size={36} strokeWidth={1.8} />
            <span>
              <strong className="block text-xl">MoGuard</strong>
              <span className="text-xs">Ví mô phỏng Demo</span>
            </span>
          </Link>
          <Link
            to="/console"
            className="pressable auth-console"
            aria-label="Mở bảng điều khiển"
          >
            <Terminal size={18} strokeWidth={1.8} /> Console
          </Link>
        </header>
        <section className="glass-surface my-auto rounded-3xl border border-white/30 p-5 shadow-xl">
          <p className="text-sm">
            {register ? "Bắt đầu trải nghiệm" : "Chào mừng bạn trở lại"}
          </p>
          <h1 className="mb-5 mt-1 text-2xl font-extrabold tracking-tight">
            {register ? "Đăng ký ví mới" : "Đăng nhập MoGuard"}
          </h1>
          <form onSubmit={submit} className="space-y-4">
            <fieldset disabled={busy} className="space-y-4">
              <label className="auth-label">
                Số điện thoại
                <input
                  className="auth-input"
                  data-testid="login-phone"
                  name="phone"
                  type="tel"
                  autoComplete="tel"
                  inputMode="numeric"
                  required
                  pattern="0[0-9]{9}"
                  maxLength={10}
                  value={phone}
                  onChange={(e) => setPhone(e.target.value.replace(/\D/g, ""))}
                  placeholder="Nhập số điện thoại"
                />
              </label>
              {register && (
                <>
                  <label className="auth-label">
                    Họ tên
                    <input
                      className="auth-input"
                      data-testid="register-full-name"
                      name="fullName"
                      autoComplete="name"
                      required
                      maxLength={100}
                      placeholder="Họ và tên của bạn"
                    />
                  </label>
                  <label className="auth-label">
                    Ngày sinh
                    <input
                      className="auth-input"
                      data-testid="register-dob"
                      name="dateOfBirth"
                      type="date"
                      autoComplete="bday"
                      required
                    />
                  </label>
                </>
              )}
              <label className="auth-label" htmlFor="pin">
                Mã PIN (6 chữ số)
              </label>
              <div className="relative !mt-1.5">
                <input
                  id="pin"
                  data-testid="login-pin"
                  name="pin"
                  className="auth-input !mt-0 pr-14"
                  type={show ? "text" : "password"}
                  autoComplete={register ? "new-password" : "current-password"}
                  inputMode="numeric"
                  required
                  pattern="[0-9]{6}"
                  maxLength={6}
                  value={pin}
                  onChange={(e) => setPin(e.target.value.replace(/\D/g, ""))}
                />
                <button
                  type="button"
                  className="pressable mg-icon-button absolute right-1 top-1"
                  aria-label={show ? "Ẩn mã PIN" : "Hiện mã PIN"}
                  aria-pressed={show}
                  onClick={() => setShow(!show)}
                >
                  {show ? <EyeOff size={20} /> : <Eye size={20} />}
                </button>
              </div>
              {register && (
                <label className="auth-label">
                  Xác nhận mã PIN
                  <input
                    className="auth-input"
                    data-testid="register-pin-confirm"
                    name="confirmPin"
                    type="password"
                    autoComplete="new-password"
                    inputMode="numeric"
                    required
                    pattern="[0-9]{6}"
                    maxLength={6}
                  />
                </label>
              )}
              {error && (
                <p
                  role="alert"
                  className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-900"
                >
                  {error}
                </p>
              )}
              {register && (
                <p className="text-sm leading-relaxed">
                  Tài khoản mới được tặng{" "}
                  <strong className="tnum">100.000.000đ</strong> tiền giả lập.
                  Không cần OTP.
                </p>
              )}
              <button
                type="submit"
                data-testid="login-submit"
                className="pressable auth-submit"
                disabled={busy}
              >
                {busy
                  ? "Đang xử lý…"
                  : register
                    ? "Tạo ví MoGuard"
                    : "Đăng nhập"}
                <ArrowRight size={18} />
              </button>
            </fieldset>
          </form>
          <Link
            to={register ? "/login" : "/register"}
            className="pressable mt-4 flex min-h-11 items-center justify-center text-center text-sm font-semibold underline underline-offset-4"
          >
            {register
              ? "Đã có tài khoản? Đăng nhập"
              : "Chưa có tài khoản? Đăng ký ví mới"}
          </Link>
        </section>
        {!register && (
          <section className="rounded-2xl border border-white/25 bg-[#0F2557]/70 p-4">
            <h2 className="mb-3 text-sm font-bold">
              Thử nhanh (PIN: {DEMO_PIN})
            </h2>
            <div className="grid grid-cols-2 gap-2">
              {personas.slice(0, expanded ? 7 : 5).map((p) => (
                <button
                  type="button"
                  data-testid={`login-persona-${p.phone}`}
                  key={p.phone}
                  disabled={busy}
                  aria-pressed={phone === p.phone}
                  className={`pressable min-h-14 rounded-xl border p-2 text-left ${phone === p.phone ? "border-white bg-white text-blue-900" : "border-white/30 bg-white/10 text-white"}`}
                  onClick={() => {
                    setPhone(p.phone);
                    setPin(DEMO_PIN);
                    setError("");
                  }}
                >
                  <span className="block text-sm font-bold">{p.label}</span>
                  <span className="block text-xs">{p.detail}</span>
                </button>
              ))}
            </div>
            <button
              type="button"
              className="pressable mt-2 min-h-11 w-full text-sm font-semibold"
              data-testid="login-quick-toggle"
              aria-expanded={expanded}
              onClick={() => setExpanded(!expanded)}
            >
              {expanded ? "Thu gọn" : "Hiện đủ 7 persona"}
            </button>
          </section>
        )}
        <p className="text-center text-xs text-white/90">
          Ví giả lập phục vụ nghiên cứu AI chống lừa đảo.
        </p>
      </div>
    </MobileShell>
  );
}
