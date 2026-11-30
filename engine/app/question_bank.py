"""Story prompts, Risk Engine Spec 6.1. Plain data, no imports from schemas.

Prompts only help the user tell their story (FR-VER-03); nothing grades them one by one.
"""

from dataclasses import dataclass

MAX_PROMPTS = 4  # Spec 6.1


@dataclass(frozen=True)
class StoryPrompt:
    id: str
    text: str


GENERAL = (
    StoryPrompt("G1", "Có ai đang hướng dẫn bạn chuyển khoản qua điện thoại hoặc tin nhắn không?"),
    StoryPrompt("G2", "Người nhận có dặn bạn giữ bí mật, không kể với người thân không?"),
    StoryPrompt("G3", "Bạn có được yêu cầu chuyển gấp, nếu không sẽ bị phạt hoặc mất cơ hội không?"),
)

# Keyed by Purpose value, in Spec 6.1 order.
BY_PURPOSE: dict[str, tuple[StoryPrompt, ...]] = {
    "GOODS": (
        StoryPrompt("GD1", "Bạn đã nhận hàng hoặc kiểm tra được hàng trước khi trả tiền chưa?"),
        StoryPrompt("GD2", "Bạn biết người bán qua đâu, đã mua của họ lần nào chưa?"),
    ),
    "FAMILY": (
        StoryPrompt("FM1", "Bạn đã gọi điện hoặc gọi video trực tiếp cho người thân để xác nhận chưa?"),
        StoryPrompt("FM2", "Người thân nhắn bằng tài khoản mới hoặc số điện thoại lạ phải không?"),
    ),
    "DEPOSIT_SERVICE": (
        StoryPrompt("DS1", "Bạn đã xem trực tiếp nơi ở, sản phẩm hoặc gặp người cung cấp dịch vụ chưa?"),
        StoryPrompt("DS2", "Bạn có hợp đồng hoặc giấy tờ ghi rõ khoản đặt cọc không?"),
    ),
    "INVESTMENT": (
        StoryPrompt("IV1", "Bạn được hứa lợi nhuận bao nhiêu, có cam kết không lỗ không?"),
        StoryPrompt("IV2", "Bạn biết đến cơ hội này qua nhóm chat hoặc người lạ trên mạng phải không?"),
    ),
    "GOVERNMENT": (
        StoryPrompt("GV1", "Ai yêu cầu bạn chuyển tiền, họ liên hệ với bạn bằng cách nào?"),
        StoryPrompt("GV2", "Bạn được yêu cầu chuyển vào tài khoản để \"tạm giữ\" hoặc \"xác minh\" không?"),
    ),
    "ONLINE_JOB": (
        StoryPrompt("OJ1", "Bạn có phải nạp tiền trước để nhận nhiệm vụ hoặc hoa hồng không?"),
        StoryPrompt("OJ2", "Bạn được hứa trả lại tiền gốc kèm tiền thưởng sau khi làm nhiệm vụ phải không?"),
    ),
    "OTHER": (),  # general prompts only
}


def prompts_for(purpose: str) -> tuple[StoryPrompt, ...]:
    """Spec 6.1: the purpose's prompts first, then the general ones, at most 4."""
    return (BY_PURPOSE[purpose] + GENERAL)[:MAX_PROMPTS]
