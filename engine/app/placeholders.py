"""Reads the test-set result file for GET /evaluation (Risk Engine Spec 9.2)."""

import json
from pathlib import Path

from app.schemas import EvaluationResponse


def evaluation(results_path: Path) -> EvaluationResponse:
    if results_path.is_file():
        return EvaluationResponse.model_validate(json.loads(results_path.read_text(encoding="utf-8")))
    # No test-set run yet: testCases = 0, generatedAt and every number null (not a fake 0.0).
    return EvaluationResponse()
