// @vitest-environment jsdom
import { StrictMode, type ReactNode } from "react";
import { afterEach, beforeEach, describe, it, expect, vi } from "vitest";
import {
  act,
  cleanup,
  render,
  renderHook,
  screen,
  waitFor,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter, Routes, Route } from "react-router-dom";
import { useTransfer, usePreview } from "@/hooks/useTransfer";
import { transferApi, type Submitted } from "@/lib/transferApi";
import { ApiError, apiFetch } from "@/lib/api";
import TransferPage from "@/pages/TransferPage";
import TransferSuccessPage from "@/pages/TransferSuccessPage";
const recipient = {
  recipientType: "WALLET" as const,
  recipientKey: "W:0900000002",
  displayName: "Test recipient",
  phone: "0900000002",
};
const input = {
  recipientKey: recipient.recipientKey,
  amount: 3000000,
  note: "Test",
};
const allowed: Submitted = {
  transactionId: "tx1",
  status: "AWAITING_PIN",
  nextAction: "ENTER_PIN",
  decision: "ALLOW",
  redWarning: false,
  reasons: [],
};
let client: QueryClient;
function wrapper({ children }: { children: ReactNode }) {
  return (
    <StrictMode>
      <QueryClientProvider client={client}>{children}</QueryClientProvider>
    </StrictMode>
  );
}
beforeEach(() => {
  client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  vi.spyOn(transferApi, "createSession").mockResolvedValue({ sessionId: "s1" });
  vi.spyOn(transferApi, "submit").mockResolvedValue(allowed);
  vi.spyOn(transferApi, "proceed").mockResolvedValue({
    status: "AWAITING_PIN",
  });
  vi.spyOn(transferApi, "cancel").mockResolvedValue({ status: "CANCELLED" });
  vi.spyOn(transferApi, "confirm").mockResolvedValue({
    status: "COMPLETED",
    balance: 1,
  });
});
afterEach(() => {
  cleanup();
  client.clear();
  vi.restoreAllMocks();
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  sessionStorage.clear();
});
async function setup() {
  const done = vi.fn();
  const view = renderHook(() => useTransfer(done), { wrapper });
  await waitFor(() => expect(view.result.current.sessionId).toBe("s1"));
  return { ...view, done };
}
describe("transfer confirmation lifecycle", () => {
  it("creates one session in StrictMode and submits only once on rapid double clicks", async () => {
    const { result } = await setup();
    expect(transferApi.createSession).toHaveBeenCalledTimes(1);
    await act(async () => {
      await Promise.all([
        result.current.submit(input, recipient),
        result.current.submit(input, recipient),
      ]);
    });
    expect(transferApi.submit).toHaveBeenCalledTimes(1);
    expect(result.current.pinOpen).toBe(true);
  });
  it("rotates the key and clears the PIN after INVALID_PIN", async () => {
    const { result, done } = await setup();
    await act(async () => {
      await result.current.submit(input, recipient);
    });
    vi.mocked(transferApi.confirm).mockRejectedValueOnce(
      new ApiError("INVALID_PIN", "Sai PIN", 422),
    );
    await act(async () => {
      await result.current.confirm("000000");
    });
    expect(result.current.pinOpen).toBe(true);
    expect(result.current.pinRevision).toBe(1);
    expect(result.current.pinError).toContain("chưa đúng");
    await act(async () => {
      await result.current.confirm("111111");
    });
    const calls = vi.mocked(transferApi.confirm).mock.calls;
    expect(calls[0][2]).not.toBe(calls[1][2]);
    expect(done).toHaveBeenCalledWith(
      expect.objectContaining({ status: "COMPLETED", amount: 3000000 }),
    );
    expect(result.current.pinOpen).toBe(false);
  });
  it("reuses the same key after uncertain network failure and prevents concurrent confirms", async () => {
    const { result, done } = await setup();
    await act(async () => {
      await result.current.submit(input, recipient);
    });
    vi.mocked(transferApi.confirm).mockRejectedValueOnce(
      new ApiError("NETWORK_ERROR", "Offline", 0),
    );
    await act(async () => {
      await result.current.confirm("111111").catch(() => {});
    });
    await act(async () => {
      await Promise.all([
        result.current.confirm("111111"),
        result.current.confirm("111111"),
      ]);
    });
    const calls = vi.mocked(transferApi.confirm).mock.calls;
    expect(calls).toHaveLength(2);
    expect(calls[0][2]).toBe(calls[1][2]);
    expect(done).toHaveBeenCalledTimes(1);
  });
  it("requires proceeding after WARN and cancels when dismissed", async () => {
    vi.mocked(transferApi.submit).mockResolvedValue({
      ...allowed,
      status: "DRAFT",
      decision: "WARN",
      nextAction: "CONFIRM_WARNING",
    });
    const { result } = await setup();
    await act(async () => {
      await result.current.submit(input, recipient);
    });
    expect(result.current.pinOpen).toBe(false);
    await act(async () => {
      await result.current.proceed();
    });
    expect(transferApi.proceed).toHaveBeenCalledWith("tx1");
    expect(result.current.pinOpen).toBe(true);
    await act(async () => {
      await result.current.cancel();
    });
    expect(transferApi.cancel).toHaveBeenCalledWith("tx1");
    expect(transferApi.createSession).toHaveBeenCalledTimes(2);
    expect(result.current.active).toBeNull();
  });
  it("does not unlock editing if cancellation fails", async () => {
    const { result } = await setup();
    await act(async () => {
      await result.current.submit(input, recipient);
    });
    vi.mocked(transferApi.cancel).mockRejectedValueOnce(new Error("offline"));
    await act(async () => {
      await result.current.cancel().catch(() => {});
    });
    expect(result.current.active?.transactionId).toBe("tx1");
    expect(result.current.pinOpen).toBe(true);
  });
  it("cancels insufficient-balance transactions before allowing form edits", async () => {
    const { result } = await setup();
    await act(async () => {
      await result.current.submit(input, recipient);
    });
    vi.mocked(transferApi.confirm).mockRejectedValueOnce(
      new ApiError("INSUFFICIENT_BALANCE", "Số dư không đủ", 422),
    );
    await act(async () => {
      await result.current.confirm("111111").catch(() => {});
    });
    expect(transferApi.cancel).toHaveBeenCalledWith("tx1");
    expect(transferApi.createSession).toHaveBeenCalledTimes(2);
    expect(result.current.active).toBeNull();
    expect(result.current.pinOpen).toBe(false);
  });
});
describe("recipient and receipt screens", () => {
  it("immediately invalidates a resolved recipient when the phone changes", async () => {
    vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
    vi.stubEnv("VITE_USE_DEV_PROXY", "false");
    sessionStorage.setItem("moguard.token", "test");
    vi.stubGlobal(
      "fetch",
      vi.fn(
        async (url: string) =>
          new Response(
            JSON.stringify(
              url.endsWith("/config")
                ? { previewDebounceMs: 50, notificationPollSeconds: 0 }
                : { balance: 50000000, safeMode: "ON" },
            ),
          ),
      ),
    );
    vi.spyOn(transferApi, "banks").mockResolvedValue([]);
    vi.spyOn(transferApi, "lookup").mockResolvedValue({ recipient });
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <TransferPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );
    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: "Ví MoGuard (SĐT)" }));
    const field = screen.getByLabelText("Số điện thoại người nhận");
    await user.type(field, "0900000002");
    await screen.findByText("Test recipient");
    await user.clear(field);
    expect(screen.queryByText("Test recipient")).toBeNull();
    expect(
      (screen.getByRole("button", { name: "Tiếp tục" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
  });
  it("loads a completed receipt on direct navigation without location state", async () => {
    vi.spyOn(transferApi, "detail").mockResolvedValue({
      transactionId: "tx1",
      status: "COMPLETED",
      recipient,
      amount: 3000000,
      note: "Test",
      completedAt: "2026-11-30T18:00:00Z",
    });
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter initialEntries={["/transfers/tx1/success"]}>
          <Routes>
            <Route
              path="/transfers/:id/success"
              element={<TransferSuccessPage />}
            />
          </Routes>
        </MemoryRouter>
      </QueryClientProvider>,
    );
    await screen.findByText("Chuyển tiền thành công");
    expect(screen.getByText("01:00:00 01/12/2026")).toBeTruthy();
  });
});

