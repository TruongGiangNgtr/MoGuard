# 01 · SRS – Đặc tả yêu cầu phần mềm

> Phiên bản 1.5 (AI là cốt lõi của chế độ an toàn: kể lại tình huống bắt buộc, kết luận AI, tạm giữ, hồ sơ hành vi và bộ nhớ đặc trưng: mục 1.2, 2.2, 3.4, 4.6, 5.1, 6.1; trách nhiệm thuộc về user: BR-41; thông báo tạm giữ theo người nhận: FR-GRD-18; độ dài tối thiểu câu chuyện 30 ký tự: BR-38; mức mặc định chỉ dùng khi chưa đủ 30 giao dịch: BR-26) · 01/12/2026 · Bản 1.4: gửi lại yêu cầu người thân (BR-15, FR-GRD-10, FR-GRD-16); BR-28 áp dụng cho cả xem trước · Bản 1.3: chốt OPEN-01 – 03 · Bản 1.2: thêm FR-CON-03, BR-36; chốt OPEN-04, OPEN-05 · Tài liệu gốc cho mọi tài liệu khác (Data Model, API Contract, Test Plan). Mọi con số và luật nghiệp vụ chỉ được định nghĩa một lần tại mục 4; tài liệu khác chỉ tham chiếu mã (BR-xx, FR-xx). Mục đánh dấu **[Chưa chốt]** chưa được tự điền giá trị.

## 1. Giới thiệu

### 1.1 Mục đích

Tài liệu này mô tả chính xác hệ thống MoGuard phải làm gì trong bản dự thi MoMo Tech Contest 2026, để backend, frontend và Risk Engine làm song song trên cùng một cách hiểu. Bối cảnh, lý do và định vị sản phẩm nằm ở [00 · Tổng quan](00-overview.md).

### 1.2 Phạm vi bản dự thi

Hệ thống gồm 4 phần:

| Phần | Mô tả |
| --- | --- |
| Ví giả lập (web) | Tài khoản theo số điện thoại, số dư, chuyển tiền nội ví và tới tài khoản ngân hàng giả lập, màn hình người thân, cài đặt bảo vệ |
| Backend `ASP.NET Core` | API công khai `/v1`, lưu dữ liệu, thực thi luật nghiệp vụ và bộ đếm thời gian, gửi thông báo trong app, gọi Risk Engine |
| Risk Engine (Python) | Thống kê hành vi và tính ngưỡng; LLM đọc câu chuyện, đoạn chat cùng hồ sơ hành vi của từng user để đưa ra kết luận AI; không truy cập database |
| Developer Console | Link tài liệu API (Swagger) và trang kết quả đánh giá trên tập test |

**Vai trò của AI.** Trong chế độ an toàn, AI là thành phần quyết định với giao dịch rủi ro cao. Thống kê hành vi xác định *khi nào* cần hỏi (ma trận mục 5). Khi đó user bắt buộc kể lại tình huống; LLM đọc câu chuyện cùng hồ sơ hành vi của chính user và đưa ra kết luận AI. Kết luận này quyết định giao dịch được user tự quyết, cần người thân duyệt, hay bị tạm giữ chỉ người thân mới mở được (mục 5.1). Cả hệ thống dùng một mô hình LLM chung; cá nhân hóa nằm ở hồ sơ hành vi và bộ nhớ đặc trưng của từng user, không huấn luyện mô hình riêng. Lớp nền dành cho user không thuộc đối tượng cần bảo vệ: chỉ cảnh báo, không bắt buộc kể lại.

**AI hỗ trợ, user chịu trách nhiệm.** Cảnh báo, kết luận AI và ý kiến người thân chỉ giúp user cân nhắc; mọi giao dịch do user tạo và user chịu trách nhiệm. Tạm giữ không phải hệ thống quyết định thay user, mà là cam kết user tự chọn từ trước khi bật chế độ an toàn (BR-41).

Ngoài phạm vi: xem mục 9.

### 1.3 Thuật ngữ

| Thuật ngữ | Định nghĩa |
| --- | --- |
| User | Chủ tài khoản ví đang thực hiện chuyển tiền |
| Người thân | User khác của ví, đã chấp nhận lời mời bảo vệ của một user |
| Người nhận | Đích đến của giao dịch: một tài khoản ví (theo số điện thoại) hoặc một tài khoản trong danh bạ ngân hàng giả lập (theo ngân hàng + số tài khoản) |
| Danh bạ ngân hàng giả lập | Danh sách tài khoản ngân hàng giả do đội tạo sẵn, dùng để tra tên chủ tài khoản thay cho NAPAS |
| Lớp nền | Chế độ mặc định của mọi user; chỉ có ALLOW và WARN, không bắt buộc kể lại tình huống |
| Chế độ an toàn | Chế độ "Chuyển tiền an toàn" user tự bật; có đủ 4 trạng thái, AI xác minh và tạm giữ |
| Mức quen thuộc | Phân loại người nhận theo lịch sử của user: Quen thuộc, Từng chuyển, Mới (BR-03) |
| Ngưỡng | Hai mức tiền tính bằng thống kê từ thói quen của chính user: ngưỡng bất thường và ngưỡng người thân (BR-23) |
| Đánh giá xem trước | Kết quả tạm thời hiển thị trước khi user bấm Chuyển |
| Đánh giá chốt | Kết quả khi user bấm Chuyển; quyết định bước tiếp theo |
| Khoảng chờ | Thời gian chờ người thân phản hồi một yêu cầu xác nhận (BR-11) |
| Tăng bảo vệ / Giảm bảo vệ | Thay đổi cài đặt làm hệ thống chặt hơn / lỏng hơn (BR-19, BR-22) |
| `DEMO_MODE` | Cấu hình rút ngắn khoảng chờ để giám khảo xem đủ luồng (BR-11) |
| Câu chuyện | Lời user tự kể về tình huống dẫn đến giao dịch, gõ hoặc dùng tính năng nói thành chữ có sẵn trên bàn phím điện thoại, kèm ảnh đoạn chat nếu có. Hệ thống chỉ nhận chữ và ảnh (BR-38) |
| Kết luận AI | Kết quả LLM đưa ra sau khi đọc câu chuyện và hồ sơ hành vi: `PLAUSIBLE` (hợp lý), `UNCERTAIN` (chưa rõ), `SCAM_LIKELY` (khớp kịch bản lừa đảo). Cách áp vào kết quả: BR-37 |
| Hồ sơ hành vi | Bản tóm tắt thói quen của user (ngưỡng, mức quen thuộc của người nhận, tần suất, thời điểm hay chuyển) và bộ nhớ đặc trưng, do Risk Engine dựng và gửi cho LLM cùng câu chuyện |
| Bộ nhớ đặc trưng | Các đặc trưng rút ra từ câu chuyện đã xử lý của user: loại mục đích, quan hệ với người nhận, có lặp lại định kỳ không, loại kịch bản AI đã gắn. Không chứa tên, số điện thoại hay nguyên văn (BR-40) |
| Tóm tắt AI | Đoạn tóm tắt LLM viết từ câu chuyện và đoạn chat, gửi cho người thân thay cho bản gốc (BR-34) |
| Tạm giữ | Giao dịch có kết luận `SCAM_LIKELY` trong chế độ an toàn: chỉ hoàn tất được khi người thân duyệt, user không tự xác nhận được (BR-39) |

