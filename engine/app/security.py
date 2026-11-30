import hmac

from starlette.types import ASGIApp, Receive, Scope, Send

from app.errors import error_response

INTERNAL_KEY_HEADER = "x-internal-key"


class InternalKeyMiddleware:
    """Rejects every request without a valid X-Internal-Key (API Contract 1, NFR-07).

    Pure ASGI middleware so it also guards unknown paths and runs before body parsing.
    """

    def __init__(self, app: ASGIApp, expected_key: str, exempt_paths: frozenset[str] = frozenset()):
        self.app = app
        self.expected_key = expected_key.encode()
        self.exempt_paths = exempt_paths

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http" or scope["path"] in self.exempt_paths:
            await self.app(scope, receive, send)
            return

        provided = b""
        for name, value in scope.get("headers", []):
            if name == INTERNAL_KEY_HEADER.encode():
                provided = value
                break

        if not provided or not hmac.compare_digest(provided, self.expected_key):
            response = error_response(401, "UNAUTHORIZED", "Thiếu hoặc sai X-Internal-Key.")
            await response(scope, receive, send)
            return

        await self.app(scope, receive, send)
