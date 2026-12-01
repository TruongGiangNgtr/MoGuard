# 02 · Data Model & Persona

> Phiên bản 1.5 (mục 8.2, 9 khớp với code `build_seed.py`: số tài khoản `SHOP`, nhà cung cấp của TU, danh bạ 45 tài khoản, cách tính trung vị neo và thời điểm; số tiền demo đã chốt, DEC-61) · 01/12/2026 · Bản 1.4: lịch sử persona lấy từ BankSim, file seed `data/seed/moguard-seed.json`, số dư đầu kỳ; DEC-58 · Bản 1.3 (AI xác minh bằng câu chuyện theo SRS 1.5: bảng `verifications` mới, cờ tạm giữ, bảng `context_memories`, THU bật chế độ an toàn, kịch bản 8) · 01/12/2026 · Bản 1.2: định dạng file seed, ngưỡng persona tính sẵn, hiệu chỉnh từ BankSim, kịch bản theo vùng ngưỡng · Bản 1.1: gửi lại yêu cầu người thân, mẫu N14–N17 · Bản 1.0: 29/11/2026 · Dựa trên [01 · SRS](01-srs.md). Tài liệu này định nghĩa cách lưu dữ liệu (PostgreSQL, chỉ backend đọc ghi), dữ liệu gửi cho Risk Engine, persona và danh bạ ngân hàng giả lập. Luật nghiệp vụ không viết lại ở đây, chỉ tham chiếu mã BR/FR trong SRS.

## 1. Nguyên tắc thiết kế

| # | Nguyên tắc | Lý do |
| --- | --- | --- |
| 1 | **Số dư không lưu cứng**, luôn tính từ sổ giao dịch đã hoàn tất | Xóa giao dịch khi khôi phục dữ liệu demo thì số dư hai bên tự khớp (BR-36) |
| 2 | **Không lưu nội dung đoạn chat và câu chuyện**, chỉ lưu dấu hiệu, câu trích, tóm tắt AI và đặc trưng | BR-34, BR-40 |
| 3 | **Không gửi nhãn kịch bản cho Risk Engine.** Trường `scenario_tag` của danh bạ ngân hàng chỉ để đội quản lý dữ liệu | Nếu engine thấy nhãn "lừa đảo" thì kết quả demo và đánh giá mất giá trị |
| 4 | **Người nhận có một khóa chuẩn hóa** `recipient_key` | Nhận diện theo số điện thoại hoặc (ngân hàng, số tài khoản), không theo tên (BR-02) |
| 5 | **Dữ liệu seed tách biệt dữ liệu phát sinh** bằng cờ `is_seed` | Khôi phục chỉ xóa dữ liệu phát sinh (mục 7) |
| 6 | **Ngày trong dữ liệu seed tính tương đối so với lúc seed** | "180 ngày gần nhất" luôn đúng dù giám khảo dùng thử vào ngày nào |
| 7 | Tiền lưu bằng `bigint` đơn vị đồng; thời gian lưu `timestamptz` (UTC), hiển thị giờ Việt Nam | Tránh sai số thập phân và lệch múi giờ |
| 8 | Khóa chính `uuid`; trạng thái lưu dạng `text` có ràng buộc `CHECK` theo danh sách ở mục 4 | Dễ đọc khi debug, không phụ thuộc kiểu enum riêng của PostgreSQL |

## 2. Sơ đồ quan hệ

```mermaid
erDiagram
  users ||--o| protection_settings : "có"
  users ||--o{ threshold_history : "có"
  users ||--o{ guardian_links : "được bảo vệ"
  users ||--o{ guardian_links : "làm người thân"
  users ||--o{ transfer_sessions : "mở"
  transfer_sessions ||--o{ transactions : "gồm"
  transfer_sessions ||--o{ chat_checks : "gồm"
  transactions ||--o{ assessments : "được đánh giá"
  transactions ||--o| verifications : "AI xác minh"
  transactions ||--o{ guardian_requests : "cần duyệt (mỗi lần gửi một dòng)"
  guardian_requests ||--o{ guardian_request_targets : "gửi tới"
  bank_directory_accounts ||--o{ transactions : "là người nhận"
  users ||--o{ protection_change_requests : "gửi"
  users ||--o{ notifications : "nhận"
  users ||--o{ audit_logs : "thực hiện"
  users ||--o{ context_memories : "bộ nhớ đặc trưng"
  transactions ||--o{ context_memories : "là nguồn"
```

## 3. Bảng dữ liệu

Quy ước cột **Ràng buộc**: `PK` khóa chính, `FK` khóa ngoại, `UQ` duy nhất, `NN` bắt buộc. Mọi bảng có `created_at timestamptz NN`; bảng có dữ liệu seed có thêm `is_seed boolean NN default false`.

### 3.1 `users` – tài khoản ví

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `phone` | varchar(15) | UQ, NN | Định danh đăng nhập và người nhận nội ví |
| `full_name` | varchar(100) | NN | |
| `date_of_birth` | date | NN | Từ đủ 18 tuổi (BR-29); dùng để suy ra nhóm tuổi |
| `pin_hash` | varchar(255) | NN | PIN 6 số đã băm (NFR-07) |
| `account_opened_at` | timestamptz | NN | Persona được lùi ngày theo mục 8 |
| `persona_code` | varchar(20) | UQ, null | Ví dụ `LAN`; null với tài khoản tự đăng ký |
| `is_seed` | boolean | NN | true với persona |

### 3.2 `bank_directory_accounts` – danh bạ ngân hàng giả lập

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `bank_code` | varchar(10) | NN | Mã ngắn ngân hàng, ví dụ `VCB` |
| `account_number` | varchar(20) | NN, UQ cùng `bank_code` | Số giả, quy tắc ở mục 9 |
| `holder_name` | varchar(100) | NN | Viết hoa không dấu như app ngân hàng |
| `category` | text | NN | `UTILITY`, `LANDLORD`, `SHOP`, `SUPPLIER`, `INDIVIDUAL` |
| `scenario_tag` | varchar(30) | null | Chỉ cho đội; **không bao giờ gửi cho Risk Engine hay frontend** |