## 2. Tổng quan hệ thống

### 2.1 Tác nhân

| Tác nhân | Vai trò |
| --- | --- |
| User | Đăng ký, chuyển tiền, kiểm tra đoạn chat, bật chế độ an toàn, mời người thân |
| Người thân | Chấp nhận lời mời, duyệt hoặc từ chối giao dịch và yêu cầu giảm bảo vệ |
| Risk Engine | Trả về tín hiệu, trạng thái đề xuất, ngưỡng; dựng hồ sơ hành vi; gọi LLM đọc câu chuyện và đoạn chat, trả kết luận AI, tóm tắt AI và đặc trưng |
| Bộ đếm thời gian (backend) | Kích hoạt sự kiện theo thời gian: hết khoảng chờ, nhắc, hết hạn, 48 giờ, cập nhật ngưỡng hằng tháng |

Một người có thể vừa là user được bảo vệ, vừa là người thân của nhiều user khác (BR-18).

### 2.2 Bốn trạng thái đánh giá

| Mã | Tên hiển thị | Ý nghĩa | Lớp nền | Chế độ an toàn |
| --- | --- | --- | --- | --- |
| `ALLOW` | (không hiển thị) | Bình thường với user và người nhận này | Có | Có |
| `WARN` | Lưu ý | Lệch thói quen; user tự quyết | Có | Có |
| `AI_VERIFY` | AI xác minh | Bất thường vừa: bắt buộc kể lại tình huống; kết luận AI quyết định user tự quyết (`WARN`) hay cần người thân | Không | Có |
| `GUARDIAN_REQUIRED` | Cần người thân xác nhận | Bất thường cao: bắt buộc kể lại tình huống, sau đó người thân duyệt hoặc hết khoảng chờ; bị tạm giữ nếu kết luận AI là `SCAM_LIKELY` | Không | Có |

Riêng "cảnh báo đỏ" là một dạng hiển thị khi đoạn chat hoặc câu chuyện có dấu hiệu lừa đảo (FR-CHAT-07, FR-VER-07), không phải trạng thái riêng. "Tạm giữ" là một cờ gắn với giao dịch cần người thân (BR-39), cũng không phải trạng thái riêng.

## 3. Yêu cầu chức năng

### 3.1 Tài khoản và ví giả lập (ACC)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-ACC-01 | User đăng ký bằng số điện thoại, họ tên, ngày sinh và PIN; không gửi OTP. Tài khoản mới được tặng số dư demo | BR-29 |
| FR-ACC-02 | User đăng nhập bằng số điện thoại + PIN. Hệ thống có sẵn các persona với lịch sử giao dịch giả lập | BR-29 |
| FR-ACC-03 | User xem số dư và lịch sử giao dịch của mình | |
| FR-ACC-04 | User chuyển tới tài khoản ví khác bằng số điện thoại; hệ thống hiển thị họ tên người nhận trước khi chuyển | |
| FR-ACC-05 | User chuyển tới tài khoản ngân hàng: chọn ngân hàng, nhập số tài khoản; hệ thống tra danh bạ giả lập và hiển thị tên chủ tài khoản, hoặc báo "Không tìm thấy tài khoản" | BR-30, BR-31 |
| FR-ACC-06 | User tải ảnh mã QR để điền sẵn người nhận (và số tiền, nếu QR có) | BR-30 |
| FR-ACC-07 | User nhập nội dung chuyển khoản (tùy chọn) | |
| FR-ACC-08 | Tiền chỉ được trừ khi user nhập đúng PIN và số dư đủ; số dư không đủ thì báo lỗi và không tạo giao dịch | BR-29 |
| FR-ACC-09 | User đánh dấu một giao dịch đã thực hiện là lừa đảo; người thân đánh dấu được giao dịch họ từng được hỏi xác nhận | BR-27 |

### 3.2 Đánh giá rủi ro khi chuyển tiền (TRF)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-TRF-01 | Khi user nhập xong số tiền, hoặc đổi người nhận, số tiền hay nội dung, hệ thống chạy đánh giá xem trước và hiển thị ngay dưới ô số tiền: không hiển thị gì với `ALLOW`, thẻ lưu ý với `WARN`, dòng báo trước với `AI_VERIFY` và `GUARDIAN_REQUIRED` | BR-10 |
| FR-TRF-02 | Khi user bấm Chuyển, hệ thống chạy đánh giá chốt, gộp mọi thông tin hiện có (hành vi, nội dung, kết quả đoạn chat) | BR-04, BR-07 |
| FR-TRF-03 | Theo kết quả chốt: `ALLOW` → nhập PIN; `WARN` → thẻ cảnh báo với [Hủy] [Vẫn chuyển]; `AI_VERIFY` và `GUARDIAN_REQUIRED` → AI xác minh (3.4), sau đó theo kết luận AI: tự quyết hoặc luồng người thân (3.6) | BR-37 |
| FR-TRF-04 | Mọi trạng thái khác `ALLOW` hiển thị tối đa 2 dòng lý do dễ hiểu | BR-35 |
| FR-TRF-05 | User chưa bật chế độ an toàn chỉ nhận `ALLOW` hoặc `WARN` | BR-01 |
| FR-TRF-06 | Nếu Risk Engine quá thời gian chờ, hệ thống trả về `WARN` với mẫu lỗi hệ thống; luật so sánh số tiền với ngưỡng đã lưu vẫn áp dụng | BR-28 |
| FR-TRF-07 | User có thể hủy giao dịch ở bất kỳ bước nào trước khi tiền đi | |
| FR-TRF-08 | Thẻ `WARN`, màn hình kết quả AI xác minh và màn hình tự xác nhận luôn có một dòng nhắc user cân nhắc kỹ và tự chịu trách nhiệm với giao dịch. Không hiển thị dòng này với `ALLOW` | BR-41 |

