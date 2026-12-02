// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import App from "./App";
import { apiFetch, getToken, setToken } from "./lib/api";
import { adultBirthDate } from "./lib/validation";

const clients: QueryClient[] = [];
const json = (data: unknown, status = 200) =>
  new Response(JSON.stringify(data), {
    status,
    headers: { "Content-Type": "application/json" },
  });
let requests: { path: string; options?: RequestInit }[];
beforeEach(() => {
  vi.stubEnv("VITE_USE_DEV_PROXY", "false");
  sessionStorage.clear();
  localStorage.clear();
  requests = [];
  vi.stubEnv("VITE_API_BASE_URL", "https://api.test");
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, options?: RequestInit) => {
      const path = url.replace("https://api.test", "");
      requests.push({ path, options });
      if (path === "/v1/config")
        return json({ demoMode: true, notificationPollSeconds: 0 });
      if (path === "/v1/auth/login" || path === "/v1/auth/register")
        return json({ token: "test-session", user: { id: "u1" } });
      if (path === "/v1/me")
        return json({
          id: "u1",
          fullName: "Test User",
          balance: 1234567,
          safeMode: "ON",
          unreadNotifications: 2,
          pendingGuardianTransactionId: "pending-id",
        });
      if (path.startsWith("/v1/me/transactions"))
        return path.includes("before=")
          ? json({
              items: [
                {
                  id: "t2",
                  type: "TRANSFER",
                  direction: "OUT",
                  amount: 200,
                  note: null,
                  counterpartName: "Test Recipient",
                  completedAt: "2026-11-30T00:00:00Z",
                },
              ],
              nextBefore: null,
              nextBeforeId: null,
            })
          : json({
              items: [
                {
                  id: "t1",
                  type: "GRANT",
                  direction: "IN",
                  amount: 1000,
                  note: null,
                  counterpartName: null,
                  completedAt: "2026-11-30T00:00:00Z",
                },
              ],
              nextBefore: "2026-11-30T00:00:00Z",
              nextBeforeId: "t1",
            });
      return json({}, 404);
    }),
  );
});
afterEach(() => {
  cleanup();
  clients.forEach((c) => c.clear());
  clients.length = 0;
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});
function mount(path = "/") {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  clients.push(client);
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  );
  return client;
}
describe("Phase 1 account and wallet flows", () => {
  it("uses the local proxy in development but the backend URL in production", async () => {
    vi.stubEnv("VITE_USE_DEV_PROXY", "true");
    vi.stubEnv("DEV", true);
    vi.mocked(fetch).mockImplementation(async () => json({}));
    await apiFetch("/v1/config");
    expect(vi.mocked(fetch).mock.calls.at(-1)?.[0]).toBe("/api/v1/config");
    vi.stubEnv("DEV", false);
    await apiFetch("/v1/config");
    expect(vi.mocked(fetch).mock.calls.at(-1)?.[0]).toBe(
      "https://api.test/v1/config",
    );
  });

  it("requires login, prefills the official persona, paginates, and clears session/cache on logout", async () => {
    const user = userEvent.setup();
    const client = mount();
    await user.click(await screen.findByRole("button", { name: /Bà Lan/ }));
    expect(
      (screen.getByLabelText("Số điện thoại") as HTMLInputElement).value,
    ).toBe("0900000001");
    await user.click(screen.getByRole("button", { name: "Đăng nhập" }));
    expect(await screen.findByText("Test User")).toBeTruthy();
    expect(getToken()).toBe("test-session");
    expect(localStorage.length).toBe(0);
    expect(screen.getByText("1.234.567đ")).toBeTruthy();
    await user.click(screen.getByRole("button", { name: "Ẩn số dư" }));
    expect(screen.queryByText("1.234.567đ")).toBeNull();
    expect(screen.queryByRole("button", { name: "Tải thêm" })).toBeNull();
    await user.click(await screen.findByRole("button", { name: "Xem thêm" }));
    expect(screen.queryByRole("button", { name: "Xem thêm" })).toBeNull();
    await user.click(await screen.findByRole("button", { name: "Tải thêm" }));
    expect(await screen.findByText("Test Recipient")).toBeTruthy();
    expect(
      requests.some((r) => r.path.includes("before=2026-11-30T00%3A00%3A00Z&beforeId=t1")),
    ).toBe(true);
    expect(screen.queryByRole("button", { name: "Tải thêm" })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Đăng xuất" }));
    await screen.findByRole("heading", { name: "Đăng nhập MoGuard" });
    expect(getToken()).toBeNull();
    expect(client.getQueryData(["me"])).toBeUndefined();
  });
  it("registers with the exact API fields and rejects mismatched PINs first", async () => {
    const user = userEvent.setup();
    mount("/register");
    await user.type(screen.getByLabelText("Số điện thoại"), "0912345678");
    await user.type(screen.getByLabelText("Họ tên"), "Test Registration");
    fireEvent.change(screen.getByLabelText("Ngày sinh"), {
      target: { value: "1995-04-12" },
    });
    await user.type(screen.getByLabelText("Mã PIN (6 chữ số)"), "123456");
    await user.type(screen.getByLabelText("Xác nhận mã PIN"), "654321");
    await user.click(screen.getByRole("button", { name: "Tạo ví MoGuard" }));
    expect(await screen.findByText("Mã PIN xác nhận chưa khớp.")).toBeTruthy();
    expect(requests.some((r) => r.path === "/v1/auth/register")).toBe(false);
    await user.clear(screen.getByLabelText("Xác nhận mã PIN"));
    await user.type(screen.getByLabelText("Xác nhận mã PIN"), "123456");
    await user.click(screen.getByRole("button", { name: "Tạo ví MoGuard" }));
    await screen.findByText("Test User");
    expect(
      JSON.parse(
        String(
          requests.find((r) => r.path === "/v1/auth/register")?.options?.body,
        ),
      ),
    ).toEqual({
      phone: "0912345678",
      fullName: "Test Registration",
      dateOfBirth: "1995-04-12",
      pin: "123456",
    });
  });
  it("keeps invalid login errors visible without redirecting", async () => {
    vi.mocked(fetch).mockImplementation(async (url) =>
      String(url).endsWith("/config")
        ? json({ notificationPollSeconds: 0 })
        : json(
            {
              error: {
                code: "INVALID_CREDENTIALS",
                message: "Số điện thoại hoặc PIN không đúng.",
              },
            },
            401,
          ),
    );
    const user = userEvent.setup();
    mount("/login");
    await user.click(screen.getByRole("button", { name: /Bà Lan/ }));
    await user.click(screen.getByRole("button", { name: "Đăng nhập" }));
    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(getToken()).toBeNull();
    expect(
      screen.getByRole("heading", { name: "Đăng nhập MoGuard" }),
    ).toBeTruthy();
  });
  it("attaches Bearer tokens and clears an expired session on UNAUTHORIZED", async () => {
    window.history.replaceState(null, "", "/login");
    setToken("expired");
    vi.mocked(fetch).mockResolvedValue(
      json(
        {
          error: {
            code: "UNAUTHORIZED",
            message: "Phiên hết hạn",
            details: {},
          },
        },
        401,
      ),
    );
    await expect(apiFetch("/v1/me")).rejects.toMatchObject({
      code: "UNAUTHORIZED",
      status: 401,
    });
    expect(
      new Headers(vi.mocked(fetch).mock.calls[0][1]?.headers).get(
        "Authorization",
      ),
    ).toBe("Bearer expired");
    expect(getToken()).toBeNull();
  });
  it("shows a clear configuration error without a network request", async () => {
    vi.stubEnv("VITE_API_BASE_URL", "");
    await expect(apiFetch("/v1/me")).rejects.toMatchObject({
      code: "CONFIG_MISSING",
    });
    expect(fetch).not.toHaveBeenCalled();
  });
  it("uses the Vietnamese calendar for the exact eighteenth birthday", () => {
    const now = new Date("2026-11-29T18:00:00Z");
    expect(adultBirthDate("2008-11-30", now)).toBe(true);
    expect(adultBirthDate("2008-12-01", now)).toBe(false);
    expect(adultBirthDate("2000-02-31", now)).toBe(false);
  });
  it("provides working destination routes for home actions", async () => {
    setToken("test-session");
    const user = userEvent.setup();
    mount("/");
    await screen.findByText("Test User");
    await user.click(screen.getByRole("link", { name: "Quét mã QR" }));
    await waitFor(() =>
      expect(
        screen.getByText(
          "Chọn “Tải ảnh QR” phía trên để điền người nhận từ ảnh.",
        ),
      ).toBeTruthy(),
    );
  });
});
