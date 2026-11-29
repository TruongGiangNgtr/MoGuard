import { Link } from "react-router"

export default function NotFoundPage() {
  return (
    <main className="mx-auto max-w-md p-4">
      <h1 className="text-lg font-semibold">404</h1>
      <p className="text-sm">Không tìm thấy trang.</p>
      <Link to="/" className="text-sm underline">
        Về trang chủ
      </Link>
    </main>
  )
}
