import { Link, useNavigate } from "react-router-dom";
import { Construction } from "lucide-react";
import { MobileShell, PageHeader } from "@/components";
export default function PlaceholderPage({ title }: { title: string }) {
  const navigate = useNavigate();
  return (
    <MobileShell
      header={<PageHeader title={title} onBack={() => navigate("/")} />}
    >
      {" "}
      <section className="flex flex-col items-center gap-5 px-6 py-20 text-center">
        <Construction size={44} strokeWidth={1.8} className="text-blue-700" />
        <h1 className="text-xl font-bold">Đang phát triển ở Phase tiếp theo</h1>
        <p className="text-sm text-slate-600">
          Tính năng {title.toLowerCase()} sẽ được bổ sung trong các bước triển
          khai tiếp theo.
        </p>
        <Link to="/" className="pressable mg-button mg-primary">
          Về trang chủ
        </Link>
      </section>
    </MobileShell>
  );
}
