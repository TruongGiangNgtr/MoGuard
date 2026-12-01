# 03 · API Contract

> Phiên bản 1.4 (ví dụ đủ 4 câu hỏi gợi ý, `STORY_SCAM_SIGNALS` do backend thêm, `personalWeight` theo BR-26 mới, tỉ lệ can thiệp mạnh, `/evaluation` trả `null`) · 01/12/2026 · Bản 1.3 (AI xác minh bằng câu chuyện theo SRS 1.5: `verification/story`, `/verify/prompts`, `/verify/analyze`, tạm giữ, `AI_HOLD_ACTIVE`, tóm tắt AI cho người thân) · 01/12/2026 · Bản 1.2: `/internal/v1/health` không cần khóa · Bản 1.1: gửi lại yêu cầu người thân, `REQUEST_EXPIRED`, xem trước theo BR-28 · Bản 1.0: 29/11/2026 · Dựa trên [01 · SRS](01-srs.md) và [02 · Data Model & Persona](02-data-model-persona.md). Đây là "hợp đồng" giữa frontend, backend và Risk Engine: mỗi bên code theo tài liệu này và có thể dùng dữ liệu giả (mock) trong lúc phần kia chưa xong. Thay đổi hợp đồng phải báo cả nhóm và tăng phiên bản.

## 1. Quy ước chung

| Mục | Quy ước |
| --- | --- |
| API công khai | Backend `ASP.NET Core`, tiền tố `/v1`, tài liệu Swagger tại `/swagger` |
| API nội bộ | Risk Engine (FastAPI), tiền tố `/internal/v1`, chỉ backend được gọi |
| Định dạng | JSON UTF-8, tên trường `camelCase` ở cả hai API (Python dùng alias của Pydantic) |
| Tiền | Số nguyên, đơn vị đồng, ví dụ `50000000` |
| Thời gian | ISO 8601 UTC, ví dụ `2026-12-01T07:05:00Z`; frontend tự đổi sang giờ Việt Nam |
| Id | Chuỗi UUID |
| Xác thực user | `Authorization: Bearer <JWT>`; JWT hết hạn sau 24 giờ |
| Xác thực quản trị | Header `X-Admin-Key` (chỉ cho khôi phục dữ liệu demo) |
| Xác thực nội bộ | Header `X-Internal-Key`; Risk Engine từ chối mọi request thiếu hoặc sai khóa, trừ `GET /internal/v1/health` (để UptimeRobot gọi được, DEC-36) |
| Chống trừ tiền hai lần | Các endpoint làm tiền đi nhận header `Idempotency-Key` (UUID do frontend sinh); gửi lại cùng khóa thì trả lại kết quả cũ |
| Khóa bí mật | JWT secret, `X-Admin-Key`, `X-Internal-Key`, khóa LLM đều nằm trong biến môi trường, không commit vào repo |

### 1.1 Định dạng lỗi

Mọi lỗi trả về cùng một cấu trúc; frontend hiển thị `message`, xử lý logic theo `code`:

```json
{
  "error": {
    "code": "INSUFFICIENT_BALANCE",
    "message": "Số dư không đủ để thực hiện giao dịch.",
    "details": {}
  }
}
```

| `code` | HTTP | Khi nào |
| --- | --- | --- |
| `VALIDATION_ERROR` | 400 | Dữ liệu gửi lên sai định dạng; `details` ghi trường lỗi |
| `UNAUTHORIZED` | 401 | Thiếu hoặc sai JWT |
| `INVALID_CREDENTIALS` | 401 | Sai số điện thoại hoặc PIN khi đăng nhập |
| `INVALID_PIN` | 422 | Sai PIN khi xác nhận giao dịch |
| `FORBIDDEN` | 403 | Không có quyền với đối tượng (ví dụ không phải người thân của yêu cầu) |
| `ADMIN_KEY_INVALID` | 403 | Sai mã quản trị |
| `NOT_FOUND` | 404 | Không tìm thấy đối tượng |
| `RECIPIENT_NOT_FOUND` | 404 | Số điện thoại hoặc tài khoản ngân hàng không tồn tại (FR-ACC-04, FR-ACC-05) |
| `PHONE_NOT_REGISTERED` | 404 | Mời người thân bằng số chưa dùng ví (FR-GRD-01) |
| `PHONE_ALREADY_REGISTERED` | 409 | Đăng ký số đã có |
| `UNDER_AGE` | 422 | Chưa đủ 18 tuổi (BR-29) |
| `INSUFFICIENT_BALANCE` | 422 | Không đủ số dư (FR-ACC-08) |
| `INVALID_STATE` | 409 | Thao tác không hợp lệ với trạng thái hiện tại; `details.currentStatus` |
| `APPROVAL_EXPIRED` | 409 | Quá 15 phút sau khi người thân duyệt (BR-13) |
| `GUARDIAN_PENDING_EXISTS` | 409 | Đã có giao dịch chờ người thân (BR-16); `details.transactionId` |
| `CHANGE_REQUEST_PENDING_EXISTS` | 409 | Đã có yêu cầu giảm bảo vệ đang chờ (BR-19) |
| `REQUEST_ALREADY_DECIDED` | 409 | Người thân khác đã xử lý trước (BR-12) |
| `REQUEST_EXPIRED` | 409 | Yêu cầu xác nhận đã hết hiệu lực (hết khoảng chờ hoặc đã có lần gửi lại mới, BR-15) |
| `GUARDIAN_LIMIT_REACHED` | 409 | Đã đủ 3 người thân, tính cả lời mời đang chờ (BR-17) |
| `CANNOT_INVITE_SELF` | 422 | Tự mời chính mình (BR-18) |
| `SAFE_MODE_REQUIRES_GUARDIAN` | 422 | Bật chế độ an toàn khi chưa có người thân `ACTIVE` (FR-SAFE-01) |
| `CHAT_DAILY_LIMIT` | 429 | Đã dùng hết 10 lượt AI đọc trong ngày (BR-08), chỉ trả cho `chat-checks`. Ở câu chuyện AI xác minh, hết lượt không báo lỗi mà kết luận coi như `UNCERTAIN` (BR-38) |
| `STORY_ALREADY_SUBMITTED` | 409 | Giao dịch đã gửi câu chuyện, không kể bổ sung (BR-38) |
| `AI_HOLD_ACTIVE` | 409 | Tự xác nhận giao dịch đang bị tạm giữ (BR-39) |
| `CHAT_TOO_MANY_IMAGES` | 422 | Quá 3 ảnh (BR-08) |
| `FILE_TOO_LARGE` | 413 | Ảnh quá 5 MB |

### 1.2 Thời gian chờ khi gọi Risk Engine

| Loại xử lý | Endpoint nội bộ | Mục tiêu | Thời gian chờ tối đa | Khi quá thời gian |
| --- | --- | --- | --- | --- |
| Phân tích hành vi | `/score`, `/thresholds/suggest` | 0,5 giây | 2 giây | `/score`: áp dụng BR-28 (`kind = FALLBACK`). `/thresholds/suggest`: giữ ngưỡng hiện tại, thử lại lần sau |
| LLM đọc đoạn chat (chạy nền) | `/chat/analyze` | Dưới 8 giây | 15 giây | `chat_checks.status = FAILED`; không thay đổi mức rủi ro |
| Câu hỏi gợi ý | `/verify/prompts` | 0,5 giây | 2 giây | Frontend hiển thị câu hỏi gợi ý chung có sẵn trong `GET /v1/config` |
| AI xác minh (đọc câu chuyện) | `/verify/analyze` | Dưới 8 giây | 15 giây | Kết luận coi như `UNCERTAIN`, `verdict_source = FALLBACK_TIMEOUT` (BR-38) |