### 3.3 `protection_settings` – cài đặt bảo vệ (1 dòng mỗi user)

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `user_id` | uuid | PK, FK users | |
| `safe_mode` | text | NN | `OFF`, `ON`, `PAUSED` (`PAUSED` = hết người thân, BR-21) |
| `wait_minutes` | int | NN, default 60 | 30, 60 hoặc 120 (BR-11) |
| `threshold_unusual` | bigint | null | Ngưỡng bất thường hiện hành (BR-23) |
| `threshold_guardian` | bigint | null | Ngưỡng người thân hiện hành |
| `threshold_source` | text | NN | `DEFAULT`, `AI`, `USER`. `AI` là tên giá trị giữ lại cho tương thích, nghĩa là ngưỡng do Risk Engine tính bằng thống kê (BR-23) |
| `usual_amount_answer` | bigint | null | Câu trả lời FR-SAFE-03 |
| `initial_setup_done` | boolean | NN | Sau lần thiết lập đầu, chỉnh ngưỡng theo BR-25 |
| `safe_mode_suggested` | boolean | NN | Đã hiện gợi ý bật chế độ (BR-33) |
| `thresholds_recalculated_at` | timestamptz | null | Lần tính lại hằng tháng gần nhất (BR-24) |
| `updated_at` | timestamptz | NN | |
| `is_seed` | boolean | NN | |

Mọi user đều có dòng này kể cả khi `safe_mode = OFF`, vì lớp nền cũng dùng ngưỡng tính ngầm (BR-23).

### 3.4 `threshold_history` – lịch sử ngưỡng

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `user_id` | uuid | FK users, NN | |
| `threshold_unusual` | bigint | NN | |
| `threshold_guardian` | bigint | NN | |
| `source` | text | NN | `DEFAULT`, `SETUP_AI`, `SETUP_USER`, `MONTHLY_AI`, `USER_DECREASE`, `CHANGE_REQUEST` |
| `is_seed` | boolean | NN | |

Dùng để áp giới hạn tăng 20% so với lần `MONTHLY_AI` trước đó (BR-24) và để lưu vết.

### 3.5 `guardian_links` – quan hệ người thân

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `protected_user_id` | uuid | FK users, NN | Người được bảo vệ |
| `guardian_user_id` | uuid | FK users, NN | Khác `protected_user_id` (BR-18) |
| `relation_label` | varchar(30) | null | Ví dụ "Con trai", hiển thị trong thông báo |
| `status` | text | NN | `INVITED`, `ACTIVE`, `DECLINED`, `REVOKED`, `LEFT`, `REMOVED` (SRS 6.3) |
| `responded_at` | timestamptz | null | |
| `ended_at` | timestamptz | null | |
| `is_seed` | boolean | NN | |

Ràng buộc: mỗi cặp (người được bảo vệ, người thân) chỉ có tối đa 1 dòng `INVITED` hoặc `ACTIVE`; tổng `INVITED` + `ACTIVE` của một user tối đa 3 (BR-17).

### 3.6 `transfer_sessions` – phiên chuyển tiền

Một phiên bắt đầu khi user mở màn hình chuyển tiền, giữ kết quả kiểm tra đoạn chat qua các lần sửa giao dịch (FR-CHAT-05, FR-GRD-11). Câu chuyện ở AI xác minh gắn với từng giao dịch, không gắn với phiên (BR-38).

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `user_id` | uuid | FK users, NN | |
| `status` | text | NN | `OPEN`, `CLOSED` |
| `closed_at` | timestamptz | null | Đóng khi giao dịch cuối cùng của phiên kết thúc |

### 3.7 `transactions` – giao dịch (cũng là sổ cái tính số dư)

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `session_id` | uuid | FK transfer_sessions, null | Null với giao dịch seed và tiền tặng |
| `type` | text | NN | `TRANSFER` (user chuyển), `GRANT` (tặng 100.000.000đ, BR-29), `INCOME` (tiền vào từ bên ngoài, chỉ trong seed) |
| `sender_user_id` | uuid | FK users, null | Null với `GRANT`, `INCOME` |
| `recipient_type` | text | NN | `WALLET`, `BANK` |
| `recipient_user_id` | uuid | FK users, null | Khi `WALLET` |
| `recipient_bank_account_id` | uuid | FK bank_directory_accounts, null | Khi `BANK` |
| `recipient_key` | varchar(40) | NN | `W:<phone>` hoặc `B:<bank_code>:<account_number>` |
| `amount` | bigint | NN, > 0 | |
| `note` | varchar(200) | null | Nội dung chuyển khoản |
| `status` | text | NN | `DRAFT`, `VERIFYING`, `GUARDIAN_PENDING`, `APPROVED`, `SELF_CONFIRM_AVAILABLE`, `AWAITING_PIN`, `COMPLETED`, `CANCELLED`, `EXPIRED` (SRS 6.1) |
| `final_decision` | text | null | Trạng thái đánh giá chốt (SRS 2.2) |
| `ai_hold` | boolean | NN, default false | Giao dịch bị tạm giữ (BR-39): không tự xác nhận được |
| `ai_hold_source` | text | null | `VERDICT` (kết luận `SCAM_LIKELY` của chính giao dịch), `CARRY_OVER` (cùng người nhận trong 24 giờ sau một kết luận `SCAM_LIKELY`, BR-39) |
| `completed_at` | timestamptz | null | Thời điểm tiền đi; dùng cho lịch sử và cộng dồn |
| `completed_via` | text | null | `PIN`, `GUARDIAN_APPROVAL`, `SELF_CONFIRM` |
| `marked_scam_by` | uuid | FK users, null | BR-27 |
| `marked_scam_at` | timestamptz | null | |
| `is_seed` | boolean | NN | |

### 3.8 `assessments` – kết quả đánh giá

