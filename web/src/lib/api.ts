const TOKEN_KEY = "moguard.token";
export const AUTH_EVENT = "moguard:auth";
export function getToken(): string | null {
  return sessionStorage.getItem(TOKEN_KEY);
}
export function setToken(token: string | null) {
  if (token) sessionStorage.setItem(TOKEN_KEY, token);
  else sessionStorage.removeItem(TOKEN_KEY);
  window.dispatchEvent(new Event(AUTH_EVENT));
}
export class ApiError extends Error {
  readonly code: string;
  readonly status: number;
  readonly details: unknown;
  constructor(
    code: string,
    message: string,
    status: number,
    details?: unknown,
  ) {
    super(message);
    this.name = "ApiError";
    this.code = code;
    this.status = status;
    this.details = details;
  }
}
type RequestOptions = Omit<RequestInit, "body"> & {
  body?: unknown;
  anonymous?: boolean;
  idempotencyKey?: string;
};
export async function apiFetch<T>(
  path: string,
  { body, anonymous, idempotencyKey, ...options }: RequestOptions = {},
): Promise<T> {
  const configuredBase = import.meta.env.VITE_API_BASE_URL?.trim().replace(
    /\/+$/,
    "",
  );
  if (!configuredBase)
    throw new ApiError(
      "CONFIG_MISSING",
      "Thiếu VITE_API_BASE_URL. Hãy cấu hình URL backend trong web/.env và khởi động lại Vite.",
      0,
    );
  // Only Vite dev serves /api. Production always calls the configured backend.
  const base =
    import.meta.env.DEV && import.meta.env.VITE_USE_DEV_PROXY === "true"
      ? "/api"
      : configuredBase;
  const token = anonymous ? null : getToken();
  const headers = new Headers(options.headers);
  if (token) headers.set("Authorization", `Bearer ${token}`);
  if (idempotencyKey) headers.set("Idempotency-Key", idempotencyKey);
  const isForm = body instanceof FormData;
  if (isForm) headers.delete("Content-Type");
  if (body !== undefined && !isForm)
    headers.set("Content-Type", "application/json");
  let response: Response;
  try {
    response = await fetch(base + path, {
      ...options,
      headers,
      body:
        body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });
  } catch (error) {
    if (options.signal?.aborted) throw error;
    throw new ApiError(
      "NETWORK_ERROR",
      "Không kết nối được máy chủ. Vui lòng thử lại.",
      0,
    );
  }
  if (!response.ok) {
    const payload = await response.json().catch(() => null);
    const error = new ApiError(
      payload?.error?.code ?? "HTTP_ERROR",
      payload?.error?.message ?? `Máy chủ trả lỗi ${response.status}.`,
      response.status,
      payload?.error?.details,
    );
    if (
      response.status === 401 &&
      error.code !== "INVALID_CREDENTIALS" &&
      token === getToken()
    ) {
      setToken(null);
      if (window.location.pathname !== "/login")
        window.location.replace("/login");
    }
    throw error;
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}
export const api = {
  get: <T>(path: string) => apiFetch<T>(path),
  post: <T>(path: string, body?: unknown, headers?: HeadersInit) =>
    apiFetch<T>(path, { method: "POST", body, headers }),
  patch: <T>(path: string, body?: unknown) =>
    apiFetch<T>(path, { method: "PATCH", body }),
};
export function errorMessage(error: unknown): string {
  return error instanceof Error
    ? error.message
    : "Đã xảy ra lỗi. Vui lòng thử lại.";
}