### 3.3 Kiểm tra đoạn chat (CHAT)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-CHAT-01 | Màn hình chuyển tiền luôn có nút "Nhờ AI kiểm tra đoạn chat", ở mọi chế độ và mọi bước, tùy chọn. Nút mở bottom sheet cho phép gửi ảnh chụp hoặc dán chữ. Đây là kênh tùy chọn; việc kể lại tình huống bắt buộc ở AI xác minh thuộc mục 3.4 | BR-08 |
| FR-CHAT-02 | Mỗi lần gửi, user phải xác nhận đồng ý cho AI xử lý nội dung | BR-34 |
| FR-CHAT-03 | Việc đọc đoạn chat không chặn thao tác khác. Nếu user bấm Chuyển khi chưa có kết quả, hệ thống chờ tối đa theo BR-09 rồi đánh giá chốt với thông tin đang có | BR-09 |
| FR-CHAT-04 | Kết quả hiển thị thành một thẻ trên màn hình chuyển tiền: các dấu hiệu lừa đảo kèm câu trích ngắn, hoặc thông báo không phát hiện dấu hiệu rõ ràng | |
| FR-CHAT-05 | Kết quả đoạn chat được gắn với phiên chuyển tiền hiện tại và được gộp vào mọi lần đánh giá sau đó, bất kể gửi trước hay sau khi nhập số tiền | BR-07 |
| FR-CHAT-06 | Ảnh và chữ đoạn chat bị xóa ngay sau khi xử lý; hệ thống chỉ lưu dấu hiệu và câu trích đã rút ra | BR-34 |
| FR-CHAT-07 | Ở lớp nền, nếu đoạn chat có dấu hiệu lừa đảo, hệ thống hiển thị cảnh báo đỏ; user vẫn tự quyết và được gợi ý bật chế độ an toàn | BR-33 |

### 3.4 AI xác minh (VER) – chỉ trong chế độ an toàn

Bắt buộc khi đánh giá chốt là `AI_VERIFY` hoặc `GUARDIAN_REQUIRED`. Đây là bước AI đóng vai trò quyết định (mục 1.2).

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-VER-01 | User chọn một mục đích: Trả tiền hàng, Gửi người thân, Đặt cọc / thanh toán dịch vụ, Đầu tư, Nộp tiền cho cơ quan nhà nước, Việc làm online, Khác | |
| FR-VER-02 | Đánh giá chốt là `AI_VERIFY` hoặc `GUARDIAN_REQUIRED` → giao dịch vào bước AI xác minh. Với `GUARDIAN_REQUIRED`, yêu cầu người thân chỉ được gửi sau khi có kết luận AI | BR-37 |
| FR-VER-03 | Hệ thống hiển thị câu hỏi gợi ý theo mục đích để user dễ kể (ví dụ "Ai bảo bạn chuyển khoản này?", "Bạn biết người nhận qua đâu?"). Câu hỏi chỉ để gợi ý, user không phải trả lời từng câu | |
| FR-VER-04 | User kể lại tình huống trong một ô chữ (gõ hoặc dùng tính năng nói thành chữ của bàn phím) và/hoặc gửi ảnh đoạn chat; phải có ít nhất một trong hai. User xác nhận đồng ý cho AI xử lý nội dung | BR-08, BR-34, BR-38 |
| FR-VER-05 | Trước khi gửi, popup hỏi "Bạn đã kể xong chưa?". Mỗi giao dịch chỉ gửi câu chuyện một lần; đã gửi thì không kể bổ sung | BR-38 |
| FR-VER-06 | LLM đọc câu chuyện, ảnh, kết quả đoạn chat của phiên (nếu có) cùng hồ sơ hành vi của user; trả kết luận AI, loại kịch bản, dấu hiệu kèm câu trích và tóm tắt AI. Hệ thống áp kết luận theo BR-37 | BR-37 |
| FR-VER-07 | Màn hình kết quả hiển thị tối đa 2 dòng lý do. Kết luận `SCAM_LIKELY` hiển thị cảnh báo đỏ và nói rõ giao dịch chỉ đi được khi người thân duyệt | BR-35, BR-39 |
| FR-VER-08 | LLM lỗi, quá thời gian chờ, câu chuyện quá ngắn hoặc user đã hết lượt trong ngày → kết luận coi như `UNCERTAIN` | BR-38 |
| FR-VER-09 | User có thể hủy giao dịch trong lúc xác minh | |
| FR-VER-10 | Khi giao dịch về trạng thái cuối, đặc trưng rút ra từ câu chuyện được lưu vào bộ nhớ đặc trưng nếu đủ điều kiện; giao dịch bị đánh dấu lừa đảo sau đó thì đặc trưng của nó bị xóa | BR-40 |

### 3.5 Chế độ an toàn và ngưỡng (SAFE)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-SAFE-01 | User chỉ bật được chế độ an toàn khi có ít nhất 1 người thân đã chấp nhận. Trước khi bật, hệ thống thông báo rõ: (1) giao dịch rủi ro cao có thể mất tối đa bằng khoảng chờ đã chọn; (2) giao dịch mà AI kết luận `SCAM_LIKELY` sẽ bị tạm giữ, chỉ đi được khi người thân duyệt; (3) user vẫn chịu trách nhiệm với mọi giao dịch của mình. User tick đồng ý mới bật được | BR-17, BR-39, BR-41 |
| FR-SAFE-02 | Khi bật, hệ thống hiển thị ngưỡng tính từ thói quen trong lịch sử của user (hoặc mức mặc định nếu chưa đủ dữ liệu); user giữ nguyên hoặc chỉnh tự do trong lần thiết lập này | BR-23, BR-25, BR-26 |
| FR-SAFE-03 | Khi bật, user có thể trả lời câu hỏi tùy chọn "Mỗi lần bạn thường chuyển khoảng bao nhiêu?" | BR-26 |
| FR-SAFE-04 | User chọn khoảng chờ: 30 phút, 1 giờ (mặc định) hoặc 2 giờ | BR-11 |
| FR-SAFE-05 | Mỗi tháng hệ thống tự tính lại ngưỡng và thông báo cho user | BR-24 |
| FR-SAFE-06 | User xem và đổi cài đặt bảo vệ; mọi thay đổi tuân theo BR-19 đến BR-22 | BR-19 – BR-22 |

