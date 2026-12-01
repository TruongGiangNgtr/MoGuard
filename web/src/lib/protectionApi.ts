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
  pendingChangeRequest: unknown;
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
  if (
    next.thresholdUnusual > current.thresholdUnusual ||
    next.thresholdGuardian > current.thresholdGuardian
  )
    throw new Error(
      "Nâng ngưỡng là thao tác giảm bảo vệ, sẽ hoàn thiện ở Phase 7.",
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
    apiFetch<{ applied: ProtectionPatch; changeRequest: unknown }>(
      "/v1/protection",
      { method: "PATCH", body },
    ),
};
