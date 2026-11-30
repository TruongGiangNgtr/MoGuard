"""Error envelope shared with the public API (API Contract 1.1)."""

import logging

from fastapi import FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from starlette.exceptions import HTTPException as StarletteHTTPException

from app.llm import LLMUnavailable

logger = logging.getLogger("engine")

_STATUS_CODES = {
    400: "VALIDATION_ERROR",
    401: "UNAUTHORIZED",
    403: "FORBIDDEN",
    404: "NOT_FOUND",
    405: "METHOD_NOT_ALLOWED",
    413: "PAYLOAD_TOO_LARGE",
}


def error_response(status: int, code: str, message: str, details: dict | None = None) -> JSONResponse:
    return JSONResponse(
        status_code=status,
        content={"error": {"code": code, "message": message, "details": details or {}}},
    )


def _validation_details(exc: RequestValidationError) -> dict:
    # Deliberately drop pydantic's "input" field: it would echo chat text or base64
    # images back to the caller (BR-34).
    fields = []
    for err in exc.errors():
        location = [str(part) for part in err.get("loc", ()) if part != "body"]
        fields.append({"field": ".".join(location) or "body", "message": err.get("msg", "invalid")})
    return {"fields": fields}


def register_error_handlers(app: FastAPI) -> None:
    @app.exception_handler(RequestValidationError)
    async def on_validation_error(_: Request, exc: RequestValidationError) -> JSONResponse:
        return error_response(400, "VALIDATION_ERROR", "Dữ liệu gửi lên không hợp lệ.", _validation_details(exc))

    @app.exception_handler(StarletteHTTPException)
    async def on_http_error(_: Request, exc: StarletteHTTPException) -> JSONResponse:
        code = _STATUS_CODES.get(exc.status_code, "ERROR")
        return error_response(exc.status_code, code, str(exc.detail))

    @app.exception_handler(LLMUnavailable)
    async def on_llm_unavailable(request: Request, exc: LLMUnavailable) -> JSONResponse:
        # Spec 6.6, 8: internal code for the backend only. The reason never holds user content.
        logger.warning("LLM unavailable on %s: %s", request.url.path, exc)
        return error_response(502, "LLM_UNAVAILABLE", "Không gọi được LLM.")

    @app.exception_handler(Exception)
    async def on_unexpected_error(request: Request, exc: Exception) -> JSONResponse:
        # Log only the path and exception type; never request bodies (BR-34).
        logger.error("Unhandled error on %s: %s", request.url.path, type(exc).__name__)
        return error_response(500, "INTERNAL_ERROR", "Risk Engine gặp lỗi nội bộ.")
