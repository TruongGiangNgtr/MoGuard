"""Reason templates, Risk Engine Spec 7 and BR-35 (Test Plan 6.1, "Lý do")."""

import pytest

from app import reasons
from app.schemas import ChatSignal, ChatSignalType, ScenarioType, Signal, Verdict, VerifyOutcome

WARN, GUARDIAN = VerifyOutcome.WARN, VerifyOutcome.GUARDIAN_REQUIRED


@pytest.mark.parametrize("line", reasons.ALL_TEMPLATES)
def test_every_template_follows_br35(line):
    assert 0 < len(line) <= 80
    lowered = line.lower()
    for banned in ("otp", "mật khẩu", "http", "www.", "lừa đảo bạn", "kẻ gian"):
        assert banned not in lowered


@pytest.mark.parametrize("line", reasons.ALL_TEMPLATES)
def test_no_template_addresses_the_user(line):
    # Guardians read the same reasons (FR-GRD-04).
    assert "bạn" not in line.lower()


def test_every_scenario_and_signal_type_has_a_line():
    assert set(reasons.SCENARIO_LINES) == set(ScenarioType)
    assert set(reasons.STORY_SIGNAL_LINES) == set(ChatSignalType) - {ChatSignalType.OTHER}


def _signals(*codes):
    return [Signal(code=code, detail="x") for code in codes]


def test_priority_follows_spec_7():
    lines = reasons.for_verification(
        Verdict.UNCERTAIN,
        GUARDIAN,
        ScenarioType.NONE,
        [],
        _signals("NEW_RECIPIENT", "UNUSUAL_HOUR", "RISKY_NOTE", "AMOUNT_ABOVE_GUARDIAN"),
        [],
        None,
    )
    assert lines == ["Thông tin chưa đủ để chắc chắn giao dịch an toàn", "Số tiền vượt mức cần người thân xác nhận"]


def test_story_comes_before_chat_and_score():
    lines = reasons.for_verification(
        Verdict.SCAM_LIKELY,
        GUARDIAN,
        ScenarioType.AUTHORITY_IMPERSONATION,
        [ChatSignal(type="SAFE_ACCOUNT", quote="tài khoản tạm giữ")],
        _signals("AMOUNT_ABOVE_GUARDIAN"),
        [ChatSignal(type="URGENCY", quote="ngay")],
        12,
    )
    assert lines == [
        "Câu chuyện có dấu hiệu giống kịch bản giả danh cơ quan nhà nước",
        "Tiền được yêu cầu chuyển vào tài khoản để tạm giữ hoặc xác minh",
    ]


def test_amount_times_median_when_history_exists():
    lines = reasons.for_verification(Verdict.UNCERTAIN, GUARDIAN, ScenarioType.NONE, [], _signals("AMOUNT_ABOVE_GUARDIAN"), [], 12)
    assert lines[1] == "Số tiền gấp 12 lần mức thường chuyển"


def test_other_signal_type_falls_through_to_next_reason():
    lines = reasons.for_verification(
        Verdict.SCAM_LIKELY, GUARDIAN, ScenarioType.OTHER_SCAM, [ChatSignal(type="OTHER", quote="x")], _signals("NEW_RECIPIENT"), [], None
    )
    assert lines == ["Câu chuyện có dấu hiệu giống một kịch bản lừa đảo", "Chưa từng chuyển tiền cho tài khoản này"]


@pytest.mark.parametrize(
    "outcome,first",
    [
        (WARN, "Câu chuyện hợp lý, chưa thấy dấu hiệu lừa đảo"),
        (GUARDIAN, "Câu chuyện hợp lý, nhưng giao dịch vẫn cần người thân xác nhận"),
    ],
)
def test_plausible_first_line_depends_on_outcome(outcome, first):
    lines = reasons.for_verification(Verdict.PLAUSIBLE, outcome, ScenarioType.NONE, [], _signals("NEW_RECIPIENT"), [], None)
    assert lines == [first, "Chưa từng chuyển tiền cho tài khoản này"]


@pytest.mark.parametrize(
    "scenario,same_type",
    [
        (ScenarioType.AUTHORITY_IMPERSONATION, "AUTHORITY_IMPERSONATION"),
        (ScenarioType.INVESTMENT, "INVESTMENT_PROMISE"),
        (ScenarioType.FAKE_RELATIVE, "IMPERSONATED_RELATIVE"),
    ],
)
def test_line_two_skips_sign_that_repeats_the_scenario(scenario, same_type):
    story = [ChatSignal(type=same_type, quote="a"), ChatSignal(type="URGENCY", quote="b")]
    lines = reasons.for_verification(Verdict.SCAM_LIKELY, GUARDIAN, scenario, story, [], [], None)
    assert lines == [reasons.SCENARIO_LINES[scenario], "Bị hối thúc phải chuyển gấp"]
