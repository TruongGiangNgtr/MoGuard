import logging

from fastapi import APIRouter, FastAPI, Request

from app import ENGINE_VERSION, placeholders
from app.config import Settings, load_settings
from app.errors import register_error_handlers
from app.schemas import (
    ChatAnalyzeRequest,
    ChatAnalyzeResponse,
    EvaluationResponse,
    HealthResponse,
    ScoreRequest,
    ScoreResponse,
    ThresholdsRequest,
    ThresholdsResponse,
    VerifyEvaluateRequest,
    VerifyEvaluateResponse,
    VerifyQuestionsRequest,
    VerifyQuestionsResponse,
)
from app.security import InternalKeyMiddleware

API_PREFIX = "/internal/v1"
DOCS_PATHS = frozenset({"/docs", "/docs/oauth2-redirect", "/openapi.json"})

router = APIRouter(prefix=API_PREFIX)


@router.get("/health", response_model=HealthResponse)
def health(request: Request) -> HealthResponse:
    settings: Settings = request.app.state.settings
    return HealthResponse(status="ok", engine_version=ENGINE_VERSION, llm_provider=settings.llm_provider)


@router.post("/score", response_model=ScoreResponse)
def score(body: ScoreRequest) -> ScoreResponse:
    return placeholders.score(body)


@router.post("/thresholds/suggest", response_model=ThresholdsResponse)
def suggest_thresholds(body: ThresholdsRequest) -> ThresholdsResponse:
    return placeholders.suggest_thresholds(body)


@router.post("/chat/analyze", response_model=ChatAnalyzeResponse)
def analyze_chat(body: ChatAnalyzeRequest) -> ChatAnalyzeResponse:
    return placeholders.analyze_chat(body)


@router.post("/verify/questions", response_model=VerifyQuestionsResponse)
def verify_questions(body: VerifyQuestionsRequest) -> VerifyQuestionsResponse:
    return placeholders.verify_questions(body)


@router.post("/verify/evaluate", response_model=VerifyEvaluateResponse)
def verify_evaluate(body: VerifyEvaluateRequest) -> VerifyEvaluateResponse:
    return placeholders.verify_evaluate(body)


@router.get("/evaluation", response_model=EvaluationResponse)
def evaluation(request: Request) -> EvaluationResponse:
    settings: Settings = request.app.state.settings
    return placeholders.evaluation(settings.evaluation_results_path)


def create_app(settings: Settings | None = None) -> FastAPI:
    settings = settings or load_settings()
    logging.basicConfig(level=logging.INFO)

    docs_kwargs = {} if settings.docs_enabled else {"docs_url": None, "redoc_url": None, "openapi_url": None}
    app = FastAPI(title="Guardian Risk Engine", version=ENGINE_VERSION, **docs_kwargs)
    app.state.settings = settings

    register_error_handlers(app)
    app.include_router(router)
    app.add_middleware(
        InternalKeyMiddleware,
        expected_key=settings.internal_api_key,
        exempt_paths=DOCS_PATHS if settings.docs_enabled else frozenset(),
    )
    return app
