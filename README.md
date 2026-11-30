# MoGuard – Lớp phanh giao dịch chống lừa đảo

MoGuard là lớp phanh AI cho luồng chuyển tiền của ví điện tử và ngân hàng: AI hiểu thói quen chuyển tiền của từng người với từng người nhận, chỉ lên tiếng khi có điều bất thường, và cho người thân đã được chọn từ trước cùng xác nhận các giao dịch rủi ro cao.

Dự thi **MoMo Tech Contest 2026**. Repo để **private** đến khi kết thúc cuộc thi (thể lệ Điều 28.6: không chia sẻ mã nguồn bài dự thi cho đội khác trong thời gian thi).

## Tài liệu dự án

Thư mục [`docs/`](docs/) là **source of truth** của dự án. Mọi thay đổi về ý tưởng, luật nghiệp vụ, kiến trúc và API cập nhật tại đây trước.

| # | Tài liệu | Nội dung |
| --- | --- | --- |
| 00 | [Tổng quan](docs/00-overview.md) | Bối cảnh cuộc thi, vấn đề, định vị, kiến trúc, luồng chính |
| 01 | [SRS](docs/01-srs.md) | Yêu cầu chức năng (FR), luật nghiệp vụ (BR), state machine, yêu cầu phi chức năng |
| 02 | [Data Model & Persona](docs/02-data-model-persona.md) | Bảng dữ liệu, persona, danh bạ ngân hàng giả lập, khôi phục dữ liệu demo |
| 03 | [API Contract](docs/03-api-contract.md) | API công khai `/v1`, API nội bộ Risk Engine, mã lỗi, mã tín hiệu |
| 04 | [Kế hoạch dev](docs/04-dev-plan.md) | Thứ tự làm và điều kiện hoàn thành cho backend và frontend (do Giang lập) |
| 05 | [Giao việc và mốc bàn giao](docs/05-assignments.md) | Đầu ra từng vai trò, tiêu chí nghiệm thu, mốc hạn, quy tắc làm việc chung |
| 06 | [Risk Engine Spec](docs/06-risk-engine-spec.md) | Thuật toán ngưỡng, mức quen thuộc, quy tắc nâng mức, AI xác minh bằng câu chuyện và hồ sơ hành vi, tập test và số đo, kết nối LLM |
| 07 | [Test Plan](docs/07-test-plan.md) | Ca kiểm thử tích hợp, test tự động, hiệu chỉnh số tiền kịch bản, cách ghi lỗi |
| 08 | [Decision Log](docs/08-decision-log.md) | Quyết định đã chốt, lý do, phương án đã loại, điểm chờ chốt |
| 09 | [Hướng dẫn cho giám khảo](docs/09-judge-guide.md) | Nội dung gốc cho bản PDF 1 trang: link, persona, kịch bản |
| 10 | [Nội dung AI cho slide](docs/10-ai-slide-content.md) | Phần AI và số đo cho slide, khai báo nguồn dữ liệu, README engine |

Khi các tài liệu mâu thuẫn nhau, thứ tự ưu tiên là: SRS → Data Model → API Contract → Risk Engine Spec → Tổng quan → Giao việc → Kế hoạch dev (giống [CLAUDE.md](CLAUDE.md)). Các tài liệu 07–10 chỉ tham chiếu, không định nghĩa luật.

## Cấu trúc repo (dự kiến)

| Thư mục | Nội dung |
| --- | --- |
| `docs/` | Tài liệu dự án |
| `backend/` | ASP.NET Core Web API, ví giả lập |
| `engine/` | Risk Engine (Python, FastAPI) |
| `web/` | Frontend React + TypeScript + Vite |
| `data/` | Persona, danh bạ ngân hàng giả lập, tập test |

## Quy tắc

- Không commit khóa bí mật (JWT secret, `X-Admin-Key`, `X-Internal-Key`, khóa LLM, chuỗi kết nối database); dùng biến môi trường.
- Không dùng số tài khoản, số điện thoại hay tên người thật trong dữ liệu giả lập (SRS BR-31).
