import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import {
  CountdownRing,
  MoneyAmount,
  RiskPreviewCard,
  TransactionCard,
} from "./index";

describe("MoGuard component display contracts", () => {
  it("masks balances without exposing the amount in markup", () => {
    const html = renderToStaticMarkup(<MoneyAmount amount={50000000} hidden />);
    expect(html).toContain("••••••••đ");
    expect(html).not.toContain("50.000.000");
  });

  it("formats signed VND without duplicate negative signs", () => {
    expect(
      renderToStaticMarkup(<MoneyAmount amount={-3000000} signed="OUT" />),
    ).toContain("-3.000.000đ");
    expect(
      renderToStaticMarkup(<MoneyAmount amount={6500000} signed="IN" />),
    ).toContain("+6.500.000đ");
  });

  it("hides normal ALLOW results but preserves red warnings", () => {
    expect(
      renderToStaticMarkup(<RiskPreviewCard decision="ALLOW" reasons={[]} />),
    ).toBe("");
    expect(
      renderToStaticMarkup(
        <RiskPreviewCard decision="ALLOW" redWarning reasons={[]} />,
      ),
    ).toContain("mg-danger");
  });

  it("limits reasons to two and does not lose supplied chat evidence", () => {
    const html = renderToStaticMarkup(
      <RiskPreviewCard
        decision="WARN"
        reasons={["Reason one", "Reason two", "Reason three"]}
        chatSignals={[{ type: "UNKNOWN", quote: "Evidence quote" }]}
      />,
    );
    expect(html).toContain("Reason two");
    expect(html).not.toContain("Reason three");
    expect(html).toContain("Evidence quote");
  });

  it("handles expired and invalid countdowns without NaN or negative time", () => {
    for (const remainingSeconds of [-1, 0, Number.NaN]) {
      const html = renderToStaticMarkup(
        <CountdownRing remainingSeconds={remainingSeconds} totalSeconds={0} />,
      );
      expect(html).toContain("00:00");
      expect(html).toContain("Đã hết giờ");
      expect(html).not.toContain("NaN");
    }
    expect(
      renderToStaticMarkup(
        <CountdownRing remainingSeconds={75} totalSeconds={90} />,
      ),
    ).toContain("01:15");
  });

  it("renders grant fallback and Vietnam time across a UTC date boundary", () => {
    const html = renderToStaticMarkup(
      <TransactionCard
        type="GRANT"
        direction="IN"
        amount={50000000}
        counterpartName={null}
        completedAt="2026-01-01T18:30:00Z"
      />,
    );
    expect(html).toContain("Tiền tặng mở ví giả lập");
    expect(html).toContain("01:30:00 02/01/2026");
  });
});
