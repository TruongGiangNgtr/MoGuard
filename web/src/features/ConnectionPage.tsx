import { useQuery } from "@tanstack/react-query"
import { ApiError } from "@/api/client"
import { getConfig, getHealth } from "@/api/config"
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"

function Status({
  label,
  q,
}: {
  label: string
  q: { isPending: boolean; isError: boolean; error: unknown }
}) {
  let text = "ok"
  if (q.isPending) text = "đang tải…"
  else if (q.isError) {
    text = q.error instanceof ApiError ? `lỗi: ${q.error.code} (${q.error.message})` : "lỗi không xác định"
  }
  return (
    <p className="text-sm">
      <span className="font-mono">{label}</span>: <strong>{text}</strong>
    </p>
  )
}

export default function ConnectionPage() {
  const health = useQuery({ queryKey: ["health"], queryFn: getHealth, retry: false })
  const config = useQuery({ queryKey: ["config"], queryFn: getConfig, retry: false })

  return (
    <main className="mx-auto max-w-md p-4">
      <Card>
        <CardHeader>
          <CardTitle>Kiểm tra kết nối</CardTitle>
        </CardHeader>
        <CardContent className="space-y-2">
          <Status label="GET /health" q={health} />
          <Status label="GET /v1/config" q={config} />
          {config.data && (
            <pre className="overflow-x-auto rounded bg-muted p-2 text-xs">
              {JSON.stringify(config.data, null, 2)}
            </pre>
          )}
        </CardContent>
      </Card>
    </main>
  )
}
