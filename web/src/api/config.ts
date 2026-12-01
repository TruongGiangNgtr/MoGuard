import { api } from "./client";

export interface AppConfig {
  storyMaxChars?: number;
  storyMinChars?: number;
  storyWaitSeconds?: number;
  defaultStoryPrompts?: string[];
  demoMode: boolean;
  guardianWaitOptionsMinutes: number[];
  effectiveGuardianWaitSeconds: number;
  effectiveReminderSeconds: number;
  approvalValidityMinutes: number;
  selfConfirmValidityHours: number;
  changeRequestAutoApplyHours: number;
  chatMaxImages: number;
  chatMaxImageBytes: number;
  chatDailyLimit: number;
  chatSubmitWaitSeconds: number;
  previewDebounceMs: number;
  notificationPollSeconds: number;
}

export const getConfig = () => api.get<AppConfig>("/v1/config");
export const getHealth = () => api.get<unknown>("/health");
