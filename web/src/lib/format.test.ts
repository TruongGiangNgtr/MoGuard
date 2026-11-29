import { describe, expect, it } from "vitest"
import { formatVnd, formatVnTime } from "./format"

describe("formatVnd", () => {
  it("number", () => expect(formatVnd(50000000)).toBe("50.000.000đ"))
  it("bigint", () => expect(formatVnd(100000000n)).toBe("100.000.000đ"))
  it("zero", () => expect(formatVnd(0)).toBe("0đ"))
})

describe("formatVnTime", () => {
  it("UTC -> UTC+7", () =>
    expect(formatVnTime("2026-12-01T07:05:00Z")).toBe("14:05:00 01/12/2026"))
  it("qua nửa đêm", () =>
    expect(formatVnTime("2026-12-03T17:00:00Z")).toBe("00:00:00 04/12/2026"))
  it("sai định dạng", () => expect(formatVnTime("abc")).toBe(""))
})
