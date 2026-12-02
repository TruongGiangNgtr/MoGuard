// @vitest-environment jsdom
import { beforeEach, afterEach, it, expect, vi } from "vitest";
import {
  render,
  screen,
  cleanup,
  fireEvent,
  waitFor,
  within,
} from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import Console from "@/pages/MoGuardDeveloperConsole";
import Decision from "@/pages/ChangeRequestDecisionPage";
import Protection from "@/pages/ProtectionSettingsPage";
import { MarkScamButton } from "@/components/transfer/MarkScamButton";
import * as consoleApi from "@/lib/consoleApi";
import * as protectionApi from "@/lib/protectionApi";
import * as transferApi from "@/lib/transferApi";
import Guardians from "@/pages/GuardiansPage";
import * as guardianModule from "@/lib/guardianApi";
import { guardianApi } from "@/lib/guardianApi";
import { ApiError } from "@/lib/api";
let client: QueryClient;
const config = {
  notificationPollSeconds: 0,
  changeRequestAutoApplyHours: 36,
  guardianWaitOptionsMinutes: [15, 45, 90],
  demoMode: false,
};
const pending: protectionApi.ChangeRequest = {
  requestId: "request",
  changeType: "SHORTEN_WAIT",
  status: "PENDING",
  autoApplyAt: new Date(Date.now() + 3600000).toISOString(),
  protectedUser: { name: "Sender" },
  payload: { waitMinutes: 15 },
  canDecide: true,
};
const protection: protectionApi.Protection = {
  safeMode: "ON",
  waitMinutes: 45,
  thresholdUnusual: 1000000,
  thresholdGuardian: 5000000,
  thresholdSource: "USER",
  initialSetupDone: true,
  activeGuardianCount: 1,
  pendingChangeRequest: null,
};
beforeEach(() => {
  // jsdom has no stylesheet/animation lifecycle; let Radix unmount closed portals.
  const style = document.createElement("style");
  style.textContent = "* { animation-name: none !important; }";
  style.id = "test-no-animation";
  document.head.appendChild(style);
  client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  client.setQueryData(["config"], config);
  sessionStorage.setItem("moguard.token", "test");
  vi.spyOn(protectionApi, "getChangeRequest").mockResolvedValue(pending);
  vi.spyOn(protectionApi, "decideChangeRequest").mockResolvedValue({});
  vi.spyOn(protectionApi, "requestDisableSafeMode").mockResolvedValue({
    changeRequest: pending,
  });
  vi.spyOn(protectionApi, "withdrawChangeRequest").mockResolvedValue({});
  vi.spyOn(protectionApi.protectionApi, "get").mockResolvedValue(protection);
  vi.spyOn(guardianApi, "list").mockResolvedValue({
    myGuardians: [],
    protecting: [],
    invitationsReceived: [],
  });
  vi.spyOn(consoleApi, "consoleEvaluation").mockResolvedValue({
    generatedAt: "2026-12-01T00:00:00Z",
    testCases: 14,
    recall: 0.92,
    precision: 88.5,
    interruptionRate: null,
    strongInterventionRate: 0.11,
    bankSimInterruptionRate: 0.125,
    bankSimStrongInterventionRate: 0.04,
    confusionMatrix: {
      labels: ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"],
      scam: [1, 2, 3, 4],
      legit: [4, 0, 0, 0],
    },
  });
  vi.spyOn(consoleApi, "resetDemoData").mockResolvedValue({
    resetAt: "2026-12-01T00:00:00Z",
    deleted: { transactions: 2, notifications: 3 },
  });
});
afterEach(() => {
  cleanup();
  document.getElementById("test-no-animation")?.remove();
  client.clear();
  sessionStorage.clear();
  localStorage.clear();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});
function mount(node: import("react").ReactNode) {
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={["/change-requests/request"]}>
        <Routes>
          <Route path="/change-requests/:requestId" element={node} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}
