# CLAUDE.md

Hướng dẫn chung cho Claude Code khi làm việc trong repo này. File này dùng chung cho cả nhóm.

## Dự án

MoGuard: lớp phanh AI trước khi chuyển tiền, dự thi MoMo Tech Contest 2026.
Deadline nộp 23:59:59 ngày 03/12/2026. Sau deadline không sửa code. Sản phẩm phải chạy ổn định đến hết 11/12.

Repo gồm `docs/`, `backend/`, `web/`; `engine/` và `data/` do Risk Engine bổ sung. Thứ tự làm theo [docs/04-dev-plan.md](docs/04-dev-plan.md).

## Nguồn sự thật

`docs/` là nguồn sự thật duy nhất. Không dùng Notion, không tự suy đoán.

Khi các tài liệu mâu thuẫn, ưu tiên theo thứ tự:
1. [01-srs.md](docs/01-srs.md) (luật nghiệp vụ BR, yêu cầu FR/NFR)
2. [02-data-model-persona.md](docs/02-data-model-persona.md)
3. [03-api-contract.md](docs/03-api-contract.md)
4. [06-risk-engine-spec.md](docs/06-risk-engine-spec.md) (thuật toán Risk Engine, không định nghĩa lại BR)
5. [00-overview.md](docs/00-overview.md)
6. [05-assignments.md](docs/05-assignments.md) (vai trò, đầu ra, mốc hạn chính thức)
7. [04-dev-plan.md](docs/04-dev-plan.md) (chỉ nêu thứ tự làm, không định nghĩa luật)

Quy tắc làm việc:
- Không có trong docs thì không bịa. Mơ hồ thì hỏi.
- Mã tài liệu dùng viết tắt tiếng Anh: BR, FR, NFR, OQ, TC, PR. Không tạo mã kiểu tiếng Việt.
- Chỉ làm đúng phạm vi được giao, không mở rộng.

## Quy ước dữ liệu và API

- Tiền: `bigint`, đơn vị VND. Số dư không lưu, tính từ giao dịch `COMPLETED` (BR-36).
- Thời gian: `timestamptz`, lưu UTC. Khóa chính: `uuid`. Cột trạng thái: `text` + `CHECK`.
- JSON dùng camelCase. Lỗi trả dạng `{ "error": { "code", "message", "details" } }`.
- JWT 24 giờ. Header đặc biệt: `X-Admin-Key`, `X-Internal-Key`, `Idempotency-Key`.
- Risk Engine gọi qua `/internal/v1/*`, timeout 2s (`/score`, `/thresholds/suggest`, `/verify/prompts`) / 15s (`/chat/analyze`, `/verify/analyze`), không retry. `/score` timeout thì dùng fallback WARN theo BR-28; `/verify/analyze` lỗi hoặc timeout thì kết luận `UNCERTAIN` theo BR-38.
- Hằng số nghiệp vụ ở web lấy từ `GET /v1/config`, không hard-code.

## Bảo mật

- Không commit secret. Các giá trị sau chỉ nằm trong biến môi trường: JWT secret, `X-Admin-Key`, `X-Internal-Key`, khóa LLM, chuỗi kết nối DB. `.env.example` chỉ chứa tên biến.
- Dữ liệu giả không dùng thông tin cá nhân thật (BR-31).
- CORS chỉ cho domain Vercel, cấu hình qua biến môi trường.
- Repo giữ private đến khi cuộc thi kết thúc (thể lệ Điều 28.6).

## Lệnh build, chạy, test

Backend (chạy từ `backend/`, cần .NET 10 SDK và `dotnet tool install -g dotnet-ef`):

- Chạy local: copy `backend/.env.example` thành `backend/.env`, điền giá trị, rồi `dotnet run --project MoGuard.Api` (http://localhost:5193, Swagger tại `/swagger`). Chỉ khi `ASPNETCORE_ENVIRONMENT=Development` thì `.env` mới được nạp.
- Build: `dotnet build MoGuard.sln`
- Test: `dotnet test MoGuard.sln`
- Tạo migration: `dotnet ef migrations add <Tên> --project MoGuard.Api -o Common/Persistence/Migrations`
- Áp migration lên database của `DB_CONNECTION_STRING` (Supabase): `dotnet ef database update --project MoGuard.Api`. Chạy với `ASPNETCORE_ENVIRONMENT=Development` để nạp `backend/.env`. Backend không tự chạy migration khi khởi động.
- Docker (Render): `backend/Dockerfile`, đặt Root Directory của service là `backend`.

Web (chạy từ `web/`): `npm install`, `npm run dev`, `npm run build`, `npm run lint`, `npm test`. Biến `VITE_API_BASE_URL` trỏ tới backend (Vercel đọc lúc build, cần Redeploy khi đổi).