describe("request contracts and stale previews", () => {
  it("encodes lookup parameters and attaches the provided idempotency key", async () => {
    vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
    vi.stubEnv("VITE_USE_DEV_PROXY", "false");
    const fetcher = vi.fn(
      async (_url: RequestInfo | URL, _options?: RequestInit) =>
        new Response(JSON.stringify({ recipient })),
    );
    vi.stubGlobal("fetch", fetcher);
    await transferApi.lookup({
      type: "BANK",
      bankCode: "VCB",
      accountNumber: "999901236789",
    });
    expect(String(fetcher.mock.calls[0]?.[0])).toContain(
      "type=BANK&bankCode=VCB&accountNumber=999901236789",
    );
    await apiFetch("/v1/transactions/tx1/confirm", {
      method: "POST",
      body: { pin: "111111" },
      idempotencyKey: "fixed-key",
    });
    const options = vi.mocked(fetch).mock.calls[1][1];
    expect(new Headers(options?.headers).get("Idempotency-Key")).toBe(
      "fixed-key",
    );
    expect(options?.body).toBe('{"pin":"111111"}');
  });
  it("ignores a late preview for the previous amount", async () => {
    let resolveOld!: (value: typeof allowed) => void;
    vi.spyOn(transferApi, "preview").mockImplementation((_id, body) =>
      body.amount === 3000000
        ? new Promise((resolve) => {
            resolveOld = resolve;
          })
        : Promise.resolve({
            ...allowed,
            decision: "WARN",
            reasons: ["New amount"],
          }),
    );
    const { result, rerender } = renderHook(
      ({ amount }) => usePreview("s1", { ...input, amount }),
      { wrapper, initialProps: { amount: 3000000 } },
    );
    await waitFor(() => expect(transferApi.preview).toHaveBeenCalled());
    rerender({ amount: 30000000 });
    await waitFor(() => expect(result.current.data?.decision).toBe("WARN"));
    await act(async () => {
      resolveOld(allowed);
    });
    expect(result.current.data?.decision).toBe("WARN");
    expect(result.current.data?.reasons).toEqual(["New amount"]);
  });
});
