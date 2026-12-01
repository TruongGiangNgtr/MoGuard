import { apiFetch } from "./api";
export interface GuardianLink {
  linkId: string;
  name: string;
  phone?: string;
  relationLabel: string | null;
  status: "ACTIVE" | "INVITED";
}
export interface Invitation {
  linkId: string;
  fromName: string;
  relationLabel: string | null;
  status: "INVITED";
}
export interface Guardians {
  myGuardians: GuardianLink[];
  protecting: GuardianLink[];
  invitationsReceived: Invitation[];
}
export type GuardianAction = "accept" | "decline" | "revoke" | "leave";
export const guardianApi = {
  list: (signal?: AbortSignal) =>
    apiFetch<Guardians>("/v1/guardians", { signal }),
  invite: (body: { phone: string; relationLabel: string | null }) =>
    apiFetch<GuardianLink>("/v1/guardians/invitations", {
      method: "POST",
      body,
    }),
  action: (id: string, action: GuardianAction) =>
    apiFetch<unknown>(
      `/v1/guardians/links/${encodeURIComponent(id)}/${action}`,
      { method: "POST" },
    ),
};

export interface GuardianRequestDetail {
  transactionId?: string;
  transactionStatus?: string;
  isScam?: boolean;
  requestId: string;
  status: string;
  protectedUser: { name: string; phone: string };
  amount: number;
  recipient: {
    displayName: string;
    bankCode?: string;
    maskedAccount?: string;
    familiarity: string;
  };
  reasons: string[];
  chatSignals: { type: string; quote: string }[];
  waitUntil: string;
  decidedByName: string | null;
  aiHold?: boolean;
  aiSummary?: {
    summary: string;
    scenarioType: string;
    signals: { type: string; quote: string }[];
  } | null;
}
export const guardianRequestApi = {
  detail: (id: string, signal?: AbortSignal) =>
    apiFetch<GuardianRequestDetail>(
      `/v1/guardian-requests/${encodeURIComponent(id)}`,
      { signal },
    ),
  decide: (id: string, decision: "APPROVE" | "REJECT") =>
    apiFetch<unknown>(
      `/v1/guardian-requests/${encodeURIComponent(id)}/decision`,
      { method: "POST", body: { decision } },
    ),
};

export const requestRemoveGuardian = (id: string) =>
  apiFetch<{ changeRequest: import("./protectionApi").ChangeRequest }>(
    `/v1/guardians/links/${encodeURIComponent(id)}/removal-request`,
    { method: "POST", body: {} },
  );
