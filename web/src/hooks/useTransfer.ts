import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  transferApi,
  type Lookup,
  type TransferInput,
  type Submitted,
  type Recipient,
  type Receipt,
} from "@/lib/transferApi";
import { ApiError } from "@/lib/api";
export function useBanks() {
  return useQuery({
    queryKey: ["banks"],
    queryFn: ({ signal }) => transferApi.banks(signal),
    staleTime: Infinity,
  });
}
export function useRecipient(query: Lookup | null) {
  return useQuery({
    queryKey: ["recipient", query],
    enabled: !!query,
    queryFn: ({ signal }) => transferApi.lookup(query!, signal),
    retry: false,
    staleTime: 0,
  });
}
export function usePreview(id: string | null, input: TransferInput | null) {
  return useQuery({
    queryKey: ["preview", id, input],
    enabled: !!id && !!input,
    queryFn: ({ signal }) => transferApi.preview(id!, input!, signal),
    retry: false,
    staleTime: 0,
  });
}
export function useReceipt(id: string, initialData?: Receipt) {
  return useQuery({
    queryKey: ["receipt", id],
    queryFn: ({ signal }) => transferApi.detail(id, signal),
    initialData: initialData?.transactionId === id ? initialData : undefined,
  });
}
export function useTransfer(onCompleted: (receipt: Receipt) => void) {
  const client = useQueryClient();
  const [sessionId, setSessionId] = useState<string | null>(null);
  const [sessionError, setSessionError] = useState<unknown>(null);
  const sessionPromise = useRef<Promise<{ sessionId: string }> | null>(null);
  const [active, setActive] = useState<
    (Submitted & { input: TransferInput; recipient: Recipient }) | null
  >(null);
  const [pinOpen, setPinOpen] = useState(false);
  const [pinError, setPinError] = useState("");
  const [pinRevision, setPinRevision] = useState(0);
  const pendingPin = useRef<string | null>(null);
  const key = useRef<string | null>(null);
  const locked = useRef(false);
  const [busy, setBusy] = useState(false);
  const create = useMutation({
    mutationFn: transferApi.createSession,
    retry: false,
  });
  const submitMutation = useMutation({
    mutationFn: ({ id, input }: { id: string; input: TransferInput }) =>
      transferApi.submit(id, input),
    retry: false,
  });
  const confirmMutation = useMutation({
    mutationFn: ({ id, pin, key }: { id: string; pin: string; key: string }) =>
      transferApi.confirm(id, pin, key),
    retry: false,
  });
  const createFn = create.mutateAsync;
  useEffect(() => {
    let mounted = true;
    sessionPromise.current ??= createFn();
    sessionPromise.current
      .then((r) => {
        if (mounted) setSessionId(r.sessionId);
      })
      .catch((e) => {
        if (mounted) setSessionError(e);
      });
    return () => {
      mounted = false;
    };
  }, [createFn]);
  async function retrySession() {
    if (locked.current) return;
    locked.current = true;
    setBusy(true);
    setSessionError(null);
    try {
      sessionPromise.current = createFn();
      setSessionId((await sessionPromise.current).sessionId);
    } catch (e) {
      setSessionError(e);
    } finally {
      locked.current = false;
      setBusy(false);
    }
  }
  async function guard<T>(fn: () => Promise<T>): Promise<T | undefined> {
    if (locked.current) return;
    locked.current = true;
    setBusy(true);
    try {
      return await fn();
    } finally {
      locked.current = false;
      setBusy(false);
    }
  }
  async function submit(input: TransferInput, recipient: Recipient) {
    return guard(async () => {
      if (!sessionId || active) return;
      const result = await submitMutation.mutateAsync({ id: sessionId, input });
      setActive({ ...result, input, recipient });
      setPinError("");
      if (result.nextAction === "ENTER_PIN") {
        key.current = crypto.randomUUID();
        setPinOpen(true);
      }
      return result;
    });
  }
  async function proceed() {
    return guard(async () => {
      if (!active) return;
      await transferApi.proceed(active.transactionId);
      setActive({ ...active, nextAction: "ENTER_PIN", status: "AWAITING_PIN" });
      key.current = crypto.randomUUID();
      setPinError("");
      setPinOpen(true);
    });
  }
  async function renewSession() {
    setSessionId(null);
    setSessionError(null);
    try {
      sessionPromise.current = createFn();
      setSessionId((await sessionPromise.current).sessionId);
    } catch (error) {
      setSessionError(error);
    }
  }
  async function cancel() {
    return guard(async () => {
      if (!active) return;
      await transferApi.cancel(active.transactionId);
      setActive(null);
      setPinOpen(false);
      setPinError("");
      pendingPin.current = null;
      key.current = null;
      await renewSession();
    });
  }
  async function confirm(pin: string) {
    return guard(async () => {
      if (!active || !key.current) return;
      if (pendingPin.current !== null && pendingPin.current !== pin) {
        setPinRevision((v) => v + 1);
        setPinError(
          "Kết quả lần gửi trước chưa rõ. Hãy nhập lại cùng mã PIN để gửi lại đúng yêu cầu.",
        );
        return;
      }
      pendingPin.current = pin;
      try {
        const result = await confirmMutation.mutateAsync({
          id: active.transactionId,
          pin,
          key: key.current,
        });
        if (result.status !== "COMPLETED")
          throw new Error(
            "Giao dịch chưa hoàn tất. Vui lòng kiểm tra lại trạng thái.",
          );
        const receipt: Receipt = {
          transactionId: active.transactionId,
          status: "COMPLETED",
          amount: active.input.amount,
          note: active.input.note,
          recipient: active.recipient,
        };
        setPinOpen(false);
        setActive(null);
        pendingPin.current = null;
        key.current = null;
        void client.invalidateQueries({ queryKey: ["me"] });
        void client.invalidateQueries({ queryKey: ["transactions"] });
        onCompleted(receipt);
      } catch (e) {
        setPinRevision((v) => v + 1);
        if (e instanceof ApiError && e.code === "INVALID_PIN") {
          pendingPin.current = null;
          key.current = crypto.randomUUID();
          setPinError("Mã PIN chưa đúng. Gợi ý demo: 111111");
          return;
        }
        if (e instanceof ApiError && e.code === "INSUFFICIENT_BALANCE") {
          setPinOpen(false);
          // Unlock editing only after cancellation succeeds; otherwise keep a retry-cancel action.
          await transferApi.cancel(active.transactionId);
          setActive(null);
          pendingPin.current = null;
          key.current = null;
          await renewSession();
          void client.invalidateQueries({ queryKey: ["me"] });
        } else {
          setPinError(
            "Chưa xác nhận được kết quả. Bạn có thể nhập lại PIN để thử lại an toàn.",
          );
        }
        throw e;
      }
    });
  }
  function applyVerification(result: {
    status: string;
    reasons: string[];
    nextAction: "CONFIRM_WARNING" | "WAIT_GUARDIAN";
    outcome: "WARN" | "GUARDIAN_REQUIRED";
    redWarning: boolean;
  }) {
    setActive((current) =>
      current ? { ...current, ...result, decision: result.outcome } : null,
    );
  }
  return {
    applyVerification,
    sessionId,
    sessionError,
    retrySession,
    active,
    pinOpen,
    pinError,
    pinRevision,
    busy,
    submit,
    proceed,
    cancel,
    confirm,
  };
}

export {
  useTransactionDetail,
  useSelfConfirmTransaction,
  useResendGuardianRequest,
} from "./useGuardianFlow";

export { useChatCheckResult } from "./useAiTransfer";

export { useMarkTransactionAsScam } from "./usePhase7";
