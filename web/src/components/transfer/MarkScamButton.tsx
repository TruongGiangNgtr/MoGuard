import { useRef, useState } from "react";
import { useMarkTransactionAsScam } from "@/hooks/usePhase7";
import { DrawerFrame } from "./DrawerFrame";
import { errorMessage } from "@/lib/api";
export function MarkScamButton({
  id,
  marked,
  nested = false,
}: {
  id: string;
  marked?: boolean;
  nested?: boolean;
}) {
  const q = useMarkTransactionAsScam();
  const [open, setOpen] = useState(false);
  const [done, setDone] = useState(false);
  const [error, setError] = useState("");
  const lock = useRef(false);
  return (
    <>
      {marked || done ? (
        <p role="status" className="text-sm text-red-800">
          Đã đánh dấu giao dịch lừa đảo
        </p>
      ) : (
        <button
          className="mg-button mg-secondary pressable w-full text-red-800"
          onClick={() => {
            setError("");
            setOpen(true);
          }}
        >
          Đánh dấu giao dịch lừa đảo
        </button>
      )}
      <DrawerFrame
        nested={nested}
        open={open}
        onOpenChange={(v) => {
          if (!q.isPending) setOpen(v);
        }}
        title="Đánh dấu giao dịch lừa đảo"
        description="Kiểm tra kỹ giao dịch trước khi xác nhận."
        height="45dvh"
      >
        <p>
          Giao dịch bị đánh dấu lừa đảo sẽ được loại khỏi dữ liệu học thói quen
          của AI.
        </p>
        {error && (
          <p role="alert" className="mt-3 text-red-800">
            {error}
          </p>
        )}
        <button
          className="mg-button mg-primary pressable mt-4 w-full"
          disabled={q.isPending}
          onClick={() => {
            if (lock.current) return;
            lock.current = true;
            void q
              .mutateAsync(id)
              .then(() => {
                setDone(true);
                setOpen(false);
              })
              .catch((e) => setError(errorMessage(e)))
              .finally(() => {
                lock.current = false;
              });
          }}
        >
          Xác nhận đánh dấu
        </button>
      </DrawerFrame>
    </>
  );
}
