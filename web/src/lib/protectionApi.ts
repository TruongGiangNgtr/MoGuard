import { apiFetch } from "./api";
import type { SafeMode } from "@/types/moguard";
export interface Protection {
  safeMode: SafeMode;
  waitMinutes: number;
  thresholdUnusual: number | null;
  thresholdGuardian: number | null;
  thresholdSource: "AI" | "DEFAULT" | "USER";
  initialSetupDone: boolean;
  activeGuardianCount: number;
  pendingChangeRequest: ChangeRequest | null;
}
export interface Suggestion {
  thresholdUnusual: number;
  thresholdGuardian: number;
  source: "AI" | "DEFAULT" | "USER";
  basedOnTransactions: number | null;
}
export interface Thresholds {
  thresholdUnusual: number;
  thresholdGuardian: number;
}
export type ProtectionPatch = Partial<Thresholds & { waitMinutes: number }>;
export interface EnableInput extends Thresholds {
  acknowledged: true;
  waitMinutes: number;
  usualAmountAnswer: number | null;
}
export function thresholdPatch(
  current: Thresholds,
  next: Thresholds,
): ProtectionPatch {
  if (
    !Number.isSafeInteger(next.thresholdUnusual) ||
    !Number.isSafeInteger(next.thresholdGuardian) ||
    next.thresholdUnusual <= 0 ||
    next.thresholdUnusual >= next.thresholdGuardian
  )
    throw new Error(
      "Ngưỡng bất thường phải lớn hơn 0 và nhỏ hơn ngưỡng người thân.",
    );
  return {
    ...(next.thresholdUnusual !== current.thresholdUnusual
      ? { thresholdUnusual: next.thresholdUnusual }
      : {}),
    ...(next.thresholdGuardian !== current.thresholdGuardian
      ? { thresholdGuardian: next.thresholdGuardian }
      : {}),
  };
}
export const protectionApi = {
  get: (signal?: AbortSignal) =>
    apiFetch<Protection>("/v1/protection", { signal }),
  suggestion: (usualAmount: number | null, signal?: AbortSignal) =>
    apiFetch<Suggestion>(
      `/v1/protection/suggestion${usualAmount !== null ? `?usualAmount=${usualAmount}` : ""}`,
      { signal },
    ),
  enable: (body: EnableInput) =>
    apiFetch<Protection>("/v1/protection/enable", { method: "POST", body }),
  patch: (body: ProtectionPatch) =>
    apiFetch<{
      applied?: ProtectionPatch;
      changeRequest?: ChangeRequest | null;
    }>("/v1/protection", { method: "PATCH", body }),
};

export interface ChangeRequest {
  requestId: string;
  changeType: string;
  status: string;
  autoApplyAt: string;
  protectedUser?: { id?: string; name: string };
  payload?: {
    thresholdUnusual?: number;
    thresholdGuardian?: number;
    waitMinutes?: number;
    guardianName?: string;
    linkId?: string;
  };
  canDecide?: boolean;
}
export const changeLabels: Record<string, string> = {
  DISABLE_SAFE_MODE: "Tắt chế độ an toàn",
  RAISE_THRESHOLD: "Nâng ngưỡng bảo vệ",
  SHORTEN_WAIT: "Rút ngắn khoảng chờ",
  REMOVE_GUARDIAN: "Xóa người thân",
};
const changePath = (id: string) =>
  `/v1/protection/change-requests/${encodeURIComponent(id)}`;
export const requestDisableSafeMode = () =>
  apiFetch<{ changeRequest: ChangeRequest }>("/v1/protection/disable", {
    method: "POST",
    body: {},
  });
export const getChangeRequest = (id: string, signal?: AbortSignal) =>
  apiFetch<ChangeRequest>(changePath(id), { signal });
export const withdrawChangeRequest = (id: string) =>
  apiFetch<unknown>(`${changePath(id)}/withdraw`, { method: "POST", body: {} });
export const decideChangeRequest = (
  id: string,
  decision: "APPROVE" | "REJECT",
) =>
  apiFetch<unknown>(`${changePath(id)}/decision`, {
    method: "POST",
    body: { decision },
  });
