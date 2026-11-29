const BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/+$/, "")

const TOKEN_KEY = "guardian.token"

export function getToken(): string | null {
  try {
    return localStorage.getItem(TOKEN_KEY)
  } catch {
    return null
  }
}

export function setToken(token: string | null): void {
  try {
    if (token) localStorage.setItem(TOKEN_KEY, token)
    else localStorage.removeItem(TOKEN_KEY)
  } catch {
    // storage blocked: nothing to persist
  }
}

export class ApiError extends Error {
  readonly code: string
  readonly status: number
  readonly details: unknown

  constructor(code: string, message: string, status: number, details?: unknown) {
    super(message)
    this.name = "ApiError"
    this.code = code
    this.status = status
    this.details = details
  }
}

type RequestOptions = Omit<RequestInit, "body"> & { body?: unknown }

export async function apiFetch<T>(path: string, opts: RequestOptions = {}): Promise<T> {
  if (!BASE_URL) {
    throw new ApiError("CONFIG_MISSING", "Thiếu VITE_API_BASE_URL.", 0)
  }
  const headers = new Headers(opts.headers)
  const token = getToken()
  if (token) headers.set("Authorization", `Bearer ${token}`)
  if (opts.body !== undefined) headers.set("Content-Type", "application/json")

  let res: Response
  try {
    res = await fetch(BASE_URL + path, {
      ...opts,
      headers,
      body: opts.body === undefined ? undefined : JSON.stringify(opts.body),
    })
  } catch {
    throw new ApiError("NETWORK_ERROR", "Không kết nối được máy chủ.", 0)
  }

  if (!res.ok) {
    let err: { code?: string; message?: string; details?: unknown } | undefined
    try {
      err = (await res.json())?.error
    } catch {
      // body is not JSON
    }
    throw new ApiError(
      err?.code ?? "UNKNOWN_ERROR",
      err?.message ?? `Lỗi ${res.status}`,
      res.status,
      err?.details,
    )
  }
  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

export const api = {
  get: <T>(path: string) => apiFetch<T>(path),
  post: <T>(path: string, body?: unknown, headers?: HeadersInit) =>
    apiFetch<T>(path, { method: "POST", body, headers }),
  patch: <T>(path: string, body?: unknown) => apiFetch<T>(path, { method: "PATCH", body }),
}