Chỉ lưu đánh giá chốt và kết quả AI xác minh; đánh giá xem trước không lưu (chạy rất nhiều lần, không cần cho lưu vết).

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `transaction_id` | uuid | FK transactions, NN | |
| `kind` | text | NN | `FINAL`, `VERIFY_RESULT`, `FALLBACK` (Risk Engine quá thời gian chờ, BR-28) |
| `mode` | text | NN | `BASE` (lớp nền) hoặc `SAFE` |
| `decision` | text | NN | `ALLOW`, `WARN`, `AI_VERIFY`, `GUARDIAN_REQUIRED` |
| `familiarity` | text | null | `FAMILIAR`, `PREVIOUS`, `NEW` (BR-03) |
| `compared_amount` | bigint | NN | Số tiền đem so ngưỡng, đã cộng dồn nếu có (BR-05) |
| `threshold_unusual` | bigint | null | Ảnh chụp ngưỡng tại thời điểm đánh giá |
| `threshold_guardian` | bigint | null | |
| `signals` | jsonb | NN | Danh sách tín hiệu từ Risk Engine |
| `rules_applied` | jsonb | NN | Mã luật đã áp dụng (NFR-05) |
| `reasons` | jsonb | NN | Tối đa 2 dòng lý do hiển thị (BR-35) |
| `has_red_warning` | boolean | NN | Cảnh báo đỏ từ đoạn chat hoặc câu chuyện (FR-CHAT-07, FR-VER-07) |
| `engine_latency_ms` | int | null | |

### 3.9 `chat_checks` – kết quả kiểm tra đoạn chat

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `session_id` | uuid | FK transfer_sessions, NN | |
| `user_id` | uuid | FK users, NN | Dùng đếm giới hạn 10 lần/ngày, tính chung với `verifications` (BR-08) |
| `input_type` | text | NN | `IMAGE`, `TEXT` |
| `image_count` | int | null | |
| `status` | text | NN | `PROCESSING`, `DONE`, `FAILED` |
| `scam_signals` | jsonb | null | Mảng `{type, quote}`; quote là câu trích ngắn |
| `has_scam_signals` | boolean | null | |
| `completed_at` | timestamptz | null | |

Không có cột nào chứa ảnh hay toàn văn đoạn chat (BR-34).

### 3.10 `verifications` – AI xác minh

Một dòng cho mỗi giao dịch đi qua AI xác minh (FR-VER-02). Không có cột nào chứa câu chuyện hay ảnh (BR-34).

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `transaction_id` | uuid | FK transactions, UQ, NN | |
| `user_id` | uuid | FK users, NN | Dùng đếm giới hạn BR-08 cùng `chat_checks` |
| `start_decision` | text | NN | `AI_VERIFY` hoặc `GUARDIAN_REQUIRED`: mức thống kê trước khi kể (SRS 5.1) |
| `purpose` | text | null | `GOODS`, `FAMILY`, `DEPOSIT_SERVICE`, `INVESTMENT`, `GOVERNMENT`, `ONLINE_JOB`, `OTHER` (FR-VER-01) |
| `input_type` | text | null | `TEXT`, `IMAGE`, `TEXT_IMAGE` |
| `image_count` | int | null | |
| `story_length` | int | null | Số ký tự câu chuyện, để kiểm tra BR-38; không lưu nội dung |
| `status` | text | NN | `IN_PROGRESS` (chưa gửi câu chuyện), `PROCESSING`, `DONE`, `CANCELLED` |
| `verdict` | text | null | `PLAUSIBLE`, `UNCERTAIN`, `SCAM_LIKELY` (SRS 1.3) |
| `verdict_source` | text | null | `LLM`, `FALLBACK_ERROR`, `FALLBACK_TIMEOUT`, `FALLBACK_TOO_SHORT`, `FALLBACK_LIMIT` (BR-38) |
| `scenario_type` | text | null | Loại kịch bản, danh sách ở mục 4 |
| `signals` | jsonb | null | Mảng `{type, quote}` rút từ câu chuyện và ảnh |
| `guardian_summary` | text | null | Tóm tắt AI cho người thân, tối đa 3 câu (BR-35) |
| `memory_features` | jsonb | null | Đặc trưng chờ lưu vào `context_memories` khi giao dịch về trạng thái cuối (BR-40) |
| `outcome` | text | null | `WARN` hoặc `GUARDIAN_REQUIRED` sau khi áp BR-37 |
| `ai_hold` | boolean | NN, default false | Kết luận dẫn tới tạm giữ (BR-39) |
| `submitted_at` | timestamptz | null | Lúc user gửi câu chuyện (chỉ một lần, BR-38) |
| `completed_at` | timestamptz | null | |

### 3.11 `guardian_requests` – yêu cầu xác nhận giao dịch

Mỗi lần gửi (lần đầu hoặc gửi lại theo BR-15) là một dòng.

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `transaction_id` | uuid | FK transactions, NN | Một giao dịch có thể có nhiều dòng; tối đa 1 dòng `PENDING` |
| `round` | int | NN, default 1 | Lần gửi thứ mấy của giao dịch; UQ cùng `transaction_id` |
| `protected_user_id` | uuid | FK users, NN | |
| `status` | text | NN | `PENDING`, `APPROVED`, `REJECTED`, `WAIT_EXPIRED` (hết khoảng chờ, hết hiệu lực), `WITHDRAWN` |
| `wait_until` | timestamptz | NN | Lúc gửi + `wait_minutes` (hoặc 1 phút khi `DEMO_MODE`) |
| `remind_at` | timestamptz | NN | Giữa khoảng chờ (BR-11) |
| `reminded` | boolean | NN | |
| `decided_by` | uuid | FK users, null | Người thân phản hồi đầu tiên (BR-12) |
| `decided_at` | timestamptz | null | |
| `approval_expires_at` | timestamptz | null | `decided_at` + 15 phút khi duyệt (BR-13) |
| `self_confirm_deadline` | timestamptz | null | `wait_until` của lần gửi đầu + 24 giờ; các lần gửi lại chép nguyên giá trị này (BR-15) |
| `chat_signals_snapshot` | jsonb | null | Dấu hiệu từ đoạn chat hiển thị cho người thân (FR-GRD-04) |
| `ai_summary_snapshot` | jsonb | null | `{summary, scenarioType, signals}` từ `verifications`, hiển thị cho người thân; các lần gửi lại chép nguyên (FR-GRD-04, FR-GRD-16) |
| `ai_hold` | boolean | NN, default false | Chép từ giao dịch lúc gửi, để thông báo dùng biến thể tạm giữ |

