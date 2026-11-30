"""Schema tests: every endpoint accepts the API Contract examples and answers in its shape."""

import base64
import json

import pytest


def test_health(client):
    body = client.get("/internal/v1/health").json()
    assert body["status"] == "ok"
    assert set(body) == {"status", "engineVersion", "llmProvider"}


def test_score_response_shape(client, score_body):
    response = client.post("/internal/v1/score", json=score_body)
    assert response.status_code == 200
    body = response.json()
    assert set(body) == {
        "decision", "familiarity", "comparedAmount", "redWarning",
        "signals", "rulesApplied", "reasons", "engineVersion",
    }
    assert body["decision"] in {"ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"}
    assert len(body["reasons"]) <= 2
    assert all(len(r) <= 80 for r in body["reasons"])
    assert body["redWarning"] is True  # chat signals present


def test_base_mode_only_allow_or_warn(client, score_body):
    score_body["mode"] = "BASE"
    assert client.post("/internal/v1/score", json=score_body).json()["decision"] in {"ALLOW", "WARN"}


@pytest.mark.parametrize(
    "path,value",
    [
        (("transaction", "amount"), 0),
        (("transaction", "recipientKey"), "TRAN VAN BINH"),
        (("transaction", "recipientType"), "WALLET"),  # prefix is B:
        (("transaction", "createdAt"), "2026-12-01T07:05:00"),  # no timezone
        (("mode",), "STRICT"),
        (("user", "ageYears"), 17),
        (("settings", "thresholdUnusual"), 20000000),  # not below guardian
    ],
)
def test_score_rejects_invalid_input(client, score_body, path, value):
    target = score_body
    for key in path[:-1]:
        target = target[key]
    target[path[-1]] = value
    response = client.post("/internal/v1/score", json=score_body)
    assert response.status_code == 400
    assert response.json()["error"]["code"] == "VALIDATION_ERROR"


def test_snake_case_fields_are_not_part_of_the_contract_output(client, score_body):
    body = client.post("/internal/v1/score", json=score_body).json()
    assert "compared_amount" not in body


def test_scenario_tag_is_ignored_not_used(client, score_body):
    # Data Model principle 3: the engine must never see labels. Extra fields are dropped.
    score_body["transaction"]["scenarioTag"] = "SCAM-POLICE"
    plain = client.post("/internal/v1/score", json={**score_body, "chatSignals": []}).json()
    score_body["chatSignals"] = []
    tagged = client.post("/internal/v1/score", json=score_body).json()
    assert plain == tagged


def test_thresholds_suggest(client):
    body = client.post(
        "/internal/v1/thresholds/suggest",
        json={"user": {"ageYears": 62, "accountAgeDays": 1095}, "history": [], "usualAmountAnswer": None},
    ).json()
    assert set(body) == {"thresholdUnusual", "thresholdGuardian", "source", "basedOnTransactions", "personalWeight"}
    assert body["source"] == "DEFAULT"
    assert body["thresholdUnusual"] < body["thresholdGuardian"]


def test_thresholds_exclude_marked_scam(client):
    history = [
        {"recipientKey": "W:0900000002", "amount": 3000000, "completedAt": "2026-11-10T02:00:00Z", "markedScam": False},
        {"recipientKey": "B:VCB:999901236789", "amount": 9000000, "completedAt": "2026-11-11T02:00:00Z", "markedScam": True},
    ]
    body = client.post(
        "/internal/v1/thresholds/suggest",
        json={"user": {"ageYears": 62, "accountAgeDays": 1095}, "history": history},
    ).json()
    assert body["basedOnTransactions"] == 1


def test_chat_analyze_text(client):
    body = client.post(
        "/internal/v1/chat/analyze",
        json={"requestId": "r1", "text": "Tôi là cán bộ công an quận. Không được báo cho người nhà.", "images": None},
    ).json()
    assert body["hasScamSignals"] is True
    types = {s["type"] for s in body["signals"]}
    assert {"AUTHORITY_IMPERSONATION", "SECRECY"} <= types
    assert all(len(s["quote"]) <= 120 for s in body["signals"])