it("shows backend metrics, handles ratio or percent and avoids fabricated missing metrics", async () => {
  mount(<Console />);
  await screen.findByText("92.0%");
  expect(screen.getByText("88.5%")).toBeTruthy();
  expect(screen.getByText("Chưa có dữ liệu")).toBeTruthy();
  expect(screen.getByText("100.0%")).toBeTruthy();
  expect(consoleApi.percent(undefined)).toBe("Chưa có dữ liệu");
});
it("requires explicit reset confirmation and never caches the runtime key", async () => {
  mount(<Console />);
  await screen.findByText("92.0%");
  const input = screen.getByLabelText("Mã quản trị (Admin Key)");
  fireEvent.change(input, { target: { value: "test-runtime-only-key" } });
  fireEvent.click(
    screen.getByRole("button", { name: "Khôi phục dữ liệu demo" }),
  );
  expect(consoleApi.resetDemoData).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Xác nhận khôi phục" }));
  await screen.findByText(/Đã khôi phục lúc/);
  expect(consoleApi.resetDemoData).toHaveBeenCalledWith(
    "test-runtime-only-key",
  );
  expect((input as HTMLInputElement).value).toBe("");
  expect(JSON.stringify(client.getMutationCache().getAll())).not.toContain(
    "test-runtime-only-key",
  );
  expect(
    JSON.stringify(
      client
        .getQueryCache()
        .getAll()
        .map((q) => q.state.data),
    ),
  ).not.toContain("test-runtime-only-key");
  expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain(
    "test-runtime-only-key",
  );
});
it("reports invalid admin keys", async () => {
  vi.mocked(consoleApi.resetDemoData).mockRejectedValue(
    new ApiError("ADMIN_KEY_INVALID", "Bad", 403),
  );
  mount(<Console />);
  fireEvent.change(screen.getByLabelText("Mã quản trị (Admin Key)"), {
    target: { value: "invalid" },
  });
  fireEvent.click(
    screen.getByRole("button", { name: "Khôi phục dữ liệu demo" }),
  );
  fireEvent.click(screen.getByRole("button", { name: "Xác nhận khôi phục" }));
  await screen.findByText("Mã quản trị không đúng");
});
it("calls reset anonymously using only the supplied admin header", async () => {
  vi.mocked(consoleApi.resetDemoData).mockRestore();
  vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
  vi.stubEnv("VITE_USE_DEV_PROXY", "false");
  const fetcher = vi.fn().mockResolvedValue(new Response("{}"));
  vi.stubGlobal("fetch", fetcher);
  await consoleApi.resetDemoData("runtime-test");
  expect(fetcher.mock.calls[0][1].headers.get("X-Admin-Key")).toBe(
    "runtime-test",
  );
  expect(fetcher.mock.calls[0][1].headers.has("Authorization")).toBe(false);
});
it("keeps current wait unchanged while a shorter-wait request is pending", async () => {
  const patch = vi
    .spyOn(protectionApi.protectionApi, "patch")
    .mockResolvedValue({ applied: {}, changeRequest: pending });
  mount(<Protection />);
  fireEvent.click(await screen.findByRole("button", { name: "15 phút" }));
  expect(patch).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Gửi yêu cầu" }));
  await waitFor(() => expect(patch).toHaveBeenCalledWith({ waitMinutes: 15 }));
  await waitFor(() =>
    expect(
      screen
        .getByRole("button", { name: "45 phút" })
        .getAttribute("aria-pressed"),
    ).toBe("true"),
  );
});
it("withdraws pending request without applying reduced settings", async () => {
  vi.mocked(protectionApi.protectionApi.get).mockResolvedValue({
    ...protection,
    pendingChangeRequest: pending,
  });
  mount(<Protection />);
  fireEvent.click(
    await screen.findByRole("button", { name: "Rút lại yêu cầu" }),
  );
  await waitFor(() =>
    expect(protectionApi.withdrawChangeRequest).toHaveBeenCalledWith("request"),
  );
  expect(
    screen
      .getByRole("button", { name: "45 phút" })
      .getAttribute("aria-pressed"),
  ).toBe("true");
});
it("handles a competing guardian decision and hides buttons", async () => {
  vi.mocked(protectionApi.decideChangeRequest).mockRejectedValue(
    new ApiError("REQUEST_ALREADY_DECIDED", "Conflict", 409),
  );
  mount(<Decision />);
  fireEvent.click(await screen.findByRole("button", { name: "Đồng ý" }));
  await screen.findAllByText("Yêu cầu đã được người thân khác xử lý.");
  expect(screen.queryByRole("button", { name: "Đồng ý" })).toBeNull();
});
it("blocks decisions when required detail or permission is absent", async () => {
  vi.mocked(protectionApi.getChangeRequest).mockResolvedValue({
    ...pending,
    protectedUser: undefined,
    canDecide: false,
  });
  mount(<Decision />);
  await screen.findByText(/Chưa có đủ thông tin người gửi/);
  expect(screen.queryByRole("button", { name: "Đồng ý" })).toBeNull();
});
it("does not offer decisions after auto-apply deadline", async () => {
  vi.mocked(protectionApi.getChangeRequest).mockResolvedValue({
    ...pending,
    autoApplyAt: "2020-01-01T00:00:00Z",
  });
  mount(<Decision />);
  await screen.findByText(/Đã tới hạn tự áp dụng/);
  expect(screen.queryByRole("button", { name: "Đồng ý" })).toBeNull();
});
it("marks scam only after confirmation and prevents duplicate clicks", async () => {
  const mark = vi
    .spyOn(transferApi, "markTransactionAsScam")
    .mockResolvedValue({});
  mount(<MarkScamButton id="tx" />);
  fireEvent.click(
    screen.getByRole("button", { name: "Đánh dấu giao dịch lừa đảo" }),
  );
  expect(mark).not.toHaveBeenCalled();
  const dialog = screen.getByRole("dialog");
  const button = within(dialog).getByRole("button", {
    name: "Xác nhận đánh dấu",
  });
  fireEvent.click(button);
  fireEvent.click(button);
  await screen.findByText("Đã đánh dấu giao dịch lừa đảo");
  expect(mark).toHaveBeenCalledTimes(1);
  expect(mark.mock.calls[0][0]).toBe("tx");
});

