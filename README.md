# MoGuard – Lớp phanh AI trước khi tiền rời ví

MoGuard là lớp phanh cho luồng chuyển tiền của ví điện tử và ngân hàng. **Thống kê** thói quen chuyển tiền của từng người với từng người nhận cho biết khi nào cần hỏi. Khi giao dịch thật sự bất thường, người dùng kể lại chuyện gì đang xảy ra (gõ hoặc dùng tính năng nói thành chữ của bàn phím), và **AI đọc câu chuyện cùng hồ sơ thói quen của chính người đó** để nhận ra kịch bản lừa đảo; người thân đã được chọn từ trước cùng xác nhận giao dịch rủi ro cao.

Bài dự thi **MoMo Tech Contest 2026** · Chủ đề: Chống lừa đảo, Trợ lý thanh toán · Nhóm **newgen**: Dương Trí Dũng, Phạm Tuấn Triển, Nguyễn Trần Trường Giang.

> Đây là **ví giả lập**: mọi tên, số điện thoại, số tài khoản và số tiền đều là dữ liệu giả, không liên quan tới MoMo hay ngân hàng thật. Tên, màu sắc và giao diện không mô phỏng MoMo.

## Dùng thử

| | Link |
| --- | --- |
| Ví MoGuard | https://mo-guard.vercel.app |
| Developer Console (Swagger, số đo đánh giá, khôi phục dữ liệu demo) | https://mo-guard.vercel.app/console |
| Tài liệu API (Swagger của backend) | https://moguard.onrender.com/swagger |

- **Tài khoản có sẵn:** 7 persona, PIN chung `111111` (bà Lan 0900000001, Khang 0900000002, Hoa 0900000003, Bảo 0900000004, Thu 0900000005, An 0900000006, Tú 0900000007). Có thể tự đăng ký tài khoản mới, không cần OTP.
- **Kịch bản gợi ý và câu chuyện mẫu:** [Hướng dẫn cho giám khảo](docs/09-judge-guide.md).
- **`DEMO_MODE` đang bật:** khoảng chờ người thân rút còn **1 phút** (thực tế 30 phút / 1 giờ / 2 giờ), nhắc ở **giây 30**. Các mốc khác giữ như thiết kế thật: 15 phút hiệu lực của lần duyệt, 24 giờ hết hạn tự xác nhận, 48 giờ cho yêu cầu giảm bảo vệ, tạm giữ theo người nhận 24 giờ, cập nhật ngưỡng hằng tháng. Các mốc dài được kiểm chứng bằng unit test.

## AI nằm ở đâu

| Thành phần | Bản chất | Vai trò |
| --- | --- | --- |
| Ngưỡng cá nhân, mức quen thuộc người nhận | **Thống kê** (P90, 3 × P95, `w = min(1, n/30)`) | Quyết định khi nào cần hỏi; tất định, chạy được khi LLM lỗi |
| AI xác minh | **LLM (Claude Haiku 5.5)** đọc câu chuyện và ảnh, cùng hồ sơ hành vi và bộ nhớ đặc trưng của chính user | Kết luận hợp lý / chưa rõ / có dấu hiệu lừa đảo kèm câu trích; quyết định user tự đi, cần người thân, hay **tạm giữ** (chỉ người thân mới mở được); viết tóm tắt cho người thân |
| Kiểm tra đoạn chat (tùy chọn) | LLM | Nhận ra dấu hiệu lừa đảo trong ảnh hoặc chữ, chỉ giữ hoặc nâng mức rủi ro |