def test_chat_analyze_image(client):
    image = base64.b64encode(b"\x89PNG fake image bytes").decode()
    response = client.post(
        "/internal/v1/chat/analyze",
        json={"requestId": "r2", "images": [{"mimeType": "image/png", "data": image}], "text": None},
    )
    assert response.status_code == 200
    assert set(response.json()) == {"hasScamSignals", "signals", "summary"}


@pytest.mark.parametrize(
    "payload",
    [
        {"requestId": "r", "text": None, "images": None},  # neither
        {"requestId": "r", "text": "hi", "images": [{"mimeType": "image/png", "data": "aGk="}]},  # both
        {"requestId": "r", "images": [{"mimeType": "image/png", "data": "aGk="}] * 4},  # > 3 images
        {"requestId": "r", "images": [{"mimeType": "image/gif", "data": "aGk="}]},  # bad mime
        {"requestId": "r", "images": [{"mimeType": "image/png", "data": "not base64!"}]},
        {"requestId": "r", "text": "x" * 5001},
    ],
)
def test_chat_analyze_rejects_invalid_input(client, payload):
    assert client.post("/internal/v1/chat/analyze", json=payload).status_code == 400


def test_chat_analyze_rejects_image_over_5mb(client):
    big = base64.b64encode(b"\0" * (5 * 1024 * 1024 + 1)).decode()
    payload = {"requestId": "r", "images": [{"mimeType": "image/png", "data": big}]}
    assert client.post("/internal/v1/chat/analyze", json=payload).status_code == 400


def test_validation_error_never_echoes_chat_content(client):
    secret = "Noi dung rieng tu " * 400  # > 5000 chars
    response = client.post("/internal/v1/chat/analyze", json={"requestId": "r", "text": secret})
    assert response.status_code == 400
    assert "Noi dung rieng tu" not in response.text


@pytest.mark.parametrize(
    "purpose,expected_ids",
    [
        ("GOODS", ["GD1", "GD2"]),
        ("FAMILY", ["FM1", "FM2"]),
        ("DEPOSIT_SERVICE", ["DS1", "DS2"]),
        ("INVESTMENT", ["IV1", "IV2"]),
        ("GOVERNMENT", ["GV1", "GV2"]),
        ("ONLINE_JOB", ["OJ1", "OJ2"]),
        ("OTHER", ["G1", "G2"]),
    ],
)
def test_verify_questions_default_pick_from_bank(client, purpose, expected_ids):
    # Spec 6.2 step 3: without an LLM, the first two questions of the purpose; OTHER uses G1, G2.
    body = client.post(
        "/internal/v1/verify/questions",
        json={"purpose": purpose, "familiarity": "NEW", "amount": 2000000, "signals": [], "chatSignals": []},
    ).json()
    assert [q["id"] for q in body["questions"]] == expected_ids
    assert all(set(q) == {"id", "text"} and q["text"] for q in body["questions"])


def _evaluate(client, body, **changes):
    body.update(changes)
    response = client.post("/internal/v1/verify/evaluate", json=body)
    assert response.status_code == 200, response.text
    result = response.json()
    assert result["outcome"] in {"WARN", "GUARDIAN_REQUIRED"}
    assert len(result["reasons"]) <= 2 and all(len(r) <= 80 for r in result["reasons"])
    return result


def test_verify_e1_red_flag_yes(client, evaluate_body):
    result = _evaluate(client, evaluate_body)
    assert result["outcome"] == "GUARDIAN_REQUIRED"
    assert [s["code"] for s in result["signals"]] == ["VERIFY_UPFRONT_PAYMENT", "VERIFY_TASK_REFUND_PROMISE"]


def test_verify_e1_red_flag_can_be_no(client, evaluate_body):
    # GD1 asks whether the goods were received: answering NO is the red flag.
    result = _evaluate(
        client, evaluate_body, purpose="GOODS",
        questions=[{"id": "GD1", "text": "a"}, {"id": "GD2", "text": "b"}],
        answers=[{"id": "GD1", "value": "NO"}, {"id": "GD2", "value": "NO"}],
    )
    assert result["outcome"] == "GUARDIAN_REQUIRED"
    assert [s["code"] for s in result["signals"]] == ["VERIFY_UNSEEN_GOODS"]


