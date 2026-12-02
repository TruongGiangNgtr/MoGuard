import { useRef, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { NumericFormat } from "react-number-format";
import { useDebounce } from "use-debounce";
import { ShieldCheck, Plus } from "lucide-react";
import { toast } from "sonner";
import {
  MobileShell,
  PageHeader,
  BottomNavigation,
  MoneyAmount,
  StatusBadge,
  GuardianCard,
} from "@/components";
import { ReductionConfirm } from "@/components/transfer/ReductionConfirm";
import { useChangeActions } from "@/hooks/usePhase7";
import { changeLabels } from "@/lib/protectionApi";
import { changeError } from "@/lib/changeError";
import { formatVnDateTime } from "@/lib/format";
import { DrawerFrame } from "@/components/transfer/DrawerFrame";
import {
  useProtection,
  useProtectionActions,
  useProtectionSuggestion,
} from "@/hooks/useProtection";
import { useGuardians } from "@/hooks/useGuardians";
import { useConfig } from "@/hooks/useConfig";
import { errorMessage } from "@/lib/api";
import {
  thresholdPatch,
  type Protection,
  type Thresholds,
  type Suggestion,
  type EnableInput,
  type ProtectionPatch,
} from "@/lib/protectionApi";
import type { AppConfig } from "@/api/config";
const routes = {
  home: "/",
  transfer: "/transfer",
  guardians: "/guardians",
  settings: "/settings/protection",
};
const sources = {
  AI: "AI cá nhân hóa",
  DEFAULT: "Mặc định",
  USER: "Tự điều chỉnh",
};
const waitLabel = (n: number) => (n % 60 === 0 ? `${n / 60} giờ` : `${n} phút`);
function AmountField({
  label,
  value,
  onChange,
}: {
  label: string;
  value: number | null;
  onChange: (value: number | null) => void;
}) {
  return (
    <label className="transfer-label">
      {label}
      <NumericFormat
        className="transfer-input tnum"
        value={value ?? ""}
        thousandSeparator="."
        decimalSeparator=","
        decimalScale={0}
        allowNegative={false}
        inputMode="numeric"
        suffix=" đ"
        onValueChange={(v) => onChange(v.floatValue ?? null)}
        isAllowed={(v) =>
          v.floatValue === undefined || Number.isSafeInteger(v.floatValue)
        }
      />
    </label>
  );
}
function WaitOptions({
  config,
  value,
  onChange,
  disabled,
}: {
  config: AppConfig;
  value: number;
  onChange: (n: number) => void;
  disabled: boolean;
}) {
  return (
    <div className="space-y-3">
      <div
        role="group"
        aria-label="Thời gian chờ người thân"
        className="flex flex-wrap gap-2"
      >
        {config.guardianWaitOptionsMinutes.map((n) => (
          <button
            type="button"
            key={n}
            disabled={disabled}
            aria-pressed={value === n}
            className={`mg-button pressable ${value === n ? "mg-primary" : "mg-secondary"}`}
            onClick={() => onChange(n)}
          >
            {waitLabel(n)}
          </button>
        ))}
      </div>
      {config.demoMode && (
        <p className="mg-info rounded-xl border p-3 text-sm tnum">
          Đang bật DEMO_MODE: thời gian chờ thực tế rút gọn còn{" "}
          {config.effectiveGuardianWaitSeconds} giây.
        </p>
      )}
    </div>
  );
}
function ThresholdFields({
  value,
  onChange,
}: {
  value: Thresholds;
  onChange: (v: Thresholds) => void;
}) {
  return (
    <>
      <AmountField
        label="Ngưỡng bất thường"
        value={value.thresholdUnusual || null}
        onChange={(n) => onChange({ ...value, thresholdUnusual: n ?? 0 })}
      />
      <AmountField
        label="Ngưỡng người thân"
        value={value.thresholdGuardian || null}
        onChange={(n) => onChange({ ...value, thresholdGuardian: n ?? 0 })}
      />
    </>
  );
}
function validThresholds(v: Thresholds) {
  return (
    Number.isSafeInteger(v.thresholdUnusual) &&
    Number.isSafeInteger(v.thresholdGuardian) &&
    v.thresholdUnusual > 0 &&
    v.thresholdUnusual < v.thresholdGuardian
  );
}
function EnableConsent({ disabled, onEnable, children }: {
  disabled: boolean;
  onEnable: () => void;
  children: React.ReactNode;
}) {
  const [acknowledged, setAcknowledged] = useState(false);
  return (
    <div className="space-y-3">
      <p className="text-sm text-slate-700">
        Nếu AI phát hiện khả năng lừa đảo cao, giao dịch sẽ bị tạm giữ và chỉ
        được chuyển khi người thân duyệt. AI và người thân hỗ trợ cân nhắc;
        bạn vẫn chịu trách nhiệm với giao dịch của mình.
      </p>
      <label className="flex min-h-11 cursor-pointer items-start gap-3 rounded-xl border border-slate-300 p-3 text-sm">
        <input
          type="checkbox"
          className="mt-0.5 size-5 shrink-0 accent-blue-700"
          checked={acknowledged}
          disabled={disabled}
          onChange={(event) => setAcknowledged(event.target.checked)}
        />
        Tôi hiểu và đồng ý với khoảng chờ, việc tạm giữ và trách nhiệm của mình.
      </label>
      <button
        type="button"
        className="mg-button mg-primary pressable w-full"
        disabled={disabled || !acknowledged}
        onClick={() => { if (acknowledged && !disabled) onEnable(); }}
      >
        {children}
      </button>
    </div>
  );
}
function SetupFields({
  suggestion,
  config,
  protection,
  usualAmount,
  pending,
  saving,
  onEnable,
}: {
  suggestion: Suggestion;
  config: AppConfig;
  protection: Protection;
  usualAmount: number | null;
  pending: boolean;
  saving: boolean;
  onEnable: (body: EnableInput) => void;
}) {
  // Initialize once per answer; background refetches must not erase manual edits.
  const [value, setValue] = useState<Thresholds>(() => ({
    thresholdUnusual: suggestion.thresholdUnusual,
    thresholdGuardian: suggestion.thresholdGuardian,
  }));
  const [wait, setWait] = useState(protection.waitMinutes);
  const valid = validThresholds(value);
  return (
    <div className="space-y-4">
      <p className="text-sm text-slate-600">
        {suggestion.source === "AI"
          ? `Nguồn: AI từ thói quen 6 tháng gần nhất (${suggestion.basedOnTransactions ?? 0} giao dịch)`
          : suggestion.source === "DEFAULT"
            ? "Nguồn: Mức mặc định theo nhóm tuổi"
            : "Nguồn: Tự điều chỉnh"}
      </p>
      <ThresholdFields value={value} onChange={setValue} />
      {!valid && (
        <p role="alert" className="text-sm text-red-800">
          Ngưỡng bất thường phải lớn hơn 0 và nhỏ hơn ngưỡng người thân.
        </p>
      )}
      <h3 className="font-bold">Thời gian chờ người thân</h3>
      <WaitOptions
        config={config}
        value={wait}
        onChange={setWait}
        disabled={pending}
      />
      <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950">
        Giao dịch rủi ro cao có thể mất tối đa {waitLabel(wait)} để chờ người
        thân xác nhận; giao dịch thông thường không bị ảnh hưởng.
      </p>
      <EnableConsent
        disabled={
          pending || !valid || !config.guardianWaitOptionsMinutes.includes(wait)
        }
        onEnable={() =>
          onEnable({
            ...value,
            acknowledged: true,
            waitMinutes: wait,
            usualAmountAnswer: usualAmount,
          })
        }
      >
        {saving ? "Đang bật…" : "Bật chế độ an toàn"}
      </EnableConsent>
    </div>
  );
}
function Setup({
  config,
  protection,
  pending,
  onEnable,
}: {
  config: AppConfig;
  protection: Protection;
  pending: boolean;
  onEnable: (body: EnableInput) => void;
}) {
  const [amount, setAmount] = useState<number | null>(null);
  const [debounced] = useDebounce(amount, 400);
  const suggestion = useProtectionSuggestion(
    debounced,
    amount === null || amount > 0,
  );
  return (
    <section className="transfer-card space-y-4">
      <fieldset disabled={pending} className="space-y-4">
        <AmountField
          label="Mỗi lần bạn thường chuyển khoảng bao nhiêu? (tùy chọn)"
          value={amount}
          onChange={setAmount}
        />
        {amount === 0 && (
          <p role="alert" className="text-sm text-red-800">
            Hãy nhập số tiền lớn hơn 0 hoặc để trống.
          </p>
        )}
        {suggestion.isPending && <p role="status">Đang lấy ngưỡng đề xuất…</p>}
        {suggestion.isError && (
          <div role="alert">
            {errorMessage(suggestion.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void suggestion.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        {suggestion.data && (
          <SetupFields
            key={debounced ?? "empty"}
            suggestion={suggestion.data}
            config={config}
            protection={protection}
            usualAmount={debounced}
            saving={pending}
            pending={
              pending ||
              amount !== debounced ||
              amount === 0 ||
              suggestion.isError
            }
            onEnable={onEnable}
          />
        )}
      </fieldset>
    </section>
  );
}
function TightenForm({
  current,
  pending,
  future,
  onSave,
}: {
  current: Thresholds;
  pending: boolean;
  future: string;
  onSave: (body: ProtectionPatch) => void;
}) {
  const [value, setValue] = useState(current);
  const increases =
    value.thresholdUnusual > current.thresholdUnusual ||
    value.thresholdGuardian > current.thresholdGuardian;
  let patch: ProtectionPatch = {};
  let validation = "";
  try {
    patch = thresholdPatch(current, value);
  } catch (e) {
    validation = errorMessage(e);
  }
  return (
    <form
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault();
        if (!validation && Object.keys(patch).length) onSave(patch);
      }}
    >
      <fieldset disabled={pending} className="space-y-4">
        <ThresholdFields value={value} onChange={setValue} />
        {increases ? (
          <p
            role="alert"
            className="rounded-xl bg-orange-100 p-3 text-sm text-orange-900"
          >
            Nâng ngưỡng là thao tác giảm bảo vệ. {future}
          </p>
        ) : validation ? (
          <p role="alert" className="text-sm text-red-800">
            {validation}
          </p>
        ) : Object.keys(patch).length > 0 ? (
          <p className="text-sm text-emerald-800">
            Tăng bảo vệ · Có hiệu lực ngay
          </p>
        ) : (
          <p className="text-sm text-slate-500">
            Nhập ngưỡng mới để thay đổi bảo vệ.
          </p>
        )}
        <button
          className="mg-button mg-primary pressable w-full"
          disabled={pending || !!validation || !Object.keys(patch).length}
        >
          {pending ? "Đang lưu…" : "Lưu ngưỡng bảo vệ"}
        </button>
      </fieldset>
    </form>
  );
}
export default function ProtectionSettingsPage() {
  const nav = useNavigate();
  const query = useProtection();
  const guardians = useGuardians();
  const configQuery = useConfig();
  const mutation = useProtectionActions();
  const lock = useRef(false);
  const changes = useChangeActions();
  const [reduction, setReduction] = useState<
    { kind: "disable" } | { kind: "patch"; body: ProtectionPatch } | null
  >(null);
  const [edit, setEdit] = useState(false);
  const [error, setError] = useState("");
  const p = query.data;
  const config = configQuery.data;
  const mine =
    guardians.data?.myGuardians.filter(
      (g) => g.status === "ACTIVE" || g.status === "INVITED",
    ) ?? [];
  const future = `Cần người thân đồng ý hoặc chờ ${config?.changeRequestAutoApplyHours ?? "…"} giờ nếu không ai phản hồi; từ chối sẽ hủy yêu cầu. Cài đặt cũ vẫn áp dụng trong khi chờ.`;
  async function save(
    input: Parameters<typeof mutation.mutateAsync>[0],
    message: string,
  ) {
    if (lock.current) return;
    lock.current = true;
    setError("");
    try {
      const result = await mutation.mutateAsync(input);
      setEdit(false);
      setReduction(null);
      toast.success(
        "changeRequest" in result && result.changeRequest
          ? "Đã gửi yêu cầu giảm bảo vệ; cài đặt cũ vẫn áp dụng"
          : message,
      );
    } catch (e) {
      const text = changeError(e);
      setError(text);
      toast.error(text);
      void query.refetch();
    } finally {
      lock.current = false;
    }
  }
  async function change(action: Parameters<typeof changes.mutateAsync>[0]) {
    if (lock.current) return;
    lock.current = true;
    setError("");
    try {
      await changes.mutateAsync(action);
      setReduction(null);
      toast.success(
        action.action === "withdraw"
          ? "Đã rút lại yêu cầu giảm bảo vệ"
          : "Đã gửi yêu cầu giảm bảo vệ",
      );
    } catch (e) {
      setError(changeError(e));
      toast.error(changeError(e));
    } finally {
      lock.current = false;
    }
  }
  function requestReduction(value: NonNullable<typeof reduction>) {
    setError("");
    if (p?.pendingChangeRequest) {
      toast.error(
        "Bạn đang có một yêu cầu giảm bảo vệ chờ xử lý. Hãy rút lại yêu cầu cũ trước khi gửi yêu cầu mới.",
      );
      return;
    }
    setReduction(value);
  }
  const enable = (body: EnableInput) =>
    void save({ action: "enable", body }, "Đã bật chế độ an toàn");
  const thresholds =
    p && p.thresholdUnusual !== null && p.thresholdGuardian !== null
      ? {
          thresholdUnusual: p.thresholdUnusual,
          thresholdGuardian: p.thresholdGuardian,
        }
      : null;
  return (
    <MobileShell
      header={
        <PageHeader title="Chuyển tiền an toàn" onBack={() => nav("/")} />
      }
      footer={
        <BottomNavigation
          activeTab="settings"
          guardianBadgeCount={guardians.data?.invitationsReceived.length}
          onSelect={(t) => nav(routes[t])}
          onScanQr={() => nav("/transfer?qr=1")}
        />
      }
    >
      <div className="space-y-5 p-4">
        {(query.isPending || configQuery.isPending) && (
          <p role="status">Đang tải cài đặt bảo vệ…</p>
        )}
        {(query.isError || configQuery.isError) && (
          <div role="alert">
            {errorMessage(query.error ?? configQuery.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => {
                void query.refetch();
                void configQuery.refetch();
              }}
            >
              Thử lại
            </button>
          </div>
        )}
        {p && config && (
          <>
            {p.pendingChangeRequest && (
              <section className="rounded-2xl border border-orange-200 bg-orange-50 p-4 space-y-3">
                <h2 className="font-bold">
                  Đang chờ:{" "}
                  {changeLabels[p.pendingChangeRequest.changeType] ??
                    p.pendingChangeRequest.changeType}
                </h2>
                <p className="tnum">
                  Tự áp dụng:{" "}
                  {formatVnDateTime(p.pendingChangeRequest.autoApplyAt)}
                </p>
                <p className="text-sm">
                  Trong thời gian chờ, cài đặt bảo vệ cũ vẫn đang áp dụng đầy
                  đủ.
                </p>
                <button
                  className="mg-button mg-secondary pressable"
                  disabled={changes.isPending}
                  onClick={() =>
                    void change({
                      action: "withdraw",
                      id: p.pendingChangeRequest!.requestId,
                    })
                  }
                >
                  Rút lại yêu cầu
                </button>
              </section>
            )}
            <section
              className={`space-y-3 rounded-[20px] p-5 ${p.safeMode === "PAUSED" ? "border border-orange-300 bg-orange-100 text-orange-900" : "bg-[var(--brand-navy-deep)] text-white"}`}
            >
              <ShieldCheck size={32} strokeWidth={1.8} />
              <h2 className="text-xl font-extrabold">
                {p.safeMode === "ON"
                  ? "Chế độ an toàn đang BẬT"
                  : p.safeMode === "PAUSED"
                    ? "Chế độ an toàn đang TẠM DỪNG"
                    : "Bật chế độ an toàn"}
              </h2>
              <StatusBadge
                label={
                  p.safeMode === "ON"
                    ? "Đang bảo vệ"
                    : p.safeMode === "PAUSED"
                      ? "Tạm dừng"
                      : "Chưa bật"
                }
                variant={
                  p.safeMode === "ON"
                    ? "safe-on"
                    : p.safeMode === "PAUSED"
                      ? "safe-paused"
                      : "safe-off"
                }
                dot
              />
              <p className="text-sm">
                AI học từ thói quen 6 tháng gần nhất của bạn để bảo vệ giao
                dịch. Người thân xác nhận các giao dịch rủi ro cao.
              </p>
              {p.safeMode === "ON" && (
                <>
                  <button
                    className="mg-button mg-secondary pressable"
                    disabled={changes.isPending || mutation.isPending}
                    onClick={() => requestReduction({ kind: "disable" })}
                  >
                    Tắt chế độ an toàn
                  </button>
                  <p className="text-xs">{future}</p>
                </>
              )}
              {p.safeMode === "PAUSED" && (
                <>
                  <p className="text-sm">
                    Tất cả người thân đã rời vai trò bảo vệ. Ví đang tạm áp dụng
                    lớp nền (chỉ cảnh báo WARN). Hãy thêm ít nhất 1 người thân
                    mới để tiếp tục chế độ an toàn.
                  </p>
                  <Link
                    className="mg-button mg-secondary pressable"
                    to="/guardians"
                  >
                    Thêm người thân mới
                  </Link>
                  {p.activeGuardianCount > 0 && (
                    <p className="text-sm font-semibold">
                      Đã có người thân bảo vệ. Bạn có thể bật lại với cài đặt
                      trước đó.
                    </p>
                  )}
                </>
              )}
            </section>
            {p.safeMode !== "ON" && p.activeGuardianCount < 1 && (
              <section className="transfer-card space-y-3">
                <p>
                  Cần ít nhất 1 người thân đã chấp nhận lời mời để bật Chế độ an
                  toàn
                </p>
                <Link
                  className="mg-button mg-primary pressable"
                  to="/guardians"
                >
                  Mời người thân ngay
                </Link>
                <button disabled className="mg-button mg-secondary w-full">
                  Bật chế độ an toàn
                </button>
              </section>
            )}
            {p.safeMode === "OFF" &&
              !p.initialSetupDone &&
              p.activeGuardianCount >= 1 && (
                <Setup
                  config={config}
                  protection={p}
                  pending={mutation.isPending}
                  onEnable={enable}
                />
              )}
            {p.safeMode !== "ON" &&
              p.initialSetupDone &&
              p.activeGuardianCount >= 1 &&
              thresholds && (
                <section className="transfer-card space-y-3">
                  <p>Khôi phục ngưỡng và khoảng chờ đã thiết lập trước đó.</p>
                  <p className="text-sm">
                    Giao dịch rủi ro cao có thể mất tối đa{" "}
                    {waitLabel(p.waitMinutes)} để chờ người thân xác nhận; giao
                    dịch thông thường không bị ảnh hưởng.
                  </p>
                  <EnableConsent
                    disabled={mutation.isPending}
                    onEnable={() =>
                      enable({
                        ...thresholds,
                        acknowledged: true,
                        waitMinutes: p.waitMinutes,
                        usualAmountAnswer: null,
                      })
                    }
                  >
                    Bật lại chế độ an toàn
                  </EnableConsent>
                </section>
              )}
            {thresholds && p.initialSetupDone && (
              <section className="transfer-card space-y-3">
                <h2 className="text-lg font-bold">Ngưỡng bảo vệ hiện hành</h2>
                <span className="inline-block rounded-full bg-blue-50 px-3 py-1 text-xs font-semibold text-blue-900">
                  Nguồn: {sources[p.thresholdSource]}
                </span>
                <p className="text-sm">Ngưỡng bất thường</p>
                <MoneyAmount amount={thresholds.thresholdUnusual} />
                <p className="text-sm">Ngưỡng người thân</p>
                <MoneyAmount amount={thresholds.thresholdGuardian} />
                <p className="text-sm text-slate-600">
                  Tự động cập nhật hằng tháng (tăng tối đa 20%).
                </p>
                {p.safeMode === "ON" && (
                  <button
                    className="mg-button mg-secondary pressable"
                    onClick={() => {
                      setError("");
                      setEdit(true);
                    }}
                  >
                    Điều chỉnh ngưỡng
                  </button>
                )}
              </section>
            )}
            {p.safeMode === "ON" && (
              <section className="transfer-card space-y-3">
                <h2 className="text-lg font-bold">Thời gian chờ người thân</h2>
                <WaitOptions
                  config={config}
                  value={p.waitMinutes}
                  disabled={mutation.isPending}
                  onChange={(n) => {
                    if (n < p.waitMinutes)
                      requestReduction({
                        kind: "patch",
                        body: { waitMinutes: n },
                      });
                    else if (n > p.waitMinutes)
                      void save(
                        { action: "patch", body: { waitMinutes: n } },
                        "Đã kéo dài thời gian chờ, có hiệu lực ngay",
                      );
                  }}
                />
                <p className="text-xs text-slate-500">
                  Rút ngắn khoảng chờ: {future}
                </p>
              </section>
            )}
            <section className="space-y-3">
              <h2 className="text-lg font-bold">
                Người thân bảo vệ{" "}
                {guardians.data && (
                  <span className="tnum">({mine.length}/3)</span>
                )}
              </h2>
              {guardians.isPending && <p role="status">Đang tải người thân…</p>}
              {guardians.isError && (
                <div role="alert">
                  {errorMessage(guardians.error)}
                  <button
                    className="mg-button mg-secondary pressable"
                    onClick={() => void guardians.refetch()}
                  >
                    Thử lại
                  </button>
                </div>
              )}
              {guardians.data && !mine.length && (
                <p className="text-sm text-slate-500">
                  Chưa có người thân bảo vệ.
                </p>
              )}
              {mine.map((g) => (
                <GuardianCard
                  key={g.linkId}
                  name={g.name}
                  phone={g.phone}
                  relationshipLabel={g.relationLabel ?? undefined}
                  status={g.status}
                  statusLabel={
                    g.status === "INVITED" ? "Đã gửi lời mời" : undefined
                  }
                />
              ))}
              <Link
                className="mg-button mg-secondary pressable w-full gap-2 border-dashed"
                to="/guardians"
              >
                <Plus size={18} />
                Mời thêm người thân (tối đa 3)
              </Link>
            </section>
          </>
        )}
        {error && !edit && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
      </div>
      <DrawerFrame
        open={edit && !reduction && p?.safeMode === "ON"}
        onOpenChange={(o) => {
          if (!mutation.isPending) setEdit(o);
        }}
        title="Điều chỉnh ngưỡng"
        description="Hạ ngưỡng áp dụng ngay; nâng ngưỡng cần gửi yêu cầu."
        height="70dvh"
      >
        {edit && thresholds && (
          <TightenForm
            current={thresholds}
            pending={mutation.isPending}
            future={future}
            onSave={(body) => {
              if (
                (body.thresholdUnusual ?? thresholds.thresholdUnusual) >
                  thresholds.thresholdUnusual ||
                (body.thresholdGuardian ?? thresholds.thresholdGuardian) >
                  thresholds.thresholdGuardian
              )
                requestReduction({ kind: "patch", body });
              else
                void save(
                  { action: "patch", body },
                  "Đã tăng bảo vệ, có hiệu lực ngay",
                );
            }}
          />
        )}
        {error && (
          <p role="alert" className="mt-3 text-red-800">
            {error}
          </p>
        )}
      </DrawerFrame>
      <ReductionConfirm
        open={!!reduction}
        title={
          reduction?.kind === "disable"
            ? "Yêu cầu tắt chế độ an toàn"
            : "Xác nhận thay đổi bảo vệ"
        }
        hours={config?.changeRequestAutoApplyHours}
        pending={mutation.isPending || changes.isPending}
        error={error}
        onClose={() => setReduction(null)}
        onConfirm={() => {
          if (reduction?.kind === "disable") void change({ action: "disable" });
          else if (reduction)
            void save(
              { action: "patch", body: reduction.body },
              "Đã cập nhật các thay đổi được áp dụng",
            );
        }}
      >
        {reduction?.kind === "patch" && (
          <div className="space-y-2">
            {reduction.body.thresholdUnusual !== undefined && (
              <p>
                Ngưỡng bất thường mới:{" "}
                <MoneyAmount amount={reduction.body.thresholdUnusual} />
              </p>
            )}
            {reduction.body.thresholdGuardian !== undefined && (
              <p>
                Ngưỡng người thân mới:{" "}
                <MoneyAmount amount={reduction.body.thresholdGuardian} />
              </p>
            )}
            {reduction.body.waitMinutes !== undefined && (
              <p>Khoảng chờ mới: {waitLabel(reduction.body.waitMinutes)}</p>
            )}
            <p className="text-sm">
              Phần tăng bảo vệ (nếu có) áp dụng ngay; phần giảm bảo vệ cần được
              duyệt.
            </p>
          </div>
        )}
      </ReductionConfirm>
    </MobileShell>
  );
}
