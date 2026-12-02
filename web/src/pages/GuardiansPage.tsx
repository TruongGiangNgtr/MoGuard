import { useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { Plus } from "lucide-react";
import {
  MobileShell,
  PageHeader,
  BottomNavigation,
  GuardianCard,
} from "@/components";
import { ReductionConfirm } from "@/components/transfer/ReductionConfirm";
import { useChangeActions } from "@/hooks/usePhase7";
import { changeError } from "@/lib/changeError";
import { DrawerFrame } from "@/components/transfer/DrawerFrame";
import { useGuardians, useGuardianActions } from "@/hooks/useGuardians";
import { useConfig } from "@/hooks/useConfig";
import { ApiError, errorMessage } from "@/lib/api";
const routes = {
  home: "/",
  transfer: "/transfer",
  guardians: "/guardians",
  settings: "/settings/protection",
};
export default function GuardiansPage() {
  const nav = useNavigate();
  const query = useGuardians();
  const mutation = useGuardianActions();
  const config = useConfig();
  const lock = useRef(false);
  const removal = useChangeActions();
  const [remove, setRemove] = useState<{ id: string; name: string } | null>(
    null,
  );
  const [invite, setInvite] = useState(false);
  const [leave, setLeave] = useState<{ id: string; name: string } | null>(null);
  const [phone, setPhone] = useState("");
  const [relation, setRelation] = useState("");
  const [error, setError] = useState("");
  const data = query.data;
  const mine =
    data?.myGuardians.filter(
      (g) => g.status === "ACTIVE" || g.status === "INVITED",
    ) ?? [];
  const future = `Cần người thân đồng ý hoặc chờ ${config.data?.changeRequestAutoApplyHours ?? "…"} giờ nếu không có phản hồi`;
  async function run(
    input: Parameters<typeof mutation.mutateAsync>[0],
    message: string,
  ) {
    if (lock.current) return;
    lock.current = true;
    setError("");
    try {
      await mutation.mutateAsync(input);
      toast.success(message);
      setInvite(false);
      setLeave(null);
    } catch (e) {
      const map: Record<string, string> = {
        PHONE_NOT_REGISTERED: "Số điện thoại này chưa dùng ví",
        CANNOT_INVITE_SELF: "Bạn không thể tự mời chính mình",
        GUARDIAN_LIMIT_REACHED:
          "Bạn đã đủ tối đa 3 người thân (tính cả lời mời đang chờ)",
      };
      const text =
        e instanceof ApiError ? (map[e.code] ?? e.message) : errorMessage(e);
      setError(text);
      toast.error(text);
      void query.refetch();
    } finally {
      lock.current = false;
    }
  }
  return (
    <MobileShell
      header={<PageHeader title="Người thân" onBack={() => nav("/")} />}
      footer={
        <BottomNavigation
          activeTab="guardians"
          guardianBadgeCount={data?.invitationsReceived.length}
          onSelect={(t) => nav(routes[t])}
          onScanQr={() => nav("/transfer?qr=1")}
        />
      }
    >
      <div className="space-y-5 p-4">
        {query.isPending && <p role="status">Đang tải người thân…</p>}
        {query.isError && (
          <div role="alert">
            {errorMessage(query.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void query.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        {data && (
          <>
            <section className="space-y-3">
              <h2 className="text-lg font-bold">Lời mời nhận được</h2>
              {!data.invitationsReceived.length && (
                <p className="text-sm text-slate-500">
                  Bạn chưa có lời mời mới.
                </p>
              )}
              {data.invitationsReceived.map((g) => (
                <div key={g.linkId} className="transfer-card space-y-3">
                  <GuardianCard
                    name={g.fromName}
                    relationshipLabel={g.relationLabel ?? undefined}
                    status="INVITED"
                  />
                  <p className="text-sm">
                    Bạn chỉ xác nhận giao dịch rủi ro cao, không thấy số dư của
                    người mời.
                  </p>
                  <div className="grid grid-cols-2 gap-3">
                    <button
                      disabled={mutation.isPending}
                      className="mg-button mg-secondary pressable"
                      onClick={() =>
                        void run(
                          { action: "decline", id: g.linkId },
                          "Đã từ chối lời mời",
                        )
                      }
                    >
                      Từ chối
                    </button>
                    <button
                      disabled={mutation.isPending}
                      className="mg-button mg-primary pressable"
                      onClick={() =>
                        void run(
                          { action: "accept", id: g.linkId },
                          "Đã chấp nhận làm người thân bảo vệ, có hiệu lực ngay",
                        )
                      }
                    >
                      Chấp nhận
                    </button>
                  </div>
                </div>
              ))}
            </section>
            <section className="space-y-3">
              <h2 className="text-lg font-bold">
                Người thân bảo vệ tôi{" "}
                <span className="tnum">({mine.length}/3)</span>
              </h2>
              {!mine.length && (
                <p className="text-sm text-slate-500">
                  Chưa có người thân bảo vệ bạn. Hãy gửi lời mời để bắt đầu.
                </p>
              )}
              {mine.map((g) => (
                <div key={g.linkId}>
                  <GuardianCard
                    name={g.name}
                    phone={g.phone}
                    relationshipLabel={g.relationLabel ?? undefined}
                    status={g.status}
                    statusLabel={
                      g.status === "INVITED" ? "Đã gửi lời mời" : undefined
                    }
                    rightSlot={
                      g.status === "INVITED" ? (
                        <div>
                          <button
                            className="mg-button mg-secondary pressable"
                            disabled={mutation.isPending}
                            onClick={() =>
                              void run(
                                { action: "revoke", id: g.linkId },
                                "Đã hủy lời mời",
                              )
                            }
                          >
                            Hủy lời mời
                          </button>
                        </div>
                      ) : (
                        <button
                          className="mg-button mg-secondary pressable"
                          onClick={() => {
                            setError("");
                            setRemove({ id: g.linkId, name: g.name });
                          }}
                        >
                          Xóa
                        </button>
                      )
                    }
                  />
                  {g.status === "ACTIVE" && (
                    <p className="mt-1 text-xs text-slate-500">{future}</p>
                  )}
                </div>
              ))}
              <button
                disabled={mine.length >= 3 || mutation.isPending}
                className="mg-button mg-secondary pressable w-full gap-2 border-dashed"
                onClick={() => {
                  setError("");
                  setPhone("");
                  setRelation("");
                  setInvite(true);
                }}
              >
                <Plus size={18} />
                Mời thêm người thân (tối đa 3)
              </button>
              {mine.length >= 3 && (
                <p className="text-sm text-amber-900">
                  Đã đủ tối đa 3 người thân
                </p>
              )}
            </section>
            <section className="space-y-3">
              <h2 className="text-lg font-bold">Người tôi đang bảo vệ</h2>
              {!data.protecting.length && (
                <p className="text-sm text-slate-500">
                  Bạn chưa bảo vệ người nào.
                </p>
              )}
              {data.protecting.map((g) => (
                <GuardianCard
                  key={g.linkId}
                  name={g.name}
                  relationshipLabel={g.relationLabel ?? undefined}
                  status="ACTIVE"
                  rightSlot={
                    <button
                      disabled={mutation.isPending}
                      className="mg-button mg-secondary pressable"
                      onClick={() => {
                        setError("");
                        setLeave({ id: g.linkId, name: g.name });
                      }}
                    >
                      Rời vai trò
                    </button>
                  }
                />
              ))}
            </section>
          </>
        )}
        {error && !invite && !leave && (
          <p role="alert" className="text-sm text-red-800">
            {error}
          </p>
        )}
      </div>
      <DrawerFrame
        open={invite}
        onOpenChange={(o) => {
          if (!mutation.isPending) setInvite(o);
        }}
        title="Mời người thân bảo vệ"
        description="Người nhận cần có tài khoản ví MoGuard."
        height="75dvh"
      >
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault();
            if (/^0\d{9}$/.test(phone))
              void run(
                {
                  action: "invite",
                  phone,
                  relationLabel: relation.trim() || null,
                },
                "Đã gửi lời mời",
              );
          }}
        >
          <fieldset disabled={mutation.isPending} className="space-y-4">
            <label className="transfer-label">
              Số điện thoại
              <input
                className="transfer-input"
                type="tel"
                inputMode="tel"
                pattern="0[0-9]{9}"
                required
                maxLength={10}
                value={phone}
                onChange={(e) => setPhone(e.target.value.replace(/\D/g, ""))}
              />
            </label>
            <label className="transfer-label">
              Mối quan hệ
              <input
                className="transfer-input"
                maxLength={30}
                value={relation}
                onChange={(e) => setRelation(e.target.value)}
              />
            </label>
            <div className="flex flex-wrap gap-2">
              {["Con trai", "Con gái", "Mẹ", "Bố", "Chị/Anh", "Bạn thân"].map(
                (r) => (
                  <button
                    key={r}
                    type="button"
                    className="mg-button mg-secondary pressable text-sm"
                    onClick={() => setRelation(r)}
                  >
                    {r}
                  </button>
                ),
              )}
            </div>
            {error && (
              <p role="alert" className="text-sm text-red-800">
                {error}
              </p>
            )}
            <button
              disabled={
                !/^0\d{9}$/.test(phone) ||
                mutation.isPending ||
                mine.length >= 3
              }
              className="mg-button mg-primary pressable w-full"
            >
              {mutation.isPending ? "Đang gửi…" : "Gửi lời mời"}
            </button>
          </fieldset>
        </form>
      </DrawerFrame>
      <DrawerFrame
        open={!!leave}
        onOpenChange={(o) => {
          if (!o && !mutation.isPending) setLeave(null);
        }}
        title="Rời vai trò bảo vệ"
        description={`Bạn đang bảo vệ ${leave?.name ?? ""}.`}
        height="45dvh"
      >
        <p>
          Rời vai trò sẽ có hiệu lực ngay và người được bảo vệ sẽ nhận thông
          báo.
        </p>
        {error && (
          <p role="alert" className="mt-3 text-red-800">
            {error}
          </p>
        )}
        <div className="mt-5 grid grid-cols-2 gap-3">
          <button
            className="mg-button mg-secondary pressable"
            disabled={mutation.isPending}
            onClick={() => setLeave(null)}
          >
            Ở lại
          </button>
          <button
            className="mg-button mg-primary pressable"
            disabled={mutation.isPending}
            onClick={() => {
              if (leave)
                void run(
                  { action: "leave", id: leave.id },
                  "Đã rời vai trò bảo vệ",
                );
            }}
          >
            Xác nhận rời
          </button>
        </div>
      </DrawerFrame>
      <ReductionConfirm
        open={!!remove}
        title={`Xóa người thân ${remove?.name ?? ""}`}
        hours={config.data?.changeRequestAutoApplyHours}
        pending={removal.isPending}
        error={error}
        onClose={() => setRemove(null)}
        onConfirm={() => {
          if (!remove || lock.current) return;
          lock.current = true;
          void removal
            .mutateAsync({ action: "remove", id: remove.id })
            .then(() => {
              setRemove(null);
              toast.success("Đã gửi yêu cầu xóa người thân");
            })
            .catch((e) => {
              setError(changeError(e));
              toast.error(changeError(e));
            })
            .finally(() => {
              lock.current = false;
            });
        }}
      >
        <p>
          {mine.filter((g) => g.status === "ACTIVE").length === 1
            ? "Đây là người thân cuối cùng, xóa sẽ tạo yêu cầu tắt Chế độ an toàn gửi tới chính người thân này."
            : "Yêu cầu xóa sẽ được gửi tới các người thân bảo vệ còn lại. Người bị xin xóa không được duyệt yêu cầu này."}
        </p>
      </ReductionConfirm>
    </MobileShell>
  );
}
