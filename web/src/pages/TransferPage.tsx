import { useRef, useState } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { NumericFormat } from "react-number-format";
import { useDebounce } from "use-debounce";
import { toast } from "sonner";
import { ImagePlus, MessageSquare, Wallet } from "lucide-react";
import {
  MobileShell,
  PageHeader,
  MoneyAmount,
  StatusBadge,
  RiskPreviewCard,
  PinDrawer,
} from "@/components";
import { SessionChat } from "@/components/transfer/SessionChat";
import { AiStoryVerifyDrawer } from "@/components/transfer/AiStoryVerifyDrawer";
import { SafeModePrompt } from "@/components/transfer/SafeModePrompt";
import { DrawerFrame } from "@/components/transfer/DrawerFrame";
import { useConfig } from "@/hooks/useConfig";
import { useMe } from "@/hooks/useMe";
import {
  useBanks,
  useRecipient,
  usePreview,
  useTransfer,
} from "@/hooks/useTransfer";
import { transferApi, type Lookup, type Recipient } from "@/lib/transferApi";
import { decodeQrFromImageFile } from "@/lib/qr";
import { ApiError, errorMessage } from "@/lib/api";
export default function TransferPage() {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const config = useConfig();
  const me = useMe();
  const banks = useBanks();
  const [chatOpen, setChatOpen] = useState(false);
  const [chatProcessing, setChatProcessing] = useState(false);
  const [chatUploading, setChatUploading] = useState(false);
  const flow = useTransfer((receipt) =>
    navigate(`/transfers/${receipt.transactionId}/success`, {
      replace: true,
      state: { receipt },
    }),
  );
  const [type, setType] = useState<"BANK" | "WALLET">("BANK");
  const [bank, setBank] = useState("");
  const [account, setAccount] = useState("");
  const [phone, setPhone] = useState("");
  const [amount, setAmount] = useState<number | undefined>();
  const [note, setNote] = useState("");
  const [qrRecipient, setQrRecipient] = useState<Recipient | null>(null);
  const [qrBusy, setQrBusy] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);
  const query: Lookup | null =
    type === "BANK"
      ? bank && account
        ? { type, bankCode: bank, accountNumber: account }
        : null
      : /^0\d{9}$/.test(phone)
        ? { type, phone }
        : null;
  const signature = JSON.stringify(query);
  const [lookupSignature] = useDebounce(signature, 350);
  const lookup = useRecipient(
    signature === lookupSignature && !qrRecipient ? query : null,
  );
  const recipient =
    qrRecipient ??
    (signature === lookupSignature ? lookup.data?.recipient : undefined);
  const input =
    recipient && amount && Number.isSafeInteger(amount) && amount > 0
      ? { recipientKey: recipient.recipientKey, amount, note }
      : null;
  const inputSignature = JSON.stringify(input);
  const [previewSignature] = useDebounce(
    inputSignature,
    config.data?.previewDebounceMs ?? 0,
  );
  const preview = usePreview(
    flow.sessionId,
    config.data && inputSignature === previewSignature && !flow.active
      ? input
      : null,
  );
  const locked = flow.busy || !!flow.active || qrBusy;
  const insufficient =
    amount !== undefined && me.data !== undefined && amount > me.data.balance;
  function report(e: unknown) {
    if (e instanceof ApiError && e.code === "GUARDIAN_PENDING_EXISTS") {
      const id = (e.details as { transactionId?: string } | undefined)
        ?.transactionId;
      toast.error(
        e.message,
        id
          ? {
              action: {
                label: "Xem giao dịch",
                onClick: () =>
                  navigate(`/transfers/${encodeURIComponent(id)}/waiting`),
              },
            }
          : undefined,
      );
    } else toast.error(errorMessage(e));
  }
  async function cancel() {
    if (flow.busy) return;
    try {
      await flow.cancel();
      toast.success("Đã hủy giao dịch");
    } catch (e) {
      report(e);
    }
  }
  async function back() {
    if (flow.busy || qrBusy) return;
    try {
      if (flow.active) await flow.cancel();
      navigate("/");
    } catch (e) {
      report(e);
    }
  }
  async function submit() {
    if (
      chatUploading ||
      !input ||
      !recipient ||
      locked ||
      !flow.sessionId ||
      insufficient ||
      !me.data
    )
      return;
    try {
      const tx = await flow.submit(input, recipient);
      if (tx?.nextAction === "WAIT_GUARDIAN")
        navigate(`/transfers/${encodeURIComponent(tx.transactionId)}/waiting`, {
          replace: true,
        });
    } catch (e) {
      report(e);
    }
  }
  async function readQr(file: File) {
    if (locked) return;
    setQrBusy(true);
    try {
      const payload = await decodeQrFromImageFile(file);
      const result = await transferApi.decode(payload);
      const r = result.recipient;
      // Only apply a fully validated server response; recover the editable account from the canonical key.
      const parts = r.recipientKey.split(":");
      if (
        (r.recipientType === "BANK" &&
          (parts.length !== 3 ||
            parts[0] !== "B" ||
            !/^\d+$/.test(parts[2]))) ||
        (r.recipientType === "WALLET" &&
          (parts[0] !== "W" || !/^0\d{9}$/.test(parts[1]))) ||
        (result.amount !== null &&
          (!Number.isSafeInteger(result.amount) || result.amount <= 0)) ||
        (result.note !== null && result.note.length > 200)
      )
        throw new Error("Dữ liệu QR không hợp lệ.");
      setType(r.recipientType);
      if (r.recipientType === "BANK") {
        setBank(r.bankCode ?? parts[1]);
        setAccount(parts[2]);
      } else setPhone(r.phone ?? parts[1]);
      setQrRecipient(r);
      if (result.amount !== null) setAmount(result.amount);
      if (result.note !== null) setNote(result.note);
    } catch (e) {
      report(e);
    } finally {
      setQrBusy(false);
    }
  }
  const chat = () => {
    if (!flow.sessionId || !config.data) {
      toast.error("Chưa tải được phiên chuyển tiền hoặc cấu hình.");
      return;
    }
    setChatOpen(true);
  };
  return (
    <MobileShell
      header={
        <PageHeader
          title="Chuyển tiền"
          onBack={() => void back()}
          rightSlot={
            <button
              type="button"
              data-testid="transfer-qr-upload"
              disabled={locked}
              onClick={() => fileInput.current?.click()}
              className={`mg-button pressable gap-1 text-sm ${params.get("qr") === "1" ? "mg-primary" : "mg-secondary"}`}
            >
              <ImagePlus size={18} />
              {qrBusy ? "Đang đọc…" : "Tải ảnh QR"}
            </button>
          }
        />
      }
      footer={
        <div className="grid grid-cols-2 gap-3 p-4">
          <button
            type="button"
            disabled={flow.busy || qrBusy}
            data-testid="transfer-back"
            onClick={() => void back()}
            className="mg-button mg-secondary pressable"
          >
            Quay lại
          </button>
          <button
            type="button"
            disabled={
              locked ||
              chatUploading ||
              !input ||
              !flow.sessionId ||
              !me.data ||
              insufficient ||
              !config.data
            }
            data-testid="transfer-continue"
            onClick={() => void submit()}
            className="mg-button mg-primary pressable"
          >
            {flow.busy
              ? chatProcessing
                ? `Đang hoàn tất kiểm tra đoạn chat (tối đa ${config.data?.chatSubmitWaitSeconds}s)…`
                : "Đang xử lý…"
              : "Tiếp tục"}
          </button>
        </div>
      }
    >
      <input
        ref={fileInput}
        data-testid="transfer-qr-file"
        type="file"
        accept="image/*"
        hidden
        onChange={(e) => {
          const file = e.target.files?.[0];
          e.target.value = "";
          if (file) void readQr(file);
        }}
      />
      <div className="space-y-4 p-4">
        {!flow.sessionId && (
          <div role="status" className="text-sm text-slate-600">
            {flow.sessionError ? (
              <>
                <p role="alert">{errorMessage(flow.sessionError)}</p>
                <button
                  className="mg-button mg-secondary pressable"
                  onClick={() => void flow.retrySession()}
                  disabled={flow.busy}
                >
                  Tạo lại phiên
                </button>
              </>
            ) : (
              "Đang chuẩn bị phiên chuyển tiền…"
            )}
          </div>
        )}
        {params.get("qr") === "1" && (
          <p className="mg-info rounded-xl p-3 text-sm">
            Chọn “Tải ảnh QR” phía trên để điền người nhận từ ảnh.
          </p>
        )}
        <fieldset disabled={locked} className="min-w-0 space-y-4">
          <div className="grid grid-cols-2 gap-2">
            {(["BANK", "WALLET"] as const).map((tab) => (
              <button
                key={tab}
                type="button"
                data-testid={`transfer-tab-${tab.toLowerCase()}`}
                aria-pressed={type === tab}
                onClick={() => {
                  setType(tab);
                  setQrRecipient(null);
                }}
                className={`mg-button pressable px-2 text-sm ${type === tab ? "mg-primary" : "mg-secondary"}`}
              >
                {tab === "BANK" ? "Tài khoản ngân hàng" : "Ví MoGuard (SĐT)"}
              </button>
            ))}
          </div>
          <section className="transfer-card space-y-3">
            <h2 className="font-bold">Người nhận</h2>
            {type === "BANK" ? (
              <>
                <label className="transfer-label">
                  Ngân hàng
                  <select
                    data-testid="transfer-bank-select"
                    className="transfer-input"
                    value={bank}
                    onChange={(e) => {
                      setBank(e.target.value);
                      setQrRecipient(null);
                    }}
                  >
                    <option value="">Chọn ngân hàng</option>
                    {banks.data?.map((b) => (
                      <option key={b.code} value={b.code}>
                        {b.name}
                      </option>
                    ))}
                  </select>
                </label>
                {banks.isPending && (
                  <p role="status" className="text-sm">
                    Đang tải ngân hàng…
                  </p>
                )}
                {banks.isError && (
                  <p role="alert">
                    {errorMessage(banks.error)}
                    <button
                      type="button"
                      className="mg-button mg-secondary pressable"
                      onClick={() => void banks.refetch()}
                    >
                      Tải lại
                    </button>
                  </p>
                )}
                <label className="transfer-label">
                  Số tài khoản
                  <input
                    className="transfer-input tnum"
                    data-testid="transfer-account-input"
                    inputMode="numeric"
                    maxLength={20}
                    value={account}
                    onChange={(e) => {
                      setAccount(e.target.value.replace(/\D/g, ""));
                      setQrRecipient(null);
                    }}
                  />
                </label>
              </>
            ) : (
              <label className="transfer-label">
                Số điện thoại người nhận
                <input
                  data-testid="transfer-phone-input"
                  type="tel"
                  inputMode="tel"
                  className="transfer-input tnum"
                  maxLength={10}
                  value={phone}
                  onChange={(e) => {
                    setPhone(e.target.value.replace(/\D/g, ""));
                    setQrRecipient(null);
                  }}
                />
              </label>
            )}
            {query &&
              !recipient &&
              (signature !== lookupSignature || lookup.isFetching) && (
                <p role="status" className="text-sm">
                  Đang tra cứu người nhận…
                </p>
              )}
            {lookup.isError &&
              !qrRecipient &&
              signature === lookupSignature && (
                <p role="alert" className="text-sm text-red-800">
                  {lookup.error instanceof ApiError &&
                  lookup.error.code === "RECIPIENT_NOT_FOUND"
                    ? "Không tìm thấy tài khoản"
                    : errorMessage(lookup.error)}
                </p>
              )}
            {recipient && (
              <p
                data-testid="transfer-recipient-name"
                className="mg-info rounded-xl p-3 text-sm font-extrabold uppercase"
                role="status"
              >
                {recipient.displayName}
              </p>
            )}
          </section>
          <section className="transfer-card">
            <div className="mb-2 flex items-center gap-2 font-bold">
              <Wallet size={20} />
              Nguồn tiền · Ví MoGuard
            </div>
            {me.data ? (
              <MoneyAmount amount={me.data.balance} className="text-blue-900" />
            ) : (
              <p role="status">
                {me.isError ? errorMessage(me.error) : "Đang tải số dư…"}
              </p>
            )}
            {me.isError && (
              <button
                type="button"
                className="mg-button mg-secondary pressable"
                onClick={() => void me.refetch()}
              >
                Tải lại số dư
              </button>
            )}
          </section>
          <section className="transfer-card space-y-3">
            <label className="transfer-label text-center">
              Số tiền (đ)
              <NumericFormat
                data-testid="transfer-amount-input"
                className="transfer-input tnum text-center text-3xl font-extrabold text-blue-900"
                value={amount ?? ""}
                thousandSeparator="."
                decimalSeparator=","
                decimalScale={0}
                allowNegative={false}
                inputMode="numeric"
                isAllowed={({ floatValue }) =>
                  floatValue === undefined || Number.isSafeInteger(floatValue)
                }
                onValueChange={({ floatValue }) => setAmount(floatValue)}
                placeholder="0"
              />
            </label>
            {insufficient && (
              <p role="alert" className="text-sm text-red-800">
                Số tiền vượt quá số dư hiện có
              </p>
            )}
            {input &&
              !flow.active &&
              (inputSignature !== previewSignature || preview.isFetching) && (
                <RiskPreviewCard decision="ALLOW" reasons={[]} isLoading />
              )}
            {input &&
              !flow.active &&
              inputSignature === previewSignature &&
              preview.data && <RiskPreviewCard {...preview.data} />}
            {preview.isError && inputSignature === previewSignature && (
              <p role="alert" className="text-sm text-amber-900">
                Chưa xem trước được rủi ro. Khi tiếp tục, hệ thống sẽ đánh giá
                lại giao dịch.
              </p>
            )}
            <label className="transfer-label">
              Nội dung (tùy chọn)
              <textarea
                data-testid="transfer-note-input"
                className="transfer-input min-h-24"
                maxLength={200}
                value={note}
                onChange={(e) => setNote(e.target.value)}
              />
              <span className="text-xs font-normal text-slate-500 tnum">
                {note.length}/200 ký tự
              </span>
            </label>
          </section>
        </fieldset>
        <button
          type="button"
          data-testid="transfer-chat-open"
          onClick={chat}
          className="mg-button mg-secondary pressable w-full gap-2 rounded-2xl border-dashed text-sm"
        >
          <MessageSquare size={20} />
          Nhờ AI kiểm tra đoạn chat (tùy chọn)
        </button>
        {flow.sessionId && config.data && (
          <SessionChat
            key={flow.sessionId}
            sessionId={flow.sessionId}
            config={config.data}
            open={chatOpen}
            onOpenChange={setChatOpen}
            onProcessing={setChatProcessing}
            onUploading={setChatUploading}
          />
        )}
        {!flow.active &&
          me.data?.safeMode === "OFF" &&
          preview.data?.redWarning && (
            <SafeModePrompt key={me.data.id} userId={me.data.id} />
          )}
        {flow.active &&
          !flow.pinOpen &&
          flow.active.nextAction !== "CONFIRM_WARNING" && (
            <div className="transfer-card space-y-3">
              <StatusBadge
                variant="safe-paused"
                label="Giao dịch chưa hoàn tất"
              />
              <p className="text-sm">
                {flow.active.nextAction === "VERIFY"
                  ? "Hãy kể rõ tình huống để AI xác minh giao dịch."
                  : "Hãy hủy giao dịch hiện tại để sửa thông tin hoặc thử lại."}
              </p>
              <button
                type="button"
                disabled={flow.busy}
                data-testid="transfer-pending-cancel"
                className="mg-button mg-secondary pressable"
                onClick={() => void cancel()}
              >
                Hủy giao dịch
              </button>
            </div>
          )}
      </div>
      <DrawerFrame
        open={
          !chatOpen &&
          !!flow.active &&
          flow.active.nextAction === "CONFIRM_WARNING"
        }
        onOpenChange={(open) => {
          if (!open) void cancel();
        }}
        testId="warn-drawer"
        title="Kiểm tra trước khi chuyển"
        description="Xem lại thông tin và lưu ý của giao dịch."
        height="75dvh"
        footer={
          <div className="grid grid-cols-2 gap-3">
            <button
              type="button"
              disabled={flow.busy}
              data-testid="warn-cancel"
              onClick={() => void cancel()}
              className="mg-button mg-secondary pressable"
            >
              Hủy giao dịch
            </button>
            <button
              type="button"
              disabled={flow.busy}
              data-testid="warn-proceed"
              onClick={() => void flow.proceed().catch(report)}
              className="mg-button mg-primary pressable"
            >
              Vẫn chuyển
            </button>
          </div>
        }
      >
        {flow.active && (
          <div className="space-y-4">
            <p className="font-bold text-blue-900">
              {flow.active.recipient.displayName}
            </p>
            <MoneyAmount amount={flow.active.input.amount} size="lg" />
            <p className="break-words text-sm">{flow.active.input.note}</p>
            <RiskPreviewCard {...flow.active} />
            {me.data?.safeMode === "OFF" && flow.active.redWarning && (
              <SafeModePrompt key={me.data.id} userId={me.data.id} />
            )}
            <p className="text-sm">
              Nếu có ai đang hối thúc bạn chuyển tiền, hãy dừng lại và kiểm tra.
            </p>
            <button
              type="button"
              data-testid="warn-chat-open"
              onClick={chat}
              className="mg-button mg-secondary pressable w-full"
            >
              Nhờ AI kiểm tra đoạn chat
            </button>
          </div>
        )}
      </DrawerFrame>
      {flow.active?.nextAction === "VERIFY" && config.data && (
        <AiStoryVerifyDrawer
          key={flow.active.transactionId}
          id={flow.active.transactionId}
          config={config.data}
          open={!chatOpen}
          onOpenChat={chat}
          onCancel={async () => {
            await flow.cancel();
            setChatOpen(false);
            toast.success("Đã hủy giao dịch");
          }}
          onResult={(result) => {
            flow.applyVerification(result);
            if (result.nextAction === "WAIT_GUARDIAN")
              navigate(
                `/transfers/${encodeURIComponent(flow.active!.transactionId)}/waiting`,
                { replace: true },
              );
          }}
        />
      )}
      <PinDrawer
        key={flow.pinRevision}
        open={flow.pinOpen}
        onOpenChange={(open) => {
          if (!open) void cancel();
        }}
        amount={flow.active?.input.amount}
        subtitle={
          flow.active
            ? `Chuyển đến ${flow.active.recipient.displayName}`
            : undefined
        }
        error={flow.pinError}
        isSubmitting={flow.busy}
        onComplete={(pin) => void flow.confirm(pin).catch(report)}
      />
    </MobileShell>
  );
}