Gọi Risk Engine không tự thử lại (retry) trong cùng một thao tác của user, để không kéo dài thời gian chờ.

## 2. Danh sách endpoint công khai

| Nhóm | Method & path | Mô tả | SRS |
| --- | --- | --- | --- |
| Cấu hình | `GET /v1/config` | Giá trị cấu hình cho frontend (không cần đăng nhập) | FR-DEMO-01 |
| Tài khoản | `POST /v1/auth/register` | Đăng ký | FR-ACC-01 |
| | `POST /v1/auth/login` | Đăng nhập | FR-ACC-02 |
| | `GET /v1/me` | Thông tin user, số dư, trạng thái chế độ an toàn | FR-ACC-03 |
| | `GET /v1/me/transactions` | Lịch sử giao dịch (`?limit=20&before=<ISO>`) | FR-ACC-03 |
| Người nhận | `GET /v1/banks` | Danh sách mã và tên ngân hàng | FR-ACC-05 |
| | `GET /v1/recipients/lookup` | Tra tên người nhận | FR-ACC-04, 05 |
| | `POST /v1/qr/decode` | Giải chuỗi QR (frontend đọc ảnh QR ra chuỗi rồi gửi lên) | FR-ACC-06 |
| Chuyển tiền | `POST /v1/transfer-sessions` | Mở phiên chuyển tiền | – |
| | `POST /v1/transfer-sessions/{sessionId}/preview` | Đánh giá xem trước (không lưu) | FR-TRF-01 |
| | `POST /v1/transfer-sessions/{sessionId}/chat-checks` | Gửi đoạn chat (chạy nền) | FR-CHAT-01 – 06 |
| | `GET /v1/chat-checks/{chatCheckId}` | Lấy kết quả đoạn chat | FR-CHAT-04 |
| | `POST /v1/transfer-sessions/{sessionId}/submit` | Bấm Chuyển: tạo giao dịch, đánh giá chốt | FR-TRF-02, 03 |
| | `GET /v1/transactions/{transactionId}` | Trạng thái đầy đủ của giao dịch (gồm thông tin chờ người thân) | FR-GRD-06 |
| | `POST /v1/transactions/{transactionId}/proceed` | Bấm "Vẫn chuyển" ở `WARN` | FR-TRF-03 |
| | `POST /v1/transactions/{transactionId}/verification/start` | Chọn mục đích, nhận câu hỏi gợi ý | FR-VER-01, 03 |
| | `POST /v1/transactions/{transactionId}/verification/story` | Gửi câu chuyện (chữ, ảnh) một lần, nhận kết luận AI | FR-VER-04 – 08 |
| | `POST /v1/transactions/{transactionId}/confirm` | Nhập PIN để tiền đi | FR-ACC-08, FR-GRD-08 |
| | `POST /v1/transactions/{transactionId}/self-confirm` | Tự xác nhận sau khoảng chờ (không dùng được khi tạm giữ) | FR-GRD-10, 17 |
| | `POST /v1/transactions/{transactionId}/guardian-request/resend` | Gửi lại yêu cầu cho người thân sau khoảng chờ | FR-GRD-16 |
| | `POST /v1/transactions/{transactionId}/cancel` | Hủy | FR-TRF-07 |
| | `POST /v1/transactions/{transactionId}/mark-scam` | Đánh dấu lừa đảo | FR-ACC-09 |
| Người thân | `GET /v1/guardians` | Người thân của tôi, người tôi bảo vệ, lời mời nhận được | FR-GRD-01, 02 |
| | `POST /v1/guardians/invitations` | Mời người thân | FR-GRD-01 |
| | `POST /v1/guardians/links/{linkId}/accept` | Chấp nhận lời mời | FR-GRD-02 |
| | `POST /v1/guardians/links/{linkId}/decline` | Từ chối lời mời | FR-GRD-02 |
| | `POST /v1/guardians/links/{linkId}/revoke` | Người mời hủy lời mời chưa trả lời | FR-GRD-02 |
| | `POST /v1/guardians/links/{linkId}/leave` | Người thân tự rời vai trò | FR-GRD-15 |
| | `POST /v1/guardians/links/{linkId}/removal-request` | User xin xóa một người thân | FR-CHG-03 |
| | `GET /v1/guardian-requests/{requestId}` | Người thân xem yêu cầu xác nhận | FR-GRD-04 |
| | `POST /v1/guardian-requests/{requestId}/decision` | Duyệt hoặc từ chối | FR-GRD-05 |
| Chế độ an toàn | `GET /v1/protection` | Cài đặt hiện tại và yêu cầu đang chờ | FR-SAFE-06 |
| | `GET /v1/protection/suggestion` | Ngưỡng đề xuất tính từ thói quen (`?usualAmount=` tùy chọn) | FR-SAFE-02, 03 |
| | `POST /v1/protection/enable` | Bật chế độ an toàn (kèm xác nhận đồng ý) | FR-SAFE-01 – 04 |
| | `PATCH /v1/protection` | Đổi ngưỡng hoặc khoảng chờ | FR-CHG-01, 02 |
| | `POST /v1/protection/disable` | Xin tắt chế độ an toàn | FR-CHG-02 |
| | `GET /v1/protection/change-requests/{requestId}` | Xem yêu cầu giảm bảo vệ | FR-CHG-02 |
| | `POST /v1/protection/change-requests/{requestId}/withdraw` | User rút lại | FR-CHG-04 |
| | `POST /v1/protection/change-requests/{requestId}/decision` | Người thân đồng ý hoặc từ chối | FR-CHG-02, 03 |
| Thông báo | `GET /v1/notifications` | Danh sách thông báo (`?since=<ISO>`), frontend gọi mỗi 3 giây | FR-NOTI-01 |
| | `POST /v1/notifications/{notificationId}/read` | Đánh dấu đã đọc | FR-NOTI-01 |
| Console | `GET /v1/console/evaluation` | Kết quả đánh giá tập test (backend lấy từ Risk Engine) | FR-CON-02 |
| | `POST /v1/admin/demo-reset` | Khôi phục dữ liệu demo (`X-Admin-Key`) | FR-CON-03 |

Mọi endpoint trừ `/v1/config`, `/v1/auth/*`, `/v1/console/evaluation` và `/v1/admin/*` đều cần JWT.

## 3. Chi tiết endpoint công khai

Các endpoint không liệt kê chi tiết dưới đây có request rỗng (hoặc chỉ có tham số trên đường dẫn) và trả về đối tượng sau khi cập nhật.

### 3.1 Cấu hình – `GET /v1/config`

```json
{
  "demoMode": true,
  "guardianWaitOptionsMinutes": [30, 60, 120],
  "effectiveGuardianWaitSeconds": 60,
  "effectiveReminderSeconds": 30,
  "approvalValidityMinutes": 15,
  "selfConfirmValidityHours": 24,
  "changeRequestAutoApplyHours": 48,
  "chatMaxImages": 3,
  "chatMaxImageBytes": 5242880,
  "chatDailyLimit": 10,
  "chatSubmitWaitSeconds": 8,
  "storyMaxChars": 5000,
  "storyMinChars": 30,
  "storyWaitSeconds": 15,
  "aiHoldCarryOverHours": 24,
  "defaultStoryPrompts": ["Ai bảo bạn chuyển khoản này?", "Bạn biết người nhận qua đâu?", "Có ai dặn bạn giữ bí mật không?"],
  "previewDebounceMs": 500,
  "notificationPollSeconds": 3
}
```

