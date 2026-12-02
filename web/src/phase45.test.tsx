// @vitest-environment jsdom
import { beforeEach, afterEach, it, expect, vi } from "vitest";
import {
  render,
  screen,
  cleanup,
  fireEvent,
  waitFor,
  renderHook,
  act,
} from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter, Routes, Route } from "react-router-dom";
import Waiting from "@/pages/MoGuardWaitingRelative";
import Approval from "@/pages/MoGuardRelativeApproval";
import { transferApi, type Receipt } from "@/lib/transferApi";
import { guardianRequestApi } from "@/lib/guardianApi";
import {
  mergeNotifications,
  notificationPath,
  type Notification,
} from "@/lib/notificationApi";
import { notificationApi } from "@/lib/notificationApi";
import { useNotifications } from "@/hooks/useNotifications";
import { ApiError } from "@/lib/api";
import { remaining, terminal } from "@/hooks/useGuardianFlow";
let client: QueryClient;
const future = () => new Date(Date.now() + 60000).toISOString();
const transaction = (): Receipt => ({
  transactionId: "tx",
  status: "SELF_CONFIRM_AVAILABLE",
  amount: 1000,
  note: null,
  recipient: { displayName: "Receiver" },
  guardianRequest: {
    requestId: "r",
    status: "WAIT_EXPIRED",
    waitUntil: new Date().toISOString(),
    approvalExpiresAt: future(),
    selfConfirmDeadline: future(),
    decidedBy: null,
    targets: [],
  },
});
beforeEach(() => {
  client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  client.setQueryData(["config"], {
    notificationPollSeconds: 0,
    demoMode: true,
    effectiveGuardianWaitSeconds: 42,
    effectiveReminderSeconds: 21,
  });
  vi.spyOn(transferApi, "detail").mockResolvedValue(transaction());
  vi.spyOn(transferApi, "confirm").mockResolvedValue({
    status: "COMPLETED",
    balance: 0,
  });
  vi.spyOn(transferApi, "selfConfirm").mockResolvedValue({
    status: "COMPLETED",
    balance: 0,
  });
  vi.spyOn(transferApi, "resend").mockResolvedValue({});
  vi.spyOn(guardianRequestApi, "detail").mockResolvedValue({
    requestId: "r",
    status: "PENDING",
    protectedUser: { name: "Sender", phone: "0900000001" },
    amount: 1000,
    recipient: {
      displayName: "Receiver",
      maskedAccount: "123456789",
      familiarity: "NEW",
    },
    reasons: ["Risk"],
    chatSignals: [],
    waitUntil: future(),
    decidedByName: null,
  });
  vi.spyOn(guardianRequestApi, "decide").mockResolvedValue({});
});
afterEach(() => {
  cleanup();
  client.clear();
  vi.restoreAllMocks();
});
function mount(approval = false) {
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter
        initialEntries={[
          approval ? "/guardian-requests/r" : "/transfers/tx/waiting",
        ]}
      >
        <Routes>
          <Route path="/transfers/:id/waiting" element={<Waiting />} />
          <Route path="/guardian-requests/:requestId" element={<Approval />} />
          <Route path="/transfers/:id/success" element={<p>Receipt</p>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}
it("merges overlap by ID, updates read flags and preserves history", () => {
  const n: Notification = {
    notificationId: "1",
    templateCode: "N06",
    createdAt: "2026-12-01T01:00:00Z",
    read: false,
    title: "Title",
    body: "Body",
    action: { type: "GUARDIAN_REQUEST", refId: "a/b" },
  };
  const old = { serverTime: "one", unreadCount: 1, items: [n] };
  const next = mergeNotifications(old, {
    serverTime: "two",
    unreadCount: 1,
    items: [
      { ...n, read: true },
      { ...n, notificationId: "2", createdAt: "2026-12-01T02:00:00Z" },
    ],
  });
  expect(next.items.map((x) => x.notificationId)).toEqual(["2", "1"]);
  expect(next.items[1].read).toBe(true);
  expect(notificationPath(n)).toBe("/guardian-requests/a%2Fb");
  expect(next.serverTime).toBe("two");
});
it("uses absolute timestamps and terminal status boundaries", () => {
  expect(
    remaining("2026-12-01T01:00:00Z", Date.parse("2026-12-01T00:59:18Z")),
  ).toBe(42);
  expect(
    remaining("2026-12-01T01:00:00Z", Date.parse("2026-12-01T01:00:01Z")),
  ).toBe(0);
  expect(terminal("COMPLETED")).toBe(true);
  expect(terminal("SELF_CONFIRM_AVAILABLE")).toBe(false);
});
it("requires acknowledgement and hides self confirmation for AI holds", async () => {
  const view = transaction();
  view.aiHold = true;
  vi.mocked(transferApi.detail).mockResolvedValue(view);
  mount();
  await screen.findByText("Gửi lại cho người thân");
  expect(screen.queryByText("Tự xác nhận giao dịch")).toBeNull();
  expect(transferApi.selfConfirm).not.toHaveBeenCalled();
});
it("gates self confirmation on acknowledgement", async () => {
  mount();
  const button = await screen.findByRole("button", {
    name: "Tự xác nhận giao dịch",
  });
  expect((button as HTMLButtonElement).disabled).toBe(true);
  fireEvent.click(screen.getByRole("checkbox"));
  expect((button as HTMLButtonElement).disabled).toBe(false);
});
it("redirects completed notifications to receipt", async () => {
  vi.mocked(transferApi.detail).mockResolvedValue({
    ...transaction(),
    status: "COMPLETED",
  });
  mount();
  await screen.findByText("Receipt");
});
it("masks recipient details and locks decisions when another guardian wins", async () => {
  vi.mocked(guardianRequestApi.decide).mockRejectedValue(
    new ApiError("REQUEST_ALREADY_DECIDED", "Conflict", 409, {
      decidedByName: "Other Guardian",
    }),
  );
  mount(true);
  fireEvent.click(
    await screen.findByRole("button", { name: "Duyệt giao dịch" }),
  );
  await screen.findByText("Yêu cầu này đã được xử lý bởi Other Guardian");
  expect(screen.queryByRole("button", { name: "Duyệt giao dịch" })).toBeNull();
  expect(screen.queryByText("123456789")).toBeNull();
  expect(screen.getByText(/6789/)).toBeTruthy();
});
it("shows AI summary and chat signals in plain Vietnamese, not raw codes", async () => {
  vi.mocked(guardianRequestApi.detail).mockResolvedValue({
    ...(await guardianRequestApi.detail("r")),
    reasons: ["First reason", "Second reason"],
    aiSummary: {
      summary: "Summary text",
      scenarioType: "AUTHORITY_IMPERSONATION",
      signals: [{ type: "SECRECY", quote: "keep it secret" }],
    },
    chatSignals: [{ type: "SAFE_ACCOUNT", quote: "safe account" }],
  });
  mount(true);
  await screen.findByText("Summary text");
  expect(screen.getByText("Second reason")).toBeTruthy();
  expect(
    screen.getByText("Giả danh công an, tòa án, ngân hàng, cơ quan nhà nước"),
  ).toBeTruthy();
  expect(screen.getByText("Yêu cầu giữ bí mật:")).toBeTruthy();
  expect(screen.getByText("Tài khoản tạm giữ:")).toBeTruthy();
  expect(document.body.textContent).not.toMatch(
    /AUTHORITY_IMPERSONATION|SECRECY|SAFE_ACCOUNT/,
  );
});
it("locks expired requests without waiting for a decision error", async () => {
  vi.mocked(guardianRequestApi.detail).mockResolvedValue({
    ...(await guardianRequestApi.detail("r")),
    waitUntil: new Date(Date.now() - 1000).toISOString(),
  });
  mount(true);
  await screen.findByText("Yêu cầu này đã hết hạn");
  expect(screen.queryByRole("button", { name: "Duyệt giao dịch" })).toBeNull();
});
it("does not render private request data after forbidden response", async () => {
  vi.mocked(guardianRequestApi.detail).mockRejectedValue(
    new ApiError("FORBIDDEN", "No", 403),
  );
  mount(true);
  await screen.findByText("Bạn không có quyền xem yêu cầu xác nhận này");
  expect(screen.queryByText("Sender")).toBeNull();
});
it("retries confirmation with the same UUID after network uncertainty and rotates after invalid PIN", async () => {
  vi.mocked(transferApi.detail).mockResolvedValue({
    ...transaction(),
    status: "APPROVED",
  });
  vi.mocked(transferApi.confirm)
    .mockRejectedValueOnce(new ApiError("NETWORK_ERROR", "Network", 0))
    .mockRejectedValueOnce(new ApiError("INVALID_PIN", "Invalid", 422));
  mount();
  fireEvent.click(
    await screen.findByRole("button", { name: "Chuyển ngay (Nhập PIN)" }),
  );
  fireEvent.change(screen.getByLabelText("Mã PIN 6 chữ số"), {
    target: { value: "111111" },
  });
  await screen.findAllByText("Network");
  fireEvent.change(screen.getByLabelText("Mã PIN 6 chữ số"), {
    target: { value: "111111" },
  });
  await screen.findAllByText("Invalid");
  expect(vi.mocked(transferApi.confirm).mock.calls[0][2]).toBe(
    vi.mocked(transferApi.confirm).mock.calls[1][2],
  );
  fireEvent.change(screen.getByLabelText("Mã PIN 6 chữ số"), {
    target: { value: "111111" },
  });
  await waitFor(() => expect(transferApi.confirm).toHaveBeenCalledTimes(3));
  expect(vi.mocked(transferApi.confirm).mock.calls[2][2]).not.toBe(
    vi.mocked(transferApi.confirm).mock.calls[1][2],
  );
});

it("passes the last serverTime on subsequent polls and merges overlapping results", async () => {
  sessionStorage.setItem("moguard.token", "feed-test");
  const list = vi.spyOn(notificationApi, "list").mockResolvedValue({
    serverTime: "2026-12-01T00:00:00Z",
    unreadCount: 0,
    items: [],
  });
  const { result } = renderHook(() => useNotifications(), {
    wrapper: ({ children }) => (
      <QueryClientProvider client={client}>{children}</QueryClientProvider>
    ),
  });
  await waitFor(() => expect(result.current.data?.serverTime).toBe("2026-12-01T00:00:00Z"));
  list.mockResolvedValue({
    serverTime: "2026-12-01T00:00:03Z",
    unreadCount: 0,
    items: [],
  });
  await act(async () => {
    await result.current.refetch();
  });
  expect(list.mock.calls[1][0]).toBe("2026-12-01T00:00:00Z");
  await waitFor(() =>
    expect(result.current.data?.serverTime).toBe("2026-12-01T00:00:03Z"),
  );
  sessionStorage.clear();
});
it("sends self-confirm acknowledgement and idempotency header on the wire", async () => {
  vi.mocked(transferApi.selfConfirm).mockRestore();
  vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
  vi.stubEnv("VITE_USE_DEV_PROXY", "false");
  const fetcher = vi.fn().mockResolvedValue(
    new Response(JSON.stringify({ status: "COMPLETED", balance: 0 }), {
      status: 200,
    }),
  );
  vi.stubGlobal("fetch", fetcher);
  try {
    await transferApi.selfConfirm("tx", "111111", "uuid-test");
    const [url, options] = fetcher.mock.calls[0];
    expect(url).toBe("https://api.test/v1/transactions/tx/self-confirm");
    expect(options.headers.get("Idempotency-Key")).toBe("uuid-test");
    expect(JSON.parse(options.body)).toEqual({
      pin: "111111",
      acknowledged: true,
    });
  } finally {
    vi.unstubAllEnvs();
    vi.unstubAllGlobals();
  }
});