def test_verify_e2_chat_signals(client, evaluate_body):
    result = _evaluate(
        client, evaluate_body,
        answers=[{"id": "OJ1", "value": "NO"}, {"id": "OJ2", "value": "NO"}],
        chatSignals=[{"type": "UPFRONT_PAYMENT", "quote": "nạp trước 500k"}],
    )
    assert result["outcome"] == "GUARDIAN_REQUIRED"


def test_verify_e3_government_new_recipient(client, evaluate_body):
    result = _evaluate(
        client, evaluate_body, purpose="GOVERNMENT",
        questions=[{"id": "GV1", "text": "a"}, {"id": "GV2", "text": "b"}],
        answers=[{"id": "GV1", "value": "NO"}, {"id": "GV2", "value": "NO"}],
    )
    assert result["outcome"] == "GUARDIAN_REQUIRED"
    assert [s["code"] for s in result["signals"]] == ["VERIFY_AUTHORITY_REQUEST"]


def test_verify_e4_lowers_one_step_to_warn(client, evaluate_body):
    result = _evaluate(client, evaluate_body, answers=[{"id": "OJ1", "value": "NO"}, {"id": "OJ2", "value": "NO"}])
    assert result["outcome"] == "WARN"
    assert result["signals"] == []


def test_verify_government_previous_recipient_without_red_flag_is_warn(client, evaluate_body):
    evaluate_body["score"]["familiarity"] = "PREVIOUS"
    result = _evaluate(
        client, evaluate_body, purpose="GOVERNMENT",
        questions=[{"id": "GV1", "text": "a"}, {"id": "GV2", "text": "b"}],
        answers=[{"id": "GV1", "value": "NO"}, {"id": "GV2", "value": "NO"}],
    )
    assert result["outcome"] == "WARN"


@pytest.mark.parametrize(
    "mutate",
    [
        lambda b: b["score"].update(decision="WARN"),  # BR-06: only from AI_VERIFY
        lambda b: b["score"].update(familiarity="FAMILIAR"),  # BR-06: not for familiar
        lambda b: b.update(answers=[{"id": "OJ1", "value": "YES"}, {"id": "G1", "value": "NO"}]),  # id mismatch
        lambda b: b.update(answers=[{"id": "OJ1", "value": "MAYBE"}, {"id": "OJ2", "value": "NO"}]),
        lambda b: b.update(  # ids outside the bank cannot be graded
            questions=[{"id": "q1", "text": "a"}, {"id": "q2", "text": "b"}],
            answers=[{"id": "q1", "value": "YES"}, {"id": "q2", "value": "YES"}],
        ),
    ],
)
def test_verify_evaluate_rejects_invalid_input(client, evaluate_body, mutate):
    mutate(evaluate_body)
    assert client.post("/internal/v1/verify/evaluate", json=evaluate_body).status_code == 400


def test_signal_codes_outside_contract_are_rejected(client, evaluate_body):
    evaluate_body["score"]["signals"] = [{"code": "VERIFY_MADE_UP", "detail": "x"}]
    assert client.post("/internal/v1/verify/evaluate", json=evaluate_body).status_code == 400


def test_evaluation_placeholder_when_no_results(client):
    body = client.get("/internal/v1/evaluation").json()
    assert body["testCases"] == 0
    assert body["confusionMatrix"]["labels"] == ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"]


def test_evaluation_reads_results_file(tmp_path):
    from fastapi.testclient import TestClient

    from app.main import create_app
    from tests.conftest import TEST_KEY, make_settings

    results = {
        "generatedAt": "2026-12-01T10:00:00Z", "testCases": 150,
        "recall": 0.9, "precision": 0.8, "interruptionRate": 0.1,
        "confusionMatrix": {"labels": ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"], "scam": [5, 3, 30, 37], "legit": [60, 8, 5, 2]},
    }
    path = tmp_path / "result.json"
    path.write_text(json.dumps(results), encoding="utf-8")
    client = TestClient(create_app(make_settings(evaluation_result_path=path)), headers={"X-Internal-Key": TEST_KEY})
    assert client.get("/internal/v1/evaluation").json()["testCases"] == 150
