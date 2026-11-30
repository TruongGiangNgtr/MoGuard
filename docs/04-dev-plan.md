# Kế hoạch dev – MoGuard

> Kế hoạch thực thi cho phần backend và frontend, lập ngày 29/11/2026. Tài liệu này chỉ nêu thứ tự làm và điều kiện hoàn thành, không định nghĩa luật nghiệp vụ, dữ liệu hay API. Khi lệch với [01 · SRS](01-srs.md), [02 · Data Model](02-data-model-persona.md) hoặc [03 · API Contract](03-api-contract.md), các tài liệu đó đúng.
>
> **Cập nhật 30/11:** lịch đã dời cho khớp mốc chính thức ở [05 · Giao việc](05-assignments.md#2-mốc-hạn-chung): khung chạy được trước 23:59 ngày 30/11 (M1), **đóng băng tính năng 23:59 ngày 01/12** (M2), kiểm thử và sửa lỗi ngày 02/12 (M3), nộp trước 18:00 ngày 03/12 (M4). Đủ 15 bảng được tạo ở Phase 0 vì [05 mục 4](05-assignments.md#4-backend) yêu cầu database đúng 15 bảng ở M1; mục **Database** của các phase sau chỉ ghi ràng buộc và logic phase đó dùng.
>
> Thời lượng từng phase là ước lượng.

## Nguyên tắc

- **Làm theo lát cắt dọc:** mỗi phase xong là một luồng chạy được từ màn hình tới database, đã deploy.
- **Risk Engine dùng mock** đến khi có bản thật; mock trả kết quả theo ma trận [SRS mục 5](01-srs.md#5-ma-trận-quyết-định) với ngưỡng cố định.
- **Ghi `audit_logs` ngay trong từng phase** cho các hành động NFR-06 yêu cầu.
- **Deploy sau mỗi phase.**

## Tiến độ

| Phase | Nội dung | Dự kiến | Trạng thái |
| --- | --- | --- | --- |
| 0 | Nền tảng, database và deploy | Sáng 30/11 | Xong (30/11) |
| 1 | Tài khoản, ví, dữ liệu persona; deploy Risk Engine | Chiều 30/11 | Đang làm (backend xong, còn web, `data/`, Risk Engine) |
| 2 | Chuyển tiền ALLOW / WARN | Tối 30/11 (M1) | Đang làm (backend xong, còn web, `data/`) |
| 3 | Người thân và bật chế độ an toàn | Sáng 01/12 | Chưa làm |
| 4 | Người thân xác nhận giao dịch | Trưa 01/12 | Chưa làm |
| 5 | Thông báo trong app | Chiều 01/12 | Chưa làm |
| 6 | Risk Engine thật, AI xác minh, kiểm tra đoạn chat | Chiều – tối 01/12 | Chưa làm |
| 7 | Giảm bảo vệ, đánh dấu lừa đảo, Console, khôi phục dữ liệu demo | Tối 01/12 (M2) | Chưa làm |
| 8 | Kiểm thử, sửa lỗi và nộp | 02/12 – 18:00 03/12 | Chưa làm |

---

## Phase 0 – Nền tảng, database và deploy | DONE

- Monorepo: `backend/` (ASP.NET Core, EF Core, PostgreSQL), `web/` (React, TypeScript, Vite).
- Middleware lỗi theo [API Contract mục 1.1](03-api-contract.md#11-định-dạng-lỗi); JWT hết hạn 24 giờ; khóa bí mật đọc từ biến môi trường.
- `GET /v1/config`, Swagger tại `/swagger`, CORS cho web.
- `RiskEngineClient` với thời gian chờ theo [API Contract mục 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine), tạm trỏ tới mock.

**Database:**

- Tạo project Supabase (gói free); đặt `DB_CONNECTION_STRING` trong biến môi trường Render và trong `backend/.env` local.
- Entity và configuration cho đủ 15 bảng ở [Data Model mục 3](02-data-model-persona.md#3-bảng-dữ-liệu), theo nguyên tắc mục 1: khóa `uuid`, tiền `bigint`, thời gian `timestamptz`, trạng thái `text` + `CHECK` theo danh sách mục 4, `created_at` ở mọi bảng, `is_seed` ở bảng có dữ liệu seed.
- Ràng buộc và index: unique `users(phone)`, `users(persona_code)`, `bank_directory_accounts(bank_code, account_number)`, `verifications(transaction_id)`, `guardian_requests(transaction_id, round)` (mỗi lần gửi lại một dòng, BR-15); mỗi cặp người thân tối đa 1 dòng `INVITED`/`ACTIVE`; unique có điều kiện `guardian_requests(protected_user_id) WHERE status = 'PENDING'` (BR-16) và `protection_change_requests(user_id) WHERE status = 'PENDING'` (BR-19); index `transactions(sender_user_id, recipient_key, completed_at)`, `guardian_requests(status, wait_until)`, `guardian_requests(status, remind_at)`, `notifications(recipient_user_id, created_at)`; `CHECK (amount > 0)`.
- Migration tạo 15 bảng, áp lên Supabase.
- Ghi lệnh chạy, test, tạo và áp migration vào mục "Lệnh build, chạy, test" của `CLAUDE.md`.

**Xong khi:** link web online gọi được `/v1/config`; Swagger mở được online; 15 bảng có trên Supabase và backend trên Render kết nối được database.

**Hosting:** Vercel (web), Render free cho backend và Risk Engine ở hai tài khoản riêng, Supabase free ([Tổng quan mục 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch)). Phase 0 gồm thêm: CORS chỉ cho domain Vercel (biến môi trường), `VITE_API_BASE_URL`, rewrite SPA về `index.html` trong `vercel.json`, endpoint health check.

## Phase 1 – Tài khoản, ví và dữ liệu persona

- API: `POST /v1/auth/register`, `POST /v1/auth/login`, `GET /v1/me`, `GET /v1/me/transactions`, `GET /v1/banks`, `GET /v1/recipients/lookup`, `POST /v1/qr/decode`.
- Nạp dữ liệu từ `data/` do Triển bàn giao ở M1: 7 persona, lịch sử 6 tháng (ngày tương đối), khoảng 40 tài khoản danh bạ ngân hàng ([Data Model mục 8–9](02-data-model-persona.md#8-persona)), `is_seed = true`. Trong lúc chờ `data/`, tự tạo vài user mẫu để thử ([05 mục 6](05-assignments.md#6-làm-song-song-và-bàn-giao)).
- Deploy Risk Engine lên Render (tài khoản 2) theo hướng dẫn deploy Triển bàn giao ở M1; đặt `RISK_ENGINE_URL` cho backend. Engine chưa có thì backend vẫn dùng mock ([05 mục 4](05-assignments.md#4-backend)).
- Màn hình: đăng nhập, đăng ký, trang chủ (số dư, lịch sử).

**Database:**

- `users`: `phone` duy nhất, `pin_hash`, `persona_code`.
- `transactions`: sổ cái; `type` là `GRANT`, `INCOME` hoặc `TRANSFER`; `recipient_key`. Index `(sender_user_id, recipient_key, completed_at)` cho cộng dồn 24 giờ và lịch sử.
- `bank_directory_accounts`: duy nhất theo `(bank_code, account_number)`; `scenario_tag` không bao giờ trả ra ngoài.
- `protection_settings`: tạo một dòng `OFF` cho mỗi user.
- Số dư tính từ `transactions`, không lưu cứng (BR-36).

**Xong khi:** đăng nhập LAN / 111111 thấy đúng số dư; tài khoản mới đăng ký có 100.000.000đ; Risk Engine có URL công khai và backend gọi được `/internal/v1/health`.

**Phụ thuộc:** `data/` và hướng dẫn deploy engine của Triển (M1). Ngưỡng của persona do Risk Engine tính từ lịch sử seed ([Data Model mục 8.1](02-data-model-persona.md#81-tổng-quan)): cần hỏi Triển ngưỡng có sẵn trong `data/` hay backend phải gọi `/internal/v1/thresholds/suggest` lúc nạp.

**Tiến độ (30/11):**

Đã xong (backend):

- 7 endpoint: `POST /v1/auth/register`, `POST /v1/auth/login`, `GET /v1/me`, `GET /v1/me/transactions`, `GET /v1/banks`, `GET /v1/recipients/lookup`, `POST /v1/qr/decode` (code ở `Features/Auth`, `Features/Wallet`, `Features/Recipients`).
- Đăng ký tặng 100.000.000đ, tạo `protection_settings` với ngưỡng mặc định theo tuổi; PIN băm BCrypt; JWT 24 giờ; số dư tính từ `transactions` (BR-36).
- Seed tạm (`SEED_ON_START=true`): 7 persona PIN 111111 với số dư mở đầu 50.000.000đ, 4 quan hệ người thân, 8 tài khoản danh bạ của kịch bản demo; đã nạp vào Supabase.
- Hợp đồng đã chốt: `GET /v1/me/transactions` trả `{ items, nextBefore }`; lookup và QR bọc người nhận trong `recipient` ([API Contract mục 3.2, 3.3](03-api-contract.md#32-tài-khoản)).
- 13 test tự động (in-memory), chạy thật trên Supabase: LAN / 111111 thấy 50.000.000đ.

Chưa xong:

- Màn hình web: đăng nhập, đăng ký, trang chủ (số dư, lịch sử).
- Nạp `data/` của Triển: lịch sử 6 tháng của 7 persona, khoảng 40 tài khoản danh bạ; ngưỡng persona từ Risk Engine. Hiện persona chỉ có số dư mở đầu, ngưỡng là mức mặc định theo tuổi.
- Deploy Risk Engine lên Render (tài khoản 2), đặt `RISK_ENGINE_URL`, kiểm `/internal/v1/health`. Backend đang dùng mock.
- Đặt `SEED_ON_START=true` trên Render để đăng nhập persona được trên bản deploy.

## Phase 2 – Chuyển tiền cơ bản: ALLOW và WARN

- API: `POST /v1/transfer-sessions`, `.../preview`, `.../submit`, `POST /v1/transactions/{id}/proceed`, `.../confirm`, `.../cancel`, `GET /v1/transactions/{id}`.
- `confirm`: header `Idempotency-Key`; kiểm tra số dư trong cùng database transaction, khóa theo người gửi ([Data Model mục 5](02-data-model-persona.md#5-quy-tắc-tính-toán-từ-dữ-liệu)).
- Fallback khi Risk Engine quá 2 giây (BR-28); backend tự xác định người nhận Mới.
- Màn hình: chuyển tiền (preview debounce 500 ms), thẻ WARN, nhập PIN.

**Database:**

- `transfer_sessions`: `OPEN`, `CLOSED`.
- `assessments`: chỉ đánh giá chốt; `kind` là `FINAL` hoặc `FALLBACK`; `signals`, `rules_applied` dạng `jsonb`.

**Xong khi:** kịch bản 1, 2 (LAN → KHANG) và 6 (TU) chạy đúng với mock. Đây cũng là mốc M1: cả 3 service và database đã deploy, đăng nhập persona và mở được màn hình chuyển tiền trên bản online.

**Đã chốt (30/11):** preview áp dụng BR-28 giống đánh giá chốt, gồm cả nhánh `GUARDIAN_REQUIRED` (DEC-27).

**Tiến độ (30/11):**

Đã xong (backend):

- 7 endpoint: `POST /v1/transfer-sessions`, `.../preview`, `.../submit`, `POST /v1/transactions/{id}/proceed`, `.../confirm`, `.../cancel`, `GET /v1/transactions/{id}` (code ở `Features/Transfers`).
- Đánh giá dùng chung cho preview và submit (`TransferService`): gọi Risk Engine, lưu `assessments` (`FINAL` hoặc `FALLBACK`); engine lỗi hoặc quá 2 giây thì áp BR-28, kể cả nhánh `GUARDIAN_REQUIRED` (DEC-27); lớp nền luôn chỉ `ALLOW` hoặc `WARN` (BR-01).
- `confirm`: bắt buộc header `Idempotency-Key`; kiểm PIN; khóa dòng người gửi (`SELECT ... FOR UPDATE`) trong một database transaction; kiểm số dư; gửi lại giao dịch đã `COMPLETED` trả kết quả cũ và không trừ thêm. Đã chạy thật trên Supabase.
- Mock Risk Engine theo Risk Engine Spec 5.2 đến 5.5 (mức quen thuộc, số tiền cộng dồn, ma trận, từ khóa nội dung), ngưỡng lấy từ `protection_settings`. `HttpRiskEngineClient` đã có `ScoreAsync` gọi `/internal/v1/score` để dùng khi có `RISK_ENGINE_URL`.
- 25 test tự động (in-memory) cho ALLOW, WARN, AI_VERIFY, GUARDIAN_REQUIRED, quen thuộc, engine lỗi, sai PIN, gửi lại `confirm`, thiếu số dư.

Chưa xong:

- Màn hình web: chuyển tiền (preview debounce 500 ms), thẻ WARN, nhập PIN.
- Kịch bản 1, 2 (LAN → KHANG) và 6 (TU) chưa kiểm được đúng số liệu: cần lịch sử 6 tháng và ngưỡng của persona từ `data/` của Triển. Với ngưỡng mặc định theo tuổi, kịch bản 6 (TU → nhà cung cấp mới 5 triệu) ra `WARN` thay vì `ALLOW`.
- `GUARDIAN_REQUIRED` và `AI_VERIFY` mới dừng ở trạng thái `GUARDIAN_PENDING` và `VERIFYING`: chưa tạo `guardian_requests` (Phase 4) và chưa có AI xác minh (Phase 6); hiện chỉ hủy được.
- Chưa nối Risk Engine thật (cần `RISK_ENGINE_URL`).

## Phase 3 – Người thân và bật chế độ an toàn

- API: `POST /v1/guardians/invitations`, `.../accept`, `.../decline`, `.../revoke`, `.../leave`, `GET /v1/guardians`, `GET /v1/protection`, `GET /v1/protection/suggestion`, `POST /v1/protection/enable`, `PATCH /v1/protection` (chỉ chiều tăng bảo vệ).
- Người thân cuối cùng rời → `safe_mode = PAUSED` (BR-21).
- Màn hình: danh sách người thân, lời mời nhận được, thiết lập chế độ an toàn (ngưỡng đề xuất, khoảng chờ).

**Database:**

- `guardian_links`: 6 trạng thái; mỗi cặp tối đa 1 dòng `INVITED` hoặc `ACTIVE`; tổng tối đa 3 mỗi user.
- `threshold_history`: ghi mỗi lần thiết lập.

**Xong khi:** user mới mời được người thân, người thân chấp nhận, user bật được chế độ an toàn; bật khi chưa có người thân trả `SAFE_MODE_REQUIRES_GUARDIAN`.

**Đã chốt (30/11):** lịch sử 180 ngày; câu hiển thị "Dựa trên thói quen 6 tháng gần nhất của bạn…" (DEC-28).

## Phase 4 – Người thân xác nhận giao dịch

- `submit` tạo `guardian_requests` khi `GUARDIAN_REQUIRED`; đổi số tiền hoặc người nhận thì rút lại yêu cầu cũ (FR-GRD-11).
- API: `GET /v1/guardian-requests/{id}`, `POST .../decision` (yêu cầu hết hiệu lực → `REQUEST_EXPIRED`), `POST /v1/transactions/{id}/self-confirm`, `POST /v1/transactions/{id}/guardian-request/resend` (BR-15, FR-GRD-16).
- Tác vụ nền mỗi 5 giây: nhắc người thân, hết khoảng chờ, hết hiệu lực duyệt 15 phút, hết hạn tự xác nhận 24 giờ kể từ lần hết chờ đầu tiên ([API Contract mục 4](03-api-contract.md#4-tác-vụ-nền-của-backend)).
- `DEMO_MODE`: khoảng chờ 60 giây, nhắc ở giây 30.
- Màn hình: chờ người thân (đếm ngược, mốc muộn nhất), yêu cầu xác nhận của người thân (hiện "Yêu cầu này đã hết hạn" khi hết hiệu lực), hết khoảng chờ: tự xác nhận hoặc gửi lại.

**Database:**

- `guardian_requests`: mỗi lần gửi một dòng (`round`); `wait_until`, `remind_at`, `approval_expires_at`, `self_confirm_deadline`; unique index có điều kiện cho mỗi user tối đa 1 dòng `PENDING` (BR-16).
- `guardian_request_targets`: khóa chính `(request_id, guardian_user_id)`.
- Người phản hồi đầu tiên thắng: cập nhật có điều kiện `status = PENDING` để tránh race condition (BR-12).

**Xong khi:** kịch bản 3 (LAN giả công an → Khang từ chối → hủy) chạy được bằng hai tab.

## Phase 5 – Thông báo trong app

- Dựng `title` và `body` từ 17 mẫu ([Tổng quan mục 10](00-overview.md#10-thông-báo)); `GET /v1/notifications?since=`, `POST /v1/notifications/{id}/read`.
- Gắn gửi thông báo vào các sự kiện của phase 3 và 4.
- Màn hình: hộp thông báo, poll mỗi 3 giây, nút hành động mở đúng màn hình.

**Database:** `notifications` với `template_code` `N01`–`N17`, `payload` dạng `jsonb`; index `(recipient_user_id, created_at)`.

**Xong khi:** người thân thấy yêu cầu trong 5 giây (BR-32) và bấm Duyệt ngay từ thông báo.

**Đã chốt (30/11):** thêm 4 mẫu N14–N17 cho FR-GRD-08, FR-GRD-11/12, BR-19 (lúc có hiệu lực), BR-21 (DEC-29).

## Phase 6 – Risk Engine thật, AI xác minh, kiểm tra đoạn chat

- Thay mock bằng Risk Engine thật (`X-Internal-Key`).
- `POST /v1/transfer-sessions/{id}/chat-checks` (multipart), gọi Risk Engine ở nền, xóa ảnh và chữ ngay sau khi xử lý (BR-34), giới hạn 10 lần/ngày (BR-08), chờ tối đa 8 giây khi bấm Chuyển (BR-09); `GET /v1/chat-checks/{id}`.
- `POST /v1/transactions/{id}/verification/start`, `.../verification/answers`.
- Màn hình: bottom sheet kiểm tra đoạn chat, bottom sheet AI xác minh, cảnh báo đỏ.

**Database:**

- `chat_checks`: chỉ lưu `scam_signals`, không có cột chứa ảnh hay toàn văn.
- `verifications`: tối đa 1 dòng mỗi giao dịch.

**Xong khi:** kịch bản 4, 5, 7 ra đúng kết quả mong đợi.

**Phụ thuộc:** Risk Engine thật; số tiền chính xác của kịch bản 4, 5, 6 (DM-OPEN-01).

## Phase 7 – Giảm bảo vệ, đánh dấu lừa đảo, Console, khôi phục dữ liệu demo

- Yêu cầu giảm bảo vệ: `PATCH /v1/protection` (chiều giảm), `POST /v1/protection/disable`, `POST /v1/guardians/links/{id}/removal-request`, rút lại, người thân quyết định, tự áp dụng sau 48 giờ.
- `POST /v1/transactions/{id}/mark-scam` (BR-27); tác vụ tính lại ngưỡng hằng tháng (BR-24).
- Console: link Swagger, trang đánh giá; `POST /v1/admin/demo-reset` chạy trong một database transaction.

**Database:**

- `protection_change_requests`: mỗi user tối đa 1 dòng `PENDING`.
- `audit_logs`: hành động `DEMO_RESET`.

**Xong khi:** khôi phục đưa 7 persona về trạng thái seed, số dư mọi tài khoản khớp.

**Đã chốt:** người thân từ chối liên tục thì chấp nhận rủi ro, không có cơ chế vượt quyền (DEC-10).

## Phase 8 – Kiểm thử, sửa lỗi và nộp

- Từ 23:59 ngày 01/12 (M2): không thêm tính năng, chỉ sửa lỗi.
- Ngày 02/12 (M3): Triển chủ trì chạy 7 kịch bản và các luồng biên; lỗi ghi vào GitHub Issues với nhãn `backend`, `frontend` hoặc `engine` ([05 mục 7](05-assignments.md#7-kiểm-thử-tích-hợp-m3)). Test bằng trình duyệt ẩn danh trên máy khác và trên điện thoại (NFR-09).
- README phần backend và frontend: cách chạy, công nghệ, thư viện, công cụ AI đã dùng, `DEMO_MODE`.
- Gửi Frontend danh sách tài khoản test trước sáng 03/12 ([05 mục 6](05-assignments.md#6-làm-song-song-và-bàn-giao)).
- Cấu hình UptimeRobot gọi health check backend (`/health`) và Risk Engine (`/internal/v1/health`) mỗi 5 phút ([Tổng quan mục 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch)); chuyển từ Phase 0. Risk Engine từ chối mọi request thiếu `X-Internal-Key` ([API Contract mục 1](03-api-contract.md#1-quy-ước-chung)), nên cần kiểm tra UptimeRobot gửi được header này, hoặc thống nhất với Triển cách ping engine.
- Nộp trước 18:00 ngày 03/12 (M4).
- Kiểm tra hosting không "ngủ" đến 11/12 (NFR-04).

---

## Thứ tự cắt nếu trễ

Tổng quan mục 16 ưu tiên các luồng demo ở mục 12. Phase 1–6 không cắt vì 7 kịch bản demo phụ thuộc vào chúng. Nếu phải cắt, đề xuất theo thứ tự:

1. Tính lại ngưỡng hằng tháng
2. Đánh dấu lừa đảo
3. Yêu cầu giảm bảo vệ

Cắt bất kỳ mục nào là cắt yêu cầu đã có trong SRS: báo nhóm và cập nhật `docs/`.

## Việc cần nhóm chốt

| Việc | Chặn phase | Hạn |
| --- | --- | --- |
| Chọn hosting (OPEN-06) | 0 | Đã chốt 29/11 |
| Ngưỡng persona có sẵn trong `data/` hay backend gọi engine lúc nạp | 1 | Sáng 30/11 |
| Preview có áp dụng nhánh `GUARDIAN_REQUIRED` của BR-28 không | 2 | Đã chốt 30/11: có (DEC-27) |
| 90 hay 180 ngày trong câu hiển thị | 3 | Đã chốt 30/11: 180 ngày, ghi "6 tháng" (DEC-28) |
| Mẫu thông báo còn thiếu | 5 | Đã chốt 30/11: N14–N17 (DEC-29) |
| Risk Engine thật và số tiền kịch bản 4, 5, 6 | 6 | Trưa 01/12 |
| Người thân từ chối liên tục (BR-19, BR-20) | 7 | Đã chốt: chấp nhận rủi ro (DEC-10) |
