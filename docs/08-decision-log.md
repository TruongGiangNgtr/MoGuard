# 08 · Decision Log

> Phiên bản 1.3 · 01/12/2026 (mục 6: AI là cốt lõi, DEC-42 – DEC-54) · Ghi lại các quyết định đã chốt, lý do và phương án đã loại, để cả nhóm và giám khảo hiểu vì sao sản phẩm như hiện tại. Luật và con số vẫn chỉ định nghĩa trong [SRS mục 4](01-srs.md#4-luật-nghiệp-vụ); ở đây chỉ ghi quyết định và tham chiếu. Ngày ở các dòng DEC-01 – DEC-19 ghi lại theo lịch sử thảo luận, có thể lệch một ngày.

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
| DEC-25 | 29/11 | **Đã thay thế (DEC-43).** Câu hỏi xác minh lấy từ ngân hàng câu hỏi viết sẵn (Có/Không); LLM chỉ chọn 2 câu; chấm câu trả lời bằng luật | Kết quả tất định, test được, vẫn chạy khi LLM lỗi; LLM không tự ra quyết định cuối (NFR-05) | LLM tự sinh câu hỏi và tự chấm | [Spec 6](06-risk-engine-spec.md#6-ai-xác-minh) |
| DEC-26 | 30/11 | Số đo tập test: recall và precision tính trên kết quả `AI_VERIFY`/`GUARDIAN_REQUIRED`; tỉ lệ làm phiền tính trên mọi kết quả khác `ALLOW`; tập test khoảng một nửa lừa đảo | Khớp định nghĩa đã thống nhất ở Tổng quan mục 13 | Recall tính cả `WARN` (vẫn báo kèm dạng "recall mở rộng") | [Spec 9.2](06-risk-engine-spec.md#92-số-đo) |

## 4. Rà soát cuối (30/11)

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-27 | 30/11 | Khi engine lỗi, đánh giá xem trước áp dụng BR-28 giống đánh giá chốt, gồm cả nhánh `GUARDIAN_REQUIRED` | Xem trước và chốt luôn khớp nhau; user không thấy cảnh báo nhẹ rồi bất ngờ bị chặn khi bấm Chuyển | Xem trước chỉ trả `WARN` | BR-28; API Contract 3.4 |
| DEC-28 | 30/11 | Giữ lịch sử 180 ngày để tính ngưỡng; câu hiển thị ghi "6 tháng gần nhất" | Nhiều giao dịch hơn nên phân vị ổn định; khớp lịch sử seed 6 tháng. Ý tưởng ban đầu ghi 90 ngày, con số 180 do tài liệu Data Model đặt và nay được xác nhận | 90 ngày | Data Model 5; Tổng quan 9 |
| DEC-29 | 30/11 | Thêm 4 mẫu thông báo N14–N17: hoàn tất sau khi duyệt, yêu cầu bị rút lại, thay đổi bảo vệ có hiệu lực, người thân đã rời | Các tình huống SRS bắt buộc báo nhưng chưa có mẫu | Dùng lại mẫu cũ không khớp nội dung | Tổng quan 10; FR-NOTI-02 |
| DEC-30 | 30/11 | Hết khoảng chờ thì yêu cầu hết hiệu lực, người thân không phản hồi được nữa; user tự xác nhận hoặc gửi lại yêu cầu, không giới hạn số lần nhưng chỉ sau khi lượt trước hết hiệu lực; hạn 24 giờ tính từ lần hết chờ đầu tiên | Không làm rối người thân bằng nhiều yêu cầu cùng lúc; cho user thêm cơ hội nhờ người thân mà giao dịch không treo vô hạn | Cho người thân phản hồi muộn yêu cầu cũ; giới hạn số lần gửi lại | BR-15; FR-GRD-10, 16; API Contract 3.8, 3.9 |

## 5. Báo cáo chốt Risk Engine (30/11)

Nguồn: báo cáo chốt quyết định Risk Engine của nhóm ngày 30/11/2026 (D1–D11).

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-31 | 30/11 | LLM: Claude Haiku 5.5 (`claude-haiku-5-5`) qua Anthropic API, SDK Python chính thức; quyết định cuối vẫn do luật | Đọc được ảnh; structured outputs ép đúng schema; ước tính khoảng $1,5 cho 2.000 lần gọi đến 11/12 (chưa đo thực tế). Điều kiện: có người nạp tiền tài khoản API, đặt hạn mức chi tiêu, báo nhóm trước khi trả | – | SRS OPEN-06; [Spec 8, 10](06-risk-engine-spec.md#8-đọc-đoạn-chat--post-internalv1chatanalyze); 10 · AI slide |
| DEC-32 | 30/11 | Ngưỡng ban đầu của persona do script `data/` tính sẵn bằng chính hàm của engine; giao dịch seed lưu `offsetSeconds`, backend lấy giờ hiện tại trừ đi khi nạp và khôi phục | Nạp và khôi phục không phụ thuộc engine đang chạy; một công thức duy nhất; seed cố định cho cùng dữ liệu và cùng ngưỡng | Backend gọi `/thresholds/suggest` lúc nạp | Data Model 7, 8.1; Dev plan Phase 1; [Spec 4.5](06-risk-engine-spec.md#45-ngưỡng-ban-đầu-của-persona-và-vòng-cập-nhật-theo-thói-quen) |
| DEC-33 | 30/11 | Ngưỡng cập nhật theo thói quen qua vòng hằng tháng sẵn có (BR-24); chỉ mô tả trong tài liệu và trích code, không làm tính năng demo riêng | Vòng này đã có trong luật; tránh thêm việc trước hạn | Tính năng demo cập nhật ngưỡng riêng | Spec 4.5; 10 · AI slide |
| DEC-34 | 30/11 | Dùng BankSim (Kaggle `ntnu-testimon/banksim1`) để hiệu chỉnh cách sinh dữ liệu persona và đo tỉ lệ làm phiền trên khách hàng hợp lệ; recall vẫn đo trên kịch bản của nhóm | Không có bộ dữ liệu công khai về lừa đảo nạn nhân tự chuyển tiền; BankSim có lịch sử theo khách hàng. Ràng buộc: kiểm tra giấy phép, không commit dữ liệu gốc | PaySim (gian lận chiếm đoạt tài khoản, rò rỉ nhãn); Bank Account Fraud (gian lận mở tài khoản); dữ liệu APP của FCA (chỉ qua sandbox) | Data Model 8.2; [Spec 9](06-risk-engine-spec.md#9-tập-test-và-đánh-giá--get-internalv1evaluation); Test Plan 7; 10 · AI slide |
| DEC-35 | 30/11 | Kịch bản test mô tả theo vùng số tiền so với ngưỡng (dưới U, U – G, từ G), cách biên 20%; số tiền tính khi chạy; ca biên chỉ ở unit test | Ngưỡng thật chỉ có sau khi sinh dữ liệu; số cố định dễ rơi sai ô (8 triệu của kịch bản 5) | Chốt số tiền cố định | [Test Plan 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản); Data Model 8.3; Tổng quan 12 |
| DEC-36 | 30/11 | `GET /internal/v1/health` không cần `X-Internal-Key`; response chỉ có `status`, `engineVersion`, `llmProvider` | UptimeRobot gọi không kèm header, nhận `401` và báo sập; engine ngủ thì lần gọi đầu mất 16,7 giây (đo 30/11), vượt thời gian chờ 2 giây của backend. Rủi ro thấp | Giữ khóa cho `/health` | API Contract 1, 5; Spec 10; Dev plan Phase 8; TC-OPS-05 |
| DEC-37 | 30/11 | Đối chiếu Mock C# của backend với engine thật trên cùng bộ input (cùng `decision`, `familiarity`, `comparedAmount`, ngưỡng) trước khi đặt lại `RISK_ENGINE_URL` | Có hai bản cài đặt cùng một bộ luật | Chuyển thẳng sang engine thật | [Test Plan 6.3](07-test-plan.md#63-đối-chiếu-mock-của-backend-với-engine-thật-triển-giang); Dev plan Phase 6 |
| DEC-38 | 30/11 | Giám khảo trải nghiệm mọi chức năng qua web; hướng dẫn giám khảo không ghi URL hay khóa của engine; trước khi nộp backend phải gọi engine thật | Mở URL engine chỉ thấy `401`, dễ bị hiểu là lỗi; nếu còn Mock thì giám khảo không thấy LLM và số đo thật | Công khai URL engine | 09 · Judge guide; Test Plan 3, TC-OPS-06 |
| DEC-39 | 30/11 | Tài liệu 10 báo số đo theo DEC-26 (recall, recall mở rộng, precision, tỉ lệ làm phiền, confusion matrix) kèm tỉ lệ làm phiền trên BankSim, 3–5 ca engine sai, giới hạn của dữ liệu; khai báo AI tách hai phần: AI trong sản phẩm và AI hỗ trợ làm bài | Báo cáo trung thực; thể lệ yêu cầu khai báo công cụ AI | – | 10 · AI slide |
| DEC-40 | 30/11 | Theo dõi tiến độ theo khối lượng việc còn lại, không chốt lại mốc giờ từng phần; hạn nộp theo thể lệ không đổi | Nhóm làm việc linh hoạt | Chốt lại mốc M1 theo giờ | [Giao việc](05-assignments.md) |
| DEC-41 | 30/11 | **Đã thay thế (DEC-43, DEC-52).** Ví dụ id câu hỏi trong API Contract dùng id ngân hàng câu hỏi (`OJ1`, `OJ2`, `G1`) thay cho `q1`, `q2` | Engine trả `400` khi nhận id ngoài ngân hàng câu hỏi; backend code theo ví dụ cũ sẽ lỗi | – | API Contract 3.7, 5.4, 5.5 |

## 6. AI là cốt lõi (01/12)

Nguồn: báo cáo rủi ro "tiêu chí AI là cốt lõi" ngày 01/12/2026 và các lần chốt sau đó trong ngày. Luật nằm ở SRS 1.5 (mục 1.2, 3.4, 4.6, 4.7, 5.1).

| Mã | Ngày | Quyết định | Lý do | Phương án đã loại | Tài liệu |
| --- | --- | --- | --- | --- | --- |
| DEC-42 | 01/12 | Định vị lại: trong chế độ an toàn, AI là thành phần quyết định với giao dịch rủi ro cao. Thống kê quyết định khi nào hỏi; LLM đọc câu chuyện cùng hồ sơ hành vi và kết luận; kết luận quyết định tự đi, cần người thân hay tạm giữ. Mọi tài liệu gọi đúng tên: ngưỡng là thống kê, đọc câu chuyện là AI | Thể lệ bắt buộc AI là cốt lõi; thiết kế cũ chấm rủi ro bằng thống kê, phần AI duy nhất là đọc đoạn chat tùy chọn; tài liệu gọi công thức phân vị là "AI" làm mất niềm tin của giám khảo kỹ thuật | Giữ thiết kế cũ; bắt user gửi ảnh đoạn chat (khó với người lớn tuổi) | SRS 1.2, 1.3; Tổng quan 1, 2, 3, 6, 9 |
| DEC-43 | 01/12 | Thay DEC-25: AI xác minh bằng câu chuyện user tự kể (gõ hoặc nói thành chữ bằng bàn phím, kèm ảnh nếu có), bắt buộc ở `AI_VERIFY` và `GUARDIAN_REQUIRED`; chỉ gửi một lần sau popup "đã kể xong"; câu hỏi chỉ để gợi ý (dùng lại ngân hàng câu hỏi); 3 kết luận `PLAUSIBLE` / `UNCERTAIN` / `SCAM_LIKELY`; LLM lỗi, quá thời gian, câu chuyện quá ngắn, hết lượt → `UNCERTAIN` | Người lớn tuổi thích kể hơn chụp màn hình; nạn nhân kể thật lòng thì lộ kịch bản; app chỉ cần nhận chữ và ảnh. Kể một lần để không sửa câu chuyện tới khi "qua" | 2 câu Có/Không chấm bằng luật; cho kể bổ sung; nhận giọng nói trực tiếp | SRS 3.4, BR-38; API Contract 3.7, 5.4, 5.5; Spec 6 |
| DEC-44 | 01/12 | `PLAUSIBLE` chỉ hạ `AI_VERIFY` xuống `WARN` khi không có dấu hiệu từ đoạn chat hay câu chuyện và không có tín hiệu phụ; `GUARDIAN_REQUIRED` không bao giờ bị hạ | Giới hạn quyền hạ mức của AI ở vùng rủi ro vừa; câu chuyện "sạch" không gỡ được vùng rủi ro cao | Cho AI hạ mọi mức | SRS BR-06, 5.1; Spec 6.4 |
| DEC-45 | 01/12 | Tạm giữ khi `SCAM_LIKELY` (chỉ chế độ an toàn): chỉ đi được khi người thân duyệt, hết khoảng chờ chỉ gửi lại hoặc hủy. Là cờ trên giao dịch, không phải trạng thái mới. Giao dịch mới tới cùng người nhận trong 24 giờ bị tạm giữ ngay; người thân cuối cùng rời không gỡ tạm giữ | Là chỗ kết luận AI thay đổi kết quả, làm AI nổi bật; bịt lỗ hổng "chờ hết giờ rồi tự xác nhận" và "đổi số tiền để kể lại" | Chặn hẳn giao dịch (chặn nhầm tiền thật, LLM tự khóa tiền); không tạm giữ, luồng người thân như cũ; thêm trạng thái thứ năm | SRS BR-39, FR-GRD-17; Data Model 3.7; API Contract 3.8 |
| DEC-46 | 01/12 | Lớp nền giữ tối đa `WARN`, không bắt kể chuyện, không tạm giữ; AI là phần chính của chế độ an toàn | MoGuard là dịch vụ API, ví hay ngân hàng bật tắt theo nhóm khách hàng; không làm phiền người không thuộc đối tượng | Bắt lớp nền kể chuyện; tạm giữ có thời hạn cho lớp nền | SRS BR-01; Tổng quan 4 |
| DEC-47 | 01/12 | Một LLM chung cho mọi user, cá nhân hóa bằng hồ sơ hành vi (từ thống kê) và bộ nhớ đặc trưng đưa vào prompt. Bộ nhớ chỉ lưu loại mục đích, quan hệ, có lặp lại không, loại kịch bản; chỉ ghi từ giao dịch hoàn tất bình thường hoặc được người thân duyệt; không ghi khi `SCAM_LIKELY`, bị từ chối, hủy, hết hạn, tự xác nhận; xóa khi bị đánh dấu lừa đảo | Cá nhân hóa rẻ, giải thích được, không cần huấn luyện; chống đầu độc bộ nhớ; không giữ dữ liệu thô | Fine-tune từng user; lưu nguyên văn câu chuyện; học từ user khác | SRS BR-40; Data Model 3.16; Spec 6.2, 6.5 |
| DEC-48 | 01/12 | Trách nhiệm thuộc về user (BR-41): AI và người thân chỉ hỗ trợ; tạm giữ là cam kết user tự chọn khi bật chế độ an toàn (màn hình đồng ý có tick); dòng nhắc cân nhắc ở `WARN`, kết quả AI xác minh, tự xác nhận | Tránh mâu thuẫn giữa "user quyết định" và tạm giữ; giải thích bằng pre-commitment | Ghi "mọi quyết định cuối thuộc về user" (mâu thuẫn tạm giữ); bỏ tạm giữ | SRS BR-41, FR-SAFE-01, FR-TRF-08; API Contract 3.10 |
| DEC-49 | 01/12 | 18 mẫu thông báo: thêm mẫu 18 (kết quả AI xác minh, 3 biến thể); biến thể tạm giữ cho mẫu 5, 6, 8; mẫu 6 có tóm tắt AI; mẫu 12 đổi "AI điều chỉnh" thành "hệ thống điều chỉnh" | Màn hình kết quả AI chưa có mẫu; tạm giữ dùng chung luồng người thân nên chỉ cần biến thể | Mẫu riêng cho người thân khi tạm giữ | Tổng quan 10; SRS FR-NOTI-02; Data Model 3.14 |
| DEC-50 | 01/12 | Số đo riêng cho AI (`aiVerdict`) trên khoảng 60 câu chuyện có nhãn, gồm ít nhất 10 cặp cùng câu chuyện khác hồ sơ; báo hai cột có và không có hồ sơ hành vi; ghi lại kết quả LLM kèm model và ngày | Chứng minh trực tiếp phần AI và phần cá nhân hóa đóng góp; recall cũ cao do chính cách dựng kịch bản | Chỉ báo recall | Spec 9.2; API Contract 5.6; Test Plan 7 |
| DEC-51 | 01/12 | THU bật chế độ an toàn với người thân là BAO; thêm kịch bản 8 (cùng câu chuyện nhập hàng, THU hợp lý, BAO đáng ngờ) và tài khoản `SUPPLIER-NEW2` | TU ở lớp nền nên không demo được AI xác minh | Cặp TU và BAO; bỏ demo trực tiếp, chỉ dùng số đo | Data Model 8.1, 8.3, 9; Test Plan TC-DEMO-11 |
| DEC-52 | 01/12 | Thay `/verify/questions`, `/verify/evaluate` bằng `/verify/prompts` (2 giây, không LLM) và `/verify/analyze` (15 giây); ước tính chi phí LLM khoảng $3 đến 11/12 thay cho $1,5 của DEC-31 | Một lần gọi LLM có ảnh và hồ sơ cần nhiều thời gian hơn 8 giây; chi phí tăng vì mọi giao dịch rủi ro cao đều gọi LLM | Giữ 8 giây | API Contract 1.2, 5; Spec 10 |
| DEC-53 | 01/12 | Giữ tạm giữ theo người nhận 24 giờ cả khi `DEMO_MODE` bật. Giải thích bằng thông báo ngay ở bước nhập số tiền và màn hình chờ (FR-GRD-18), kèm một đoạn trong hướng dẫn giám khảo | Giám khảo dùng chung persona sẽ gặp tạm giữ ngay sau giám khảo trước; đọc thông báo thì hiểu đây là tính năng chống kẻ gian đổi số tiền để kể lại | Rút còn 2 phút khi `DEMO_MODE`; tắt luật khi `DEMO_MODE`; nhiều tài khoản lừa đảo cho mỗi kịch bản; khôi phục dữ liệu định kỳ | SRS FR-GRD-18, BR-39; API Contract 3.4; Tổng quan 10; 09 · Judge guide |
| DEC-54 | 01/12 | Câu chuyện không có ảnh phải dài ít nhất 30 ký tự (đếm sau khi bỏ khoảng trắng đầu và cuối); ngắn hơn thì kết luận `UNCERTAIN` mà không gọi LLM | Khoảng một câu ngắn: chặn kiểu nhập "abc" hay "chuyển tiền" mà không làm khó người lớn tuổi; có ảnh thì không áp | Không đặt giới hạn; giới hạn theo số từ | SRS BR-38, OPEN-07; API Contract 3.1; Spec P-13; TC-VER-03 |

## 7. Chờ chốt

Các điểm dưới đây **chưa có quyết định**. Khi chốt, thêm dòng `DEC-xx` ở mục trên và xóa dòng tương ứng ở đây.

| Mã | Nội dung | Người cần quyết | Ảnh hưởng |
| --- | --- | --- | --- |
| PEND-05 | Số tiền demo cụ thể của kịch bản 3–8, điền sau khi có ngưỡng thật theo Test Plan mục 4 (cách chọn đã chốt ở DEC-35) | Triển | Hướng dẫn giám khảo, Test Plan 5.1 |

PEND-01 đóng bởi DEC-31; PEND-06 đóng bởi DEC-40.
