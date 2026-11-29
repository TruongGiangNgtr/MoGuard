# Kế hoạch dev – MoGuard

> Kế hoạch thực thi cho phần backend và frontend, lập ngày 29/11/2026. Tài liệu này chỉ nêu thứ tự làm và điều kiện hoàn thành, không định nghĩa luật nghiệp vụ, dữ liệu hay API. Khi lệch với [01 · SRS](01-srs.md), [02 · Data Model](02-data-model-persona.md) hoặc [03 · API Contract](03-api-contract.md), các tài liệu đó đúng.
>
> **Cập nhật 29/11 (Triển chốt):** mốc chính thức theo [05 · Giao việc](05-assignments.md#2-mốc-hạn-chung): khung chạy được trước 23:59 ngày 30/11 (M1), **đóng băng tính năng 23:59 ngày 01/12** (M2), kiểm thử và sửa lỗi ngày 02/12 (M3), nộp trước 18:00 ngày 03/12 (M4). Các phase dự kiến rơi vào ngày 02/12 (phase 6, 7, 8) cần dời sớm hơn cho kịp M2; Giang cập nhật lại bảng tiến độ bên dưới.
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
| 0 | Nền tảng và deploy | Tối 29/11 | Xong (30/11) |
| 1 | Tài khoản, ví, dữ liệu persona | Sáng 30/11 | Chưa làm |
| 2 | Chuyển tiền ALLOW / WARN | Chiều 30/11 | Chưa làm |
| 3 | Người thân và bật chế độ an toàn | Sáng 01/12 | Chưa làm |
| 4 | Người thân xác nhận giao dịch | Chiều 01/12 | Chưa làm |
| 5 | Thông báo trong app | Tối 01/12 | Chưa làm |
| 6 | Risk Engine thật, AI xác minh, kiểm tra đoạn chat | Sáng 02/12 | Chưa làm |
| 7 | Giảm bảo vệ, đánh dấu lừa đảo, Console, khôi phục dữ liệu demo | Chiều 02/12 | Chưa làm |
| 8 | Đóng băng và ổn định | Tối 02/12 – 03/12 | Chưa làm |

---

## Phase 0 – Nền tảng và deploy

- Monorepo: `backend/` (ASP.NET Core, EF Core, PostgreSQL), `web/` (React, TypeScript, Vite).
- Middleware lỗi theo [API Contract mục 1.1](03-api-contract.md#11-định-dạng-lỗi); JWT hết hạn 24 giờ; khóa bí mật đọc từ biến môi trường.
- `GET /v1/config`, Swagger tại `/swagger`, CORS cho web.
- `RiskEngineClient` với thời gian chờ theo [API Contract mục 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine), tạm trỏ tới mock.

**Database:** migration khởi tạo, chưa có bảng nghiệp vụ.

**Xong khi:** link web online gọi được `/v1/config`; Swagger mở được online.

**Hosting:** Vercel (web), Render free cho backend và Risk Engine ở hai tài khoản riêng, Supabase free ([Tổng quan mục 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch)). Phase 0 gồm thêm: CORS chỉ cho domain Vercel (biến môi trường), `VITE_API_BASE_URL`, rewrite SPA về `index.html` trong `vercel.json`, endpoint health check.

## Phase 1 – Tài khoản, ví và dữ liệu persona

- API: `POST /v1/auth/register`, `POST /v1/auth/login`, `GET /v1/me`, `GET /v1/me/transactions`, `GET /v1/banks`, `GET /v1/recipients/lookup`, `POST /v1/qr/decode`.
- Seed 7 persona, lịch sử 6 tháng (ngày tương đối, random seed cố định) và khoảng 40 tài khoản danh bạ ngân hàng ([Data Model mục 8–9](02-data-model-persona.md#8-persona)).
- Màn hình: đăng nhập, đăng ký, trang chủ (số dư, lịch sử).

**Database:**

- `users`: `phone` duy nhất, `pin_hash`, `persona_code`.
- `transactions`: sổ cái; `type` là `GRANT`, `INCOME` hoặc `TRANSFER`; `recipient_key`. Index `(sender_user_id, recipient_key, completed_at)` cho cộng dồn 24 giờ và lịch sử.
- `bank_directory_accounts`: duy nhất theo `(bank_code, account_number)`; `scenario_tag` không bao giờ trả ra ngoài.
- `protection_settings`: tạo một dòng `OFF` cho mỗi user.
- Số dư tính từ `transactions`, không lưu cứng (BR-36).

**Xong khi:** đăng nhập LAN / 111111 thấy đúng số dư; tài khoản mới đăng ký có 100.000.000đ.

## Phase 2 – Chuyển tiền cơ bản: ALLOW và WARN

- API: `POST /v1/transfer-sessions`, `.../preview`, `.../submit`, `POST /v1/transactions/{id}/proceed`, `.../confirm`, `.../cancel`, `GET /v1/transactions/{id}`.
- `confirm`: header `Idempotency-Key`; kiểm tra số dư trong cùng database transaction, khóa theo người gửi ([Data Model mục 5](02-data-model-persona.md#5-quy-tắc-tính-toán-từ-dữ-liệu)).
- Fallback khi Risk Engine quá 2 giây (BR-28); backend tự xác định người nhận Mới.
- Màn hình: chuyển tiền (preview debounce 500 ms), thẻ WARN, nhập PIN.

**Database:**

- `transfer_sessions`: `OPEN`, `CLOSED`.
- `assessments`: chỉ đánh giá chốt; `kind` là `FINAL` hoặc `FALLBACK`; `signals`, `rules_applied` dạng `jsonb`.

**Xong khi:** kịch bản 1, 2 (LAN → KHANG) và 6 (TU) chạy đúng với mock.

**Đã chốt (30/11):** preview áp dụng BR-28 giống đánh giá chốt, gồm cả nhánh `GUARDIAN_REQUIRED` (DEC-27).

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

## Phase 8 – Đóng băng và ổn định

- Tối 02/12: đóng băng tính năng, chỉ sửa lỗi.
- Test 7 kịch bản bằng trình duyệt ẩn danh trên máy khác và trên điện thoại (NFR-09).
- README phần backend và frontend: cách chạy, công nghệ, thư viện, công cụ AI đã dùng, `DEMO_MODE`.
- Cấu hình UptimeRobot ping `/health` mỗi 5 phút (chuyển từ Phase 0).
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
| Preview có áp dụng nhánh `GUARDIAN_REQUIRED` của BR-28 không | 2 | Đã chốt 30/11: có (DEC-27) |
| 90 hay 180 ngày trong câu hiển thị | 3 | Đã chốt 30/11: 180 ngày, ghi "6 tháng" (DEC-28) |
| Mẫu thông báo còn thiếu | 5 | Đã chốt 30/11: N14–N17 (DEC-29) |
| Risk Engine thật và số tiền kịch bản 4, 5, 6 | 6 | Tối 01/12 |
| Người thân từ chối liên tục (BR-19, BR-20) | 7 | Đã chốt: chấp nhận rủi ro (DEC-10) |
