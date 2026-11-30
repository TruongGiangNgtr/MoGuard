import logging
import time

from starlette.types import ASGIApp, Message, Receive, Scope, Send

logger = logging.getLogger("engine.request")


class RequestLogMiddleware:
    """One line per request: requestId, endpoint, duration, status, LLM tokens (Risk Engine Spec 1).

    Never logs bodies, headers or client addresses, so chat text and images stay out of logs
    (BR-34). Run uvicorn with --no-access-log so its own access log does not add the client IP.
    """

    def __init__(self, app: ASGIApp):
        self.app = app

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http":
            await self.app(scope, receive, send)
            return

        started = time.perf_counter()
        status = 500

        async def capture_status(message: Message) -> None:
            nonlocal status
            if message["type"] == "http.response.start":
                status = message["status"]
            await send(message)

        try:
            await self.app(scope, receive, capture_status)
        finally:
            # Handlers put the body's requestId in request.state; it is absent for GET endpoints.
            state = scope.get("state", {})
            request_id = state.get("request_id", "-")
            elapsed_ms = (time.perf_counter() - started) * 1000
            # Token counts are set only by endpoints that called the LLM.
            tokens = state.get("llm_tokens")
            token_part = f" inputTokens={tokens[0]} outputTokens={tokens[1]}" if tokens else ""
            logger.info(
                "requestId=%s endpoint=%s %s status=%d durationMs=%.1f%s",
                request_id, scope["method"], scope["path"], status, elapsed_ms, token_part,
            )