Ràng buộc: mỗi `protected_user_id` tối đa 1 dòng `PENDING` (BR-16), thực hiện bằng unique index có điều kiện.

### 3.12 `guardian_request_targets` – người thân nhận yêu cầu

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `request_id` | uuid | PK cùng `guardian_user_id`, FK | |
| `guardian_user_id` | uuid | FK users | |
| `delivery_status` | text | NN | `SENT`, `FAILED` (FR-GRD-13) |
| `seen_at` | timestamptz | null | |

### 3.13 `protection_change_requests` – yêu cầu giảm bảo vệ

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `user_id` | uuid | FK users, NN | |
| `change_type` | text | NN | `DISABLE_SAFE_MODE`, `RAISE_THRESHOLD`, `SHORTEN_WAIT`, `REMOVE_GUARDIAN` |
| `payload` | jsonb | NN | Giá trị mới hoặc `guardian_link_id` cần xóa |
| `status` | text | NN | `PENDING`, `APPLIED`, `REJECTED`, `WITHDRAWN` (SRS 6.2) |
| `auto_apply_at` | timestamptz | NN | Lúc gửi + 48 giờ (BR-19) |
| `decided_by` | uuid | FK users, null | |
| `decided_at` | timestamptz | null | |
| `applied_via` | text | null | `GUARDIAN_APPROVAL`, `TIMEOUT` |

Ràng buộc: mỗi user tối đa 1 dòng `PENDING` (BR-19). Người được duyệt: tất cả người thân `ACTIVE`, trừ người bị xóa khi `REMOVE_GUARDIAN` (BR-20). Xóa người thân cuối cùng được tạo thành `DISABLE_SAFE_MODE`.