Một mô hình LLM chung cho mọi user, cá nhân hóa bằng hồ sơ hành vi đưa vào prompt; không huấn luyện mô hình riêng. Kết luận của LLM được áp bằng bộ luật công khai ([SRS mục 5.1](docs/01-srs.md#51-áp-kết-luận-ai-br-37)), nên mọi cảnh báo truy ngược được lý do. AI hỗ trợ, người dùng quyết định và chịu trách nhiệm (BR-41).

## Kiến trúc

| Phần | Công nghệ | Hosting |
| --- | --- | --- |
| Web (ví giả lập, màn hình người thân, Console) | React, TypeScript, Vite, Tailwind CSS | Vercel |
| Backend (API `/v1`, ví giả lập, người thân, bộ đếm thời gian, thông báo) | ASP.NET Core (.NET 10), PostgreSQL | Render, Supabase |
| Risk Engine (thống kê, bộ luật, AI xác minh) | Python, FastAPI, Anthropic API | Render |

Risk Engine không lưu dữ liệu và chỉ backend gọi được (`X-Internal-Key`). Chi tiết: [API Contract](docs/03-api-contract.md), [Risk Engine Spec](docs/06-risk-engine-spec.md).

## Cấu trúc repo

| Thư mục | Nội dung |
| --- | --- |
| `docs/` | Tài liệu dự án, nguồn sự thật duy nhất (bảng ở cuối trang) |
| `backend/` | ASP.NET Core Web API, migration, test xUnit |
| `engine/` | Risk Engine FastAPI, test pytest, kết quả đánh giá (`engine/evaluation/result.json`) – xem [engine/README.md](engine/README.md) |
| `web/` | Frontend React – xem [web/README.md](web/README.md) |
| `data/` | Script sinh dữ liệu, file seed, tập test câu chuyện – xem [data/README.md](data/README.md) |
| `test-reports/` | Biên bản các vòng kiểm thử tích hợp |

## Chạy local

Cần .NET 10 SDK, Python 3.12, Node.js. Mọi khóa bí mật đặt trong biến môi trường; file `.env.example` của từng phần chỉ chứa tên biến.

- **Backend** (từ `backend/`): copy `.env.example` thành `.env`, điền giá trị, rồi `dotnet run --project MoGuard.Api` (http://localhost:5193, Swagger tại `/swagger`). Build `dotnet build MoGuard.sln`, test `dotnet test MoGuard.sln`. Migration: `dotnet ef database update --project MoGuard.Api`. Dữ liệu persona nạp từ `data/seed/moguard-seed.json`.
- **Risk Engine**: theo [engine/README.md](engine/README.md) (Python 3.12, cài `requirements-dev.txt`, chạy `uvicorn app.main:create_app --factory`, test `pytest` với LLM giả lập, không tốn phí). Không có `LLM_API_KEY` thì engine vẫn chạy; phần AI trả lỗi và backend chuyển kết luận thành "chưa rõ".
- **Web** (từ `web/`): `npm install`, `npm run dev`; `npm run build`, `npm run lint`, `npm test`. Biến `VITE_API_BASE_URL` trỏ tới backend.

## Khai báo theo thể lệ

### Tài sản có sẵn (Điều 12.5, 28.1)

**Không có.** Toàn bộ mã nguồn, tài liệu, dữ liệu giả lập, ảnh đoạn chat mẫu và tập test câu chuyện do nhóm tạo trong thời gian cuộc thi. Nhóm chỉ dùng thư viện mã nguồn mở, bộ dữ liệu công khai BankSim và các dịch vụ bên thứ ba liệt kê dưới đây.

### Nguồn dữ liệu (Điều 12.4)

| Dữ liệu | Nguồn | Phạm vi sử dụng | Căn cứ |
| --- | --- | --- | --- |
| Persona, tài khoản ví, danh bạ ngân hàng, tên chủ tài khoản | Nhóm tự tạo | Demo và kiểm thử | Dữ liệu giả lập; không dùng tên, số điện thoại hay số tài khoản người thật (SRS BR-31); số tài khoản luôn bắt đầu bằng `9999` |
| Lịch sử giao dịch của persona | Dựng từ bộ dữ liệu **BankSim** (Kaggle [`ealaxi/banksim1`](https://www.kaggle.com/datasets/ealaxi/banksim1), Edgar Lopez-Rojas), cộng phần phủ do nhóm tạo | Sinh lịch sử 6 tháng cho persona; đo tỉ lệ làm phiền trên khách hàng hợp lệ | Dữ liệu công khai, giấy phép **[CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)**; không chứa thông tin cá nhân thật. File seed và tham số rút ra là dữ liệu phái sinh dùng cùng giấy phép. Không commit dữ liệu gốc. Trích dẫn ở [data/README.md](data/README.md) |
| Tập test câu chuyện (60 câu, 42 vụ nguồn) | Câu chuyện lừa đảo **viết lại bằng lời của nhóm** từ các vụ đã đăng trên báo chí chính thống và cổng thông tin công an; câu chuyện hợp lệ do nhóm viết | Chỉ để đo chất lượng AI xác minh, không hiển thị cho người dùng | Bài báo công khai; không chép nguyên văn; đã bỏ mọi thông tin nhận diện người thật. Danh sách nguồn (tiêu đề, đơn vị đăng, đường dẫn, ngày đăng) ở `data/testset/story_sources.jsonl` |
| Ảnh đoạn chat mẫu (`data/chat-samples/`) | Nhóm tự dựng từ kịch bản lừa đảo công khai | Demo nút "Nhờ AI kiểm tra đoạn chat" | Không dùng ảnh chụp thật của người khác |

Ảnh, đoạn chat và câu chuyện người dùng gửi chỉ nằm trong bộ nhớ lúc AI xử lý rồi bị xóa; hệ thống chỉ lưu dấu hiệu, câu trích, tóm tắt và đặc trưng không định danh (SRS BR-34, BR-40).

### Công cụ AI (Điều 28.4)

| Mục | Công cụ | Dùng để |
| --- | --- | --- |
| AI trong sản phẩm | **Claude Haiku 5.5** (`claude-haiku-5-5`) qua Anthropic API | Đọc câu chuyện, ảnh đoạn chat và hồ sơ hành vi; đưa ra kết luận kèm câu trích; viết tóm tắt cho người thân. Kết quả được áp bằng bộ luật trong code |
| AI hỗ trợ làm bài | **Claude Code** | Hỗ trợ viết code, viết và rà soát tài liệu |

Nhóm chịu trách nhiệm về toàn bộ nội dung trong bài dự thi, kể cả phần có AI hỗ trợ.

### Thư viện mã nguồn mở (Điều 28.3)

Danh sách đầy đủ và phiên bản: `web/package.json`, `engine/requirements.txt`, các file `backend/*/*.csproj`. Nhóm dùng theo giấy phép của từng dự án.

| Phần | Thư viện chính | Giấy phép |
| --- | --- | --- |
| Backend | ASP.NET Core, Entity Framework Core, Swashbuckle.AspNetCore, BCrypt.Net-Next, DotNetEnv | MIT |
| | Npgsql.EntityFrameworkCore.PostgreSQL | PostgreSQL License |
| | EFCore.NamingConventions, xUnit (test) | Apache-2.0 |
| Risk Engine | FastAPI, Pydantic, pytest, Anthropic Python SDK | MIT |
| | Uvicorn, HTTPX | BSD-3-Clause |
| Web | React, React Router, TanStack Query, Vite, Vitest, Tailwind CSS, shadcn/ui, vaul, sonner, react-hook-form, oxlint | MIT |
| | lucide-react | ISC |
| | jsQR | Apache-2.0 |

### Dịch vụ bên thứ ba

Vercel (web), Render (backend, Risk Engine), Supabase (PostgreSQL), UptimeRobot (giữ service không ngủ), Anthropic API (LLM). Nhóm tự chịu chi phí và tuân thủ điều khoản của từng nhà cung cấp (Điều 11, 28.2).

### Mã nguồn

Repo để **private** trong thời gian cuộc thi, không chia sẻ cho đội khác (Điều 28.6). Sau hạn nộp, nhóm không sửa mã nguồn, slide hay bản đang chạy (Điều 10.5, 31.4).

## Tài liệu dự án

Thư mục [`docs/`](docs/) là nguồn sự thật của dự án.

| # | Tài liệu | Nội dung |
| --- | --- | --- |
| 00 | [Tổng quan](docs/00-overview.md) | Bối cảnh cuộc thi, vấn đề, định vị, kiến trúc, luồng chính |
| 01 | [SRS](docs/01-srs.md) | Yêu cầu chức năng (FR), luật nghiệp vụ (BR), state machine, yêu cầu phi chức năng |
| 02 | [Data Model & Persona](docs/02-data-model-persona.md) | Bảng dữ liệu, persona, danh bạ ngân hàng giả lập, khôi phục dữ liệu demo |
| 03 | [API Contract](docs/03-api-contract.md) | API công khai `/v1`, API nội bộ Risk Engine, mã lỗi, mã tín hiệu |
| 04 | [Kế hoạch dev](docs/04-dev-plan.md) | Thứ tự làm và điều kiện hoàn thành cho backend và frontend |
| 05 | [Giao việc và mốc bàn giao](docs/05-assignments.md) | Đầu ra từng vai trò, tiêu chí nghiệm thu |
| 06 | [Risk Engine Spec](docs/06-risk-engine-spec.md) | Thuật toán ngưỡng, bộ luật, AI xác minh, tập test và số đo, kết nối LLM |
| 07 | [Test Plan](docs/07-test-plan.md) | Ca kiểm thử tích hợp, test tự động, số tiền kịch bản |
| 08 | [Decision Log](docs/08-decision-log.md) | Quyết định đã chốt, lý do, phương án đã loại |
| 09 | [Hướng dẫn cho giám khảo](docs/09-judge-guide.md) | Link, persona, kịch bản và câu chuyện mẫu |
| 10 | [Nội dung AI cho slide](docs/10-ai-slide-content.md) | Phần AI, số đo, giới hạn và khai báo nguồn |

Khi các tài liệu mâu thuẫn, thứ tự ưu tiên là: SRS → Data Model → API Contract → Risk Engine Spec → Tổng quan → Giao việc → Kế hoạch dev (giống [CLAUDE.md](CLAUDE.md)).
