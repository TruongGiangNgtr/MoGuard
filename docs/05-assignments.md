# 05 · Giao việc và mốc bàn giao

> Phiên bản 1.1 · 01/12/2026 (việc mới cho AI xác minh bằng câu chuyện, tạm giữ, bộ nhớ đặc trưng theo SRS 1.5) · Bản 1.0: 29/11/2026 · Dựa trên [01 · SRS](01-srs.md), [02 · Data Model & Persona](02-data-model-persona.md), [03 · API Contract](03-api-contract.md). Tài liệu này nói **mỗi vai trò cần làm gì, bàn giao gì, cho ai, trước mốc nào và thế nào là xong**. Cách làm cụ thể và thứ tự làm do từng người tự quyết.

## 1. Vai trò

| Vai trò | Người | Phụ trách chính |
| --- | --- | --- |
| **Risk Engine** | Triển | Phân tích hành vi, LLM, dữ liệu giả lập, tập test, số đo đánh giá; chủ trì kiểm thử tích hợp |
| **Backend** | Thành viên Backend | API `/v1`, database, ví giả lập, luồng người thân, tác vụ nền, **toàn bộ hosting** |
| **Frontend** | Thành viên Frontend | Giao diện ví, màn hình người thân, Developer Console, **slide, video demo, hướng dẫn 1 trang** |

Tài liệu trong `docs/` do Triển cập nhật (cùng AI viết tài liệu). Thành viên khác thấy cần đổi tài liệu thì báo Triển, không tự sửa `docs/`.

## 2. Mốc hạn chung

