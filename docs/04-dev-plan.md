# Kế hoạch dev – MoGuard

> Kế hoạch thực thi cho phần backend và frontend, lập ngày 29/11/2026. Tài liệu này chỉ nêu thứ tự làm và điều kiện hoàn thành, không định nghĩa luật nghiệp vụ, dữ liệu hay API. Khi lệch với [01 · SRS](01-srs.md), [02 · Data Model](02-data-model-persona.md) hoặc [03 · API Contract](03-api-contract.md), các tài liệu đó đúng.
>
> **Cập nhật 30/11:** lịch đã dời cho khớp mốc chính thức ở [05 · Giao việc](05-assignments.md#2-mốc-hạn-chung): khung chạy được trước 23:59 ngày 30/11 (M1), **đóng băng tính năng 23:59 ngày 01/12** (M2), kiểm thử và sửa lỗi ngày 02/12 (M3), nộp trước 18:00 ngày 03/12 (M4). Đủ 15 bảng được tạo ở Phase 0 vì [05 mục 4](05-assignments.md#4-backend) yêu cầu database đúng 15 bảng ở M1; mục **Database** của các phase sau chỉ ghi ràng buộc và logic phase đó dùng.
>
> **Cập nhật 01/12:** AI xác minh đổi sang câu chuyện user tự kể, thêm tạm giữ và bộ nhớ đặc trưng (SRS 1.5, DEC-42 – DEC-52). Việc mới nằm ở Phase 4 (tạm giữ), Phase 5 (18 mẫu) và Phase 6 (câu chuyện, bộ nhớ, bảng thứ 16 `context_memories` và các cột mới theo [Data Model 1.3](02-data-model-persona.md)).
>
> Thời lượng từng phase là ước lượng.

## Nguyên tắc

- **Làm theo lát cắt dọc:** mỗi phase xong là một luồng chạy được từ màn hình tới database, đã deploy.
- **Risk Engine dùng mock** đến khi có bản thật; mock trả kết quả theo ma trận [SRS mục 5](01-srs.md#5-ma-trận-quyết-định) với ngưỡng cố định.
- **Ghi `audit_logs` ngay trong từng phase** cho các hành động NFR-06 yêu cầu.
- **Deploy sau mỗi phase.**

## Nghiệm thu mỗi phase

Khối **Nghiệm thu** ở từng phase chỉ trỏ tới tài liệu gốc, không chép luật sang đây. AC của mỗi tính năng là cột "Kết quả mong đợi" của các TC trong [07 · Test Plan mục 5](07-test-plan.md#5-ca-kiểm-thử-tích-hợp).

1. **Trước khi code:** agent lập plan gồm bảng FR/BR → AC (TC) → endpoint → file → test. Người làm duyệt plan xong mới cho code. Mã FR/BR hoặc TC của phase mà không có trong bảng thì coi như thiếu.
2. **Khi code:** mỗi lần chỉ một tính năng, xong thì commit riêng.
3. **Review:** người làm tự đọc kỹ các mục "Review kỹ" của phase; quy ước ở `CLAUDE.md` thì cho một session mới (không phải session đã viết code) rà.
4. **Bằng chứng:** phase chỉ xong khi mục "Xong khi" đúng **và** mọi TC trong khối Nghiệm thu pass, kèm log thật của `dotnet build MoGuard.sln` và `dotnet test MoGuard.sln` (thêm `npm run build`, `npm run lint`, `npm test` khi đụng `web/`). Mỗi TC của phase có ít nhất một test, hoặc người làm tự chạy tay các TC P0. Lời agent báo "xong" không phải bằng chứng.
5. **Audit (NFR-06):** mỗi phase ghi `audit_logs` cho đúng các hành động liệt kê trong khối Nghiệm thu của phase đó.

## Tiến độ

| Phase | Nội dung | Dự kiến | Trạng thái |
| --- | --- | --- | --- |
| 0 | Nền tảng, database và deploy | Sáng 30/11 | Xong (30/11) |
| 1 | Tài khoản, ví, dữ liệu persona; deploy Risk Engine | Chiều 30/11 | Đang làm (backend xong, còn web, `data/`, Risk Engine) |
| 2 | Chuyển tiền ALLOW / WARN | Tối 30/11 (M1) | Đang làm (backend xong và đã deploy; còn web, `data/`, luật thật của engine) |
| 3 | Người thân và bật chế độ an toàn | Sáng 01/12 | Đang làm (backend xong và đã deploy; còn web, ngưỡng đề xuất theo lịch sử thật của engine) |
| 4 | Người thân xác nhận giao dịch | Trưa 01/12 | Đang làm (backend xong và đã deploy; còn web, dấu hiệu chat ở Phase 6) |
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

**Nghiệm thu:**

- **Căn cứ:** FR-ACC-01 – 06; BR-29, BR-30, BR-31, BR-36; NFR-07.
- **Test:** TC-ACC-01 – 05 ([07 · Test Plan mục 5](07-test-plan.md#5-ca-kiểm-thử-tích-hợp)). Test tự động: `AuthWalletTests.cs` có sẵn.
- **Thư mục:** `Features/Auth`, `Features/Wallet`, `Features/Recipients`; web: `web/src/features/`.
- **Review kỹ:** PIN lưu dạng băm; số dư tính từ `transactions`, không lưu cứng; `scenario_tag` không xuất hiện trong response nào; dữ liệu seed có `is_seed = true`.

**Phụ thuộc:** `data/` và hướng dẫn deploy engine của Triển (M1). Ngưỡng của persona **có sẵn trong file `data/`** (script tính bằng hàm của engine); giao dịch seed có `offsetSeconds`, backend lấy giờ hiện tại trừ đi khi nạp và khi khôi phục; không gọi engine lúc nạp ([Data Model mục 7, 8.1](02-data-model-persona.md#81-tổng-quan), DEC-32).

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

**Nghiệm thu:**

- **Căn cứ:** FR-ACC-04 – 08; FR-TRF-01 – 07; BR-01 – 05, BR-10, BR-23, BR-28, BR-35, BR-36; NFR-01.
- **Test:** TC-DEMO-01, 02, 06; TC-ACC-06, 07, 08; TC-TRF-01 – 04, 06 (các bước hủy ở phase sau kiểm tiếp), 07. xUnit ([07 mục 6.2](07-test-plan.md#62-backend-xunit-giang)): state machine, tiền, fallback. TC-TRF-05 (cộng dồn 24 giờ) kiểm ở Phase 6 vì cần Risk Engine thật.
- **Thư mục (đề xuất, chốt khi duyệt plan):** `Features/Transfers`; audit ở `Common/Audit`; test ở `backend/MoGuard.Tests`.
- **Review kỹ:** `confirm` kiểm số dư và trừ tiền trong cùng database transaction, khóa theo người gửi; `Idempotency-Key` (bấm 2 lần chỉ trừ một lần); chỉ trừ tiền khi đúng PIN; chuyển trạng thái chỉ đi qua state machine trong entity; fallback 2 giây (BR-28) và backend tự xác định người nhận Mới; user lớp nền không bao giờ nhận trên `WARN` (BR-01).
- **Audit:** đánh giá chốt.

**Đã chốt (30/11):** preview áp dụng BR-28 giống đánh giá chốt, gồm cả nhánh `GUARDIAN_REQUIRED` (DEC-27).

**Tiến độ (30/11):**

Đã xong (backend):

- 7 endpoint: `POST /v1/transfer-sessions`, `.../preview`, `.../submit`, `POST /v1/transactions/{id}/proceed`, `.../confirm`, `.../cancel`, `GET /v1/transactions/{id}` (code ở `Features/Transfers`).
- Đánh giá dùng chung cho preview và submit (`TransferService`): gọi Risk Engine, lưu `assessments` (`FINAL` hoặc `FALLBACK`); engine lỗi hoặc quá 2 giây thì áp BR-28, kể cả nhánh `GUARDIAN_REQUIRED` (DEC-27); lớp nền luôn chỉ `ALLOW` hoặc `WARN` (BR-01).
- `confirm`: bắt buộc header `Idempotency-Key`; kiểm PIN; khóa dòng người gửi (`SELECT ... FOR UPDATE`) trong một database transaction; kiểm số dư; gửi lại giao dịch đã `COMPLETED` trả kết quả cũ và không trừ thêm. Đã chạy thật trên Supabase.
- Mock Risk Engine theo Risk Engine Spec 5.2 đến 5.5 (mức quen thuộc, số tiền cộng dồn, ma trận, từ khóa nội dung), ngưỡng lấy từ `protection_settings`. `HttpRiskEngineClient` đã có `ScoreAsync` gọi `/internal/v1/score` để dùng khi có `RISK_ENGINE_URL`.
- Sau review: `proceed`, `cancel` và bước thay giao dịch cũ của `submit` chạy trong cùng khóa người gửi như `confirm`; kiểm trạng thái trước PIN; gửi lại `confirm` trả đúng số dư của lần đầu; fallback BR-28 xác định người nhận Mới theo Spec 5.2 (hoàn tất trước 24 giờ gần nhất, trong 180 ngày); hủy hoặc gửi lại giao dịch thì rút (`WITHDRAWN`) yêu cầu người thân đang chờ.
- Audit (NFR-06): mỗi đánh giá chốt ghi `audit_logs` hành động `ASSESSMENT_FINAL` (`Common/Audit/AuditLogger`); xem trước không ghi.
- 37 test tự động chạy mặc định (in-memory), thêm 2 test chỉ chạy khi đặt `TEST_PG` (Postgres thật, kiểm khóa và `Idempotency-Key` song song). Đối chiếu Test Plan: TC-ACC-06, 07, 08; TC-TRF-02, 03, 04, 06 (các bước tới giao dịch chờ người thân và AI xác minh), 07 có test. Đã chạy xong trên Postgres 16.
- Đã deploy lên Render (30/11) và chạy thật luồng ALLOW (TU → KHANG): sai PIN `INVALID_PIN`, đúng PIN `COMPLETED`, gửi lại cùng khóa chỉ trừ một lần.

Chưa xong, thuộc Backend:

- TC-TRF-05 (cộng dồn 24 giờ) kiểm ở Phase 6. TC-TRF-06 bước hủy khi người thân đang chờ, và thông báo "đã được rút lại", kiểm ở Phase 4 và 5.
- `GUARDIAN_REQUIRED` và `AI_VERIFY` mới dừng ở `GUARDIAN_PENDING` và `VERIFYING`: chưa tạo `guardian_requests` (Phase 4), chưa có AI xác minh (Phase 6); hiện chỉ hủy được.
- Nhánh WARN, `GUARDIAN_REQUIRED` và fallback 2 giây chưa kiểm được trên server. Server đang cho `ALLOW` với TU → nhà cung cấp mới 5 triệu lẫn LAN → tài khoản mới 50 triệu, khớp với engine placeholder (luôn `ALLOW`). Cần quyết `RISK_ENGINE_URL`: bỏ biến để backend dùng Mock, hoặc chờ engine có luật thật.

Việc của bộ phận khác:

- **Frontend:** màn chuyển tiền (preview debounce 500 ms, TC-TRF-01), thẻ WARN [Hủy] [Vẫn chuyển], nhập PIN; đăng nhập và trang chủ của Phase 1. Chưa có trong `web/` (mới có `ConnectionPage`). M1 cần mở được màn chuyển tiền trên bản online.
- **Risk Engine (Triển):** `data/` (persona, lịch sử 6 tháng, danh bạ) chưa có; thiếu thì TC-DEMO-01, 02, 06 chưa kiểm được đúng số liệu. `/internal/v1/score` mới là placeholder luôn trả `ALLOW`; cần luật thật theo Risk Engine Spec 5.2 đến 5.5 để dùng khi có `RISK_ENGINE_URL`.

## Phase 3 – Người thân và bật chế độ an toàn

- API: `POST /v1/guardians/invitations`, `.../accept`, `.../decline`, `.../revoke`, `.../leave`, `GET /v1/guardians`, `GET /v1/protection`, `GET /v1/protection/suggestion`, `POST /v1/protection/enable`, `PATCH /v1/protection` (chỉ chiều tăng bảo vệ).
- Người thân cuối cùng rời → `safe_mode = PAUSED` (BR-21).
- Màn hình: danh sách người thân, lời mời nhận được, thiết lập chế độ an toàn (ngưỡng đề xuất, khoảng chờ).

**Database:**

- `guardian_links`: 6 trạng thái; mỗi cặp tối đa 1 dòng `INVITED` hoặc `ACTIVE`; tổng tối đa 3 mỗi user.
- `threshold_history`: ghi mỗi lần thiết lập.

**Xong khi:** user mới mời được người thân, người thân chấp nhận, user bật được chế độ an toàn; bật khi chưa có người thân trả `SAFE_MODE_REQUIRES_GUARDIAN`.

**Nghiệm thu:**

- **Căn cứ:** FR-GRD-01, 02, 15; FR-SAFE-01 – 04, FR-SAFE-06 (chiều tăng bảo vệ); FR-CHG-01; BR-17, BR-18, BR-21, BR-22, BR-23, BR-25, BR-26.
- **Test:** TC-GRD-01 – 04, 08, 11; TC-SAFE-01 – 03. TC-SAFE-02 cần Risk Engine trả ngưỡng đề xuất (xem mục Phụ thuộc ở Phase 1). xUnit ([07 mục 6.2](07-test-plan.md#62-backend-xunit-giang)): state machine.
- **Thư mục (đề xuất, chốt khi duyệt plan):** `Features/Guardians`, `Features/Protection`.
- **Review kỹ:** giới hạn số người thân và unique cặp `INVITED`/`ACTIVE` (BR-17); không tự mời chính mình (`CANNOT_INVITE_SELF`); `PATCH /v1/protection` chỉ nhận chiều tăng bảo vệ, chiều giảm để Phase 7; người thân cuối rời → `PAUSED` ngay và user được báo (BR-21); `threshold_history` ghi mỗi lần thiết lập.
- **Audit:** bật chế độ an toàn, mọi thay đổi cài đặt.

**Đã chốt (30/11):** lịch sử 180 ngày; câu hiển thị "Dựa trên thói quen 6 tháng gần nhất của bạn…" (DEC-28).

**Tiến độ (30/11):**

Đã xong (backend):

- Người thân (`Features/Guardians`): `GET /v1/guardians`, `POST /v1/guardians/invitations`, `.../links/{linkId}/accept`, `decline`, `revoke`, `leave`. State machine nằm trong `GuardianLink` (`INVITED` → `ACTIVE`, `DECLINED`, `REVOKED`; `ACTIVE` → `LEFT`); tối đa 3 người (`INVITED` + `ACTIVE`), mỗi cặp một dòng mở, không tự mời mình, số chưa có ví trả `PHONE_NOT_REGISTERED`. Lời mời ghi thông báo mẫu 11; người thân rời ghi thông báo mẫu 17.
- BR-21: người thân cuối rời thì `safe_mode = PAUSED` ngay; bật lại bằng `enable` (khôi phục cài đặt cũ, vẫn cần người thân `ACTIVE`).
- Chế độ an toàn (`Features/Protection`): `GET /v1/protection`, `GET /v1/protection/suggestion`, `POST /v1/protection/enable`, `PATCH /v1/protection`. `enable` cần ít nhất 1 người thân `ACTIVE` (`SAFE_MODE_REQUIRES_GUARDIAN`), ngưỡng bất thường nhỏ hơn ngưỡng người thân, khoảng chờ 30/60/120 phút; ngưỡng trùng đề xuất thì nguồn là `AI` hoặc `DEFAULT`, khác thì `USER`; ghi `threshold_history`.
- `PATCH` chỉ nhận chiều tăng bảo vệ (hạ ngưỡng, kéo dài khoảng chờ) và áp ngay (BR-22). Yêu cầu có trường làm giảm bảo vệ bị từ chối cả yêu cầu bằng `VALIDATION_ERROR` kèm `details.reducingFields`; yêu cầu giảm bảo vệ qua người thân làm ở Phase 7. `pendingChangeRequest` luôn `null` tới lúc đó.
- Ngưỡng đề xuất: `IRiskEngineClient.SuggestThresholdsAsync` (`HttpRiskEngineClient` gọi `/internal/v1/thresholds/suggest`; Mock tính theo Risk Engine Spec 4.1 đến 4.3). Engine lỗi hoặc quá 2 giây thì trả ngưỡng hiện tại.
- Audit: `GUARDIAN_INVITED`, `GUARDIAN_ACCEPTED`, `GUARDIAN_DECLINED`, `GUARDIAN_INVITATION_REVOKED`, `GUARDIAN_LEFT`, `SAFE_MODE_ENABLED`, `SAFE_MODE_RESUMED`, `PROTECTION_TIGHTENED`.
- 54 test (chạy cả trên Postgres 16): TC-GRD-01, 02, 03, 04, 08, 11; TC-SAFE-01, 02, 03; công thức ngưỡng của Mock.
- Server Render đã bỏ `RISK_ENGINE_URL` (30/11) để dùng Mock, vì engine placeholder luôn trả `ALLOW`. Nhờ đó nhánh WARN và `GUARDIAN_REQUIRED` tái hiện được trên server: TU → nhà cung cấp mới 5 triệu ra `WARN`; LAN → tài khoản lạ 50 triệu ra `GUARDIAN_REQUIRED`.
- Đã deploy (30/11) và chạy thật trên Render với một user đăng ký mới: bật khi chưa có người thân (`SAFE_MODE_REQUIRES_GUARDIAN`); số chưa có ví, tự mời mình; Khang chấp nhận, chấp nhận lần hai trả `INVALID_STATE`; gợi ý 5 / 20 triệu, có câu trả lời 2 triệu thì 4 / 12 triệu; `waitMinutes = 45` bị từ chối; bật thành công; hạ ngưỡng và kéo dài khoảng chờ áp ngay, nâng ngưỡng bị từ chối; khi `ON`, xem trước 4 triệu ra `AI_VERIFY`, 30 triệu ra `GUARDIAN_REQUIRED`; người thân cuối rời thì `PAUSED`, xem trước 30 triệu chỉ còn `WARN`, bật lại bị từ chối. Đã kiểm `audit_logs`, `notifications` (mẫu 11, 17) và `threshold_history` trên Supabase.
- Còn lại trên database demo từ lần test này: user `0988000001` (`PAUSED`) và liên kết `LEFT` với Khang, cần dọn khi có `demo-reset` (Phase 7).

Chưa xong:

- Màn hình web: danh sách người thân, lời mời nhận được, thiết lập chế độ an toàn (ngưỡng đề xuất, khoảng chờ).
- Ngưỡng đề xuất theo lịch sử thật cần `data/` của Triển và `/internal/v1/thresholds/suggest` thật; hiện chỉ có Mock. TC-SAFE-02 mới kiểm với câu trả lời "thường chuyển bao nhiêu".
- Hộp thông báo: mới ghi dòng `notifications` (mẫu 11, 17), phần đọc và dựng tiêu đề, nội dung là Phase 5.
- Yêu cầu xóa người thân (FR-CHG-03) và giảm bảo vệ (FR-CHG-02) ở Phase 7.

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

**Nghiệm thu:**

- **Căn cứ:** FR-GRD-03 – 12, 14, 16; FR-DEMO-01; BR-11 – 16; NFR-06.
- **Test:** TC-DEMO-03, 08, 09; TC-GRD-05, 06, 07, 09, 10, 12, 13, 14; TC-TRF-06; TC-OPS-03. Các bước thông báo trong TC kiểm lại ở Phase 5. xUnit ([07 mục 6.2](07-test-plan.md#62-backend-xunit-giang)): mốc thời gian dài với `IClock` giả (15 phút BR-13, 24 giờ tính từ lần hết chờ đầu tiên BR-15, nhắc giữa khoảng chờ), state machine.
- **Thư mục (đề xuất, chốt khi duyệt plan):** `Features/GuardianRequests`; tác vụ nền ở `BackgroundJobs`.
- **Review kỹ:** người phản hồi đầu tiên thắng bằng update có điều kiện `status = PENDING` (BR-12); mỗi user tối đa 1 yêu cầu `PENDING` (BR-16); lượt cũ hết hiệu lực trả `REQUEST_EXPIRED` (BR-15); mốc 24 giờ tự xác nhận không bị reset khi gửi lại; tác vụ nền chỉ dựa mốc thời gian lưu trong DB, chạy lại sau khi restart vẫn đúng; lần duyệt gắn đúng số tiền và người nhận (BR-13); người thân chỉ thấy thông tin của yêu cầu, số tài khoản che dạng `•••• 6789` (FR-GRD-04, BR-34).
- **Audit:** duyệt, từ chối, tự xác nhận.

**Tiến độ (30/11):**

Đã xong (backend):

- `submit` tạo `guardian_requests` (round 1) và `guardian_request_targets` cho mọi người thân `ACTIVE` khi `GUARDIAN_REQUIRED`; `DEMO_MODE` chờ 60 giây, nhắc ở giây 30, ngoài demo chờ theo `wait_minutes` và nhắc ở giữa; `self_confirm_deadline = wait_until + 24 giờ`. Response và `GET /v1/transactions/{id}` có đối tượng `guardianRequest` (trạng thái, `waitUntil`, `decidedBy`, `approvalExpiresAt`, `selfConfirmDeadline`, `targets` kèm `seen`).
- Đổi số tiền hoặc người nhận trong cùng phiên, hoặc hủy khi đang chờ: giao dịch cũ `CANCELLED`, yêu cầu `WITHDRAWN`, người thân nhận thông báo mẫu 15 (FR-GRD-11, 12). Chặn giao dịch `GUARDIAN_REQUIRED` thứ hai bằng `GUARDIAN_PENDING_EXISTS` (BR-16).
- `GET /v1/guardian-requests/{id}`: chỉ người thân được gửi và còn `ACTIVE` (`FORBIDDEN` với người khác, kể cả người đã rời, BR-21), lần đầu ghi `seen_at`; trả tên và số điện thoại user, số tiền, người nhận với số tài khoản che `•••• 6789`, mức quen thuộc, lý do, `waitUntil`, `decidedByName`; không có số dư hay giao dịch khác (BR-34). Người nhận là ví thì che bằng 4 số cuối điện thoại (giả định, contract chỉ có ví dụ ngân hàng).
- `POST /v1/guardian-requests/{id}/decision`: người đầu tiên thắng (BR-12), duyệt thì giao dịch `APPROVED` và có hiệu lực 15 phút (BR-13), từ chối thì `CANCELLED` (BR-14); người sau nhận `REQUEST_ALREADY_DECIDED` kèm `decidedByName`; lượt hết hạn hoặc bị rút nhận `REQUEST_EXPIRED`. Cách làm khác chữ trong "Review kỹ": thay vì `UPDATE ... WHERE status = 'PENDING'`, quyết định chạy dưới khóa dòng người được bảo vệ (`SELECT ... FOR UPDATE`) rồi kiểm `PENDING`; cùng khóa đó bao cả hủy, `confirm` và tác vụ nền nên các thao tác này cũng không đua nhau.
- `POST /v1/transactions/{id}/self-confirm` (tick cam kết, PIN, số dư, `Idempotency-Key`) và `POST /v1/transactions/{id}/guardian-request/resend` (lượt `round + 1`, giữ nguyên mốc 24 giờ, không gửi lại khi còn yêu cầu đang chờ hoặc không còn người thân `ACTIVE`). `confirm` sau khi duyệt báo người thân bằng mẫu 14; tự xác nhận báo bằng mẫu 9; quá 15 phút trả `APPROVAL_EXPIRED` kể cả khi tác vụ nền đã chuyển giao dịch sang `EXPIRED`.
- `TimerJob` mỗi 5 giây (`Common/Guardians/GuardianTimers`): nhắc một lần, hết khoảng chờ → `SELF_CONFIRM_AVAILABLE` (mẫu 8), hết hiệu lực duyệt 15 phút → `EXPIRED`, quá 24 giờ → `EXPIRED` (kể cả lượt gửi lại đang chờ). Chỉ dựa mốc thời gian trong DB; các màn hình đọc (xem giao dịch, xem yêu cầu, `submit`, `resend`) cũng áp các bước đã đến hạn của user đó trước.
- Ghi dòng `notifications` mẫu 5, 6 (kể cả nhắc), 7, 8, 9, 14, 15; hộp thông báo và nội dung là Phase 5. `delivery_status` luôn `SENT` (ghi một dòng DB gần như không thể lỗi), nên FR-GRD-13 chưa có nhánh `FAILED`.
- Audit: `GUARDIAN_APPROVED`, `GUARDIAN_REJECTED`, `SELF_CONFIRMED`.
- 69 test, chạy cả trên Postgres 16 với `TEST_PG`: đồng hồ giả cho mốc 31 và 61 giây, 15 phút, 24 giờ; hai người thân bấm cùng lúc (12 vòng) chỉ ghi một quyết định; timer, gửi lại và gửi lại `submit` dưới khóa thật. Phủ TC-GRD-05, 06, 07, 09, 10, 12, 13, 14; TC-TRF-06 (bước chờ người thân); TC-OPS-03 (chạy lại timer từ mốc đã lưu); phần backend của TC-DEMO-03, 08, 09 (không có ảnh chat).
- Đã deploy (30/11) và chạy thật trên Render (`DEMO_MODE`, chờ 60 giây) với 5 user đăng ký mới, Khang và Hoa làm người thân: từ chối (người đến sau nhận `REQUEST_ALREADY_DECIDED`, người lạ nhận `FORBIDDEN`, người thân xem thấy số tài khoản `•••• 6789` và không có số dư); duyệt rồi `confirm` (sai PIN, đúng PIN, gửi lại cùng khóa chỉ trừ một lần); Khang duyệt và Hoa từ chối cùng lúc (200 và 409, chỉ một quyết định); `GUARDIAN_PENDING_EXISTS` ở phiên khác trong khi giao dịch `ALLOW` vẫn chạy; đổi số tiền cùng phiên rút yêu cầu cũ; hủy khi đang chờ; im lặng: sau 61 giây sang `SELF_CONFIRM_AVAILABLE`, duyệt lượt 1 trả `REQUEST_EXPIRED`, gửi lại thành lượt 2 với mốc 24 giờ giữ nguyên, gửi lại khi đang chờ bị từ chối; tự xác nhận (thiếu tick, sai PIN, đúng, gửi lại cùng khóa). Đã kiểm `audit_logs`, `notifications` (mẫu 5, 6 kể cả một lần nhắc, 7, 8, 9, 14, 15) và `guardian_requests` trên Supabase; log Render không có lỗi mới.
- Còn lại trên database demo từ lần test này: 5 user `0988100001` đến `0988100005` (user `0988100002` còn 50 triệu, `0988100005` còn 70 triệu) cùng giao dịch, yêu cầu và thông báo liên quan, cần dọn khi có `demo-reset` (Phase 7).

Chưa xong:

- Màn hình web: chờ người thân (đếm ngược, mốc muộn nhất), yêu cầu xác nhận của người thân, hết khoảng chờ: tự xác nhận hoặc gửi lại.
- Chưa kiểm trên server: hết hiệu lực duyệt 15 phút và mốc 24 giờ (phải chờ thật; đã có test đồng hồ giả).
- Dấu hiệu đoạn chat trong yêu cầu (`chat_signals_snapshot`, FR-GRD-04) cần chat check ở Phase 6; hiện `chatSignals` luôn rỗng.
- TC-DEMO-03 đầy đủ (ảnh chat giả công an); thông báo đến trong 5 giây (Phase 5).

## Phase 5 – Thông báo trong app

- Dựng `title` và `body` từ 18 mẫu và các biến thể ([Tổng quan mục 10](00-overview.md#10-thông-báo)); `GET /v1/notifications?since=`, `POST /v1/notifications/{id}/read`.
- Gắn gửi thông báo vào các sự kiện của phase 3 và 4.
- Màn hình: hộp thông báo, poll mỗi 3 giây, nút hành động mở đúng màn hình.

**Database:** `notifications` với `template_code` `N01`–`N18`, cột `variant`, `payload` dạng `jsonb`; index `(recipient_user_id, created_at)`.

**Xong khi:** người thân thấy yêu cầu trong 5 giây (BR-32) và bấm Duyệt ngay từ thông báo.

**Nghiệm thu:**

- **Căn cứ:** FR-NOTI-01 – 03; FR-GRD-08, 12, 13; BR-32, BR-35; NFR-03.
- **Test:** TC-NOTI-01, 02, 03; kiểm lại phần thông báo của TC-DEMO-03, 08, 09, TC-TRF-06.
- **Thư mục:** `Common/Notifications` (đã có `.gitkeep`); `Features/Notifications` (đề xuất).
- **Review kỹ:** đủ 18 mẫu N01 – N18 và biến thể tạm giữ của N05, N06, N08, không link ngoài app, không xin OTP hay mật khẩu (BR-35); nút hành động gọi cùng endpoint với màn hình chính (FR-NOTI-03); thông báo đến trong 5 giây không cần tải lại trang.
- **Lưu ý:** FR-GRD-13 (không gửi được thông báo tới người thân thì coi như người đó chưa phản hồi) trước đây không nằm trong phase nào; xếp vào đây vì phụ thuộc việc gửi thông báo. Nhóm xác nhận.

**Đã chốt (30/11):** thêm 4 mẫu N14–N17 cho FR-GRD-08, FR-GRD-11/12, BR-19 (lúc có hiệu lực), BR-21 (DEC-29).

## Phase 6 – Risk Engine thật, AI xác minh, kiểm tra đoạn chat

- Thay mock bằng Risk Engine thật (`X-Internal-Key`). **Chỉ đặt lại `RISK_ENGINE_URL` khi nhóm ca đối chiếu Mock và engine thật (Test Plan 6.3) đạt** (DEC-37).
- `POST /v1/transfer-sessions/{id}/chat-checks` (multipart), gọi Risk Engine ở nền, xóa ảnh và chữ ngay sau khi xử lý (BR-34), giới hạn 10 lần/ngày (BR-08), chờ tối đa 8 giây khi bấm Chuyển (BR-09); `GET /v1/chat-checks/{id}`.
- `submit` với `AI_VERIFY` và `GUARDIAN_REQUIRED` vào `VERIFYING` trước (API Contract 3.6); tạm giữ theo người nhận trong 24 giờ (BR-39).
- `POST /v1/transactions/{id}/verification/start` (câu hỏi gợi ý), `.../verification/story` (multipart, một lần, kết luận dự phòng BR-38, xóa câu chuyện và ảnh ngay sau xử lý).
- Tạm giữ: `self-confirm` trả `AI_HOLD_ACTIVE`; `resend` chép `ai_summary_snapshot` và `ai_hold`; màn hình người thân có `aiSummary`.
- Ghi và xóa `context_memories` theo BR-40 khi giao dịch hoàn tất hoặc bị đánh dấu lừa đảo; gửi `memories` cho `/verify/analyze`.
- `POST /v1/protection/enable` nhận `acknowledged` (FR-SAFE-01, BR-41).
- Màn hình: bottom sheet kiểm tra đoạn chat, bottom sheet "Kể cho MoGuard nghe", kết quả mẫu 18, cảnh báo đỏ, biến thể tạm giữ, dòng nhắc trách nhiệm (FR-TRF-08), màn hình đồng ý khi bật chế độ an toàn.

**Database:**

- `chat_checks`: chỉ lưu `scam_signals`, không có cột chứa ảnh hay toàn văn.
- `verifications`: tối đa 1 dòng mỗi giao dịch; không có cột chứa câu chuyện.
- Bảng mới `context_memories`; cột `transactions.ai_hold`, `ai_hold_source`; `guardian_requests.ai_summary_snapshot`, `ai_hold`.

**Xong khi:** kịch bản 3, 4, 5, 7, 8 ra đúng kết quả mong đợi.

**Nghiệm thu:**

- **Căn cứ:** FR-CHAT-01 – 07; FR-VER-01 – 10; FR-GRD-17; FR-SAFE-01; FR-TRF-08; BR-06 – BR-09, BR-33, BR-34, BR-37 – BR-41; NFR-02, NFR-05, NFR-08.
- **Test:** TC-DEMO-03, 04, 05, 07, 08, 10, 11; TC-VER-01 – 16; TC-CHAT-01 – 07; TC-TRF-05.
- **Thư mục (đề xuất, chốt khi duyệt plan):** `Features/ChatChecks`, `Features/Verification`; client Risk Engine ở `RiskEngine/`.
- **Review kỹ:** ảnh và chữ chat xóa ngay sau xử lý, không cột nào chứa ảnh hay toàn văn, log cũng không có (BR-34, TC-CHAT-06); giới hạn 10 lần/ngày, 3 ảnh, 5 MB, 5.000 ký tự (BR-08); chờ tối đa 8 giây khi bấm Chuyển (BR-09); `verifications` tối đa 1 dòng mỗi giao dịch; AI xác minh chỉ hạ một bậc và không áp cho người nhận Quen thuộc (BR-06); chat chỉ giữ hoặc nâng mức, không hạ (BR-07); LLM lỗi không làm chuyển tiền hỏng (TC-CHAT-07); khóa LLM và `X-Internal-Key` chỉ nằm trong biến môi trường.

**Phụ thuộc:** Risk Engine thật; nhóm ca đối chiếu Test Plan 6.3 đạt; số tiền demo tính theo Test Plan 4.

## Phase 7 – Giảm bảo vệ, đánh dấu lừa đảo, Console, khôi phục dữ liệu demo

- Yêu cầu giảm bảo vệ: `PATCH /v1/protection` (chiều giảm), `POST /v1/protection/disable`, `POST /v1/guardians/links/{id}/removal-request`, rút lại, người thân quyết định, tự áp dụng sau 48 giờ.
- `POST /v1/transactions/{id}/mark-scam` (BR-27); tác vụ tính lại ngưỡng hằng tháng (BR-24).
- Console: link Swagger, trang đánh giá; `POST /v1/admin/demo-reset` chạy trong một database transaction.

**Database:**

- `protection_change_requests`: mỗi user tối đa 1 dòng `PENDING`.
- `audit_logs`: hành động `DEMO_RESET`.

**Xong khi:** khôi phục đưa 7 persona về trạng thái seed, số dư mọi tài khoản khớp.

**Nghiệm thu:**

- **Căn cứ:** FR-CHG-02 – 04; FR-SAFE-05; FR-ACC-09; FR-CON-01 – 03; BR-19, BR-20, BR-24, BR-27, BR-36; NFR-06.
- **Test:** TC-SAFE-04 – 08; TC-ACC-09, 10; TC-CON-01, 02; TC-OPS-04. xUnit ([07 mục 6.2](07-test-plan.md#62-backend-xunit-giang)): giảm bảo vệ tự có hiệu lực sau 48 giờ, ngưỡng hằng tháng tăng tối đa 20%, khôi phục dữ liệu trong một transaction (lỗi giữa chừng không đổi gì).
- **Thư mục (đề xuất, chốt khi duyệt plan):** `Features/Admin`, mở rộng `Features/Protection` và `Features/Guardians`.
- **Review kỹ:** trong lúc chờ duyệt ngưỡng cũ vẫn áp dụng; người bị xóa không được duyệt việc xóa mình, xóa người thân cuối thì thành yêu cầu tắt chế độ an toàn (BR-20); chặn yêu cầu thứ hai khi đang có yêu cầu chờ (`CHANGE_REQUEST_PENDING_EXISTS`); người thân chỉ đánh dấu được giao dịch họ từng được hỏi (BR-27, `FORBIDDEN`); `demo-reset` kiểm `X-Admin-Key`, chạy trong một database transaction, giữ tài khoản tự đăng ký của giám khảo; `X-Admin-Key` không nằm trong bundle web.
- **Audit:** mọi thay đổi cài đặt, `DEMO_RESET`.

**Đã chốt:** người thân từ chối liên tục thì chấp nhận rủi ro, không có cơ chế vượt quyền (DEC-10).

## Phase 8 – Kiểm thử, sửa lỗi và nộp

- Từ 23:59 ngày 01/12 (M2): không thêm tính năng, chỉ sửa lỗi.
- Ngày 02/12 (M3): Triển chủ trì chạy 8 kịch bản (mỗi kịch bản có câu chuyện ít nhất 3 lần) và các luồng biên; lỗi ghi vào GitHub Issues với nhãn `backend`, `frontend` hoặc `engine` ([05 mục 7](05-assignments.md#7-kiểm-thử-tích-hợp-m3)). Test bằng trình duyệt ẩn danh trên máy khác và trên điện thoại (NFR-09).
- README phần backend và frontend: cách chạy, công nghệ, thư viện, công cụ AI đã dùng, `DEMO_MODE`.
- Gửi Frontend danh sách tài khoản test trước sáng 03/12 ([05 mục 6](05-assignments.md#6-làm-song-song-và-bàn-giao)).
- Cấu hình UptimeRobot gọi health check backend (`/health`) và Risk Engine (`/internal/v1/health`) mỗi 5 phút ([Tổng quan mục 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch)); chuyển từ Phase 0. `GET /internal/v1/health` của engine không cần `X-Internal-Key` ([API Contract mục 1](03-api-contract.md#1-quy-ước-chung), DEC-36), monitor gọi thẳng `https://moguard-engine.onrender.com/internal/v1/health`; kiểm tra Logs trên Render sau khi bật.
- Nộp trước 18:00 ngày 03/12 (M4).
- Kiểm tra hosting không "ngủ" đến 11/12 (NFR-04).

**Nghiệm thu:** chạy lại mọi TC P0 và các nhóm TC-OPS-01 – 05, TC-UI-01 – 03 ([07 · Test Plan mục 5](07-test-plan.md#5-ca-kiểm-thử-tích-hợp)); bằng chứng là bảng kết quả ở 07 mục 9 và log `dotnet test` / `npm test` của bản nộp.

---

## Thứ tự cắt nếu trễ

Tổng quan mục 16 ưu tiên các luồng demo ở mục 12. Phase 1–6 không cắt vì 8 kịch bản demo phụ thuộc vào chúng. Nếu phải cắt, đề xuất theo thứ tự:

1. Tính lại ngưỡng hằng tháng
2. Đánh dấu lừa đảo
3. Yêu cầu giảm bảo vệ

Cắt bất kỳ mục nào là cắt yêu cầu đã có trong SRS: báo nhóm và cập nhật `docs/`.

## Việc cần nhóm chốt

| Việc | Chặn phase | Hạn |
| --- | --- | --- |
| Chọn hosting (OPEN-06) | 0 | Đã chốt 29/11 |
| Ngưỡng persona có sẵn trong `data/` hay backend gọi engine lúc nạp | 1 | Đã chốt 30/11: có sẵn trong `data/` (DEC-32) |
| Preview có áp dụng nhánh `GUARDIAN_REQUIRED` của BR-28 không | 2 | Đã chốt 30/11: có (DEC-27) |
| 90 hay 180 ngày trong câu hiển thị | 3 | Đã chốt 30/11: 180 ngày, ghi "6 tháng" (DEC-28) |
| Mẫu thông báo còn thiếu | 5 | Đã chốt 30/11: N14–N17 (DEC-29) |
| Risk Engine thật và số tiền kịch bản 4, 5, 6 | 6 | Trưa 01/12 |
| Người thân từ chối liên tục (BR-19, BR-20) | 7 | Đã chốt: chấp nhận rủi ro (DEC-10) |
