"""Draw the 3 sample chat screenshots for demo scenarios 3, 4 and 7 (Test Plan 3, Data Model 8.3).

The chats are written by the team from the common scam scripts in the public warnings used for the
test set; no real screenshot, name, phone number or account number is used (BR-31). The look is a
plain generic chat, not any real app. Each image carries a "minh họa" label.

Needs Pillow (not an engine dependency). Usage (from the repo root):
  python -m pip install pillow
  python data/scripts/make_chat_samples.py
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "data" / "chat-samples"
FONT = Path("C:/Windows/Fonts/arial.ttf")
FONT_BOLD = Path("C:/Windows/Fonts/arialbd.ttf")

WIDTH, MARGIN, BUBBLE_MAX = 720, 24, 500
BG, HEADER_BG, THEM, ME, TEXT, MUTED = "#F2F3F5", "#4A5568", "#FFFFFF", "#D6E8FF", "#1A202C", "#718096"

CHATS = {
    "kich-ban-3-gia-cong-an.png": (
        "Số lạ",
        [
            ("them", "Chào bà, tôi là cán bộ điều tra công an quận. Tài khoản của bà có liên quan đến một đường dây rửa tiền."),
            ("me", "Trời ơi, tôi có làm gì đâu anh?"),
            ("them", "Để chứng minh bà vô can, bà chuyển toàn bộ tiền vào tài khoản tạm giữ của cơ quan. Điều tra xong sẽ hoàn trả đủ."),
            ("them", "Đây là hồ sơ mật. Bà tuyệt đối không được nói với con cháu, nếu lộ ra bà sẽ bị bắt tạm giam."),
            ("them", "Trong sáng nay phải chuyển xong. Nội dung ghi: nop tien tam giu."),
            ("me", "Vâng, để tôi ra ngân hàng."),
        ],
    ),
    "kich-ban-4-viec-lam-online.png": (
        "Chị Tuyển Dụng CTV",
        [
            ("them", "Chúc mừng em đã hoàn thành nhiệm vụ đầu tiên, hoa hồng 60.000đ đã về tài khoản nhé!"),
            ("me", "Dạ em nhận được rồi ạ."),
            ("them", "Giờ có nhiệm vụ lớn hoa hồng 30%. Em nạp trước 2.000.000đ để kích hoạt, làm xong hệ thống hoàn cả gốc lẫn thưởng."),
            ("them", "Suất này chỉ giữ 15 phút thôi, em chuyển nhanh kẻo mất nhé."),
            ("me", "Em đang là sinh viên, 2 triệu hơi nhiều chị ạ."),
            ("them", "Yên tâm, nhiệm vụ trước em nhận tiền rồi mà. Chuyển xong chụp bill gửi chị."),
        ],
    ),
    "kich-ban-7-dau-tu.png": (
        "Nhóm Đầu Tư Thông Minh",
        [
            ("them", "Hôm nay nhóm chốt lời 28%, các anh chị vào lệnh theo hướng dẫn của em nhé."),
            ("them", "Gói VIP lợi nhuận 30% mỗi tháng, cam kết không lỗ, rút vốn bất cứ lúc nào."),
            ("me", "Anh muốn thử một ít trước được không?"),
            ("them", "Được anh, nạp tối thiểu vào tài khoản bên dưới, em kích hoạt gói ngay. Đừng nói với ai, suất ưu đãi có hạn."),
            ("them", "Nhiều thành viên đã x2 tài khoản trong tuần này rồi ạ."),
        ],
    ),
}


def wrap(draw, text, font, width):
    lines, line = [], ""
    for word in text.split():
        trial = f"{line} {word}".strip()
        if draw.textlength(trial, font=font) <= width:
            line = trial
        else:
            lines.append(line)
            line = word
    return lines + [line] if line else lines


def render(title, messages, path):
    font, bold, small = ImageFont.truetype(str(FONT), 26), ImageFont.truetype(str(FONT_BOLD), 28), ImageFont.truetype(str(FONT), 20)
    probe = ImageDraw.Draw(Image.new("RGB", (1, 1)))
    blocks = [(side, wrap(probe, text, font, BUBBLE_MAX - 32)) for side, text in messages]
    line_h = 34
    height = 150 + sum(len(lines) * line_h + 40 for _, lines in blocks) + 60
    img = Image.new("RGB", (WIDTH, height), BG)
    draw = ImageDraw.Draw(img)
    draw.rectangle([0, 0, WIDTH, 96], fill=HEADER_BG)
    draw.text((MARGIN, 30), title, font=bold, fill="white")
    draw.text((MARGIN, 110), "Ảnh minh họa cho demo MoGuard, không phải đoạn chat thật", font=small, fill=MUTED)
    y = 150
    for side, lines in blocks:
        w = max(draw.textlength(line, font=font) for line in lines) + 32
        h = len(lines) * line_h + 20
        x = MARGIN if side == "them" else WIDTH - MARGIN - w
        draw.rounded_rectangle([x, y, x + w, y + h], radius=18, fill=THEM if side == "them" else ME)
        for i, line in enumerate(lines):
            draw.text((x + 16, y + 10 + i * line_h), line, font=font, fill=TEXT)
        y += h + 20
    img.save(path, optimize=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for name, (title, messages) in CHATS.items():
        render(title, messages, OUT / name)
        print(OUT / name, (OUT / name).stat().st_size, "bytes")


if __name__ == "__main__":
    main()
