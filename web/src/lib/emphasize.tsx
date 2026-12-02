import type { ReactNode } from "react";

// Wraps numbers (with an optional Vietnamese unit) in <strong> so the key figure
// stands out. Only markup changes: the rendered text stays identical.
const NUMBER_WITH_UNIT =
  /(\d[\d.,]*(?:\s?(?:lần|%|đ|triệu|tỷ|giờ|phút|giây|ngày))?)/g;

export function emphasizeNumbers(text: string): ReactNode[] {
  return text.split(NUMBER_WITH_UNIT).map((part, i) =>
    i % 2 === 1 ? (
      <strong key={i} className="mg-alert-figure">
        {part}
      </strong>
    ) : (
      part
    ),
  );
}