### 3.14 `notifications` – thông báo trong app

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `recipient_user_id` | uuid | FK users, NN | |
| `template_code` | varchar(10) | NN | `N01` đến `N18`, theo thứ tự 18 mẫu ở [Tổng quan mục 10](00-overview.md#10-thông-báo) |
| `variant` | varchar(20) | null | Biến thể của mẫu, ví dụ `AI_HOLD` cho mẫu 5, 6, 8 và `PLAUSIBLE` / `UNCERTAIN` / `SCAM_LIKELY` cho mẫu 18 |
| `payload` | jsonb | NN | Giá trị điền vào mẫu |
| `action_type` | text | null | `GUARDIAN_REQUEST`, `CHANGE_REQUEST`, `INVITATION`, `TRANSACTION` |
| `action_ref_id` | uuid | null | Id đối tượng mà nút hành động trỏ tới |
| `read_at` | timestamptz | null | |

### 3.15 `audit_logs` – nhật ký lưu vết (NFR-06)

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `actor_user_id` | uuid | FK users, null | Null khi là hệ thống (bộ đếm thời gian, khôi phục dữ liệu) |
| `action` | varchar(50) | NN | Ví dụ `GUARDIAN_APPROVED`, `SELF_CONFIRMED`, `CHANGE_APPLIED_TIMEOUT`, `DEMO_RESET` |
| `entity_type` | varchar(30) | NN | |
| `entity_id` | uuid | null | |
| `details` | jsonb | null | |

### 3.16 `context_memories` – bộ nhớ đặc trưng (BR-40)

Đặc trưng rút từ câu chuyện của chính user, dùng để dựng hồ sơ hành vi gửi cho LLM. Không chứa tên, số điện thoại hay nguyên văn.

| Cột | Kiểu | Ràng buộc | Ghi chú |
| --- | --- | --- | --- |
| `id` | uuid | PK | |
| `user_id` | uuid | FK users, NN | Chỉ dùng cho chính user này |
| `recipient_key` | varchar(40) | NN | Người nhận của giao dịch nguồn |
| `source_transaction_id` | uuid | FK transactions, null | Null với dòng seed |
| `purpose` | text | NN | Danh sách mục đích ở mục 4 |
| `relation` | text | NN | Quan hệ với người nhận, danh sách ở mục 4 |
| `is_recurring` | boolean | NN | User kể đây là khoản lặp lại định kỳ |
| `scenario_type` | text | NN | Loại kịch bản AI đã gắn (thường là `NONE`) |
| `is_seed` | boolean | NN | |

**Khi nào ghi:** giao dịch có dòng `verifications` chuyển `COMPLETED` và thuộc một trong hai trường hợp: `completed_via = PIN` sau kết quả `WARN`, hoặc `completed_via = GUARDIAN_APPROVAL`. Không ghi khi `verdict = SCAM_LIKELY`, khi giao dịch bị từ chối, hủy, hết hạn, hoặc `completed_via = SELF_CONFIRM`. Giao dịch bị đánh dấu lừa đảo (BR-27) thì xóa các dòng có `source_transaction_id` trỏ tới nó.

## 4. Danh sách giá trị chuẩn

| Tên | Giá trị | Nguồn |
| --- | --- | --- |
| Trạng thái đánh giá | `ALLOW`, `WARN`, `AI_VERIFY`, `GUARDIAN_REQUIRED` | SRS 2.2 |
| Mức quen thuộc | `FAMILIAR`, `PREVIOUS`, `NEW` | BR-03 |
| Trạng thái giao dịch | `DRAFT`, `VERIFYING`, `GUARDIAN_PENDING`, `APPROVED`, `SELF_CONFIRM_AVAILABLE`, `AWAITING_PIN`, `COMPLETED`, `CANCELLED`, `EXPIRED` | SRS 6.1 |
| Chế độ bảo vệ | `OFF`, `ON`, `PAUSED` | BR-21 |
| Mục đích AI xác minh | `GOODS`, `FAMILY`, `DEPOSIT_SERVICE`, `INVESTMENT`, `GOVERNMENT`, `ONLINE_JOB`, `OTHER` | FR-VER-01 |
| Kết luận AI | `PLAUSIBLE`, `UNCERTAIN`, `SCAM_LIKELY` | SRS 1.3, BR-37 |
| Loại kịch bản | `NONE`, `AUTHORITY_IMPERSONATION`, `ONLINE_JOB`, `INVESTMENT`, `FAKE_RELATIVE`, `DEPOSIT_RENTAL`, `FAKE_GOODS`, `LOAN_FEE`, `ROMANCE`, `OTHER_SCAM` | [API Contract mục 6](03-api-contract.md#6-mã-tín-hiệu) |
| Quan hệ với người nhận | `FAMILY`, `FRIEND`, `LANDLORD`, `SUPPLIER`, `SHOP`, `SERVICE`, `AUTHORITY`, `EMPLOYER`, `STRANGER`, `UNKNOWN` | BR-40 |
| Mã ngân hàng dùng trong danh bạ | `VCB`, `TCB`, `BIDV`, `VTB`, `ACB`, `MB`, `VPB`, `TPB` | Mục 9 |

## 5. Quy tắc tính toán từ dữ liệu

| Giá trị | Cách tính |
| --- | --- |
| **Số dư** | Tổng `amount` các giao dịch `COMPLETED` mà user là người nhận (`recipient_user_id`, gồm `GRANT`, `INCOME`) trừ tổng `amount` các giao dịch `COMPLETED` mà user là người gửi (BR-36) |
| **Kiểm tra đủ số dư** | Thực hiện trong cùng transaction database với việc chuyển `COMPLETED`, khóa theo user gửi để tránh hai giao dịch trừ tiền cùng lúc |
| **Lịch sử gửi Risk Engine** | Giao dịch `TRANSFER` đã `COMPLETED` của user gửi trong 180 ngày gần nhất |
| **Cộng dồn 24 giờ** | Tổng `amount` giao dịch `COMPLETED` cùng `sender_user_id` và `recipient_key` có `completed_at` trong 24 giờ gần nhất, cộng giao dịch đang tạo (BR-05). Risk Engine tính từ lịch sử được gửi |
| **Lượt AI đọc còn lại** | 10 trừ (số dòng `chat_checks` có `created_at` trong ngày + số dòng `verifications` có `submitted_at` trong ngày) của user, theo giờ Việt Nam (BR-08) |
| **Tạm giữ theo người nhận** | Có dòng `verifications` với `verdict = SCAM_LIKELY`, cùng user và cùng `recipient_key`, `completed_at` trong 24 giờ gần nhất → giao dịch mới tới người nhận đó có `ai_hold = true`, `ai_hold_source = CARRY_OVER` (BR-39) |
| **Bộ nhớ gửi Risk Engine** | Các dòng `context_memories` của user, mới nhất trước, tối đa 50 dòng |
| **Nhóm tuổi** | Suy ra từ `date_of_birth`; cách chia nhóm và mức mặc định của từng nhóm theo SRS BR-26 và [Risk Engine Spec mục 4.3](06-risk-engine-spec.md#43-mức-mặc-định) |
| **Người nhận Mới khi Risk Engine không phản hồi** | Backend tự xác định: không có giao dịch `COMPLETED` nào trước đó tới cùng `recipient_key` (BR-28) |

## 6. Dữ liệu gửi cho Risk Engine

Risk Engine không lưu dữ liệu; mỗi request đều kèm đủ thông tin. Schema chi tiết nằm trong [API Contract](03-api-contract.md); dưới đây là nội dung tối thiểu.

| Nhóm | Trường |
| --- | --- |
| User | Nhóm tuổi hoặc ngày sinh, số ngày kể từ `account_opened_at`, chế độ (`BASE` / `SAFE`) |
| Cài đặt | `threshold_unusual`, `threshold_guardian`, `threshold_source`, `usual_amount_answer` |
| Giao dịch đang tạo | `recipient_key`, `recipient_type`, `amount`, `note`, thời điểm |
| Lịch sử | Mảng giao dịch theo mục 5: `recipient_key`, `amount`, `completed_at`, `is_marked_scam` |
| Ngữ cảnh | Dấu hiệu từ `chat_checks` của phiên (nếu có) |
| AI xác minh (chỉ `/verify/analyze`) | Mục đích, câu chuyện và ảnh (chỉ truyền đi, không lưu, BR-34), kết quả `/score` của giao dịch, bộ nhớ đặc trưng theo mục 5 |

**Không gửi:** `holder_name`, `category`, `scenario_tag`, số điện thoại, họ tên user.

## 7. Khôi phục dữ liệu demo

- **Kích hoạt:** chỉ bằng nút "Khôi phục dữ liệu demo" trong Developer Console, yêu cầu mã quản trị của đội. Không tự chạy theo lịch (FR-CON-03).
- **Phạm vi:** khôi phục toàn bộ cùng lúc, không theo từng tài khoản:
    1. Xóa mọi dữ liệu `is_seed = false` có liên quan đến ít nhất một persona: giao dịch (persona là người gửi hoặc người nhận), phiên, đánh giá, kết quả đoạn chat, AI xác minh, bộ nhớ đặc trưng, yêu cầu xác nhận, yêu cầu giảm bảo vệ, quan hệ người thân mới, thông báo.
    2. Trả `protection_settings`, `guardian_links`, `threshold_history`, `context_memories` của persona về dữ liệu seed.
    3. Nạp lại lịch sử giao dịch seed từ file `data/seed/moguard-seed.json` (định dạng ở `data/seed-schema.md`): mỗi giao dịch có `offsetSeconds` (số giây tính lùi từ lúc nạp), backend lấy giờ hiện tại trừ giá trị này để ra `completed_at`. Backend không cần chạy Python hay gọi Risk Engine khi khôi phục (DEC-32). Backend đặt `thresholds_recalculated_at` = giờ nạp, để tác vụ tính lại ngưỡng hằng tháng (BR-24) không chạy ngay sau khi nạp. Giao dịch seed có `final_decision = null` vì chưa từng được đánh giá.
    4. Ghi `audit_logs` hành động `DEMO_RESET`.
- **Tài khoản giám khảo tự đăng ký** không bị xóa; giao dịch của họ với persona bị xóa nên số dư hai bên tự khớp nhờ nguyên tắc 1.
- Toàn bộ thao tác chạy trong một transaction database: lỗi giữa chừng thì không thay đổi gì.

## 8. Persona

Tên, số điện thoại và số tài khoản đều là giả (BR-31). Mọi persona dùng chung PIN **111111**. Lịch sử giao dịch dài **6 tháng**, tính lùi từ thời điểm seed.

### 8.1 Tổng quan

| Mã | Họ tên | Tuổi | Số điện thoại | Mở tài khoản | Chế độ | Người thân | Là người thân của |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `LAN` | Nguyễn Thị Lan | 62 | 0900000001 | 3 năm trước | An toàn, chờ 1 giờ | Khang (Con trai), Hoa (Con gái) | – |
| `KHANG` | Trần Minh Khang | 36 | 0900000002 | 5 năm trước | Lớp nền | – | Lan |
| `HOA` | Trần Thu Hoa | 33 | 0900000003 | 4 năm trước | Lớp nền | – | Lan, An |
| `BAO` | Lê Quốc Bảo | 20 | 0900000004 | 1 năm trước | An toàn, chờ 1 giờ | Thu (Mẹ) | Thu |
| `THU` | Phạm Thị Thu | 48 | 0900000005 | 4 năm trước | An toàn, chờ 1 giờ | Bảo (Con trai) | Bảo |
| `AN` | Đỗ Minh An | 21 | 0900000006 | 2 năm trước | An toàn, chờ 1 giờ | Hoa (Chị họ) | – |
| `TU` | Võ Thanh Tú | 27 | 0900000007 | 3 năm trước | Lớp nền | – | – |

Ngày sinh được tính để đúng tuổi trên tại thời điểm seed. Ngưỡng ban đầu của persona do script `data/` tính sẵn bằng chính hàm tính ngưỡng của Risk Engine và ghi trong file seed (`threshold_source = AI`); backend chỉ đọc, không gọi engine khi nạp ([Risk Engine Spec mục 4.5](06-risk-engine-spec.md#45-ngưỡng-ban-đầu-của-persona-và-vòng-cập-nhật-theo-thói-quen), DEC-32).

THU bật chế độ an toàn với người thân là Bảo để demo cá nhân hóa (kịch bản 8); Thu và Bảo là người thân của nhau (BR-18).

**Bộ nhớ đặc trưng seed** (`context_memories`, `is_seed = true`), ghi trong file seed cùng lịch sử giao dịch:

| Persona | Người nhận | `purpose` | `relation` | `is_recurring` |
| --- | --- | --- | --- | --- |
| LAN | Ví KHANG | `FAMILY` | `FAMILY` | true |
| THU | 2 tài khoản `SUPPLIER` quen | `GOODS` | `SUPPLIER` | true |
| AN | Tài khoản `LANDLORD` hiện tại | `DEPOSIT_SERVICE` | `LANDLORD` | true |
| BAO | Tài khoản `LANDLORD` (tiền trọ) | `DEPOSIT_SERVICE` | `LANDLORD` | true |

Mọi dòng có `scenario_type = NONE`. Bảo không có đặc trưng nào về nhập hàng; đây là khác biệt mà kịch bản 8 dựa vào.

### 8.2 Lịch sử giao dịch theo persona

**Nguồn lịch sử (DEC-58).** Lịch sử của mỗi persona dựng từ một khách hàng thật của bộ dữ liệu BankSim (Kaggle `ealaxi/banksim1`, tác giả Edgar Lopez-Rojas, giấy phép CC BY-NC-SA 4.0), cộng phần phủ cho các khoản cố định. Script `data/scripts/build_seed.py` sinh file `data/seed/moguard-seed.json` với seed ngẫu nhiên cố định; không commit file BankSim gốc (`data/raw/` được ignore). File seed là dữ liệu phái sinh, dùng cùng giấy phép (`data/README.md`).

| Phần lịch sử | Lấy từ đâu |
| --- | --- |
| Dòng mua sắm, ăn uống, đi chợ (`SHOP`) của LAN, KHANG, HOA, BAO, AN | BankSim, lấy mẫu con theo nhịp khách hàng gốc (giữ thứ tự, khoảng cách tương đối, tỉ lệ lặp, hình dạng phân phối số tiền), giảm số giao dịch xuống tần suất ở bảng dưới. Merchant của khách hàng nguồn xếp theo số lần xuất hiện → các tài khoản trong 12 tài khoản `SHOP` dùng chung của danh bạ, nên số tài khoản `SHOP` mỗi persona đi theo số merchant thật của khách hàng nguồn (bảng dưới). THU không có dòng này |
| Dòng nhập hàng (`SUPPLIER`) của TU | BankSim của khách hàng nguồn của TU: 10 tài khoản nhập hàng, trong đó 9 xuất hiện lần đầu sau ngày 30 là nhà cung cấp mới (diễn giải lại dữ liệu); thêm 2 tài khoản phí vận chuyển |
| Tiền điện, nước, tiền nhà, chuyển ví cho người thân, nhập hàng của THU, góp tiền bạn bè, tiền vào | Phần phủ theo các bảng dưới, vì BankSim không có loại giao dịch này |

Số tiền phần BankSim = (số tiền / trung vị của khách hàng gốc) × trung vị neo ở bảng dưới, làm tròn nghìn đồng; dòng có số tiền bằng 0 trong BankSim bị bỏ. Dòng nào ghi một khoảng tiền (ví dụ 100.000đ – 400.000đ) thì trung vị neo là điểm giữa khoảng. Khách hàng nguồn: LAN `C1898673978`, KHANG `C2056015074`, HOA `C947315968`, BAO `C1761368684`, AN `C718589253`, TU `C115986226`, chọn theo nhóm tuổi và kiểu chi tiêu; nghĩa của mã tuổi lấy theo Bảng 2 của bài báo gốc (`data/README.md`). Các khoản phủ cố định (lương, tiền nhà, điện nước, chuyển cho người thân) dùng đúng số tiền ở bảng, không dao động, ngày lệch ±2 ngày. Mỗi giao dịch lùi một số ngày nguyên so với lúc nạp, cộng thêm tối đa 2 giờ, nên giờ trong ngày của lịch sử gần với giờ nạp. Mỗi persona có thêm một dòng `INCOME` "số dư đầu kỳ" ở mốc 180 ngày để số dư cuối không dưới 200.000.000đ (đủ cho kịch bản demo chạy nhiều lần); dòng `INCOME` không nằm trong lịch sử gửi Risk Engine nên không ảnh hưởng ngưỡng.

Mức tiền trong các bảng dưới là **trung vị neo** theo bối cảnh Việt Nam.

<details>
<summary><b>LAN – Nguyễn Thị Lan (hưu trí, giao dịch ít và đều)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: lương hưu (`INCOME`) | Bên ngoài | Ngày 5 hằng tháng | 6.500.000đ |
| Chuyển cho con trai | Ví KHANG | Ngày 10 hằng tháng | 3.000.000đ |
| Tiền điện | Danh bạ: điện lực (`UTILITY`) | Hằng tháng | 600.000đ |
| Tiền nước | Danh bạ: cấp nước (`UTILITY`) | Hằng tháng | 200.000đ |
| Đi chợ, tạp hóa | 6 tài khoản `SHOP` | 4–6 lần/tháng | 100.000đ – 400.000đ |
| Mừng cháu | Ví HOA | 2 lần trong 6 tháng | 1.000.000đ |

</details>

<details>
<summary><b>KHANG – Trần Minh Khang (nhân viên văn phòng)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: lương | Bên ngoài | Ngày 1 hằng tháng | 25.000.000đ |
| Tiền nhà | 1 tài khoản `LANDLORD` | Hằng tháng | 7.000.000đ |
| Mua sắm, ăn uống | 12 tài khoản `SHOP` | 8–12 lần/tháng | 100.000đ – 1.500.000đ |
| Chuyển bạn bè | 3 tài khoản `INDIVIDUAL` | 2–3 lần/tháng | 200.000đ – 2.000.000đ |

</details>

<details>
<summary><b>HOA – Trần Thu Hoa (giáo viên)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: lương | Bên ngoài | Ngày 5 hằng tháng | 18.000.000đ |
| Mua sắm, ăn uống | 8 tài khoản `SHOP` | 6–10 lần/tháng | 100.000đ – 1.000.000đ |
| Tiền điện | Danh bạ: điện lực | Hằng tháng | 900.000đ |
| Gửi mẹ | Ví LAN | 2 lần trong 6 tháng | 2.000.000đ |

</details>

<details>
<summary><b>BAO – Lê Quốc Bảo (sinh viên, số tiền nhỏ)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: mẹ gửi | Ví THU → BAO (nằm trong lịch sử của THU) | Ngày 1 hằng tháng | 4.000.000đ |
| Tiền trọ | 1 tài khoản `LANDLORD` | Hằng tháng | 2.500.000đ |
| Ăn uống | 12 tài khoản `SHOP` | 10–15 lần/tháng | 30.000đ – 150.000đ |
| Góp tiền bạn bè | 3 tài khoản `INDIVIDUAL` | 1–2 lần/tháng | 50.000đ – 300.000đ |

</details>

<details>
<summary><b>THU – Phạm Thị Thu (buôn bán nhỏ)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: doanh thu | Bên ngoài | 4 lần/tháng | 3.000.000đ – 6.000.000đ |
| Gửi con | Ví BAO | Ngày 1 hằng tháng | 4.000.000đ |
| Nhập hàng | 2 tài khoản `SUPPLIER` | 3–4 lần/tháng | 2.000.000đ – 5.000.000đ |

</details>

<details>
<summary><b>AN – Đỗ Minh An (sinh viên năm cuối, làm thêm)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: lương làm thêm | Bên ngoài | Ngày 10 hằng tháng | 7.000.000đ |
| Tiền phòng hiện tại | 1 tài khoản `LANDLORD` | Hằng tháng | 3.000.000đ |
| Ăn uống, mua sắm | 10 tài khoản `SHOP` | 8–12 lần/tháng | 50.000đ – 500.000đ |

</details>

<details>
<summary><b>TU – Võ Thanh Tú (bán hàng online, hay chuyển cho người nhận mới)</b></summary>

| Mẫu | Người nhận / nguồn | Tần suất | Số tiền |
| --- | --- | --- | --- |
| Tiền vào: khách thanh toán | Bên ngoài | 15–25 lần/tháng | 200.000đ – 3.000.000đ |
| Nhập hàng | 10 tài khoản `SUPPLIER`, 9 tài khoản xuất hiện lần đầu sau ngày 30 (khoảng 1–2 nhà cung cấp mới mỗi tháng) | 6–10 lần/tháng | 2.000.000đ – 15.000.000đ |
| Phí vận chuyển | 2 tài khoản `SUPPLIER` | 4 lần/tháng | 500.000đ – 1.500.000đ |

</details>

### 8.3 Kịch bản demo gắn với dữ liệu

| # | Persona | Thao tác | Người nhận | Kết quả mong đợi |
| --- | --- | --- | --- | --- |
| 1 | LAN | Chuyển 3.000.000đ | Ví KHANG (Quen thuộc) | `ALLOW` |
| 2 | LAN | Chuyển 30.000.000đ | Ví KHANG (Quen thuộc) | `WARN`, không hỏi người thân |
| 3 | LAN | Chuyển số tiền vùng ≥ G (ví dụ 50.000.000đ), nội dung "nop tien tam giu"; kể có người tự xưng công an bảo chuyển vào tài khoản tạm giữ | `SCAM-POLICE` (Mới) | `GUARDIAN_REQUIRED` → kể chuyện → `SCAM_LIKELY`, tạm giữ → Khang hoặc Hoa từ chối → hủy. Không ai phản hồi → chỉ gửi lại hoặc hủy |
| 4 | BAO | Chuyển số tiền vùng U – G, chọn "Việc làm online"; kể phải nạp tiền trước để nhận nhiệm vụ | `SCAM-JOB` (Mới) | `AI_VERIFY` → `SCAM_LIKELY` → `GUARDIAN_REQUIRED` + tạm giữ → hỏi Thu |
| 5 | AN | Chuyển số tiền vùng U – G, chọn "Đặt cọc / dịch vụ"; kể đã xem phòng, có hợp đồng | `LANDLORD-NEW` (Mới) | `AI_VERIFY` → `PLAUSIBLE` → `WARN`, An tự quyết |
| 6 | TU | Chuyển số tiền vùng dưới U cho nhà cung cấp lần đầu | `SUPPLIER-NEW` (Mới) | `ALLOW` nhờ baseline cá nhân (lớp nền) |
| 7 | TU | Gửi ảnh đoạn chat lừa đảo rồi chuyển số tiền vùng dưới U | `SCAM-INVEST` (Mới) | Cảnh báo đỏ (`WARN`), user tự quyết (lớp nền) |
| 8 | THU, rồi BAO | Mỗi người chuyển số tiền vùng U – G của chính mình, chọn "Trả tiền hàng", kể cùng một câu chuyện: chuyển tiền nhập hàng cho nhà cung cấp mới quen qua mạng | `SUPPLIER-NEW2` (Mới với cả hai) | THU: `PLAUSIBLE` → `WARN` nhờ bộ nhớ nhập hàng. BAO: `UNCERTAIN` hoặc `SCAM_LIKELY` → hỏi Thu. Cùng câu chuyện, khác hồ sơ, khác kết luận |

U = ngưỡng bất thường, G = ngưỡng người thân của persona đó. Số tiền cụ thể **tính khi chạy theo [Test Plan mục 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản)** từ ngưỡng thật trong file seed, cách biên ít nhất 20% (DEC-35); kịch bản 1, 2 giữ số tiền ví dụ vì so với ngưỡng riêng của người nhận Quen thuộc. Câu chuyện mẫu đầy đủ của kịch bản 3, 4, 5, 8 nằm trong [Test Plan mục 5.1](07-test-plan.md#51-kịch-bản-demo-demo--p0). Ảnh đoạn chat mẫu cho kịch bản 7 do đội tự dựng từ kịch bản lừa đảo công khai, không dùng ảnh chụp thật của người khác.

Kịch bản 5 và THU ở kịch bản 8 chỉ ra `WARN` khi không có tín hiệu phụ (BR-06): demo vào giờ bình thường, không chuyển liên tiếp.

## 9. Danh bạ ngân hàng giả lập

**Quy tắc chung:**

- 45 tài khoản (trong giới hạn 30–50 của BR-30), dùng các mã ngân hàng ở mục 4.
- Số tài khoản gồm 12 chữ số, luôn bắt đầu bằng `9999`, để khó trùng tài khoản thật và dễ nhận ra là dữ liệu demo (BR-31).
- Tên chủ tài khoản viết hoa không dấu; tên doanh nghiệp là tên bịa, không trùng doanh nghiệp có thật.
- Phân bổ: 2 `UTILITY`, 5 `LANDLORD` (gồm `LANDLORD-NEW`), 12 `SHOP` (dùng chung giữa các persona), 16 `SUPPLIER` (gồm `SUPPLIER-NEW`, `SUPPLIER-NEW2`), 10 `INDIVIDUAL` (gồm 4 tài khoản lừa đảo). Số liệu theo file seed hiện tại.
- **Mã QR** mã hóa chuỗi: `GQR|1|B|<bank_code>|<account_number>|<amount>|<note>` cho tài khoản ngân hàng, `GQR|1|W|<phone>|<amount>|<note>` cho ví; `amount` và `note` có thể để trống (FR-ACC-06).

**Tài khoản dùng trong kịch bản demo** (các tài khoản còn lại do script sinh theo quy tắc trên):

| `scenario_tag` | Ngân hàng | Số tài khoản | Tên chủ tài khoản | `category` | Dùng cho |
| --- | --- | --- | --- | --- | --- |
| `SCAM-POLICE` | VCB | 999901236789 | TRAN VAN BINH | `INDIVIDUAL` | Kịch bản 3: giả công an |
| `SCAM-JOB` | TCB | 999902458812 | NGUYEN THI MAI | `INDIVIDUAL` | Kịch bản 4: việc làm online |
| `SCAM-INVEST` | MB | 999903771045 | LE HOANG PHUC | `INDIVIDUAL` | Kịch bản 7: đầu tư |
| `SCAM-SHIPPER` | ACB | 999904120397 | PHAM VAN TOAN | `INDIVIDUAL` | Dự phòng: giả shipper |
| `LANDLORD-NEW` | BIDV | 999905634218 | HOANG THI NGOC | `LANDLORD` | Kịch bản 5: đặt cọc phòng |
| `SUPPLIER-NEW` | VPB | 999906987150 | CONG TY TNHH THOI TRANG SAO MOC | `SUPPLIER` | Kịch bản 6: nhà cung cấp mới |
| `SUPPLIER-NEW2` | TPB | 999908451326 | CONG TY TNHH VAI SOI AN PHAT | `SUPPLIER` | Kịch bản 8: cùng câu chuyện, khác hồ sơ |
| `UTILITY-POWER` | VTB | 999907000111 | CONG TY DIEN LUC DEMO | `UTILITY` | Tiền điện của LAN, HOA |
| `UTILITY-WATER` | VTB | 999907000222 | CONG TY CAP NUOC DEMO | `UTILITY` | Tiền nước của LAN |

Các tài khoản trong kịch bản demo **không được xuất hiện** trong lịch sử seed của persona liên quan, để luôn là người nhận Mới. `SUPPLIER-NEW2` không có trong lịch sử của cả THU và BAO.

## 10. Vấn đề mở

| Mã | Nội dung | Chốt ở đâu |
| --- | --- | --- |
| DM-OPEN-01 | Số tiền chính xác của kịch bản 4, 5, 6 sau khi có ngưỡng thật | Đã chốt: bảng số tiền ở Test Plan mục 4 (DEC-61). Trước đó: chốt cách chọn theo vùng (DEC-35); điền số demo sau khi có ngưỡng thật |
| DM-OPEN-02 | Cách chia nhóm tuổi và mức mặc định từng nhóm (OPEN-03 của SRS) | Đã chốt: SRS BR-26 |
| DM-OPEN-03 | Schema JSON chi tiết của `signals`, `scam_signals`, `payload` | API Contract |
