# 08 · Decision Log

> Phiên bản 1.0 · 30/11/2026 · Ghi lại các quyết định đã chốt, lý do và phương án đã loại, để cả nhóm và giám khảo hiểu vì sao sản phẩm như hiện tại. Luật và con số vẫn chỉ định nghĩa trong [SRS mục 4](01-srs.md#4-luật-nghiệp-vụ); ở đây chỉ ghi quyết định và tham chiếu. Ngày ở các dòng DEC-01 – DEC-19 ghi lại theo lịch sử thảo luận, có thể lệch một ngày.

**Cách ghi:** mỗi quyết định một dòng mới, không sửa dòng cũ. Đổi một quyết định thì thêm dòng mới ghi "Thay thế DEC-xx" và đánh dấu dòng cũ là `Đã thay thế`. Thay đổi luật phải sửa SRS trước, rồi ghi vào đây trong cùng pull request.

## 1. Sản phẩm và phạm vi

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-01 | 26/11 | Làm lớp phanh ngay trước khi tiền rời ví, cho user cuối, dạng API mà ví hoặc ngân hàng cắm vào được | Phần lớn vụ lừa đảo kết thúc bằng một lệnh chuyển tiền; ví thật không cho bên ngoài gắn API nên đội tự dựng ví giả lập | Web tra cứu số tài khoản/QR riêng; sản phẩm thiên về giáo dục | [Tổng quan 2](00-overview.md#2-vấn-đề-insight-và-định-vị) |
| DEC-02 | 27/11 | Hai chế độ: lớp nền (chỉ `ALLOW`/`WARN`) cho mọi user và chế độ an toàn tự bật (đủ 4 trạng thái) | User luôn là người quyết định; chỉ chặn chặt khi chính user đã chọn lúc tỉnh táo (pre-commitment) | Trạng thái `CHALLENGE`, `HOLD` riêng | BR-01 |
| DEC-03 | 27/11 | Nhận diện người nhận bằng số tài khoản hoặc số điện thoại, không bằng tên; ngưỡng xét theo từng người nhận | Chuyển 30 triệu cho con khác chuyển 30 triệu cho tài khoản lạ | Một ngưỡng chung; tín hiệu trùng tên người nhận | BR-02, BR-23 |
| DEC-04 | 27/11 | AI xác minh chỉ có trong chế độ an toàn, hạ được tối đa một bậc | Tránh hỏi han user lớp nền; tránh để câu trả lời của user tự gỡ được mức cao nhất | AI xác minh ở mọi chế độ | BR-06 |
| DEC-05 | 27/11 | Nút "Nhờ AI kiểm tra đoạn chat" có ở mọi chế độ, mọi bước, hoàn toàn tùy chọn; kết quả chỉ giữ hoặc nâng mức | User cần được hỏi bất cứ lúc nào; không để đoạn chat "sạch" hạ mức rủi ro | Trang "Hỏi trước khi chuyển" riêng | BR-07, BR-08 |
| DEC-06 | 27/11 | Người thân duyệt trong app; SMS cho người thân không dùng app là định hướng sau | Không có hạ tầng SMS thật trong thời gian thi | OTP gửi người thân | [Tổng quan 15](00-overview.md#15-định-hướng-phát-triển) |
| DEC-07 | 27/11 | Ngưỡng tự tính lại hằng tháng, tăng tối đa 20%, giảm không giới hạn | Chặn kẻ gian nâng ngưỡng dần (luộc ếch) dù rủi ro thấp | Khóa ngưỡng cố định | BR-24 |
| DEC-08 | 27/11 | Giảm bảo vệ cần người thân đồng ý hoặc 48 giờ không ai phản hồi; tăng bảo vệ có hiệu lực ngay | Lúc bị dụ, user không tự tắt được lớp bảo vệ ngay | Cho tắt ngay | BR-19, BR-22 |
| DEC-09 | 28/11 | Bỏ giới hạn 7 ngày cho người thân mới | Làm trải nghiệm thiết lập nặng nề, demo khó | Giữ giới hạn 7 ngày | [Tổng quan 16](00-overview.md#16-nguyên-tắc-rủi-ro-và-câu-hỏi-mở) |
| DEC-10 | 28/11 | Người thân từ chối liên tục khiến user không giảm được bảo vệ: **chấp nhận rủi ro**, không thêm cơ chế vượt quyền | Người thân do chính user chọn và phải chấp nhận lời mời; cơ chế vượt quyền sẽ thành lỗ hổng cho kẻ gian | Cho user tự vượt sau một thời gian | BR-19, BR-20 |
| DEC-11 | 28/11 | Bỏ hướng dẫn sau giao dịch, báo cáo cộng đồng, danh sách đen, pipeline học chung | Ngoài trọng tâm "phanh trước khi chuyển"; không đủ dữ liệu thật | – | [Tổng quan 16](00-overview.md#16-nguyên-tắc-rủi-ro-và-câu-hỏi-mở) |
| DEC-12 | 28/11 | `DEMO_MODE`: khoảng chờ 1 phút, nhắc ở giây 30; các mốc khác giữ nguyên, chứng minh bằng code và test | Giám khảo xem đủ luồng người thân trong vài phút mà không đổi luật thật | Rút ngắn mọi mốc thời gian | BR-11; FR-DEMO-01 |
| DEC-13 | 29/11 | Tên sản phẩm **MoGuard** (trước đó: Guardian) | Thống nhất tên trong code, docs và slide | – | Commit `bafe218` |

## 2. Kỹ thuật và hạ tầng

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-14 | 28/11 | Web React + TS + Vite, backend ASP.NET Core + PostgreSQL, Risk Engine Python FastAPI tách riêng | Theo thế mạnh từng người; engine tách để thay đổi luật không đụng ví giả lập | Gộp engine vào backend | [Tổng quan 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch) |
| DEC-15 | 29/11 | Hosting gói miễn phí: Vercel, Render (2 tài khoản), Supabase; UptimeRobot ping `/health` mỗi 5 phút | Không phát sinh chi phí; mỗi service một tài khoản để không chung giới hạn giờ chạy | Trả phí hosting | SRS OPEN-06 |
| DEC-16 | 29/11 | Kiểm tra đoạn chat tối đa 3 ảnh; thời gian chờ engine 2 / 15 / 8 giây, không retry; engine lỗi thì `WARN` theo BR-28 | Giữ thao tác nhanh; không để LLM chậm làm treo chuyển tiền | 1–2 ảnh; retry | SRS OPEN-04, OPEN-05; [API Contract 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine) |
| DEC-17 | 29/11 | Số dư không lưu, luôn tính từ giao dịch hoàn tất | Khôi phục dữ liệu demo luôn khớp số dư hai đầu | Cột số dư | BR-36 |
| DEC-18 | 29/11 | Tài liệu chuyển từ Notion sang `docs/` trên GitHub; repo chính là `TruongGiangNgtr/MoGuard`, private đến sau 11/12 | Notion hết block miễn phí; code và tài liệu nằm cùng chỗ; thể lệ Điều 28.6 | Notion; repo `Tuw025/MomoChallenge` (đã ngừng dùng) | [README](../README.md) |
| DEC-19 | 29/11 | Mốc M1 23:59 30/11, đóng băng tính năng (M2) 23:59 01/12, kiểm thử 02/12 (M3), nộp trước 18:00 03/12 (M4); không chia việc theo ngày | Chừa một ngày test và sửa lỗi trước hạn nộp | Đóng băng 02/12 | [Giao việc](05-assignments.md) |

## 3. Risk Engine

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-20 | 29/11 | Quen thuộc: N = 3 lần, trải dài D = 30 ngày | Người nhận hằng tháng thành quen sau khoảng 2 tháng; ít làm phiền | N = 5, D = 60 | BR-03 |
| DEC-21 | 29/11 | Ngưỡng bất thường = P90, ngưỡng người thân = 3 × P95; người quen dùng max(2 × trung vị, P90) của chính người đó | Mô phỏng persona: 6/7 kịch bản rơi đúng ô; khoảng giữa đủ rộng cho AI xác minh | P90 / P99 (ngưỡng người thân quá sát); P75 / 2 × P99 (làm phiền nhiều) | BR-23; [Spec 4](06-risk-engine-spec.md#4-ngưỡng--post-internalv1thresholdssuggest) |
| DEC-22 | 29/11 | Mức mặc định 3 nhóm tuổi (18–24, 25–54, 55+), `k = 20` | Khớp ví dụ API Contract (34 giao dịch → w = 0,63); giữ ý "theo nhóm tuổi" của BR-26 | Một mức chung | BR-26 |
| DEC-23 | 29/11 | Nâng mức: chat có dấu hiệu lừa đảo nâng một bậc; ≥ 2 tín hiệu phụ nâng một bậc; người quen tối đa `WARN` | Tín hiệu phụ đơn lẻ dễ báo nhầm; giữ đúng hàng Quen thuộc của ma trận | Chat lừa đảo nhảy thẳng `GUARDIAN_REQUIRED` | [Spec 5.6](06-risk-engine-spec.md#56-quy-tắc-nâng-mức) |
| DEC-24 | 29/11 | Xét mức quen thuộc bỏ qua giao dịch trong 24 giờ gần nhất | Nếu không, lần chuyển đầu đã biến tài khoản lạ thành "Từng chuyển" và chia nhỏ khoản tiền né được BR-05 | Tính cả 24 giờ gần nhất | [Spec 5.2](06-risk-engine-spec.md#52-mức-quen-thuộc) |
| DEC-25 | 29/11 | Câu hỏi xác minh lấy từ ngân hàng câu hỏi viết sẵn (Có/Không); LLM chỉ chọn 2 câu; chấm câu trả lời bằng luật | Kết quả tất định, test được, vẫn chạy khi LLM lỗi; LLM không tự ra quyết định cuối (NFR-05) | LLM tự sinh câu hỏi và tự chấm | [Spec 6](06-risk-engine-spec.md#6-ai-xác-minh) |
| DEC-26 | 30/11 | Số đo tập test: recall và precision tính trên kết quả `AI_VERIFY`/`GUARDIAN_REQUIRED`; tỉ lệ làm phiền tính trên mọi kết quả khác `ALLOW`; tập test khoảng một nửa lừa đảo | Khớp định nghĩa đã thống nhất ở Tổng quan mục 13 | Recall tính cả `WARN` (vẫn báo kèm dạng "recall mở rộng") | [Spec 9.2](06-risk-engine-spec.md#92-số-đo) |

## 4. Chờ chốt

Các điểm dưới đây **chưa có quyết định**. Khi chốt, thêm dòng `DEC-xx` ở mục trên và xóa dòng tương ứng ở đây.

| Mã | Nội dung | Người cần quyết | Ảnh hưởng |
| --- | --- | --- | --- |
| PEND-01 | Nhà cung cấp và model LLM, ước tính chi phí đến 11/12 | Cả nhóm | Engine đọc đoạn chat, chọn câu hỏi xác minh |
| PEND-02 | Đánh giá xem trước có áp dụng nhánh `GUARDIAN_REQUIRED` của BR-28 khi engine lỗi không | Triển, Giang | Backend Phase 2, TC-TRF-03 |
| PEND-03 | Câu hiển thị "thói quen 90 ngày" hay 180 ngày (lịch sử gửi engine là 180 ngày) | Triển | Lý do hiển thị, Tổng quan mục 9 |
| PEND-04 | Mẫu thông báo còn thiếu: FR-GRD-08, FR-GRD-11, FR-GRD-12, BR-19 (lúc có hiệu lực), BR-21 | Triển | Backend Phase 5, Tổng quan mục 10 |
| PEND-05 | Số tiền kịch bản 4, 5, 6 sau khi có seed chính thức (đề xuất kịch bản 5: 6 triệu) | Triển | Data Model 8.3, Test Plan mục 4 |
| PEND-06 | Mốc M1 23:59 30/11 do tài liệu đề xuất, cả nhóm chưa xác nhận lại | Cả nhóm | Giao việc |
