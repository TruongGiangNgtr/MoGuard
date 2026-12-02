import { describe, expect, it } from "vitest";
import {
  changeRequestStatusLabel,
  scenarioLabel,
  signalLabel,
  transactionStatusLabel,
} from "./labels";

describe("plain-language labels", () => {
  it("maps known codes to Vietnamese and never echoes a raw code", () => {
    expect(signalLabel("SECRECY")).toBe("Yêu cầu giữ bí mật");
    expect(signalLabel("REMOTE_GUIDANCE")).toBe(
      "Có người hướng dẫn chuyển tiền từ xa",
    );
    expect(scenarioLabel("AUTHORITY_IMPERSONATION")).toBe(
      "Giả danh công an, tòa án, ngân hàng, cơ quan nhà nước",
    );
    expect(transactionStatusLabel("AWAITING_PIN")).toBe("Chờ nhập PIN");
    expect(changeRequestStatusLabel("WITHDRAWN")).toBe("Đã rút lại");
    for (const label of [
      signalLabel("SOMETHING_NEW"),
      scenarioLabel("SOMETHING_NEW"),
      transactionStatusLabel("SOMETHING_NEW"),
      changeRequestStatusLabel("SOMETHING_NEW"),
    ])
      expect(label).not.toMatch(/[A-Z]+_[A-Z_]+/);
  });

  it("hides the scenario line when there is no scenario", () => {
    expect(scenarioLabel("NONE")).toBeNull();
    expect(scenarioLabel(null)).toBeNull();
  });
});
