// @vitest-environment jsdom
import { beforeEach, afterEach, it, expect, vi } from "vitest";
import {
  render,
  screen,
  fireEvent,
  cleanup,
  waitFor,
  within,
} from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import { AiStoryVerifyDrawer } from "@/components/transfer/AiStoryVerifyDrawer";
import { SessionChat } from "@/components/transfer/SessionChat";
import { ChatCheckDrawer } from "@/components/transfer/ChatCheckDrawer";
import { SafeModePrompt } from "@/components/transfer/SafeModePrompt";
import { apiFetch } from "@/lib/api";
import * as api from "@/lib/transferApi";
import type { AppConfig } from "@/api/config";
const config: AppConfig = {
  demoMode: true,
  guardianWaitOptionsMinutes: [],
  effectiveGuardianWaitSeconds: 42,
  effectiveReminderSeconds: 21,
  approvalValidityMinutes: 15,
  selfConfirmValidityHours: 24,
  changeRequestAutoApplyHours: 48,
  chatMaxImages: 2,
  chatMaxImageBytes: 1000,
  chatDailyLimit: 4,
  chatSubmitWaitSeconds: 6,
  previewDebounceMs: 0,
  notificationPollSeconds: 0,
  storyMaxChars: 5000,
  storyMinChars: 30,
  storyWaitSeconds: 15,
};
let client: QueryClient;
beforeEach(() => {
  client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
  vi.stubEnv("VITE_USE_DEV_PROXY", "false");
  sessionStorage.clear();
});
afterEach(() => {
  cleanup();
  client.clear();
  vi.restoreAllMocks();
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});
it("keeps multipart boundaries browser-owned and sends text consent correctly", async () => {
  const fetcher = vi.fn().mockResolvedValue(new Response("{}"));
  vi.stubGlobal("fetch", fetcher);
  const body = api.contentForm({ text: "test chat", consent: true });
  await apiFetch("/test", {
    method: "POST",
    body,
    headers: { "Content-Type": "application/json" },
  });
  const options = fetcher.mock.calls[0][1];
  expect(options.body).toBe(body);
  expect(options.headers.has("Content-Type")).toBe(false);
  expect(body.get("consent")).toBe("true");
  expect(body.get("text")).toBe("test chat");
});
it("sends images under the repeated images field", () => {
  const body = api.contentForm({
    images: [
      new File(["1"], "one.png", { type: "image/png" }),
      new File(["2"], "two.png", { type: "image/png" }),
    ],
    consent: true,
  });
  expect(body.getAll("images")).toHaveLength(2);
  expect(body.has("text")).toBe(false);
});
it("requires consent and rejects unsupported files", () => {
  const send = vi.fn();
  const { container } = render(
    <ChatCheckDrawer
      open
      onOpenChange={() => {}}
      remainingToday={4}
      dailyLimit={4}
      maxImages={2}
      maxImageBytes={1000}
      onSubmitImages={send}
      onSubmitText={send}
    />,
  );
  fireEvent.change(container.ownerDocument.querySelector("input[type=file]")!, {
    target: { files: [new File(["text"], "a.txt", { type: "text/plain" })] },
  });
  expect(screen.getByRole("alert").textContent).toContain("JPEG");
  expect(
    (screen.getByRole("button", { name: "Kiểm tra ngay" }) as HTMLButtonElement)
      .disabled,
  ).toBe(true);
  fireEvent.click(screen.getByRole("button", { name: "Dán tin nhắn" }));
  fireEvent.change(screen.getByLabelText(/Nội dung tin nhắn/), {
    target: { value: "chat" },
  });
  expect(
    (screen.getByRole("button", { name: "Kiểm tra ngay" }) as HTMLButtonElement)
      .disabled,
  ).toBe(true);
  fireEvent.click(screen.getByRole("checkbox"));
  fireEvent.click(screen.getByRole("button", { name: "Kiểm tra ngay" }));
  expect(send).toHaveBeenCalledWith("chat");
});
it("revokes preview URLs when drawer closes", () => {
  const create = vi.fn(() => "blob:sample");
  const revoke = vi.fn();
  vi.stubGlobal(
    "URL",
    Object.assign(URL, { createObjectURL: create, revokeObjectURL: revoke }),
  );
  const props = {
    remainingToday: 4,
    dailyLimit: 4,
    maxImages: 2,
    maxImageBytes: 1000,
    onSubmitImages: vi.fn(),
    onSubmitText: vi.fn(),
    onOpenChange: vi.fn(),
  };
  const view = render(<ChatCheckDrawer {...props} open />);
  fireEvent.change(document.querySelector("input[type=file]")!, {
    target: { files: [new File(["image"], "a.png", { type: "image/png" })] },
  });
  expect(create).toHaveBeenCalled();
  view.rerender(<ChatCheckDrawer {...props} open={false} />);
  expect(revoke).toHaveBeenCalledWith("blob:sample");
});
it("requires final confirmation, preserves prompt IDs and sends story only once", async () => {
  vi.spyOn(api, "startVerification").mockResolvedValue({
    prompts: [
      { id: "OJ1", text: "Ai bảo bạn chuyển?" },
      { id: "G1", text: "Bạn biết họ ở đâu?" },
    ],
    remainingToday: 3,
  });
  const send = vi
    .spyOn(api, "submitVerificationStory")
    .mockResolvedValue({
      verdict: "PLAUSIBLE",
      verdictSource: "LLM",
      scenarioType: "OTHER",
      signals: [],
      outcome: "WARN",
      aiHold: false,
      redWarning: false,
      status: "DRAFT",
      reasons: ["Có vẻ hợp lý"],
      nextAction: "CONFIRM_WARNING",
    });
  const result = vi.fn();
  render(
    <AiStoryVerifyDrawer
      id="tx"
      open
      config={config}
      onOpenChat={() => {}}
      onCancel={async () => {}}
      onResult={result}
    />,
  );
  fireEvent.click(screen.getByRole("button", { name: "Việc làm online" }));
  await screen.findByText("Ai bảo bạn chuyển?");
  fireEvent.change(screen.getByLabelText(/Câu chuyện của bạn/), {
    target: { value: "Tôi thanh toán một dịch vụ đã kiểm tra trực tiếp." },
  });
  fireEvent.click(screen.getByRole("checkbox"));
  fireEvent.click(screen.getByRole("button", { name: "Gửi câu chuyện" }));
  expect(send).not.toHaveBeenCalled();
  const dialog = screen.getByRole("alertdialog");
  fireEvent.click(
    within(dialog).getByRole("button", { name: "Đã kể xong, gửi" }),
  );
  await screen.findByText("Tình huống có vẻ hợp lý");
  expect(send).toHaveBeenCalledTimes(1);
  expect(send.mock.calls[0][1]).toMatchObject({
    consent: true,
    text: expect.any(String),
  });
  expect(screen.queryByRole("textbox")).toBeNull();
  fireEvent.click(screen.getByRole("button", { name: "Tiếp tục" }));
  expect(result).toHaveBeenCalledWith(
    expect.objectContaining({ nextAction: "CONFIRM_WARNING" }),
  );
});
it("locks story resubmission on uncertain network result", async () => {
  vi.spyOn(api, "startVerification").mockResolvedValue({
    prompts: [],
    remainingToday: 3,
  });
  const send = vi
    .spyOn(api, "submitVerificationStory")
    .mockRejectedValue(new Error("Mất mạng"));
  render(
    <AiStoryVerifyDrawer
      id="tx"
      open
      config={config}
      onOpenChat={() => {}}
      onCancel={async () => {}}
      onResult={() => {}}
    />,
  );
  fireEvent.click(screen.getByRole("button", { name: "Khác" }));
  await waitFor(() =>
    expect((screen.getByRole("textbox") as HTMLTextAreaElement).disabled).toBe(
      false,
    ),
  );
  fireEvent.change(screen.getByRole("textbox"), {
    target: { value: "Một câu chuyện đủ dài để kiểm tra giao dịch." },
  });
  fireEvent.click(screen.getByRole("checkbox"));
  fireEvent.click(screen.getByRole("button", { name: "Gửi câu chuyện" }));
  fireEvent.click(screen.getByRole("button", { name: "Đã kể xong, gửi" }));
  await screen.findByText("Mất mạng");
  expect(screen.queryByRole("button", { name: "Gửi câu chuyện" })).toBeNull();
  expect(
    screen.getByRole("button", { name: "Kiểm tra trạng thái" }),
  ).toBeTruthy();
  expect(send).toHaveBeenCalledTimes(1);
});
it("refreshes preview after chat completes without blocking transfer inputs", async () => {
  vi.spyOn(api, "chatCheckResult").mockResolvedValue({
    chatCheckId: "chat",
    status: "DONE",
    hasScamSignals: true,
    signals: [{ type: "SECRECY", quote: "Giữ bí mật" }],
  });
  vi.spyOn(api, "submitChatCheck").mockResolvedValue({
    chatCheckId: "chat",
    status: "PROCESSING",
    remainingToday: 3,
  });
  const invalid = vi.spyOn(client, "invalidateQueries");
  render(
    <QueryClientProvider client={client}>
      <SessionChat
        sessionId="session"
        config={config}
        open
        onOpenChange={() => {}}
        onProcessing={() => {}}
      />
    </QueryClientProvider>,
  );
  fireEvent.click(screen.getByRole("button", { name: "Dán tin nhắn" }));
  fireEvent.change(screen.getByLabelText(/Nội dung tin nhắn/), {
    target: { value: "Nội dung demo" },
  });
  fireEvent.click(screen.getByRole("checkbox"));
  fireEvent.click(screen.getByRole("button", { name: "Kiểm tra ngay" }));
  await waitFor(() =>
    expect(invalid).toHaveBeenCalledWith({ queryKey: ["preview", "session"] }),
  );
});
it("shows the safe mode prompt once per user without storing chat", () => {
  const view = render(
    <MemoryRouter>
      <SafeModePrompt userId="a" />
    </MemoryRouter>,
  );
  expect(screen.getByRole("link")).toBeTruthy();
  view.unmount();
  render(
    <MemoryRouter>
      <SafeModePrompt userId="a" />
    </MemoryRouter>,
  );
  expect(screen.queryByRole("link")).toBeNull();
  expect(sessionStorage.getItem("moguard_safe_prompt_shown_a")).toBe("true");
});