### 3.6 Người thân và luồng xác nhận (GRD)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-GRD-01 | User mời người thân bằng số điện thoại. Số chưa đăng ký ví thì báo "Số điện thoại này chưa dùng ví" | BR-17 |
| FR-GRD-02 | Người được mời chấp nhận hoặc từ chối; người mời hủy được lời mời chưa trả lời. Quyền xác nhận có hiệu lực ngay khi chấp nhận | BR-17 |
| FR-GRD-03 | Khi kết luận AI đưa giao dịch sang người thân (BR-37), hệ thống gửi một yêu cầu xác nhận tới tất cả người thân cùng lúc và bắt đầu khoảng chờ | BR-11, BR-12, BR-37 |
| FR-GRD-04 | Yêu cầu hiển thị: tên user, số tiền, tên người nhận, số tài khoản đã che, mức quen thuộc, lý do, tóm tắt AI và loại kịch bản (nếu có), dấu hiệu kèm câu trích từ câu chuyện và đoạn chat (không có bản gốc), dấu tạm giữ (nếu có), thời hạn. Người thân không thấy số dư hay giao dịch khác của user | BR-34, BR-39 |
| FR-GRD-05 | Người thân bấm Duyệt hoặc Từ chối. Người phản hồi đầu tiên quyết định; yêu cầu ở những người còn lại chuyển sang "đã được xử lý bởi [tên]" | BR-12 |
| FR-GRD-06 | User thấy màn hình chờ gồm: danh sách người đã được gửi, thời gian còn lại, mốc muộn nhất và nút Hủy giao dịch | |
| FR-GRD-07 | Giữa khoảng chờ, hệ thống nhắc lại một lần những người thân chưa phản hồi | BR-11 |
| FR-GRD-08 | Duyệt → user bấm Chuyển và nhập PIN trong thời hạn hiệu lực; người thân được báo khi giao dịch hoàn tất | BR-13 |
| FR-GRD-09 | Từ chối → giao dịch bị hủy; user được báo và có thể tạo giao dịch mới | BR-14 |
| FR-GRD-10 | Hết khoảng chờ mà không ai phản hồi → yêu cầu hết hiệu lực; user chọn tự xác nhận (tick ô cam kết + PIN) hoặc gửi lại yêu cầu (FR-GRD-16). Tự xác nhận xong thì người thân được báo khi tiền đi. Giao dịch bị tạm giữ không có lựa chọn tự xác nhận (FR-GRD-17) | BR-15, BR-39 |
| FR-GRD-11 | User đổi số tiền hoặc người nhận khi đang chờ → yêu cầu cũ bị hủy, người thân được báo "yêu cầu đã được rút lại", giao dịch được đánh giá lại từ đầu | BR-13 |
| FR-GRD-12 | User hủy khi đang chờ → người thân được báo "yêu cầu đã được rút lại" | |
| FR-GRD-13 | Không gửi được thông báo tới một người thân → coi như người đó chưa phản hồi, user được báo "chưa gửi được đến [tên]" | |
| FR-GRD-14 | Đang có giao dịch chờ người thân thì giao dịch mới có kết quả `GUARDIAN_REQUIRED` không được tạo (kiểm tra ngay khi bấm Chuyển, trước bước AI xác minh); giao dịch `AI_VERIFY` có kết luận cần người thân cũng không được gửi đi. User được báo cần chờ hoặc hủy giao dịch đang chờ. Giao dịch `ALLOW` và `WARN` không bị ảnh hưởng | BR-16 |
| FR-GRD-15 | Người thân tự rời vai trò bất cứ lúc nào | BR-21 |
| FR-GRD-16 | User gửi lại yêu cầu xác nhận tới tất cả người thân đang `ACTIVE`; yêu cầu mới có khoảng chờ và lần nhắc như lần đầu, kèm lại tóm tắt AI. Người thân mở yêu cầu đã hết hiệu lực thấy "Yêu cầu này đã hết hạn" và không duyệt hay từ chối được | BR-15 |
| FR-GRD-17 | Giao dịch bị tạm giữ: màn hình chờ nói rõ giao dịch chỉ đi được khi người thân duyệt. Hết khoảng chờ, user chỉ có [Gửi lại yêu cầu] và [Hủy giao dịch]. Không còn người thân `ACTIVE` thì user hủy, hoặc thêm người thân rồi gửi lại | BR-39 |
| FR-GRD-18 | Tạm giữ theo người nhận (BR-39): ngay khi user chọn người nhận và nhập số tiền, kết quả xem trước hiện thông báo "Tài khoản này vừa được AI nhận ra dấu hiệu lừa đảo lúc [giờ, ngày]. Giao dịch tới tài khoản này sẽ được tạm giữ chờ người thân duyệt đến [giờ, ngày], không cần kể lại". Màn hình chờ người thân lặp lại cùng lý do và mốc giờ | BR-39 |

### 3.7 Thay đổi cài đặt bảo vệ (CHG)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-CHG-01 | Thay đổi tăng bảo vệ (thêm người thân, hạ ngưỡng, kéo dài khoảng chờ) có hiệu lực ngay | BR-22 |
| FR-CHG-02 | Thay đổi giảm bảo vệ (tắt chế độ an toàn, nâng ngưỡng, rút ngắn khoảng chờ) tạo một yêu cầu gửi tới tất cả người thân; màn hình xác nhận nêu rõ quy tắc BR-19 trước khi user gửi | BR-19 |
| FR-CHG-03 | Yêu cầu xóa một người thân được gửi tới những người thân còn lại | BR-20 |
| FR-CHG-04 | User rút lại được yêu cầu đang chờ | BR-19 |

