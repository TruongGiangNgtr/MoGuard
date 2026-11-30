const nf = new Intl.NumberFormat("vi-VN");

/** 50000000 -> "50.000.000đ" */
export function formatVnd(amount: bigint | number): string {
  return `${nf.format(amount)}đ`;
}

const vnFmt = new Intl.DateTimeFormat("vi-VN", {
  timeZone: "Asia/Ho_Chi_Minh",
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  second: "2-digit",
  hourCycle: "h23",
});

/** "2026-12-01T07:05:00Z" -> "14:05:00 01/12/2026" (giờ Việt Nam, UTC+7) */
export function formatVnTime(utc: string): string {
  const d = new Date(utc);
  if (Number.isNaN(d.getTime())) return "";
  const p = Object.fromEntries(
    vnFmt.formatToParts(d).map((x) => [x.type, x.value]),
  );
  return `${p.hour}:${p.minute}:${p.second} ${p.day}/${p.month}/${p.year}`;
}

export const formatVnDateTime = formatVnTime;
