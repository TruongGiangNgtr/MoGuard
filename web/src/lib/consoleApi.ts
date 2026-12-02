import { apiFetch } from "./api";
export interface Evaluation {
  generatedAt: string;
  testCases: number;
  recall: number | null;
  precision: number | null;
  interruptionRate: number | null;
  recallExtended?: number | null;
  bankSimInterruptionRate?: number | null;
  strongInterventionRate?: number | null;
  bankSimStrongInterventionRate?: number | null;
  confusionMatrix: { labels: string[]; scam: number[]; legit: number[] };
  aiVerdict?: {
    storyCases: number;
    withProfile: Record<string, number | null>;
    withoutProfile: Record<string, number | null>;
  };
}
export interface ResetResult {
  resetAt: string;
  deleted: { transactions: number; notifications: number };
}
export const consoleEvaluation = (signal?: AbortSignal) =>
  apiFetch<Evaluation>("/v1/console/evaluation", { signal, anonymous: true });
export const resetDemoData = (adminKey: string) =>
  apiFetch<ResetResult>("/v1/admin/demo-reset", {
    method: "POST",
    headers: { "X-Admin-Key": adminKey },
    body: {},
    anonymous: true,
  });
export const percent = (value: number | null | undefined) =>
  typeof value === "number" && Number.isFinite(value)
    ? `${(value <= 1 ? value * 100 : value).toFixed(1)}%`
    : "Chưa có dữ liệu";