`effectiveGuardianWaitSeconds` là 60 khi `demoMode = true`; khi `false` thì frontend dùng `waitMinutes` trong cài đặt của user. `storyMinChars` là độ dài tối thiểu của câu chuyện khi không có ảnh, đếm sau khi bỏ khoảng trắng đầu và cuối (BR-38). Frontend không tự hard-code các con số này.

### 3.2 Tài khoản

`POST /v1/auth/register`

```jsonc
// Request
{ "phone": "0912345678", "fullName": "Nguyễn Văn A", "dateOfBirth": "1995-04-12", "pin": "123456" }
// 201 Response
{ "token": "<JWT>", "user": { "id": "…", "phone": "0912345678", "fullName": "Nguyễn Văn A", "balance": 100000000 } }
```

Kiểm tra: `phone` 10 chữ số bắt đầu bằng 0; `pin` đúng 6 chữ số; đủ 18 tuổi. Tạo kèm giao dịch `GRANT` 100.000.000đ và dòng `protection_settings` (`safe_mode = OFF`, ngưỡng mặc định).

`POST /v1/auth/login` → request `{ "phone", "pin" }`, response giống register.

`GET /v1/me`

```json
{
  "id": "…", "phone": "0900000001", "fullName": "Nguyễn Thị Lan",
  "balance": 48500000,
  "safeMode": "ON",
  "pendingGuardianTransactionId": null,
  "unreadNotifications": 2
}
```

`GET /v1/me/transactions?limit=20&before=<ISO>` → chỉ trả giao dịch `COMPLETED` mà user là người gửi hoặc người nhận, mới nhất trước. `limit` mặc định 20, tối đa 100; `before` chỉ lấy giao dịch có `completedAt` sớm hơn.

```json
{
  "items": [
    {
      "id": "…", "type": "TRANSFER", "direction": "OUT", "amount": 3000000,
      "note": "tien an cho me", "counterpartName": "TRAN MINH KHANG",
      "completedAt": "2026-11-10T03:00:00Z"
    }
  ],
  "nextBefore": "2026-11-10T03:00:00Z"
}
```

`type` là `TRANSFER`, `GRANT` hoặc `INCOME`. `direction` là `IN` (tiền vào ví user) hoặc `OUT` (tiền ra), tính theo người gọi API: cùng một giao dịch, người gửi thấy `OUT`, người nhận là ví thấy `IN`. `counterpartName` là tên người nhận khi `OUT`, tên người gửi khi `IN`; `null` với `GRANT` và `INCOME` (frontend hiển thị nhãn theo `type`). `nextBefore` truyền vào `before` để lấy trang tiếp, `null` khi hết dữ liệu. Response không có `recipientKey`, `category` hay `scenario_tag`.

### 3.3 Người nhận

`GET /v1/recipients/lookup?type=BANK&bankCode=VCB&accountNumber=999901236789` hoặc `?type=WALLET&phone=0900000002`

```json
{
  "recipient": {
    "recipientType": "BANK",
    "recipientKey": "B:VCB:999901236789",
    "displayName": "TRAN VAN BINH",
    "bankCode": "VCB",
    "maskedAccount": "•••• 6789"
  }
}
```

Response luôn bọc trong `recipient`. Với `type=WALLET`, `recipient` không có `bankCode` và `maskedAccount`:

```json
{ "recipient": { "recipientType": "WALLET", "recipientKey": "W:0900000002", "displayName": "Trần Minh Khang", "phone": "0900000002" } }
```

Không tìm thấy → `RECIPIENT_NOT_FOUND`. Response **không bao giờ** có `category` hay `scenario_tag`.

`POST /v1/qr/decode` → request `{ "payload": "GQR|1|B|VCB|999901236789|50000000|nop tien tam giu" }`. Response gồm `recipient` (đối tượng người nhận như kết quả lookup ở trên), cùng `amount` và `note` ở cấp ngoài; `amount` và `note` là `null` khi mã QR để trống:

```json
{
  "recipient": {
    "recipientType": "BANK", "recipientKey": "B:VCB:999901236789", "displayName": "TRAN VAN BINH",
    "bankCode": "VCB", "maskedAccount": "•••• 6789"
  },
  "amount": 50000000, "note": "nop tien tam giu"
}
```

Chuỗi sai định dạng → `VALIDATION_ERROR`.

### 3.4 Phiên chuyển tiền và đánh giá xem trước

`POST /v1/transfer-sessions` → `201 { "sessionId": "…" }`. Frontend mở phiên mới mỗi lần vào màn hình chuyển tiền.

`POST /v1/transfer-sessions/{sessionId}/preview` – gọi sau debounce 500 ms, mỗi khi đổi người nhận, số tiền hoặc nội dung.

```jsonc
// Request
{ "recipientKey": "B:VCB:999901236789", "amount": 50000000, "note": "nop tien tam giu" }
// 200 Response
{
  "decision": "GUARDIAN_REQUIRED",
  "redWarning": false,
  "reasons": ["Lần đầu chuyển cho tài khoản này", "Số tiền vượt mức cần người thân xác nhận"],
  "hint": "Giao dịch này cần người thân xác nhận theo thiết lập của bạn",
  "aiHoldCarryOver": null
}
```

Khi tài khoản này đang trong thời gian tạm giữ theo người nhận (BR-39, chế độ an toàn, `decision` là `AI_VERIFY` hoặc `GUARDIAN_REQUIRED`), `aiHoldCarryOver = { "detectedAt": "2026-12-01T02:00:00Z", "holdUntil": "2026-12-02T02:00:00Z", "scenarioType": "AUTHORITY_IMPERSONATION" }` và `hint` là câu thông báo của FR-GRD-18. `GET /v1/transactions/{id}` của giao dịch tạm giữ theo người nhận trả cùng đối tượng này.

Preview dùng cùng logic với đánh giá chốt nhưng không lưu. Risk Engine lỗi thì áp dụng BR-28 giống hệt đánh giá chốt: `WARN` kèm lý do lỗi hệ thống, hoặc `GUARDIAN_REQUIRED` nếu chế độ an toàn, người nhận Mới và số tiền vượt ngưỡng người thân đã lưu.

### 3.5 Kiểm tra đoạn chat

`POST /v1/transfer-sessions/{sessionId}/chat-checks` – `multipart/form-data`:

| Trường | Bắt buộc | Mô tả |
| --- | --- | --- |
| `images` | Một trong hai | 1–3 file JPEG, PNG hoặc WebP, mỗi file tối đa 5 MB |
| `text` | Một trong hai | Chữ dán vào, tối đa 5.000 ký tự |
| `consent` | Có | Phải là `true` (FR-CHAT-02) |

```jsonc
// 202 Response
{ "chatCheckId": "…", "status": "PROCESSING", "remainingToday": 7 }
```

`remainingToday` tính chung kiểm tra đoạn chat và câu chuyện AI xác minh (BR-08).

Backend gọi `/internal/v1/chat/analyze` ở nền, xóa ảnh và chữ ngay khi có kết quả hoặc lỗi (BR-34). Frontend hỏi kết quả mỗi 1 giây:

`GET /v1/chat-checks/{chatCheckId}`