### 3.8 Thông báo (NOTI)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-NOTI-01 | Mỗi user có hộp thông báo trong app; thông báo mới xuất hiện mà không cần tải lại trang | BR-32 |
| FR-NOTI-02 | Hệ thống dùng đúng 18 mẫu thông báo tại [Tổng quan mục 10](00-overview.md#10-thông-báo), gồm mẫu kết quả AI xác minh (mẫu 18) và các biến thể tạm giữ của mẫu 5, 6, 8; LLM chỉ điền phần lý do và tóm tắt AI | BR-35 |
| FR-NOTI-03 | Thông báo có nút hành động (Duyệt, Từ chối, Chấp nhận…) thực hiện được ngay trong app | |

### 3.9 Developer Console (CON)

| Mã | Yêu cầu |
| --- | --- |
| FR-CON-01 | Hiển thị link tới tài liệu API (Swagger) của backend |
| FR-CON-02 | Hiển thị kết quả đánh giá trên tập test: recall, precision, tỉ lệ làm phiền, tỉ lệ can thiệp mạnh, confusion matrix theo 4 trạng thái, độ đúng của kết luận AI khi có và khi không có hồ sơ hành vi, do Risk Engine cung cấp |
| FR-CON-03 | Nút "Khôi phục dữ liệu demo" khôi phục toàn bộ dữ liệu persona về trạng thái seed; chỉ dùng được khi nhập mã quản trị của đội; không tự chạy theo lịch. Chi tiết trong [Data Model mục 7](02-data-model-persona.md#7-khôi-phục-dữ-liệu-demo) |

### 3.10 Chế độ demo (DEMO)

| Mã | Yêu cầu | Luật |
| --- | --- | --- |
| FR-DEMO-01 | Khi `DEMO_MODE` bật, khoảng chờ và lần nhắc dùng giá trị demo; mọi mốc thời gian khác giữ nguyên | BR-11 |
| FR-DEMO-02 | Giá trị demo được ghi rõ trong code (cấu hình), README, slide và hướng dẫn 1 trang | |

## 4. Luật nghiệp vụ

Đây là nơi duy nhất định nghĩa con số và quy tắc. Thay đổi luật thì sửa tại đây và ghi vào Decision Log.

### 4.1 Đánh giá rủi ro

| Mã | Luật |
| --- | --- |
| BR-01 | Lớp nền chỉ trả về `ALLOW` hoặc `WARN`; mọi kết quả cao hơn đều hiển thị thành `WARN`. Lớp nền không bắt buộc kể lại tình huống và không tạm giữ. Chế độ an toàn dùng đủ 4 trạng thái |
| BR-02 | Người nhận được nhận diện bằng số điện thoại ví hoặc cặp (ngân hàng, số tài khoản); không bao giờ bằng tên |
| BR-03 | Mức quen thuộc: **Quen thuộc** = đã chuyển ít nhất N lần, trải dài ít nhất D ngày; **Từng chuyển** = đã chuyển nhưng chưa đạt điều kiện Quen thuộc; **Mới** = chưa từng chuyển. **N = 3, D = 30 ngày** (từ giao dịch đầu tới giao dịch cuối); cách xét chi tiết trong [Risk Engine Spec mục 5.2](06-risk-engine-spec.md#52-mức-quen-thuộc) |
| BR-04 | Ma trận quyết định trong chế độ an toàn: xem bảng mục 5 |
| BR-05 | Số tiền dùng để so với ngưỡng khi chuyển tới người nhận Mới = tổng các giao dịch đã hoàn tất tới người nhận đó trong 24 giờ gần nhất cộng giao dịch đang tạo |
| BR-06 | Kết luận AI chỉ hạ được tối đa một bậc, từ `AI_VERIFY` xuống `WARN`, và chỉ khi đủ cả ba điều kiện: kết luận là `PLAUSIBLE`; không có dấu hiệu lừa đảo từ đoạn chat hay câu chuyện; không có tín hiệu phụ nào ([Risk Engine Spec mục 5.5](06-risk-engine-spec.md#55-tín-hiệu)). `GUARDIAN_REQUIRED` không bao giờ bị hạ. Không áp dụng cho người nhận Quen thuộc |
| BR-07 | Kết quả đoạn chat và câu chuyện chỉ được giữ nguyên hoặc nâng mức rủi ro, không bao giờ hạ (ngoại lệ duy nhất: BR-06) |
| BR-08 | Mỗi user gửi nội dung cho AI đọc tối đa 10 lần mỗi ngày, tính chung kiểm tra đoạn chat (3.3) và câu chuyện ở AI xác minh (3.4). Mỗi lần tối đa 3 ảnh, mỗi ảnh tối đa 5 MB, và tối đa 5.000 ký tự chữ |
| BR-09 | Bấm Chuyển khi kết quả đoạn chat chưa có: chờ tối đa 8 giây |
| BR-10 | Đánh giá xem trước chạy sau khi user ngừng nhập số tiền 0,5 giây (debounce) |

### 4.2 Người thân và khoảng chờ

| Mã | Luật |
| --- | --- |
| BR-11 | Khoảng chờ: 30 phút, 1 giờ (mặc định) hoặc 2 giờ; nhắc một lần ở giữa khoảng chờ. `DEMO_MODE`: khoảng chờ 1 phút, nhắc ở giây 30 |
| BR-12 | Một yêu cầu xác nhận gửi tới tất cả người thân; người phản hồi đầu tiên quyết định |
| BR-13 | Lần duyệt gắn với đúng số tiền và người nhận; có hiệu lực 15 phút kể từ lúc duyệt. Quá hạn thì giao dịch hết hạn |
| BR-14 | Người thân từ chối → giao dịch bị hủy |
| BR-15 | Hết khoảng chờ không ai phản hồi → yêu cầu đó **hết hiệu lực** (người thân không phản hồi được nữa) và user chọn một trong hai: (a) tự xác nhận bằng cách tick ô "Tôi hiểu rủi ro và tự chịu trách nhiệm với giao dịch này" và nhập PIN; (b) gửi lại yêu cầu tới người thân. Gửi lại **không giới hạn số lần** nhưng chỉ khi yêu cầu trước đã hết hiệu lực, nên mỗi lúc chỉ có một yêu cầu đang chờ. Giao dịch không hoàn tất trong **24 giờ kể từ lần hết khoảng chờ đầu tiên** thì hết hạn; yêu cầu đang chờ lúc đó cũng hết hiệu lực |
| BR-16 | Mỗi user tối đa 1 giao dịch đang chờ người thân tại một thời điểm |
| BR-17 | Mỗi user có 1–3 người thân khi bật chế độ an toàn. Người thân phải là user của ví và phải chấp nhận lời mời. Lời mời không hết hạn; người mời hủy được lời mời chưa trả lời |
| BR-18 | Một user có thể là người thân của nhiều user khác, không giới hạn, đồng thời tự bật chế độ an toàn cho mình. Một user không thể tự mời chính mình |

### 4.3 Thay đổi cài đặt bảo vệ

| Mã | Luật |
| --- | --- |
| BR-19 | Giảm bảo vệ: 1 người thân đồng ý → có hiệu lực ngay; người thân từ chối → hủy yêu cầu; không ai phản hồi trong 48 giờ → tự có hiệu lực. Người thân được báo lúc gửi và lúc có hiệu lực. Trong thời gian chờ, cài đặt cũ vẫn áp dụng đầy đủ; user rút lại được yêu cầu. Mỗi user tối đa 1 yêu cầu giảm bảo vệ đang chờ |
| BR-20 | Xóa một người thân: do những người thân còn lại xử lý theo BR-19 (người bị xóa không được duyệt). Xóa người thân cuối cùng = yêu cầu tắt chế độ an toàn, do chính người đó xử lý theo BR-19 |
| BR-21 | Người thân tự rời vai trò: có hiệu lực ngay, user được báo. Không còn người thân nào → chế độ an toàn tạm dừng (áp dụng lớp nền) và app nhắc user thêm người thân. Giao dịch đang chờ người thân khi đó tiếp tục chạy hết khoảng chờ theo BR-15 |
| BR-22 | Tăng bảo vệ có hiệu lực ngay, không cần duyệt |

### 4.4 Ngưỡng và dữ liệu hành vi

| Mã | Luật |
| --- | --- |
| BR-23 | Ngưỡng gồm **ngưỡng bất thường** và **ngưỡng người thân**, do Risk Engine tính từ lịch sử của chính user bằng trung vị và phân vị (không dùng trung bình); người nhận Quen thuộc được so với lịch sử chuyển cho chính người đó. Lớp nền cũng dùng ngưỡng này nhưng user không thấy và không chỉnh được. Ngưỡng bất thường = **P90**, ngưỡng người thân = **3 × P95** số tiền lịch sử; người nhận Quen thuộc dùng **max(2 × trung vị, P90)** số tiền đã chuyển cho chính người đó. Chi tiết trong [Risk Engine Spec mục 4](06-risk-engine-spec.md#4-ngưỡng--post-internalv1thresholdssuggest) |
| BR-24 | Mỗi tháng ngưỡng được tính lại và áp dụng tự động: tăng tối đa 20% so với tháng trước, giảm không giới hạn. Giao dịch đã bị đánh dấu lừa đảo bị loại khỏi dữ liệu tính. User chế độ an toàn nhận thông báo khi ngưỡng thay đổi |
| BR-25 | Trong lần thiết lập đầu tiên user chỉnh ngưỡng tự do. Sau đó, user hạ ngưỡng = tăng bảo vệ (BR-22); user nâng ngưỡng = giảm bảo vệ (BR-19) |
| BR-26 | Tài khoản chưa đủ lịch sử dùng mức mặc định cố định theo nhóm tuổi (từ ngày sinh), hoặc theo câu trả lời FR-SAFE-03 nếu có; sau đó chuyển dần sang baseline cá nhân theo **`w = min(1, n / 30)`**, với `n` là số giao dịch trong 180 ngày (đã bỏ giao dịch bị đánh dấu lừa đảo): từ **30 giao dịch** trở đi ngưỡng hoàn toàn tính từ lịch sử của chính user. Mức mặc định (bất thường / người thân): **18–24 tuổi 1 / 5 triệu, 25–54 tuổi 5 / 20 triệu, từ 55 tuổi 2 / 10 triệu**; có câu trả lời FR-SAFE-03 thì dùng 2 × và 6 × số tiền trả lời. Mức mặc định là **giá trị giả lập** do nhóm đặt, không dựa trên khảo sát chi tiêu, chỉ dùng khi chưa đủ 30 giao dịch; không học từ dữ liệu của user khác |
| BR-27 | User đánh dấu lừa đảo được mọi giao dịch đã thực hiện của mình; người thân chỉ đánh dấu được giao dịch họ từng được hỏi xác nhận |
| BR-28 | Risk Engine quá thời gian chờ → `WARN` kèm mẫu lỗi hệ thống; nếu số tiền vượt ngưỡng người thân đã lưu và người nhận Mới thì vẫn áp dụng `GUARDIAN_REQUIRED` (chế độ an toàn). Áp dụng giống nhau cho đánh giá xem trước và đánh giá chốt. Giá trị thời gian chờ: định nghĩa trong [API Contract mục 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine) |

### 4.5 Ví giả lập, thông báo và quyền riêng tư

| Mã | Luật |
| --- | --- |
| BR-29 | Đăng ký: số điện thoại (duy nhất), họ tên, ngày sinh (từ đủ 18 tuổi), PIN 6 chữ số; không OTP. Tài khoản mới được tặng 100.000.000đ tiền giả. PIN của persona được công khai trong hướng dẫn cho giám khảo |
| BR-30 | Danh bạ ngân hàng giả lập gồm 30–50 tài khoản (tên chủ tài khoản, ngân hàng, số tài khoản), bao gồm các tài khoản dùng trong kịch bản demo. Chuyển tới tài khoản ngoài chỉ trừ tiền người gửi. Mã QR được sinh từ danh bạ này. Danh sách tài khoản test có trong hướng dẫn cho giám khảo |
| BR-31 | Không dùng số tài khoản, số điện thoại hay tên người thật trong dữ liệu giả lập |
| BR-32 | Thông báo trong app đến người nhận trong vòng 5 giây kể từ sự kiện |
| BR-33 | Sau cảnh báo đỏ đầu tiên ở lớp nền, app gợi ý bật chế độ an toàn một lần và không lặp lại |
| BR-34 | Ảnh, chữ đoạn chat và câu chuyện xóa ngay sau khi AI xử lý xong; hệ thống chỉ lưu dấu hiệu, câu trích, tóm tắt AI và đặc trưng (BR-40). Người thân chỉ thấy tóm tắt AI, dấu hiệu và câu trích, không thấy bản gốc; chỉ thấy thông tin của yêu cầu họ được hỏi, số tài khoản người nhận dạng `•••• 6789` |
| BR-35 | Thông báo dùng mẫu cố định; LLM chỉ điền phần lý do (tối đa 2 dòng) và tóm tắt AI (tối đa 3 câu); không có link ngoài app; không bao giờ yêu cầu OTP hay mật khẩu; văn phong trung lập, không kết tội người nhận |
| BR-36 | Số dư không lưu cứng, luôn tính từ các giao dịch đã hoàn tất; khôi phục dữ liệu demo xóa giao dịch phát sinh ở cả hai đầu nên số dư mọi tài khoản luôn khớp |

### 4.6 AI xác minh, tạm giữ và bộ nhớ đặc trưng

| Mã | Luật |
| --- | --- |
| BR-37 | Kết luận AI được áp vào đánh giá chốt theo bảng mục 5.1. LLM chỉ đưa ra kết luận, loại kịch bản và dấu hiệu; luật này quyết định kết quả cuối (NFR-05) |
| BR-38 | Câu chuyện: chỉ nhận chữ và ảnh; gửi một lần cho mỗi giao dịch, sau popup xác nhận đã kể xong; không kể bổ sung. Kết luận coi như `UNCERTAIN` khi: LLM lỗi hoặc quá thời gian chờ ([API Contract mục 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine)); không có ảnh và chữ ngắn hơn **30 ký tự** (đếm sau khi bỏ khoảng trắng đầu và cuối); user đã hết lượt BR-08 |
| BR-39 | Tạm giữ (chỉ chế độ an toàn): kết luận `SCAM_LIKELY` → giao dịch cần người thân và bị tạm giữ. Giao dịch bị tạm giữ chỉ hoàn tất khi người thân duyệt; hết khoảng chờ user chỉ gửi lại yêu cầu hoặc hủy (phần tự xác nhận của BR-15 không áp dụng); hạn 24 giờ của BR-15 vẫn áp dụng. Người thân cuối cùng rời vai trò (BR-21) không gỡ tạm giữ. Trong 24 giờ kể từ kết luận `SCAM_LIKELY`, mọi giao dịch mới của user tới cùng người nhận được tạm giữ ngay, không cần kể lại, để user không đổi số tiền rồi kể lại câu chuyện khác; app báo rõ lý do và mốc giờ (FR-GRD-18) |
| BR-40 | Bộ nhớ đặc trưng: mỗi user chỉ dùng bộ nhớ của chính mình, không học từ user khác. Chỉ lưu đặc trưng (BR-34, thuật ngữ mục 1.3) từ giao dịch `COMPLETED` ở mức `ALLOW`/`WARN` (kể cả `WARN` sau AI xác minh) hoặc được người thân duyệt. Không lưu từ giao dịch có kết luận `SCAM_LIKELY`, bị từ chối, bị hủy, hết hạn, hoặc hoàn tất bằng tự xác nhận sau khi hết chờ. Giao dịch bị đánh dấu lừa đảo (BR-27) → xóa đặc trưng của giao dịch đó |

### 4.7 Trách nhiệm của user

| Mã | Luật |
| --- | --- |
| BR-41 | Mọi giao dịch do user tạo và user chịu trách nhiệm. Cảnh báo, kết luận AI và ý kiến người thân chỉ để hỗ trợ user cân nhắc; MoGuard không bảo đảm phát hiện mọi lừa đảo và không chịu trách nhiệm thay user. User luôn quyết định có tạo giao dịch và có hủy hay không; ở `WARN` và khi tự xác nhận, user tự quyết hoàn toàn. Tạm giữ (BR-39) là cam kết user tự chọn khi bật chế độ an toàn (FR-SAFE-01), hệ thống chỉ thực hiện đúng cam kết đó |

## 5. Ma trận quyết định

Áp dụng trong chế độ an toàn (BR-04). Ở lớp nền, mọi ô khác `ALLOW` đều là `WARN` (BR-01).

| Mức quen thuộc | Dưới ngưỡng bất thường | Từ ngưỡng bất thường đến dưới ngưỡng người thân | Từ ngưỡng người thân trở lên |
| --- | --- | --- | --- |
| Quen thuộc | `ALLOW` | `WARN` | `WARN` |
| Từng chuyển | `ALLOW` | `AI_VERIFY` | `AI_VERIFY` |
| Mới | `ALLOW` | `AI_VERIFY` | `GUARDIAN_REQUIRED` |

Các tín hiệu khác (tần suất, thời điểm, nội dung chuyển khoản, tuổi tài khoản) và kết quả đoạn chat có thể nâng kết quả lên bậc cao hơn, không bao giờ hạ xuống. Cách kết hợp cụ thể được đặc tả trong Risk Engine Spec. Ma trận chỉ quyết định khi nào cần hỏi; với `AI_VERIFY` và `GUARDIAN_REQUIRED`, kết quả cuối do kết luận AI quyết định theo mục 5.1.

### 5.1 Áp kết luận AI (BR-37)

| Kết luận AI | Từ `AI_VERIFY` | Từ `GUARDIAN_REQUIRED` |
| --- | --- | --- |
| `PLAUSIBLE`, đủ điều kiện BR-06 | `WARN`, user tự quyết | Giữ `GUARDIAN_REQUIRED` |
| `PLAUSIBLE`, không đủ điều kiện BR-06 | `GUARDIAN_REQUIRED` | Giữ `GUARDIAN_REQUIRED` |
| `UNCERTAIN` (kể cả các trường hợp của BR-38) | `GUARDIAN_REQUIRED` | Giữ `GUARDIAN_REQUIRED` |
| `SCAM_LIKELY` | `GUARDIAN_REQUIRED` + tạm giữ, cảnh báo đỏ | `GUARDIAN_REQUIRED` + tạm giữ, cảnh báo đỏ |

Mọi trường hợp đi sang người thân đều gửi kèm tóm tắt AI (FR-GRD-04).

## 6. Vòng đời đối tượng

### 6.1 Giao dịch

```mermaid
stateDiagram-v2
  [*] --> DRAFT: mở màn hình chuyển tiền
  DRAFT --> AWAITING_PIN: chốt ALLOW, hoặc WARN + Vẫn chuyển
  DRAFT --> VERIFYING: chốt AI_VERIFY hoặc GUARDIAN_REQUIRED
  VERIFYING --> AWAITING_PIN: kết luận AI cho WARN + Vẫn chuyển
  VERIFYING --> GUARDIAN_PENDING: kết luận AI cần người thân (có thể kèm tạm giữ)
  GUARDIAN_PENDING --> APPROVED: người thân duyệt
  GUARDIAN_PENDING --> CANCELLED: người thân từ chối
  GUARDIAN_PENDING --> SELF_CONFIRM_AVAILABLE: hết khoảng chờ
  APPROVED --> COMPLETED: Chuyển + PIN trong 15 phút
  APPROVED --> EXPIRED: quá 15 phút
  SELF_CONFIRM_AVAILABLE --> COMPLETED: tick cam kết + PIN (không tạm giữ)
  SELF_CONFIRM_AVAILABLE --> GUARDIAN_PENDING: gửi lại yêu cầu
  SELF_CONFIRM_AVAILABLE --> EXPIRED: quá 24 giờ kể từ lần hết chờ đầu
  GUARDIAN_PENDING --> EXPIRED: lượt gửi lại chạm hạn 24 giờ
  AWAITING_PIN --> COMPLETED: PIN đúng, đủ số dư
  COMPLETED --> [*]
  CANCELLED --> [*]
  EXPIRED --> [*]
```

- Từ mọi trạng thái trước `COMPLETED`, user hủy được → `CANCELLED` (FR-TRF-07).
- Đổi số tiền hoặc người nhận khi đang `GUARDIAN_PENDING` hoặc `APPROVED` → giao dịch cũ `CANCELLED`, tạo đánh giá mới (FR-GRD-11).
- Số dư không đủ khi nhập PIN → báo lỗi, giao dịch giữ nguyên trạng thái để user hủy hoặc sửa.
- Giao dịch bị tạm giữ (BR-39) đi qua cùng các trạng thái trên với cờ tạm giữ. Ở `SELF_CONFIRM_AVAILABLE`, giao dịch bị tạm giữ chỉ còn gửi lại yêu cầu, hủy, hoặc hết hạn; không có nhánh tự xác nhận.
- Giao dịch mới bị tạm giữ ngay theo BR-39 (cùng người nhận trong 24 giờ) đi thẳng `DRAFT → GUARDIAN_PENDING`, không qua `VERIFYING`.

### 6.2 Yêu cầu giảm bảo vệ

```mermaid
stateDiagram-v2
  [*] --> PENDING: user gửi yêu cầu
  PENDING --> APPLIED: 1 người thân đồng ý
  PENDING --> REJECTED: người thân từ chối
  PENDING --> APPLIED: 48 giờ không ai phản hồi
  PENDING --> WITHDRAWN: user rút lại
  APPLIED --> [*]
  REJECTED --> [*]
  WITHDRAWN --> [*]
```

### 6.3 Lời mời người thân

```mermaid
stateDiagram-v2
  [*] --> INVITED: user mời
  INVITED --> ACTIVE: người được mời chấp nhận
  INVITED --> DECLINED: người được mời từ chối
  INVITED --> REVOKED: người mời hủy
  ACTIVE --> LEFT: người thân tự rời
  ACTIVE --> REMOVED: yêu cầu xóa được áp dụng (BR-20)
```

## 7. Yêu cầu phi chức năng

| Mã | Nhóm | Yêu cầu |
| --- | --- | --- |
| NFR-01 | Hiệu năng | Đánh giá hành vi (không dùng LLM) trả về trong 0,5 giây |
| NFR-02 | Hiệu năng | LLM đọc đoạn chat: mục tiêu dưới 8 giây, quá thời gian thì áp dụng BR-09. AI xác minh (đọc câu chuyện và hồ sơ hành vi): mục tiêu dưới 8 giây, tối đa theo [API Contract mục 1.2](03-api-contract.md#12-thời-gian-chờ-khi-gọi-risk-engine); quá thời gian thì áp dụng BR-38 |
| NFR-03 | Hiệu năng | Thông báo đến trong 5 giây (BR-32) |
| NFR-04 | Sẵn sàng | Cả 3 service chạy liên tục, không "ngủ", đến hết 11/12/2026; dữ liệu persona khôi phục được về trạng thái seed bằng FR-CON-03 |
| NFR-05 | Giải thích được | Mọi kết quả khác `ALLOW` kèm danh sách tín hiệu và luật đã áp dụng. LLM đưa ra kết luận AI kèm dấu hiệu và câu trích làm bằng chứng; kết quả cuối do luật BR-37 quyết định. AI hỗ trợ, user chịu trách nhiệm (BR-41) |
| NFR-06 | Lưu vết | Lưu lại mọi đánh giá chốt, lần duyệt, từ chối, tự xác nhận và thay đổi cài đặt: ai, làm gì, lúc nào |
| NFR-07 | Bảo mật | PIN lưu dạng băm; khóa API LLM và chuỗi kết nối database không nằm trong repo; Risk Engine chỉ nhận request từ backend |
| NFR-08 | Quyền riêng tư | Tuân thủ BR-31, BR-34 và BR-40; chỉ thu thập dữ liệu cần cho tính năng |
| NFR-09 | Khả năng dùng | Tiếng Việt, câu ngắn, từ phổ thông, phù hợp người lớn tuổi; dùng được trên trình duyệt máy tính và điện thoại |
| NFR-10 | Thương hiệu | Tên, màu và giao diện không giống MoMo |

## 8. Dữ liệu chính

Chi tiết bảng và trường dữ liệu nằm trong [02 · Data Model & Persona](02-data-model-persona.md). Các đối tượng tối thiểu:

| Đối tượng | Mô tả |
| --- | --- |
| User | Số điện thoại, họ tên, ngày sinh, PIN đã băm, số dư, ngày mở tài khoản |
| Tài khoản ngân hàng giả lập | Ngân hàng, số tài khoản, tên chủ tài khoản |
| Giao dịch | Người gửi, người nhận, số tiền, nội dung, trạng thái (mục 6.1), cờ tạm giữ, dấu lừa đảo |
| Đánh giá | Kết quả, tín hiệu, luật đã áp dụng; chỉ lưu đánh giá chốt và kết quả AI xác minh (mục đích, kết luận AI, loại kịch bản, dấu hiệu, tóm tắt AI) |
| Kết quả đoạn chat | Dấu hiệu và câu trích, gắn với phiên chuyển tiền |
| Bộ nhớ đặc trưng | Đặc trưng theo user và người nhận, kèm giao dịch nguồn (BR-40) |
| Cài đặt bảo vệ | Bật/tắt, ngưỡng, khoảng chờ, câu trả lời cold start |
| Quan hệ người thân | User, người thân, trạng thái (mục 6.3) |
| Yêu cầu xác nhận giao dịch | Giao dịch, hạn, người quyết định, kết quả |
| Yêu cầu giảm bảo vệ | Loại thay đổi, trạng thái (mục 6.2), hạn 48 giờ |
| Thông báo | Người nhận, mã mẫu, nội dung, đã đọc |
| Nhật ký lưu vết | NFR-06 |

Risk Engine không lưu dữ liệu; backend gửi kèm dữ liệu cần thiết (lịch sử giao dịch, bộ nhớ đặc trưng) trong mỗi request.

## 9. Ngoài phạm vi

- Chuyển tiền thật, kết nối ngân hàng, NAPAS hay hệ thống của MoMo.
- OTP SMS khi đăng ký; SMS cho người thân không dùng ví (định hướng tương lai).
- Báo cáo cộng đồng, danh sách đen, học từ dữ liệu của user khác.
- Hướng dẫn xử lý sau khi đã chuyển tiền.
- User tự đánh dấu tài khoản tin cậy; tín hiệu trùng tên người nhận.
- Ghi âm cuộc gọi; nhận giọng nói trực tiếp (app chỉ nhận chữ và ảnh; user dùng tính năng nói thành chữ của bàn phím).
- Huấn luyện hoặc fine-tune mô hình riêng cho từng user (cá nhân hóa bằng hồ sơ hành vi, mục 1.2).
- Trang "Hỏi trước khi chuyển" riêng (đã gộp vào FR-CHAT).

## 10. Vấn đề mở

| Mã | Nội dung | Chốt ở đâu |
| --- | --- | --- |
| OPEN-01 | N và D của mức Quen thuộc (BR-03) | Đã chốt: BR-03 |
| OPEN-02 | Phân vị cho ngưỡng bất thường và ngưỡng người thân (BR-23) | Đã chốt: BR-23 |
| OPEN-03 | Mức mặc định theo nhóm tuổi và giá trị `k` (BR-26) | Đã chốt: BR-26 |
| OPEN-04 | Số ảnh tối đa mỗi lần kiểm tra đoạn chat (BR-08) | Đã chốt: 3 ảnh (API Contract) |
| OPEN-05 | Thời gian chờ tối đa khi backend gọi Risk Engine (BR-28) | Đã chốt: API Contract mục 1.2 |
| OPEN-06 | Nhà cung cấp LLM và hosting | Đã chốt: hosting ở [Tổng quan mục 14](00-overview.md#14-tech-stack-phân-công-và-kế-hoạch); LLM là Claude Haiku 5.5 (`claude-haiku-5-5`) qua Anthropic API ([Risk Engine Spec mục 8](06-risk-engine-spec.md#8-đọc-đoạn-chat--post-internalv1chatanalyze), DEC-31) |
| OPEN-07 | Độ dài tối thiểu của câu chuyện khi không có ảnh (BR-38) | Đã chốt: 30 ký tự (BR-38, DEC-54) |
