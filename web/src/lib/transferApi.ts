import { apiFetch } from "./api";
import type {
  ChatSignal,
  VerifyPurpose,
  VerifyQuestion,
  RiskDecision,
} from "@/types/moguard";
export interface Bank {
  code: string;
  name: string;
}
export interface Recipient {
  recipientType: "BANK" | "WALLET";
  recipientKey: string;
  displayName: string;
  bankCode?: string;
  maskedAccount?: string;
  phone?: string;
}
export type Lookup =
  | { type: "BANK"; bankCode: string; accountNumber: string }
  | { type: "WALLET"; phone: string };
export interface TransferInput {
  recipientKey: string;
  amount: number;
  note: string;
}
export interface Preview {
  decision: RiskDecision;
  redWarning: boolean;
  reasons: string[];
  hint?: string | null;
}
export interface Submitted extends Preview {
  transactionId: string;
  status: string;
  nextAction: "ENTER_PIN" | "CONFIRM_WARNING" | "WAIT_GUARDIAN" | "VERIFY";
  guardianRequest?: unknown;
}
export interface GuardianRound {
  requestId: string;
  status: string;
  waitUntil: string;
  decidedBy: string | null;
  approvalExpiresAt: string | null;
  selfConfirmDeadline: string | null;
  targets: {
    name: string;
    relationLabel: string | null;
    deliveryStatus: string;
    seen: boolean;
  }[];
}
export interface Receipt {
  isScam?: boolean;
  decision?: RiskDecision;
  redWarning?: boolean;
  verification?: { verdict: string; scenarioType: string } | null;
  aiHold?: boolean;
  aiHoldCarryOver?: { detectedAt: string; holdUntil: string } | null;
  reasons?: string[];
  guardianRequest?: GuardianRound | null;
  transactionId: string;
  status: string;
  amount: number;
  note: string | null;
  recipient: Pick<
    Recipient,
    "displayName" | "bankCode" | "maskedAccount" | "phone"
  >;
  completedAt?: string | null;
}
const tx = (id: string) => `/v1/transactions/${encodeURIComponent(id)}`;
const session = (id: string) =>
  `/v1/transfer-sessions/${encodeURIComponent(id)}`;
export const transferApi = {
  banks: (signal?: AbortSignal) => apiFetch<Bank[]>("/v1/banks", { signal }),
  lookup: (query: Lookup, signal?: AbortSignal) =>
    apiFetch<{ recipient: Recipient }>(
      `/v1/recipients/lookup?${new URLSearchParams(query)}`,
      { signal },
    ),
  decode: (payload: string) =>
    apiFetch<{
      recipient: Recipient;
      amount: number | null;
      note: string | null;
    }>("/v1/qr/decode", { method: "POST", body: { payload } }),
  createSession: () =>
    apiFetch<{ sessionId: string }>("/v1/transfer-sessions", {
      method: "POST",
    }),
  preview: (id: string, body: TransferInput, signal?: AbortSignal) =>
    apiFetch<Preview>(`${session(id)}/preview`, {
      method: "POST",
      body,
      signal,
    }),
  submit: (id: string, body: TransferInput) =>
    apiFetch<Submitted>(`${session(id)}/submit`, { method: "POST", body }),
  proceed: (id: string) =>
    apiFetch<{ status: string }>(`${tx(id)}/proceed`, { method: "POST" }),
  confirm: (id: string, pin: string, idempotencyKey: string) =>
    apiFetch<{ status: string; balance: number }>(`${tx(id)}/confirm`, {
      method: "POST",
      body: { pin },
      idempotencyKey,
    }),
  selfConfirm: (id: string, pin: string, idempotencyKey: string) =>
    apiFetch<{ status: string; balance: number }>(`${tx(id)}/self-confirm`, {
      method: "POST",
      body: { pin, acknowledged: true },
      idempotencyKey,
    }),
  resend: (id: string) =>
    apiFetch<unknown>(`${tx(id)}/guardian-request/resend`, {
      method: "POST",
      body: {},
    }),
  cancel: (id: string) =>
    apiFetch<unknown>(`${tx(id)}/cancel`, { method: "POST" }),
  detail: (id: string, signal?: AbortSignal) =>
    apiFetch<Receipt>(tx(id), { signal }),
};

export interface ChatPayload {
  images?: File[];
  text?: string;
  consent: true;
}
export interface ChatResult {
  chatCheckId: string;
  status: "PROCESSING" | "DONE" | "FAILED";
  hasScamSignals: boolean;
  signals: ChatSignal[];
  summary?: string;
}
export interface StoryResult {
  verdict: "PLAUSIBLE" | "UNCERTAIN" | "SCAM_LIKELY";
  verdictSource: string;
  scenarioType: string;
  signals: ChatSignal[];
  outcome: "WARN" | "GUARDIAN_REQUIRED";
  aiHold: boolean;
  redWarning: boolean;
  status: string;
  reasons: string[];
  nextAction: "CONFIRM_WARNING" | "WAIT_GUARDIAN";
  guardianRequest?: unknown;
}
export function contentForm(payload: ChatPayload) {
  const body = new FormData();
  payload.images?.forEach((file) => body.append("images", file));
  if (payload.text?.trim()) body.append("text", payload.text.trim());
  body.append("consent", "true");
  return body;
}
export const submitChatCheck = (id: string, payload: ChatPayload) =>
  apiFetch<{
    chatCheckId: string;
    status: "PROCESSING";
    remainingToday: number;
  }>(`${session(id)}/chat-checks`, {
    method: "POST",
    body: contentForm(payload),
  });
export const chatCheckResult = (id: string, signal?: AbortSignal) =>
  apiFetch<ChatResult>(`/v1/chat-checks/${encodeURIComponent(id)}`, { signal });
export const startVerification = (id: string, purpose: VerifyPurpose) =>
  apiFetch<{ prompts: VerifyQuestion[]; remainingToday: number }>(
    `${tx(id)}/verification/start`,
    { method: "POST", body: { purpose } },
  );
export const submitVerificationStory = (id: string, payload: ChatPayload) =>
  apiFetch<StoryResult>(`${tx(id)}/verification/story`, {
    method: "POST",
    body: contentForm(payload),
  });

export const markTransactionAsScam = (id: string) =>
  apiFetch<unknown>(`${tx(id)}/mark-scam`, { method: "POST", body: {} });