```json
{
  "chatCheckId": "…",
  "status": "DONE",
  "hasScamSignals": true,
  "signals": [
    { "type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận…" },
    { "type": "SECRECY", "quote": "Không được báo cho người nhà" }
  ],
  "summary": "Đoạn chat có dấu hiệu giả danh cơ quan công an và yêu cầu giữ bí mật."
}
```

`status = FAILED` → frontend báo "Chưa đọc được đoạn chat, vui lòng thử lại"; lượt đã dùng không được hoàn lại.

### 3.6 Bấm Chuyển – `POST /v1/transfer-sessions/{sessionId}/submit`

```jsonc
// Request
{ "recipientKey": "B:VCB:999901236789", "amount": 50000000, "note": "nop tien tam giu" }
```

Xử lý của backend:

1. Nếu phiên còn `chat_checks` đang `PROCESSING`: chờ tối đa 8 giây (BR-09).
2. Nếu phiên đang có giao dịch `GUARDIAN_PENDING` hoặc `APPROVED` với người nhận hoặc số tiền khác: hủy giao dịch đó và báo người thân (FR-GRD-11).
3. Gọi `/internal/v1/score`, lưu `assessments` (`kind = FINAL` hoặc `FALLBACK`).
4. Nếu kết quả là `GUARDIAN_REQUIRED` mà user đã có giao dịch chờ người thân ở phiên khác → `GUARDIAN_PENDING_EXISTS` (BR-16), kiểm tra trước bước AI xác minh để user không phải kể vô ích (FR-GRD-14).
5. Chế độ an toàn, kết quả `AI_VERIFY` hoặc `GUARDIAN_REQUIRED`: kiểm tra tạm giữ theo người nhận ([Data Model mục 5](02-data-model-persona.md#5-quy-tắc-tính-toán-từ-dữ-liệu)). Có → giao dịch `ai_hold = true`, `ai_hold_source = CARRY_OVER`, đi thẳng `GUARDIAN_PENDING` không qua AI xác minh (BR-39).
6. Tạo giao dịch với trạng thái theo bảng dưới; nếu `GUARDIAN_PENDING` thì tạo `guardian_requests` và gửi thông báo.

| `decision` | `status` giao dịch | `nextAction` |
| --- | --- | --- |
| `ALLOW` | `AWAITING_PIN` | `ENTER_PIN` |
| `WARN` | `DRAFT` | `CONFIRM_WARNING` (gọi `/proceed` hoặc `/cancel`) |
| `AI_VERIFY` | `VERIFYING` | `VERIFY` |
| `GUARDIAN_REQUIRED` | `VERIFYING` | `VERIFY` (kể lại trước khi gửi người thân, FR-VER-02) |
| `AI_VERIFY` / `GUARDIAN_REQUIRED` + tạm giữ theo người nhận | `GUARDIAN_PENDING` | `WAIT_GUARDIAN`, `aiHold = true` |

```jsonc
// 201 Response
{
  "transactionId": "…",
  "status": "VERIFYING",
  "decision": "GUARDIAN_REQUIRED",
  "redWarning": false,
  "aiHold": false,
  "reasons": ["Lần đầu chuyển cho tài khoản này, số tiền vượt mức cần người thân xác nhận", "Nội dung chuyển khoản có cụm 'tạm giữ'"],
  "nextAction": "VERIFY",
  "guardianRequest": null
}
```

Khi `status = GUARDIAN_PENDING` (tạm giữ theo người nhận), `guardianRequest` có dạng như response của `verification/story` ở mục 3.7.

`POST /v1/transactions/{transactionId}/proceed` chỉ hợp lệ khi giao dịch `DRAFT` với đánh giá `WARN` (kể cả `WARN` sau AI xác minh) → chuyển `AWAITING_PIN`.

### 3.7 AI xác minh

Hợp lệ khi giao dịch `VERIFYING` (SRS 3.4).

`POST /v1/transactions/{transactionId}/verification/start`

```jsonc
// Request
{ "purpose": "ONLINE_JOB" }
// 200 Response
{
  "prompts": [
    { "id": "OJ1", "text": "Bạn có phải nạp tiền trước để nhận nhiệm vụ hoặc hoa hồng không?" },
    { "id": "OJ2", "text": "Bạn được hứa trả lại tiền gốc kèm tiền thưởng sau khi làm nhiệm vụ phải không?" },
    { "id": "G1", "text": "Có ai đang hướng dẫn bạn chuyển khoản qua điện thoại hoặc tin nhắn không?" },
    { "id": "G2", "text": "Người nhận có dặn bạn giữ bí mật, không kể với người thân không?" }
  ],
  "remainingToday": 8
}
```

Câu hỏi chỉ để gợi ý user kể (FR-VER-03), không có ô trả lời riêng. Gọi lại với mục đích khác được, miễn là chưa gửi câu chuyện. Engine không phản hồi trong 2 giây → backend trả `defaultStoryPrompts` của `GET /v1/config`.

`POST /v1/transactions/{transactionId}/verification/story` – `multipart/form-data`, gọi sau popup "Bạn đã kể xong chưa?" (FR-VER-05):

| Trường | Bắt buộc | Mô tả |
| --- | --- | --- |
| `text` | Ít nhất một trong hai | Câu chuyện, tối đa 5.000 ký tự |
| `images` | Ít nhất một trong hai | 0–3 ảnh đoạn chat, JPEG, PNG hoặc WebP, mỗi ảnh tối đa 5 MB |
| `consent` | Có | Phải là `true` (FR-VER-04) |

Xử lý của backend (đồng bộ, chờ tối đa 15 giây):

1. Đã có `submitted_at` → `STORY_ALREADY_SUBMITTED`. Thiếu cả `text` lẫn `images`, hoặc `consent` khác `true` → `VALIDATION_ERROR`.
2. Ghi `submitted_at`. Chọn kết luận dự phòng `UNCERTAIN` mà không gọi engine khi: hết lượt BR-08 (`FALLBACK_LIMIT`); không có ảnh và `text` ngắn hơn `storyMinChars` (`FALLBACK_TOO_SHORT`).
3. Còn lại: gọi `/internal/v1/verify/analyze` (mục 5.5). Lỗi hoặc quá 15 giây → `UNCERTAIN` (`FALLBACK_ERROR` / `FALLBACK_TIMEOUT`).
4. Xóa chữ và ảnh khỏi bộ nhớ ngay sau bước 3 (BR-34). Lưu kết quả vào `verifications` và `assessments` (`kind = VERIFY_RESULT`).
5. Kết luận dự phòng thì backend tự áp SRS mục 5.1: `UNCERTAIN` → `GUARDIAN_REQUIRED`, không tạm giữ.
6. `outcome = GUARDIAN_REQUIRED` mà user đang có giao dịch chờ người thân khác → `GUARDIAN_PENDING_EXISTS`, giao dịch giữ `VERIFYING` để user chờ hoặc hủy (FR-GRD-14). Ngược lại tạo `guardian_requests` kèm `ai_summary_snapshot` và gửi mẫu N06 (biến thể `AI_HOLD` nếu tạm giữ).

```jsonc
// 200 Response
{
  "verdict": "SCAM_LIKELY",
  "verdictSource": "LLM",
  "scenarioType": "ONLINE_JOB",
  "signals": [ { "type": "UPFRONT_PAYMENT", "quote": "phải nạp 2 triệu mới nhận được nhiệm vụ" } ],
  "outcome": "GUARDIAN_REQUIRED",
  "aiHold": true,
  "redWarning": true,
  "status": "GUARDIAN_PENDING",
  "reasons": ["Câu chuyện khớp kịch bản lừa đảo việc làm online", "Phải nạp tiền trước để nhận nhiệm vụ"],
  "nextAction": "WAIT_GUARDIAN",
  "guardianRequest": { "requestId": "…", "waitUntil": "2026-12-01T08:05:00Z", "targets": [ { "name": "Phạm Thị Thu", "relationLabel": "Mẹ", "deliveryStatus": "SENT" } ] }
}
```

`outcome = WARN` (chỉ khi `verdict = PLAUSIBLE` và đủ điều kiện BR-06) → `status = DRAFT`, `nextAction = CONFIRM_WARNING`, `guardianRequest = null`. Web hiển thị mẫu N18 theo `verdict` (FR-VER-07). Tóm tắt AI cho người thân không trả về cho user.

### 3.8 Xác nhận, tự xác nhận, hủy

`POST /v1/transactions/{transactionId}/confirm` – header `Idempotency-Key`; request `{ "pin": "111111" }`. Hợp lệ khi `AWAITING_PIN`, hoặc `APPROVED` còn trong 15 phút. Thành công → `{ "status": "COMPLETED", "balance": 45500000 }`. Lỗi có thể gặp: `INVALID_PIN`, `INSUFFICIENT_BALANCE`, `APPROVAL_EXPIRED`, `INVALID_STATE`. Khi giao dịch có AI xác minh chuyển `COMPLETED`, backend ghi `memory_features` vào `context_memories` theo điều kiện ở [Data Model mục 3.16](02-data-model-persona.md#316-context_memories--bộ-nhớ-đặc-trưng-br-40) (BR-40).

`POST /v1/transactions/{transactionId}/self-confirm` – header `Idempotency-Key`; request `{ "pin": "111111", "acknowledged": true }`. Hợp lệ khi `SELF_CONFIRM_AVAILABLE`, chưa quá `selfConfirmDeadline` và giao dịch không bị tạm giữ; `acknowledged` phải là `true` (BR-15). Giao dịch `aiHold = true` → `AI_HOLD_ACTIVE` (BR-39). Tự xác nhận không ghi bộ nhớ đặc trưng (BR-40).

`POST /v1/transactions/{transactionId}/guardian-request/resend` – request rỗng. Hợp lệ khi `SELF_CONFIRM_AVAILABLE` và chưa quá `selfConfirmDeadline`. Tạo `guardian_requests` mới (`round` + 1) gửi tới mọi người thân đang `ACTIVE`, khoảng chờ và lần nhắc như lần đầu, chép nguyên `ai_summary_snapshot` và `ai_hold`; giao dịch về `GUARDIAN_PENDING`; response có `guardianRequest` như mục 3.7. Không còn người thân `ACTIVE` → `INVALID_STATE`; giao dịch tạm giữ vẫn giữ tạm giữ, user hủy hoặc thêm người thân rồi gửi lại (FR-GRD-17).

`POST /v1/transactions/{transactionId}/cancel` hợp lệ ở mọi trạng thái trước `COMPLETED`; nếu đang chờ người thân thì yêu cầu chuyển `WITHDRAWN` và người thân được báo.

`GET /v1/transactions/{transactionId}` trả về đầy đủ trạng thái, để màn hình chờ tự cập nhật mỗi 3 giây:

```json
{
  "transactionId": "…", "status": "GUARDIAN_PENDING", "decision": "GUARDIAN_REQUIRED", "aiHold": true,
  "verification": { "verdict": "SCAM_LIKELY", "scenarioType": "AUTHORITY_IMPERSONATION" },
  "recipient": { "displayName": "TRAN VAN BINH", "bankCode": "VCB", "maskedAccount": "•••• 6789" },
  "amount": 50000000, "note": "nop tien tam giu",
  "reasons": ["…"],
  "guardianRequest": {
    "requestId": "…", "status": "PENDING",
    "waitUntil": "2026-12-01T08:05:00Z",
    "decidedBy": null, "approvalExpiresAt": null, "selfConfirmDeadline": null,
    "targets": [ { "name": "Trần Minh Khang", "relationLabel": "Con trai", "deliveryStatus": "SENT", "seen": true } ]
  }
}
```

`POST /v1/transactions/{transactionId}/mark-scam` hợp lệ với giao dịch `COMPLETED`; người gọi là người gửi tiền hoặc người thân từng nhận yêu cầu của giao dịch đó (BR-27), nếu không thì `FORBIDDEN`.

### 3.9 Người thân

`POST /v1/guardians/invitations` → request `{ "phone": "0900000002", "relationLabel": "Con trai" }`, response là đối tượng liên kết với `status: "INVITED"`. Lỗi: `PHONE_NOT_REGISTERED`, `CANNOT_INVITE_SELF`, `GUARDIAN_LIMIT_REACHED`.

`GET /v1/guardians`

```json
{
  "myGuardians": [ { "linkId": "…", "name": "Trần Minh Khang", "phone": "0900000002", "relationLabel": "Con trai", "status": "ACTIVE" } ],
  "protecting": [ { "linkId": "…", "name": "Nguyễn Thị Lan", "relationLabel": "Con trai", "status": "ACTIVE" } ],
  "invitationsReceived": [ { "linkId": "…", "fromName": "Đỗ Minh An", "relationLabel": "Chị họ", "status": "INVITED" } ]
}
```

`GET /v1/guardian-requests/{requestId}` (chỉ người thân được gửi yêu cầu được xem; gọi lần đầu ghi `seen_at`):

```json
{
  "requestId": "…", "status": "PENDING",
  "protectedUser": { "name": "Nguyễn Thị Lan", "phone": "0900000001" },
  "amount": 50000000,
  "recipient": { "displayName": "TRAN VAN BINH", "bankCode": "VCB", "maskedAccount": "•••• 6789", "familiarity": "NEW" },
  "reasons": ["Số tiền gấp 12 lần mức thường ngày", "Nội dung chuyển khoản có cụm 'tạm giữ'"],
  "chatSignals": [ { "type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận…" } ],
  "aiHold": true,
  "aiSummary": {
    "summary": "Bà Lan kể có người tự xưng công an yêu cầu chuyển tiền vào tài khoản tạm giữ để điều tra.",
    "scenarioType": "AUTHORITY_IMPERSONATION",
    "signals": [ { "type": "SECRECY", "quote": "bảo không được nói với con cháu" } ]
  },
  "waitUntil": "2026-12-01T08:05:00Z",
  "decidedByName": null
}
```

Không trả về số dư, giao dịch khác, câu chuyện hay ảnh gốc (BR-34). `aiSummary` là `null` với giao dịch tạm giữ theo người nhận (không có câu chuyện mới); khi đó `reasons` ghi lý do tạm giữ.

`POST /v1/guardian-requests/{requestId}/decision` → request `{ "decision": "APPROVE" }` hoặc `"REJECT"`. Chỉ hợp lệ khi yêu cầu còn `PENDING`. Người đến sau → `REQUEST_ALREADY_DECIDED` kèm `details.decidedByName`. Yêu cầu đã hết khoảng chờ hoặc bị rút lại → `REQUEST_EXPIRED`; web hiển thị "Yêu cầu này đã hết hạn" (BR-15).

### 3.10 Chế độ an toàn và thay đổi cài đặt

`GET /v1/protection/suggestion?usualAmount=2000000`

```json
{ "thresholdUnusual": 5000000, "thresholdGuardian": 15000000, "source": "AI", "basedOnTransactions": 34 }
```

`source = AI` là giá trị giữ cho tương thích, nghĩa là ngưỡng do Risk Engine tính bằng thống kê từ lịch sử (BR-23).

`POST /v1/protection/enable` → request `{ "thresholdUnusual", "thresholdGuardian", "waitMinutes", "usualAmountAnswer", "acknowledged" }` (`usualAmountAnswer` có thể `null`; `acknowledged` phải là `true`: user đã tick màn hình đồng ý về khoảng chờ, tạm giữ và trách nhiệm, FR-SAFE-01, BR-41). Yêu cầu ít nhất 1 người thân `ACTIVE`; `thresholdUnusual` phải nhỏ hơn `thresholdGuardian`. Lần bật đầu tiên được chỉnh ngưỡng tự do (BR-25).

`PATCH /v1/protection` → request chỉ gồm trường muốn đổi: `thresholdUnusual`, `thresholdGuardian`, `waitMinutes`.

- Trường làm tăng bảo vệ (hạ ngưỡng, kéo dài khoảng chờ) được áp dụng ngay (BR-22).
- Trường làm giảm bảo vệ được gom vào một yêu cầu giảm bảo vệ (BR-19); đã có yêu cầu đang chờ → `CHANGE_REQUEST_PENDING_EXISTS`.

```jsonc
// 200 Response
{ "applied": { "waitMinutes": 120 }, "changeRequest": { "requestId": "…", "changeType": "RAISE_THRESHOLD", "status": "PENDING", "autoApplyAt": "2026-12-03T07:00:00Z" } }
```

`POST /v1/protection/disable` và `POST /v1/guardians/links/{linkId}/removal-request` đều trả về đối tượng `changeRequest` như trên. Xóa người thân cuối cùng được tạo thành `DISABLE_SAFE_MODE` (BR-20).

`POST /v1/protection/change-requests/{requestId}/decision` → request `{ "decision": "APPROVE" }` hoặc `"REJECT"`; chỉ người thân đủ điều kiện (BR-20) được gọi.

`GET /v1/protection`

```json
{
  "safeMode": "ON", "waitMinutes": 60,
  "thresholdUnusual": 5000000, "thresholdGuardian": 15000000, "thresholdSource": "AI",
  "initialSetupDone": true, "activeGuardianCount": 2,
  "pendingChangeRequest": null
}
```

### 3.11 Thông báo

`GET /v1/notifications?since=2026-12-01T07:00:00Z`

```json
{
  "serverTime": "2026-12-01T07:05:03Z",
  "unreadCount": 1,
  "items": [
    {
      "notificationId": "…", "templateCode": "N06", "variant": "AI_HOLD", "createdAt": "2026-12-01T07:05:01Z", "read": false,
      "title": "Bà Nguyễn Thị Lan cần bạn xác nhận giao dịch",
      "body": "Số tiền: 50.000.000đ …",
      "action": { "type": "GUARDIAN_REQUEST", "refId": "…" }
    }
  ]
}
```

Backend tự dựng `title` và `body` từ mẫu ([Tổng quan mục 10](00-overview.md#10-thông-báo)) và `payload`; frontend chỉ hiển thị và dùng `action` để mở đúng màn hình. Lần gọi sau truyền `since = serverTime` của lần trước.

### 3.12 Console và quản trị

`GET /v1/console/evaluation` trả về nguyên kết quả của `/internal/v1/evaluation` (mục 5.6).

`POST /v1/admin/demo-reset` (header `X-Admin-Key`) → `{ "resetAt": "…", "deleted": { "transactions": 37, "notifications": 52 } }`. Quy trình theo [Data Model mục 7](02-data-model-persona.md#7-khôi-phục-dữ-liệu-demo).

## 4. Tác vụ nền của backend

Không phải endpoint nhưng là một phần hợp đồng về hành vi. Chạy định kỳ mỗi 5 giây.

| Tác vụ | Điều kiện | Hành động | Luật |
| --- | --- | --- | --- |
| Nhắc người thân | `remind_at` đã qua, chưa nhắc, yêu cầu còn `PENDING` | Gửi lại thông báo cho người chưa phản hồi | BR-11 |
| Hết khoảng chờ | `wait_until` đã qua, yêu cầu `PENDING` | Yêu cầu → `WAIT_EXPIRED`, giao dịch → `SELF_CONFIRM_AVAILABLE`, gửi mẫu N08 (biến thể `AI_HOLD` nếu tạm giữ: chỉ gửi lại hoặc hủy) | BR-15, BR-39 |
| Hết hiệu lực duyệt | `approval_expires_at` đã qua, giao dịch `APPROVED` | Giao dịch → `EXPIRED` | BR-13 |
| Hết hạn tự xác nhận | `self_confirm_deadline` đã qua, giao dịch `SELF_CONFIRM_AVAILABLE` hoặc `GUARDIAN_PENDING` ở lượt gửi lại | Giao dịch → `EXPIRED`; yêu cầu đang `PENDING` → `WAIT_EXPIRED` | BR-15 |
| Tự áp dụng giảm bảo vệ | `auto_apply_at` đã qua, yêu cầu `PENDING` | Áp dụng, `applied_via = TIMEOUT`, báo user và người thân (mẫu N16) | BR-19 |
| Tính lại ngưỡng hằng tháng | Đủ 1 tháng kể từ `thresholds_recalculated_at` | Gọi `/thresholds/suggest`, backend áp giới hạn tăng 20%, lưu `threshold_history`, gửi N12 nếu chế độ an toàn | BR-24 |

## 5. API nội bộ Risk Engine

Risk Engine chứa bộ luật quyết định (ma trận SRS mục 5) và trả về kết quả cuối cùng. Lỗi trả về theo định dạng mục 1.1; riêng `/chat/analyze` và `/verify/analyze` có thêm mã nội bộ `LLM_UNAVAILABLE` (HTTP 502, chỉ dùng giữa engine và backend). Backend chỉ tự quyết khi engine lỗi (BR-28), khi dùng kết luận dự phòng của BR-38, khi kiểm tra tạm giữ theo người nhận (BR-39) và khi áp giới hạn tăng ngưỡng 20% (BR-24). Engine không lưu dữ liệu và không nhận họ tên, số điện thoại, tên người nhận hay `scenario_tag`.

| Endpoint | Mục đích | Chờ tối đa |
| --- | --- | --- |
| `POST /internal/v1/score` | Đánh giá một giao dịch | 2 giây |
| `POST /internal/v1/thresholds/suggest` | Tính ngưỡng đề xuất | 2 giây |
| `POST /internal/v1/chat/analyze` | LLM đọc đoạn chat | 15 giây |
| `POST /internal/v1/verify/prompts` | Câu hỏi gợi ý theo mục đích (không gọi LLM) | 2 giây |
| `POST /internal/v1/verify/analyze` | LLM đọc câu chuyện cùng hồ sơ hành vi, trả kết luận AI và kết quả sau BR-37 | 15 giây |
| `GET /internal/v1/evaluation` | Kết quả đánh giá tập test | 2 giây |
| `GET /internal/v1/health` | Kiểm tra engine còn sống; **không cần** `X-Internal-Key`; response chỉ gồm `status`, `engineVersion`, `llmProvider` | 2 giây |

### 5.1 `POST /internal/v1/score`

```jsonc
// Request
{
  "requestId": "…",
  "mode": "SAFE",
  "user": { "ageYears": 62, "accountAgeDays": 1095 },
  "settings": { "thresholdUnusual": 5000000, "thresholdGuardian": 15000000, "thresholdSource": "AI", "usualAmountAnswer": null },
  "transaction": { "recipientKey": "B:VCB:999901236789", "recipientType": "BANK", "amount": 50000000, "note": "nop tien tam giu", "createdAt": "2026-12-01T07:05:00Z" },
  "history": [ { "recipientKey": "W:0900000002", "amount": 3000000, "completedAt": "2026-11-10T02:00:00Z", "markedScam": false } ],
  "chatSignals": [ { "type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận…" } ]
}
```

```jsonc
// Response
{
  "decision": "GUARDIAN_REQUIRED",
  "familiarity": "NEW",
  "comparedAmount": 50000000,
  "redWarning": true,
  "signals": [
    { "code": "NEW_RECIPIENT", "detail": "Chưa từng chuyển cho tài khoản này" },
    { "code": "AMOUNT_ABOVE_GUARDIAN", "detail": "Gấp 12 lần mức thường ngày" },
    { "code": "RISKY_NOTE", "detail": "Nội dung có cụm 'tam giu'" },
    { "code": "CHAT_SCAM_SIGNALS", "detail": "Giả danh cơ quan công an" }
  ],
  "rulesApplied": ["BR-04", "BR-07"],
  "reasons": ["Số tiền gấp 12 lần mức thường ngày", "Nội dung chuyển khoản có cụm 'tạm giữ'"],
  "engineVersion": "0.1.0"
}
```

`history` là giao dịch `TRANSFER` đã hoàn tất trong 180 ngày ([Data Model mục 5](02-data-model-persona.md#5-quy-tắc-tính-toán-từ-dữ-liệu)). Với `mode = BASE`, engine chỉ trả `ALLOW` hoặc `WARN` (BR-01). `reasons` tối đa 2 phần tử, mỗi phần tử tối đa 80 ký tự.

### 5.2 `POST /internal/v1/thresholds/suggest`

```jsonc
// Request
{ "user": { "ageYears": 62, "accountAgeDays": 1095 }, "history": [ "…" ], "usualAmountAnswer": null }
// Response
{ "thresholdUnusual": 5000000, "thresholdGuardian": 15000000, "source": "AI", "basedOnTransactions": 34, "personalWeight": 1.0 }
```

`source = DEFAULT` khi chưa có lịch sử. `personalWeight = min(1, n / 30)` (BR-26): từ 30 giao dịch là 1,0. Engine trả giá trị thô; backend áp giới hạn 20% khi tính hằng tháng. Request không có thời điểm giao dịch nên engine không lọc cửa sổ 180 ngày; backend gửi đúng lịch sử 180 ngày.

### 5.3 `POST /internal/v1/chat/analyze`

```jsonc
// Request: có images (base64, 1–3 ảnh) hoặc text
{ "requestId": "…", "images": [ { "mimeType": "image/png", "data": "<base64>" } ], "text": null }
// Response
{
  "hasScamSignals": true,
  "signals": [ { "type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận…" } ],
  "summary": "Đoạn chat có dấu hiệu giả danh cơ quan công an."
}
```

Engine không lưu ảnh, không ghi ảnh vào log. `quote` tối đa 120 ký tự.

### 5.4 `POST /internal/v1/verify/prompts`

```jsonc
// Request
{ "purpose": "ONLINE_JOB" }
// Response
{ "prompts": [ { "id": "OJ1", "text": "…" }, { "id": "OJ2", "text": "…" }, { "id": "G1", "text": "…" }, { "id": "G2", "text": "…" } ] }
```

Lấy từ ngân hàng câu hỏi ([Risk Engine Spec mục 6.1](06-risk-engine-spec.md#61-câu-hỏi-gợi-ý)): câu của mục đích trước, rồi câu chung, tối đa 4 câu. `purpose` lạ → `400 VALIDATION_ERROR`.

### 5.5 `POST /internal/v1/verify/analyze`

```jsonc
// Request
{
  "requestId": "…",
  "purpose": "ONLINE_JOB",
  "story": { "text": "Có chị trên Facebook nhận em làm cộng tác viên, bảo nạp 2 triệu mới nhận được nhiệm vụ…", "images": [] },
  "user": { "ageYears": 20, "accountAgeDays": 365 },
  "settings": { "thresholdUnusual": 1000000, "thresholdGuardian": 5000000, "thresholdSource": "AI", "usualAmountAnswer": null },
  "transaction": { "recipientKey": "B:TCB:999902458812", "recipientType": "BANK", "amount": 2000000, "note": "", "createdAt": "2026-12-01T07:05:00Z" },
  "history": [ "…" ],
  "memories": [ { "recipientKey": "B:BIDV:999900000000", "purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "isRecurring": true, "scenarioType": "NONE" } ],
  "score": { "decision": "AI_VERIFY", "familiarity": "NEW", "comparedAmount": 2000000, "redWarning": false, "signals": [ "…" ] },
  "chatSignals": []
}
```

```jsonc
// Response
{
  "verdict": "SCAM_LIKELY",
  "scenarioType": "ONLINE_JOB",
  "signals": [ { "type": "UPFRONT_PAYMENT", "quote": "phải nạp 2 triệu mới nhận được nhiệm vụ" } ],
  "guardianSummary": "Bảo kể được nhận làm cộng tác viên qua Facebook và phải nạp 2 triệu để nhận nhiệm vụ.",
  "outcome": "GUARDIAN_REQUIRED",
  "aiHold": true,
  "redWarning": true,
  "reasons": ["Câu chuyện khớp kịch bản lừa đảo việc làm online", "Phải nạp tiền trước để nhận nhiệm vụ"],
  "memoryFeatures": { "purpose": "ONLINE_JOB", "relation": "STRANGER", "isRecurring": false, "scenarioType": "ONLINE_JOB" },
  "rulesApplied": ["BR-37", "BR-39"],
  "engineVersion": "0.2.0"
}
```

- `history`, `user`, `settings` giống `/score`; `memories` theo [Data Model mục 5](02-data-model-persona.md#5-quy-tắc-tính-toán-từ-dữ-liệu). Engine dựng hồ sơ hành vi từ các trường này ([Risk Engine Spec mục 6.2](06-risk-engine-spec.md#62-hồ-sơ-hành-vi)).
- `score` là kết quả `/score` của chính giao dịch; engine trả `400 VALIDATION_ERROR` nếu `score.decision` không phải `AI_VERIFY` hay `GUARDIAN_REQUIRED`, hoặc nếu `story` không có cả chữ lẫn ảnh.
- `outcome`, `aiHold` đã áp SRS mục 5.1; backend dùng nguyên. `outcome` chỉ là `WARN` hoặc `GUARDIAN_REQUIRED`; `WARN` chỉ khi `score.decision = AI_VERIFY`.
- `guardianSummary` tối đa 3 câu, `quote` tối đa 120 ký tự, `reasons` tối đa 2 phần tử (BR-35). `memoryFeatures` chỉ gồm giá trị trong danh sách chuẩn của [Data Model mục 4](02-data-model-persona.md#4-danh-sách-giá-trị-chuẩn).
- Engine không lưu câu chuyện hay ảnh, không ghi vào log (BR-34).

### 5.6 `GET /internal/v1/evaluation`

```json
{
  "generatedAt": "…", "testCases": 150,
  "recall": 0.0, "recallExtended": 0.0, "precision": 0.0, "interruptionRate": 0.0, "bankSimInterruptionRate": 0.0,
  "strongInterventionRate": 0.0, "bankSimStrongInterventionRate": 0.0,
  "confusionMatrix": { "labels": ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"], "scam": [0, 0, 0, 0], "legit": [0, 0, 0, 0] },
  "aiVerdict": {
    "storyCases": 0,
    "withProfile": { "accuracy": 0.0, "scamLikelyRecall": 0.0, "plausibleOnScamRate": 0.0, "legitToGuardianRate": 0.0 },
    "withoutProfile": { "accuracy": 0.0, "scamLikelyRecall": 0.0, "plausibleOnScamRate": 0.0, "legitToGuardianRate": 0.0 }
  }
}
```

Số liệu lấy từ file kết quả do Risk Engine sinh khi chạy tập test; giá trị `0.0` ở trên chỉ là mẫu định dạng. **Chưa có kết quả** thì `testCases = 0`, còn `generatedAt` và mọi số đo (kể cả `confusionMatrix`, `aiVerdict`) là `null`; frontend hiển thị "chưa có số liệu". Tỉ lệ làm phiền (`interruptionRate`) và tỉ lệ can thiệp mạnh (`strongInterventionRate`) được hiển thị ngang hàng (DEC-56). Định nghĩa từng số đo, gồm `aiVerdict` (có và không có hồ sơ hành vi), ở [Risk Engine Spec mục 9.2](06-risk-engine-spec.md#92-số-đo).

## 6. Mã tín hiệu

| Nhóm | Mã | Ý nghĩa |
| --- | --- | --- |
| Hành vi | `NEW_RECIPIENT` | Người nhận Mới |
| | `AMOUNT_ABOVE_UNUSUAL` | Vượt ngưỡng bất thường |
| | `AMOUNT_ABOVE_GUARDIAN` | Vượt ngưỡng người thân |
| | `FAMILIAR_ABOVE_USUAL` | Người nhận quen nhưng số tiền cao bất thường so với chính người đó |
| | `CUMULATIVE_24H` | Cộng dồn 24 giờ vượt ngưỡng (BR-05) |
| | `HIGH_FREQUENCY` | Nhiều giao dịch liên tiếp, số tiền tăng dần |
| | `UNUSUAL_HOUR` | Giờ lạ so với thói quen |
| | `RISKY_NOTE` | Nội dung chuyển khoản chứa từ khóa rủi ro |
| | `NEW_ACCOUNT` | Tài khoản mới mở |
| | `CHAT_SCAM_SIGNALS` | Đoạn chat có dấu hiệu lừa đảo |
| | `STORY_SCAM_SIGNALS` | Câu chuyện hoặc ảnh ở AI xác minh có dấu hiệu lừa đảo. Backend tự thêm vào `assessments.signals` khi `signals` của `/verify/analyze` không rỗng; engine không trả mã này |
| | `AI_HOLD_CARRY_OVER` | Tạm giữ vì cùng người nhận trong 24 giờ sau kết luận `SCAM_LIKELY` (BR-39) |
| Đoạn chat và câu chuyện (`type`) | `AUTHORITY_IMPERSONATION` | Giả danh công an, tòa án, ngân hàng, cơ quan nhà nước |
| | `URGENCY` | Tạo áp lực thời gian |
| | `SECRECY` | Yêu cầu giữ bí mật |
| | `SAFE_ACCOUNT` | Chuyển vào "tài khoản an toàn", "tạm giữ" |
| | `UPFRONT_PAYMENT` | Nạp tiền trước để nhận nhiệm vụ, hoa hồng, khoản vay |
| | `INVESTMENT_PROMISE` | Hứa lợi nhuận cao, chắc chắn |
| | `CREDENTIAL_REQUEST` | Xin OTP, mật khẩu, cài ứng dụng lạ |
| | `REMOTE_GUIDANCE` | Có người hướng dẫn chuyển khoản từ xa qua điện thoại hoặc tin nhắn |
| | `IMPERSONATED_RELATIVE` | Người nhắn tự nhận là người thân, dùng tài khoản hoặc số mới |
| | `UNSEEN_GOODS_SERVICE` | Trả tiền cho hàng, phòng, dịch vụ chưa xem hoặc người chưa gặp |
| | `OTHER` | Dấu hiệu khác (kèm `quote`) |
| Loại kịch bản (`scenarioType`) | `NONE` | Không khớp kịch bản lừa đảo nào |
| | `AUTHORITY_IMPERSONATION` | Giả danh công an, tòa án, ngân hàng, cơ quan nhà nước |
| | `ONLINE_JOB` | Việc làm online, nạp tiền làm nhiệm vụ |
| | `INVESTMENT` | Đầu tư, tiền ảo, lợi nhuận cao |
| | `FAKE_RELATIVE` | Giả người thân, bạn bè cần tiền gấp |
| | `DEPOSIT_RENTAL` | Lừa đặt cọc thuê nhà, phòng |
| | `FAKE_GOODS` | Hàng giả, giả shipper, không giao hàng |
| | `LOAN_FEE` | Vay tiền online, phải đóng phí trước |
| | `ROMANCE` | Lừa tình cảm, nhận quà, gửi tiền |
| | `OTHER_SCAM` | Kịch bản lừa đảo khác |

Thêm mã mới phải cập nhật bảng này để frontend và backend không gặp mã lạ.

## 7. Luồng gọi mẫu

**Kịch bản giả công an (LAN):**

1. `POST /v1/transfer-sessions` → `sessionId`.
2. `GET /v1/recipients/lookup?type=BANK&bankCode=VCB&accountNumber=999901236789`.
3. User nhập số tiền → `POST …/preview` (500 ms sau khi ngừng gõ) → `GUARDIAN_REQUIRED`.
4. (Tùy chọn) `POST …/chat-checks` → `GET /v1/chat-checks/{id}` mỗi 1 giây đến khi `DONE`.
5. Bấm Chuyển → `POST …/submit` → `VERIFYING`, `nextAction = VERIFY`.
6. Chọn "Nộp tiền cho cơ quan nhà nước" → `POST …/verification/start` → câu hỏi gợi ý.
7. Bà Lan kể (gõ hoặc nói thành chữ), xác nhận popup → `POST …/verification/story` → `SCAM_LIKELY`, `aiHold = true`, `GUARDIAN_PENDING`; web hiển thị N18 biến thể đỏ.
8. Màn hình chờ gọi `GET /v1/transactions/{id}` mỗi 3 giây.
9. Khang: `GET /v1/notifications` thấy N06 biến thể `AI_HOLD` → `GET /v1/guardian-requests/{id}` (có `aiSummary`) → `POST …/decision` với `REJECT`.
10. LAN thấy giao dịch `CANCELLED` và thông báo N07. Nếu không ai phản hồi: N08 biến thể `AI_HOLD`, chỉ gửi lại hoặc hủy; gọi `self-confirm` → `AI_HOLD_ACTIVE`.

**Kịch bản đặt cọc hợp lý (AN):** `submit` → `VERIFYING` → `verification/start` với `DEPOSIT_SERVICE` → `verification/story` → `PLAUSIBLE`, `outcome = WARN`, `status = DRAFT` → `proceed` → `confirm` với PIN → `COMPLETED`, backend ghi bộ nhớ đặc trưng (BR-40).
