import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
export function SafeModePrompt({ userId }: { userId: string }) {
  const key = `moguard_safe_prompt_shown_${userId}`;
  const [show] = useState(() => {
    try {
      return !sessionStorage.getItem(key);
    } catch {
      return true;
    }
  });
  useEffect(() => {
    if (show)
      try {
        sessionStorage.setItem(key, "true");
      } catch {
        /* Storage may be disabled. */
      }
  }, [key, show]);
  return show ? (
    <Link
      data-testid="safe-mode-prompt"
      to="/settings/protection"
      className="pressable block rounded-xl border border-blue-200 bg-blue-50 p-3 text-sm text-blue-900"
    >
      Bạn đang ở lớp nền nên vẫn có thể tự chuyển. Bật Chế độ an toàn để người
      thân cùng bảo vệ các giao dịch rủi ro cao →
    </Link>
  ) : null;
}
