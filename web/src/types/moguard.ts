export type RiskDecision = "ALLOW" | "WARN" | "AI_VERIFY" | "GUARDIAN_REQUIRED";
export type SafeMode = "OFF" | "ON" | "PAUSED";
export type Familiarity = "FAMILIAR" | "PREVIOUS" | "NEW";
export type TransactionType = "TRANSFER" | "GRANT" | "INCOME";
export type TransactionDirection = "IN" | "OUT";
export type VerifyPurpose =
  | "GOODS"
  | "FAMILY"
  | "DEPOSIT_SERVICE"
  | "INVESTMENT"
  | "GOVERNMENT"
  | "ONLINE_JOB"
  | "OTHER";
export interface ChatSignal {
  type: string;
  quote: string;
}
export interface VerifyQuestion {
  id: string;
  text: string;
}
export type VerifyAnswerValue = "YES" | "NO";
