"""AI verification, Risk Engine Spec 6.

/verify/prompts: fixed story prompts by purpose (Spec 6.1), no LLM.
"""

from app import question_bank
from app.schemas import StoryPrompt, VerifyPromptsRequest, VerifyPromptsResponse


def story_prompts(request: VerifyPromptsRequest) -> VerifyPromptsResponse:
    prompts = question_bank.prompts_for(request.purpose.value)
    return VerifyPromptsResponse(prompts=[StoryPrompt(id=p.id, text=p.text) for p in prompts])
