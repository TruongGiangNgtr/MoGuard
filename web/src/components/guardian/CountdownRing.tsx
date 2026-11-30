export interface CountdownRingProps {
  remainingSeconds: number;
  totalSeconds: number;
  isExpired?: boolean;
  size?: number;
  label?: string;
}
export function CountdownRing({
  remainingSeconds,
  totalSeconds,
  isExpired,
  size = 124,
  label,
}: CountdownRingProps) {
  const seconds = Number.isFinite(remainingSeconds)
    ? Math.max(0, Math.ceil(remainingSeconds))
    : 0;
  const expired = isExpired || seconds === 0;
  const ratio =
    expired || !Number.isFinite(totalSeconds) || totalSeconds <= 0
      ? 0
      : Math.min(1, seconds / totalSeconds);
  const value = expired ? 0 : seconds;
  const time = `${Math.floor(value / 60)
    .toString()
    .padStart(2, "0")}:${(value % 60).toString().padStart(2, "0")}`;
  return (
    <div
      role="timer"
      aria-label={`${label ?? (expired ? "Đã hết giờ" : "Còn lại")}: ${time}`}
      className="relative flex shrink-0 items-center justify-center"
      style={{ width: size, height: size }}
    >
      <svg
        aria-hidden="true"
        viewBox="0 0 120 120"
        className="size-full -rotate-90"
      >
        <circle
          cx="60"
          cy="60"
          r="52"
          fill="none"
          stroke="var(--risk-high-bg)"
          strokeWidth="8"
        />
        <circle
          cx="60"
          cy="60"
          r="52"
          fill="none"
          stroke={expired ? "var(--border-input)" : "var(--risk-high-border)"}
          strokeWidth="8"
          strokeLinecap="round"
          strokeDasharray={2 * Math.PI * 52}
          strokeDashoffset={2 * Math.PI * 52 * (1 - ratio)}
          className="mg-countdown"
        />
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <span
          className="font-extrabold text-[var(--risk-high-text)] tabular-nums"
          style={{ fontSize: size * 0.24 }}
        >
          {time}
        </span>
        <span className="text-xs text-[var(--text-muted)]">
          {label ?? (expired ? "Đã hết giờ" : "Còn lại")}
        </span>
      </div>
    </div>
  );
}
