import logging

from fastapi import APIRouter, Depends, FastAPI, Request
from fastapi.security import APIKeyHeader

from app import ENGINE_VERSION, chat, placeholders, score as scoring, thresholds, verification
from app.config import Settings, load_settings
from app.errors import register_error_handlers
from app.llm import LLMClient, LLMResult
from app.llm.factory import build_llm_client
from app.schemas import (
    ChatAnalyzeRequest,
    ChatAnalyzeResponse,
    EvaluationResponse,
    HealthResponse,
    ScoreRequest,
    ScoreResponse,
    ThresholdsRequest,
    ThresholdsResponse,
    VerifyAnalyzeRequest,
    VerifyAnalyzeResponse,
    VerifyPromptsRequest,
    VerifyPromptsResponse,
)
from app.request_log import RequestLogMiddleware
from app.security import InternalKeyMiddleware

API_PREFIX = "/internal/v1"
DOCS_PATHS = frozenset({"/docs", "/docs/oauth2-redirect", "/openapi.json"})
# DEC-36: uptime monitors call /health without the key; it exposes no request data.
HEALTH_PATH = f"{API_PREFIX}/health"

# Only documents the header in OpenAPI so Swagger's Authorize button sends it.
# Enforcement stays in InternalKeyMiddleware, which also guards unknown paths.
_internal_key_doc = APIKeyHeader(name="X-Internal-Key", auto_error=False)

router = APIRouter(prefix=API_PREFIX, dependencies=[Depends(_internal_key_doc)])


@router.head("/health", include_in_schema=False)  # UptimeRobot probes with HEAD
@router.get("/health", response_model=HealthResponse)
def health(request: Request) -> HealthResponse:
    llm: LLMClient = request.app.state.llm
    return HealthResponse(status="ok", engine_version=ENGINE_VERSION, llm_provider=llm.provider)


def _record_tokens(request: Request, result: LLMResult) -> None:
    # Read by RequestLogMiddleware: token counts are the only LLM detail that gets logged.
    request.state.llm_tokens = (result.input_tokens, result.output_tokens)


@router.post("/score", response_model=ScoreResponse)
def score(body: ScoreRequest, request: Request) -> ScoreResponse:
    request.state.request_id = body.request_id
    return scoring.score(body)


@router.post("/thresholds/suggest", response_model=ThresholdsResponse)
def suggest_thresholds(body: ThresholdsRequest) -> ThresholdsResponse:
    return thresholds.suggest(body)


@router.post("/chat/analyze", response_model=ChatAnalyzeResponse)
def analyze_chat(body: ChatAnalyzeRequest, request: Request) -> ChatAnalyzeResponse:
    request.state.request_id = body.request_id
    response, result = chat.analyze(body, request.app.state.llm)
    _record_tokens(request, result)
    return response


@router.post("/verify/prompts", response_model=VerifyPromptsResponse)
def verify_prompts(body: VerifyPromptsRequest) -> VerifyPromptsResponse:
    return verification.story_prompts(body)


@router.post("/verify/analyze", response_model=VerifyAnalyzeResponse)
def verify_analyze(body: VerifyAnalyzeRequest, request: Request) -> VerifyAnalyzeResponse:
    request.state.request_id = body.request_id
    response, result = verification.analyze(body, request.app.state.llm)
    _record_tokens(request, result)
    return response


@router.get("/evaluation", response_model=EvaluationResponse)
def evaluation(request: Request) -> EvaluationResponse:
    settings: Settings = request.app.state.settings
    return placeholders.evaluation(settings.evaluation_result_path)


def create_app(settings: Settings | None = None, llm_client: LLMClient | None = None) -> FastAPI:
    settings = settings or load_settings()
    logging.basicConfig(level=logging.INFO)

    docs_kwargs = {} if settings.docs_enabled else {"docs_url": None, "redoc_url": None, "openapi_url": None}
    app = FastAPI(title="MoGuard Risk Engine", version=ENGINE_VERSION, **docs_kwargs)
    app.state.settings = settings
    app.state.llm = llm_client or build_llm_client(settings)

    register_error_handlers(app)
    app.include_router(router)
    app.add_middleware(
        InternalKeyMiddleware,
        expected_key=settings.internal_key,
        exempt_paths=frozenset({HEALTH_PATH}) | (DOCS_PATHS if settings.docs_enabled else frozenset()),
    )
    # Added last so it is outermost and also logs 401 responses.
    app.add_middleware(RequestLogMiddleware)
    return app
