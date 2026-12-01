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