it.each([1, 2])(
  "explains guardian removal for %i active guardians and waits for confirmation",
  async (count) => {
    vi.mocked(guardianApi.list).mockResolvedValue({
      myGuardians: Array.from({ length: count }, (_, i) => ({
        linkId: `g${i}`,
        name: `Guardian ${i}`,
        relationLabel: null,
        status: "ACTIVE" as const,
      })),
      protecting: [],
      invitationsReceived: [],
    });
    const remove = vi
      .spyOn(guardianModule, "requestRemoveGuardian")
      .mockResolvedValue({ changeRequest: pending });
    mount(<Guardians />);
    fireEvent.click((await screen.findAllByRole("button", { name: "Xóa" }))[0]);
    expect(
      screen.getByText(
        count === 1
          ? /Đây là người thân cuối cùng/
          : /Người bị xin xóa không được duyệt/,
      ),
    ).toBeTruthy();
    expect(remove).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Gửi yêu cầu" }));
    await waitFor(() => expect(remove).toHaveBeenCalledWith("g0"));
  },
);
it("shows the pending-request conflict without changing protection", async () => {
  vi.mocked(protectionApi.requestDisableSafeMode).mockRejectedValue(
    new ApiError("CHANGE_REQUEST_PENDING_EXISTS", "Conflict", 409),
  );
  mount(<Protection />);
  fireEvent.click(
    await screen.findByRole("button", { name: "Tắt chế độ an toàn" }),
  );
  fireEvent.click(screen.getByRole("button", { name: "Gửi yêu cầu" }));
  await screen.findAllByText(/Hãy rút lại yêu cầu cũ/);
  await expect(
    vi.mocked(protectionApi.protectionApi.get).mock.results[0].value,
  ).resolves.toMatchObject({ safeMode: "ON", waitMinutes: 45 });
});
