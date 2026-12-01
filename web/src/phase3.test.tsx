// @vitest-environment jsdom
import type { ReactNode } from "react";
import { afterEach, beforeEach, describe, it, expect, vi } from "vitest";
import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import GuardiansPage from "@/pages/GuardiansPage";
import ProtectionSettingsPage from "@/pages/ProtectionSettingsPage";
import { guardianApi, type Guardians } from "@/lib/guardianApi";
import {
  protectionApi,
  thresholdPatch,
  type Protection,
} from "@/lib/protectionApi";
import { ApiError } from "@/lib/api";
import type { AppConfig } from "@/api/config";
const config: AppConfig = {
  demoMode: true,
  guardianWaitOptionsMinutes: [15, 45, 90],
  effectiveGuardianWaitSeconds: 42,
  effectiveReminderSeconds: 10,
  approvalValidityMinutes: 10,
  selfConfirmValidityHours: 24,
  changeRequestAutoApplyHours: 36,
  chatMaxImages: 3,
  chatMaxImageBytes: 1000,
  chatDailyLimit: 10,
  chatSubmitWaitSeconds: 5,
  previewDebounceMs: 400,
  notificationPollSeconds: 0,
};
const current: Protection = {
  safeMode: "ON",
  waitMinutes: 45,
  thresholdUnusual: 1000000,
  thresholdGuardian: 5000000,
  thresholdSource: "AI",
  initialSetupDone: true,
  activeGuardianCount: 1,
  pendingChangeRequest: null,
};
const empty: Guardians = {
  myGuardians: [],
  protecting: [],
  invitationsReceived: [],
};
let client: QueryClient;
let protection: Protection;
let guardians: Guardians;
beforeEach(() => {
  // jsdom has no stylesheet/animation lifecycle; let Radix unmount closed portals.
  const style = document.createElement("style");
  style.textContent = "* { animation-name: none !important; }";
  style.id = "test-no-animation";
  document.head.appendChild(style);
  // jsdom does not implement the pointer capture API used by Vaul.
  Object.defineProperty(HTMLElement.prototype, "setPointerCapture", {
    configurable: true,
    value: vi.fn(),
  });
  sessionStorage.setItem("moguard.token", "test");
  protection = { ...current };
  guardians = structuredClone(empty);
  client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  client.setQueryData(["config"], config);
  vi.spyOn(protectionApi, "get").mockImplementation(async () => protection);
  vi.spyOn(protectionApi, "suggestion").mockResolvedValue({
    thresholdUnusual: 1000000,
    thresholdGuardian: 5000000,
    source: "AI",
    basedOnTransactions: 12,
  });
  vi.spyOn(protectionApi, "patch").mockImplementation(async (body) => {
    protection = { ...protection, ...body };
    return { applied: body, changeRequest: null };
  });
  vi.spyOn(protectionApi, "enable").mockImplementation(async (body) => {
    protection = {
      ...protection,
      ...body,
      safeMode: "ON",
      initialSetupDone: true,
    };
    return protection;
  });
  vi.spyOn(guardianApi, "list").mockImplementation(async () => guardians);
  vi.spyOn(guardianApi, "action").mockResolvedValue({});
  vi.spyOn(guardianApi, "invite").mockResolvedValue({
    linkId: "new",
    name: "Guardian",
    phone: "0900000002",
    relationLabel: "Mẹ",
    status: "INVITED",
  });
});
afterEach(() => {
  cleanup();
  document.getElementById("test-no-animation")?.remove();
  client.clear();
  sessionStorage.clear();
  vi.restoreAllMocks();
  Reflect.deleteProperty(HTMLElement.prototype, "setPointerCapture");
});
function mount(node: ReactNode) {
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>{node}</MemoryRouter>
    </QueryClientProvider>,
  );
}
const amount = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
describe("protection business boundaries", () => {
  it("sends changed fields for both protection directions", () => {
    const base = { thresholdUnusual: 100, thresholdGuardian: 500 };
    expect(thresholdPatch(base, { ...base, thresholdUnusual: 90 })).toEqual({
      thresholdUnusual: 90,
    });
    expect(thresholdPatch(base, base)).toEqual({});
    expect(
      thresholdPatch(base, { thresholdUnusual: 90, thresholdGuardian: 600 }),
    ).toEqual({ thresholdUnusual: 90, thresholdGuardian: 600 });
    for (const v of [
      { thresholdUnusual: 0, thresholdGuardian: 500 },
      { thresholdUnusual: 600, thresholdGuardian: 500 },
      { thresholdUnusual: 1.5, thresholdGuardian: 500 },
    ])
      expect(() => thresholdPatch(base, v)).toThrow();
  });
  it("uses config wait options, requires confirmation for shorter waits and applies longer waits immediately", async () => {
    mount(<ProtectionSettingsPage />);
    await screen.findByText("Chế độ an toàn đang BẬT");
    expect(screen.getByText(/42 giây/)).toBeTruthy();
    expect(screen.queryByRole("button", { name: "1 giờ" })).toBeNull();
    await userEvent.click(screen.getByRole("button", { name: "15 phút" }));
    expect(protectionApi.patch).not.toHaveBeenCalled();
    await userEvent.click(
      screen.getByRole("button", { name: "Giữ cài đặt hiện tại" }),
    );
    await userEvent.click(
      await screen.findByRole("button", { name: "90 phút" }),
    );
    await waitFor(() =>
      expect(protectionApi.patch).toHaveBeenCalledWith({ waitMinutes: 90 }),
    );
    await waitFor(() =>
      expect(
        screen
          .getByRole("button", { name: "90 phút" })
          .getAttribute("aria-pressed"),
      ).toBe("true"),
    );
    await userEvent.click(
      screen.getByRole("button", { name: "Tắt chế độ an toàn" }),
    );
    expect(protectionApi.patch).toHaveBeenCalledTimes(1);
  });
  it("warns about raised thresholds and saves only a changed lower field", async () => {
    mount(<ProtectionSettingsPage />);
    await userEvent.click(
      await screen.findByRole("button", { name: "Điều chỉnh ngưỡng" }),
    );
    amount("Ngưỡng bất thường", "900000");
    amount("Ngưỡng người thân", "6000000");
    expect(
      (
        screen.getByRole("button", {
          name: "Lưu ngưỡng bảo vệ",
        }) as HTMLButtonElement
      ).disabled,
    ).toBe(false);
    expect(screen.getByRole("alert").textContent).toContain("36 giờ");
    expect(protectionApi.patch).not.toHaveBeenCalled();
    amount("Ngưỡng người thân", "5000000");
    await userEvent.click(
      screen.getByRole("button", { name: "Lưu ngưỡng bảo vệ" }),
    );
    await waitFor(() =>
      expect(protectionApi.patch).toHaveBeenCalledWith({
        thresholdUnusual: 900000,
      }),
    );
  });
  it("blocks first enable with no active guardian", async () => {
    protection = {
      ...current,
      safeMode: "OFF",
      initialSetupDone: false,
      activeGuardianCount: 0,
    };
    mount(<ProtectionSettingsPage />);
    expect(
      (
        (await screen.findByRole("button", {
          name: "Bật chế độ an toàn",
        })) as HTMLButtonElement
      ).disabled,
    ).toBe(true);
    expect(protectionApi.suggestion).not.toHaveBeenCalled();
    expect(protectionApi.enable).not.toHaveBeenCalled();
  });
  it("debounces new answers, preserves edits on refresh and enables with an explicit null answer", async () => {
    protection = { ...current, safeMode: "OFF", initialSetupDone: false };
    mount(<ProtectionSettingsPage />);
    await screen.findByLabelText("Ngưỡng bất thường");
    amount("Ngưỡng bất thường", "1200000");
    await act(async () => {
      client.setQueryData(["protection-suggestion", null], {
        thresholdUnusual: 2000000,
        thresholdGuardian: 7000000,
        source: "AI",
        basedOnTransactions: 14,
      });
    });
    expect(
      (screen.getByLabelText("Ngưỡng bất thường") as HTMLInputElement).value,
    ).toBe("1.200.000 đ");
    amount("Mỗi lần bạn thường chuyển khoảng bao nhiêu? (tùy chọn)", "300000");
    expect(
      (
        screen.getByRole("button", {
          name: "Bật chế độ an toàn",
        }) as HTMLButtonElement
      ).disabled,
    ).toBe(true);
    await waitFor(() =>
      expect(protectionApi.suggestion).toHaveBeenCalledWith(
        300000,
        expect.any(AbortSignal),
      ),
    );
    await waitFor(() =>
      expect(
        (screen.getByLabelText("Ngưỡng bất thường") as HTMLInputElement).value,
      ).toBe("1.000.000 đ"),
    );
    amount("Mỗi lần bạn thường chuyển khoảng bao nhiêu? (tùy chọn)", "");
    await waitFor(() => expect(
      (screen.getByRole("checkbox") as HTMLInputElement).disabled,
    ).toBe(false));
    expect((screen.getByRole("button", { name: "Bật chế độ an toàn" }) as HTMLButtonElement).disabled).toBe(true);
    expect(protectionApi.enable).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole("checkbox"));
    await waitFor(() =>
      expect(
        (
          screen.getByRole("button", {
            name: "Bật chế độ an toàn",
          }) as HTMLButtonElement
        ).disabled,
      ).toBe(false),
    );
    await userEvent.click(
      screen.getByRole("button", { name: "Bật chế độ an toàn" }),
    );
    await waitFor(() =>
      expect(protectionApi.enable).toHaveBeenCalledWith(
        expect.objectContaining({ usualAmountAnswer: null, waitMinutes: 45, acknowledged: true }),
      ),
    );
    await screen.findByText("Chế độ an toàn đang BẬT");
  });
  it("resumes PAUSED with existing thresholds instead of running first setup", async () => {
    protection = { ...current, safeMode: "PAUSED" };
    mount(<ProtectionSettingsPage />);
    const resume = await screen.findByRole("button", { name: "Bật lại chế độ an toàn" });
    expect((resume as HTMLButtonElement).disabled).toBe(true);
    await userEvent.click(resume);
    expect(protectionApi.enable).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole("checkbox"));
    await userEvent.click(
      await screen.findByRole("button", { name: "Bật lại chế độ an toàn" }),
    );
    await waitFor(() =>
      expect(protectionApi.enable).toHaveBeenCalledWith({
        thresholdUnusual: 1000000,
        thresholdGuardian: 5000000,
        waitMinutes: 45,
        usualAmountAnswer: null,
        acknowledged: true,
      }),
    );
    expect(protectionApi.suggestion).not.toHaveBeenCalled();
  });
});
describe("guardian lifecycle", () => {
  it("counts active and invited links toward the limit of three", async () => {
    guardians.myGuardians = [0, 1, 2].map((i) => ({
      linkId: String(i),
      name: `Guardian ${i}`,
      relationLabel: null,
      status: i === 0 ? "ACTIVE" : "INVITED",
    }));
    mount(<GuardiansPage />);
    expect(
      (
        (await screen.findByRole("button", {
          name: /Mời thêm người thân/,
        })) as HTMLButtonElement
      ).disabled,
    ).toBe(true);
    expect(screen.getByText("(3/3)")).toBeTruthy();
  });
  it.each([
    "PHONE_NOT_REGISTERED",
    "CANNOT_INVITE_SELF",
    "GUARDIAN_LIMIT_REACHED",
  ])("shows %s inline and keeps the invite open", async (code) => {
    vi.mocked(guardianApi.invite).mockRejectedValue(
      new ApiError(code, "Backend error", 422),
    );
    mount(<GuardiansPage />);
    await userEvent.click(
      await screen.findByRole("button", { name: /Mời thêm người thân/ }),
    );
    await userEvent.type(screen.getByLabelText("Số điện thoại"), "0900000002");
    await userEvent.click(screen.getByRole("button", { name: "Mẹ" }));
    await userEvent.click(screen.getByRole("button", { name: "Gửi lời mời" }));
    await waitFor(() =>
      expect(guardianApi.invite).toHaveBeenCalledWith({
        phone: "0900000002",
        relationLabel: "Mẹ",
      }),
    );
    const dialog = screen.getByRole("dialog");
    await waitFor(() =>
      expect(within(dialog).getByRole("alert").textContent).not.toBe(
        "Backend error",
      ),
    );
  });
  it("accepts an invitation, refetches guardian data and invalidates related caches", async () => {
    guardians.invitationsReceived = [
      {
        linkId: "invite",
        fromName: "Người mời",
        relationLabel: "Con",
        status: "INVITED",
      },
    ];
    vi.mocked(guardianApi.action).mockImplementation(async () => {
      guardians = {
        ...empty,
        protecting: [
          {
            linkId: "invite",
            name: "Người mời",
            relationLabel: "Con",
            status: "ACTIVE",
          },
        ],
      };
      return {};
    });
    const invalidated = vi.spyOn(client, "invalidateQueries");
    mount(<GuardiansPage />);
    await userEvent.click(
      await screen.findByRole("button", { name: "Chấp nhận" }),
    );
    await screen.findByRole("button", { name: "Rời vai trò" });
    expect(guardianApi.action).toHaveBeenCalledWith("invite", "accept");
    for (const key of ["guardians", "protection", "me"])
      expect(invalidated).toHaveBeenCalledWith({ queryKey: [key] });
  });
  it("requires confirmation before leaving a guardian role", async () => {
    guardians.protecting = [
      {
        linkId: "link",
        name: "Người được bảo vệ",
        relationLabel: null,
        status: "ACTIVE",
      },
    ];
    mount(<GuardiansPage />);
    await userEvent.click(
      await screen.findByRole("button", { name: "Rời vai trò" }),
    );
    expect(guardianApi.action).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole("button", { name: "Xác nhận rời" }));
    await waitFor(() =>
      expect(guardianApi.action).toHaveBeenCalledWith("link", "leave"),
    );
  });
});