| Mốc | Hạn | Thế nào là đạt |
| --- | --- | --- |
| **M0 · Hợp đồng** | Đã xong (29/11) | SRS, Data Model, API Contract đã chốt. Ba người code song song theo hợp đồng |
| **M1 · Khung chạy được** | **23:59 ngày 30/11** | Cả 3 service và database đã deploy, gọi được nhau; persona đã nạp vào database; đăng nhập persona và mở được màn hình chuyển tiền |
| **M2 · Demo hoàn chỉnh** | **23:59 ngày 01/12** | 8 kịch bản demo ([Data Model 8.3](02-data-model-persona.md#83-kịch-bản-demo-gắn-với-dữ-liệu)) chạy được trên bản đã deploy. **Sau mốc này không thêm tính năng** |
| **M3 · Kiểm thử và sửa lỗi** | **Ngày 02/12** | Triển chạy toàn bộ kịch bản, ghi lỗi; lỗi chặn demo được sửa hết |
| **M4 · Nộp bài** | **Trước 18:00 ngày 03/12** | Đủ 4 thành phần bài nộp; chừa khoảng 6 giờ phòng sự cố so với hạn 23:59 |

Không chia việc theo ngày: mỗi người tự sắp xếp, miễn đạt đầu ra của mình trước mốc.

## 3. Risk Engine – Triển

**Yêu cầu:** xây Risk Engine (Python, FastAPI) theo [API Contract mục 5](03-api-contract.md#5-api-nội-bộ-risk-engine) và các luật trong SRS; chuẩn bị dữ liệu giả lập và bằng chứng đánh giá.

| Đầu ra | Mốc | Tiêu chí nghiệm thu |
| --- | --- | --- |
| Script sinh dữ liệu trong `data/`: persona, lịch sử 6 tháng, danh bạ ngân hàng giả lập | M1 | Đúng [Data Model mục 8–9](02-data-model-persona.md#8-persona); chạy lại ra cùng dữ liệu (seed cố định); không có dữ liệu người thật (BR-31) |
| `GET /internal/v1/health`, `POST /internal/v1/score`, `POST /internal/v1/thresholds/suggest` | M1 (bản đầu), M2 (đủ luật) | Đúng schema; trả về trong 0,5 giây; ma trận quyết định đúng SRS mục 5; `mode = BASE` chỉ trả `ALLOW`/`WARN` |
| `POST /internal/v1/chat/analyze` | M2 | Trả tín hiệu kèm câu trích; dưới 15 giây; không lưu, không log ảnh |
| `POST /internal/v1/verify/prompts`, `POST /internal/v1/verify/analyze` | M2 | Câu hỏi gợi ý theo mục đích; LLM đọc câu chuyện cùng hồ sơ hành vi, trả kết luận, tóm tắt, đặc trưng; áp kết luận đúng [Spec 6.4](06-risk-engine-spec.md#64-áp-kết-luận-ai-br-37); dưới 15 giây; không lưu, không log câu chuyện |
| Bộ nhớ đặc trưng seed (THU, LAN, AN, BAO) và tài khoản `SUPPLIER-NEW2` trong `data/` | M2 | Đúng [Data Model 8.1, 9](02-data-model-persona.md#81-tổng-quan) |
| Hướng dẫn kết nối LLM và đặt hạn mức cho người giữ tài khoản | Ngay | [Spec 10.1](06-risk-engine-spec.md#101-kết-nối-llm-và-đặt-hạn-mức) |
| Tập test khoảng 150 kịch bản có nhãn và khoảng 60 câu chuyện có nhãn, file kết quả, `GET /internal/v1/evaluation` | M2 | Tập test tách riêng khỏi dữ liệu viết luật; có recall, precision, tỉ lệ làm phiền, confusion matrix, `aiVerdict` có và không có hồ sơ |
| Hướng dẫn deploy engine cho Backend: lệnh chạy (hoặc Dockerfile), danh sách biến môi trường, `.env.example` | M1 | Backend deploy được mà không cần hỏi thêm |
| Chủ trì kiểm thử tích hợp (mục 7) | M3 | Checklist kịch bản chạy xong, lỗi được ghi vào GitHub Issues |
| Nội dung slide phần AI và số đo; phần README của engine | M4 | Gửi Frontend trước sáng 03/12 |

**Tham số còn mở** (SRS OPEN-01 đến OPEN-03): Triển chốt khi viết Risk Engine Spec, dựa trên dữ liệu persona và tập test.

## 4. Backend

**Yêu cầu:** xây backend `ASP.NET Core` và ví giả lập theo [API Contract mục 1–4](03-api-contract.md) và [Data Model](02-data-model-persona.md); quản lý toàn bộ hosting.

| Đầu ra | Mốc | Tiêu chí nghiệm thu |
| --- | --- | --- |
| Database PostgreSQL đúng 15 bảng của Data Model (migration), nạp dữ liệu từ `data/` | M1 | Đăng nhập được 7 persona bằng PIN 111111; số dư tính từ giao dịch (BR-36) |
| Migration bổ sung: bảng `context_memories`, cột mới của `verifications`, `transactions.ai_hold`, `guardian_requests.ai_summary_snapshot`, `notifications.variant`; THU bật chế độ an toàn với người thân BAO trong seed | M2 | Đúng [Data Model mục 3](02-data-model-persona.md#3-bảng-dữ-liệu) |
| Hosting cho **backend, Risk Engine, frontend, database**; quản lý biến môi trường và khóa bí mật | M1 | Cả 3 service có URL công khai, không "ngủ"; khóa không nằm trong repo. **Báo nhóm chi phí trước khi trả bất kỳ khoản nào** |
| Nhóm endpoint tài khoản, người nhận, QR, phiên chuyển tiền, preview, submit, confirm, cancel | M1 (bản đầu), M2 | Đúng schema và mã lỗi; `Idempotency-Key` chống trừ tiền hai lần |
| Gọi Risk Engine với `X-Internal-Key`, timeout và fallback theo API Contract mục 1.2 và BR-28 | M2 | Tắt engine thì vẫn trả `WARN` (hoặc `GUARDIAN_REQUIRED` theo BR-28), không treo |
| Kiểm tra đoạn chat (multipart, chạy nền, xóa ảnh sau xử lý) | M2 | Đúng BR-08, BR-09, BR-34 |
| AI xác minh bằng câu chuyện (`verification/start`, `verification/story`, kết luận dự phòng BR-38), tạm giữ (`AI_HOLD_ACTIVE`, tạm giữ theo người nhận BR-39), ghi bộ nhớ đặc trưng (BR-40); người thân (mời, chấp nhận, duyệt, từ chối, rời), yêu cầu giảm bảo vệ | M2 | Đúng state machine SRS mục 6 và [API Contract 3.6 – 3.8](03-api-contract.md#37-ai-xác-minh); TC-VER-01 – 16 |
| Tác vụ nền (API Contract mục 4) và `DEMO_MODE` (khoảng chờ 60 giây, nhắc ở giây 30) | M2 | Kịch bản 3 chạy hết luồng trong khoảng 1 phút |
| Thông báo trong app: dựng `title`/`body` từ 18 mẫu và các biến thể | M2 | Đúng nội dung mẫu ([Tổng quan mục 10](00-overview.md#10-thông-báo)); đến trong 5 giây với polling 3 giây |
| `GET /v1/config`, `GET /v1/console/evaluation`, `POST /v1/admin/demo-reset` | M2 | Khôi phục dữ liệu đúng [Data Model mục 7](02-data-model-persona.md#7-khôi-phục-dữ-liệu-demo) |
| Swagger tại `/swagger`; phần README của backend | M4 | Giám khảo mở Swagger thử được |
| Giữ cả 3 service chạy ổn định đến hết 11/12/2026 | Sau M4 | Kiểm tra định kỳ; không sửa code sau hạn nộp |

## 5. Frontend

**Yêu cầu:** xây giao diện web (React + TypeScript + Vite) theo các FR của SRS, gọi API `/v1`; làm slide, video demo và hướng dẫn 1 trang.

| Đầu ra | Mốc | Tiêu chí nghiệm thu |
| --- | --- | --- |
| Đăng ký, đăng nhập, trang chủ (số dư, lịch sử), hộp thông báo (polling 3 giây) | M1 (đăng nhập), M2 | FR-ACC-01 – 03, FR-NOTI-01 – 03 |
| Màn hình chuyển tiền: chọn ngân hàng/ví, tra tên, quét QR (đọc ảnh ra chuỗi), ô số tiền với kết quả xem trước, nút Chuyển, nhập PIN | M1 (khung), M2 | FR-ACC-04 – 08, FR-TRF-01 – 07; debounce 500 ms |
| Bottom sheet kiểm tra đoạn chat (1–3 ảnh hoặc chữ, đồng ý, hiển thị tín hiệu) | M2 | FR-CHAT-01 – 07; không chặn thao tác; chờ tối đa 8 giây khi bấm Chuyển |
| Bottom sheet "Kể cho MoGuard nghe": chọn mục đích, câu hỏi gợi ý, ô kể chuyện (gợi ý bấm micro bàn phím), thêm ảnh, đồng ý, popup "đã kể xong"; màn hình kết quả mẫu 18 (3 biến thể) | M2 | FR-VER-01 – 10, FR-TRF-08 |
| Màn hình chờ người thân (người được gửi, đồng hồ, mốc muộn nhất, Hủy), màn hình hết khoảng chờ: tự xác nhận (tick cam kết + PIN) hoặc gửi lại yêu cầu (FR-GRD-16); biến thể tạm giữ chỉ có gửi lại và hủy | M2 | FR-GRD-06, FR-GRD-10, FR-GRD-17; tự cập nhật mỗi 3 giây |
| Màn hình người thân: lời mời, danh sách, xem và duyệt/từ chối yêu cầu (có tóm tắt AI, biến thể tạm giữ màu đỏ) | M2 | FR-GRD-01 – 05, FR-GRD-15 |
| Cài đặt bảo vệ: bật chế độ (ngưỡng đề xuất từ thói quen, câu hỏi tùy chọn, khoảng chờ, màn hình đồng ý có tick), đổi cài đặt, yêu cầu giảm bảo vệ | M2 | FR-SAFE-01 – 06, FR-CHG-01 – 04, BR-41 |
| Developer Console: link Swagger, trang đánh giá, nút khôi phục dữ liệu (nhập mã quản trị) | M2 | FR-CON-01 – 03 |
| Slide PDF tối đa 10 trang | Bản nháp M3, bản cuối M4 | Nội dung AI và số đo lấy từ Triển |
| Video MP4 tối đa 3 phút, quay sản phẩm chạy thật | M4 | Quay trên bản đã deploy |
| Hướng dẫn sử dụng PDF tối đa 1 trang A4 | M4 | Link ví, link console, tài khoản persona, PIN 111111, danh sách tài khoản test, ghi chú `DEMO_MODE` |
| Phần README của frontend | M4 | |

**Ràng buộc giao diện:** mọi con số lấy từ `GET /v1/config`, không hard-code; tên, màu, giao diện không giống MoMo (NFR-10); dùng tốt trên điện thoại (NFR-09).

## 6. Làm song song và bàn giao

Ba phần làm song song được nhờ API Contract: bên nào chưa có phần phụ thuộc thì dùng dữ liệu giả (mock) theo ví dụ JSON trong hợp đồng.

| Bàn giao | Từ | Cho | Mốc | Trong lúc chờ |
| --- | --- | --- | --- | --- |
| Dữ liệu `data/` (persona, danh bạ ngân hàng) | Triển | Backend | M1 | Backend tự tạo vài user mẫu để thử |
| Hướng dẫn deploy và biến môi trường của engine | Triển | Backend | M1 | – |
| Risk Engine chạy được trên URL nội bộ | Triển (code), Backend (deploy) | Backend | M1 | Backend dùng engine giả trả kết quả cố định theo ví dụ API Contract 5.1 |
| API `/v1` chạy được trên URL công khai | Backend | Frontend | M1 | Frontend mock theo ví dụ JSON API Contract mục 3 |
| File kết quả đánh giá tập test | Triển | Frontend (console, slide) | M2 | Frontend dùng ví dụ API Contract 5.6 |
| Nội dung slide phần AI, số đo, danh sách tài khoản test | Triển, Backend | Frontend | Sáng 03/12 | – |

## 7. Kiểm thử tích hợp (M3)

- **Triển chủ trì:** chạy 8 kịch bản demo và các luồng biên (từ chối, hết khoảng chờ, tự xác nhận, giảm bảo vệ, khôi phục dữ liệu) trên bản đã deploy, bằng trình duyệt ẩn danh và điện thoại.
- **Ghi lỗi** vào GitHub Issues của repo, gắn nhãn `backend`, `frontend` hoặc `engine`; ghi rõ bước tái hiện và kết quả mong đợi.
- **Ai phụ trách phần nào sửa phần đó.** Lỗi chặn kịch bản demo sửa trước; lỗi giao diện nhỏ sửa sau.
- Chi tiết kịch bản, bước thao tác và kết quả mong đợi nằm trong [Test Plan](07-test-plan.md).

## 8. Quy tắc làm việc chung

| Việc | Quy tắc |
| --- | --- |
| Nhánh git | Mỗi người làm trên nhánh riêng theo phần: `backend/<việc>`, `web/<việc>`, `engine/<việc>` |
| Đưa vào `main` | Qua pull request; người phụ trách phần đó tự kiểm tra rồi merge. Không force push `main` |
| Commit | Message tiếng Anh, ngắn, mô tả rõ thay đổi |
| Khóa bí mật | Chỉ nằm trong biến môi trường và nền tảng hosting; repo chỉ có `.env.example` |
| Đổi hợp đồng | Thấy cần đổi API, luật hay dữ liệu: báo Triển trước, chờ tài liệu cập nhật rồi mới đổi code |
| Repo | Giữ **private** đến sau 11/12/2026 (thể lệ Điều 28.6) |
| Chi phí | Mọi khoản trả tiền (hosting, LLM) báo nhóm trước khi trả |
