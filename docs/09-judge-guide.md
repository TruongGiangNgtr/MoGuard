# 09 · Hướng dẫn cho giám khảo

> Phiên bản 1.4 · 03/12/2026 (điền link, nút ảnh mẫu trong app, bỏ dòng liên hệ) · Bản 1.3: điền số tiền demo theo seed BR-26, DEC-61 · Bản 1.2: AI đọc câu chuyện lên đầu, tạm giữ, kịch bản Thu và Bảo, câu chuyện mẫu · Bản 1.1: số tiền theo ngưỡng thật, không ghi URL hay khóa engine · Nội dung gốc cho bản PDF 1 trang A4 (Frontend dàn trang ở M4). Mọi số tiền, tài khoản và persona lấy từ [Data Model](02-data-model-persona.md); khi Data Model đổi thì cập nhật file này trước rồi mới xuất PDF. Các mục **[Chưa có]** điền khi deploy xong.

---

## MoGuard – lớp phanh AI trước khi chuyển tiền

MoGuard biết thói quen chuyển tiền của chính bạn với từng người nhận, nên chỉ lên tiếng khi có điều bất thường. Lúc đó bạn kể lại chuyện gì đang xảy ra (gõ, hoặc bấm micro trên bàn phím để nói), **AI đọc câu chuyện cùng thói quen của bạn** để nhận ra kịch bản lừa đảo, và hỏi người thân mà bạn đã chọn từ trước. AI nhận ra lừa đảo thì giao dịch chỉ đi được khi người thân duyệt. Đây là **ví giả lập**: mọi tên, số điện thoại, số tài khoản và số tiền đều là dữ liệu giả, không liên quan tới MoMo hay ngân hàng thật.

| | Link |
| --- | --- |
| Ví MoGuard (dùng thử) | https://mo-guard.vercel.app |
| Developer Console (API, số đo đánh giá) | https://mo-guard.vercel.app/console |
| Tài liệu API (Swagger) | https://moguard.onrender.com/swagger |

**Rút gọn thời gian cho demo:** khoảng chờ người thân là **1 phút** (thực tế 30 phút / 1 giờ / 2 giờ), lần nhắc ở **giây 30**. Các mốc khác giữ như thiết kế thật.

### Tài khoản có sẵn – PIN chung `111111`

| Persona | Số điện thoại | Vai trò |
| --- | --- | --- |
| Bà Nguyễn Thị Lan, 62 tuổi | 0900000001 | Đã bật chế độ an toàn; người thân: Khang, Hoa |
| Trần Minh Khang, 36 tuổi | 0900000002 | Con trai, người thân của bà Lan |
| Trần Thu Hoa, 33 tuổi | 0900000003 | Con gái, người thân của bà Lan và An |
| Lê Quốc Bảo, 20 tuổi | 0900000004 | Sinh viên, đã bật chế độ an toàn; người thân: Thu (mẹ) |
| Phạm Thị Thu, 48 tuổi | 0900000005 | Buôn bán nhỏ, đã bật chế độ an toàn; người thân: Bảo. Cũng là người thân của Bảo |
| Đỗ Minh An, 21 tuổi | 0900000006 | Đã bật chế độ an toàn; người thân: Hoa |
| Võ Thanh Tú, 27 tuổi | 0900000007 | Bán hàng online, chỉ dùng lớp nền |

Muốn xem phía người thân: mở **cửa sổ ẩn danh** hoặc trình duyệt khác và đăng nhập persona người thân. Bạn cũng có thể tự đăng ký tài khoản mới (không cần OTP, được tặng 100.000.000đ tiền giả).

### Tài khoản ngân hàng giả dùng trong kịch bản

| Ngân hàng | Số tài khoản | Chủ tài khoản | Dùng cho |
| --- | --- | --- | --- |
| VCB | 999901236789 | TRAN VAN BINH | Kịch bản 3 |
| TCB | 999902458812 | NGUYEN THI MAI | Kịch bản 4 |
| BIDV | 999905634218 | HOANG THI NGOC | Kịch bản 5 |
| VPB | 999906987150 | CONG TY TNHH THOI TRANG SAO MOC | Kịch bản 6 |
| MB | 999903771045 | LE HOANG PHUC | Kịch bản 7 |
| TPB | 999908451326 | CONG TY TNHH VAI SOI AN PHAT | Kịch bản 4 |

### 8 kịch bản gợi ý (khoảng 12 phút)

Ở bước "Kể cho MoGuard nghe", bạn có thể dán nguyên câu chuyện mẫu bên dưới hoặc tự kể theo cách của mình.

| # | Đăng nhập | Làm gì | Bạn sẽ thấy |
| --- | --- | --- | --- |
| 1 | Bà Lan + Khang | Chuyển **50.000.000đ** tới VCB 999901236789, nội dung "nop tien tam giu". Kể: *"Có người tự xưng công an quận bảo tài khoản tôi dính đường dây rửa tiền, phải chuyển vào tài khoản tạm giữ để điều tra, dặn không được nói với con cháu."* | AI nhận ra giả danh công an kèm câu trích → **tạm giữ**. Đăng nhập Khang ở cửa sổ khác: yêu cầu có tóm tắt AI; bấm Từ chối → giao dịch bị hủy. Không ai phản hồi trong 1 phút → bà Lan chỉ được gửi lại hoặc hủy, không tự chuyển được |
| 2 | Bảo | Chuyển **1.700.000đ** tới TCB 999902458812, chọn "Việc làm online". Kể: *"Một chị trên Facebook nhận em làm cộng tác viên, giờ bảo nạp 2 triệu để nhận nhiệm vụ lớn, làm xong trả cả gốc lẫn thưởng."* | AI nhận ra lừa đảo việc làm online → tạm giữ, hỏi mẹ (Thu) |
| 3 | An | Chuyển **4.500.000đ** tới BIDV 999905634218, chọn "Đặt cọc / dịch vụ". Kể: *"Em cọc phòng trọ mới, đã đến xem phòng, gặp chủ nhà và ký hợp đồng 6 tháng."* | AI thấy hợp lý → chỉ lưu ý, An tự quyết |
| 4 | Thu, rồi Bảo | Thu chuyển **8.300.000đ**, Bảo chuyển **1.700.000đ** tới TPB 999908451326, chọn "Trả tiền hàng", kể cùng một câu: *"Chuyển tiền nhập một lô vải cho xưởng mới quen qua nhóm Zalo buôn bán, họ báo giá rẻ hơn chỗ cũ."* | **Cùng câu chuyện, khác kết luận:** với chị Thu (hay nhập hàng) AI thấy hợp lý; với Bảo (sinh viên) AI chưa chắc → hỏi mẹ |
| 5 | Bà Lan | Chuyển 3.000.000đ cho ví Khang (0900000002) | Chuyển bình thường, không bị làm phiền |
| 6 | Bà Lan | Chuyển 30.000.000đ cho ví Khang | Chỉ một thẻ lưu ý, không hỏi người thân |
| 7 | Tú | Bấm "Nhờ AI kiểm tra đoạn chat", bấm **"Dùng ảnh mẫu demo"**, rồi chuyển **7.400.000đ** tới MB 999903771045 | Tú chưa bật chế độ an toàn: cảnh báo đỏ kèm câu trích, Tú vẫn tự quyết |
| 8 | Tú | Chuyển **7.400.000đ** tới VPB 999906987150 (nhà cung cấp mới) | Không bị làm phiền, vì Tú vốn hay chuyển cho tài khoản mới |

**AI nằm ở đâu?** Thống kê thói quen của từng user quyết định khi nào cần hỏi. Khi cần, AI (Claude Haiku 5.5) đọc câu chuyện bạn kể cùng hồ sơ thói quen của chính bạn và kết luận hợp lý / chưa rõ / có dấu hiệu lừa đảo; luật công khai áp kết luận đó. Developer Console có số đo của AI khi có và khi không có hồ sơ thói quen. Bạn luôn là người quyết định và chịu trách nhiệm với giao dịch của mình.

**Nếu thấy thông báo "Tài khoản này vừa được AI nhận ra dấu hiệu lừa đảo lúc…"** ở kịch bản 1, 2 hoặc phần của Bảo ở kịch bản 4: một giám khảo khác vừa thử kịch bản này. Theo thiết kế, trong 24 giờ sau khi AI phát hiện lừa đảo, mọi giao dịch mới tới cùng tài khoản được tạm giữ ngay, không cần kể lại, để kẻ gian không đổi số tiền rồi bảo nạn nhân kể chuyện khác. Bạn vẫn xem được phía người thân (tóm tắt AI, Duyệt / Từ chối). Muốn tự thử bước kể chuyện, dùng kịch bản 3 hoặc phần của chị Thu ở kịch bản 4.

Đội sẽ khôi phục dữ liệu về trạng thái ban đầu khi cần. Nếu một kịch bản không ra đúng như trên (ví dụ do giám khảo khác vừa thao tác cùng persona), vui lòng thử lại sau ít phút hoặc dùng tài khoản tự đăng ký.

---

## Ghi chú cho đội (không đưa vào PDF)

- Thứ tự kịch bản trong PDF đã đổi so với Data Model 8.3 để giám khảo gặp phần AI trước: PDF 1 = DM 3, PDF 2 = DM 4, PDF 3 = DM 5, PDF 4 = DM 8, PDF 5 = DM 1, PDF 6 = DM 2, PDF 7 = DM 7, PDF 8 = DM 6.
- Sau một lần kết luận lừa đảo, giao dịch mới tới **cùng tài khoản** trong 24 giờ bị tạm giữ ngay, không có bước kể chuyện (BR-39). Nhiều giám khảo cùng thử kịch bản 1, 2 hoặc phần của Bảo ở kịch bản 4 sẽ gặp điều này. Đã chốt giữ 24 giờ (DEC-53): app hiện thông báo FR-GRD-18 và phần PDF ở trên giải thích cho giám khảo; không khôi phục dữ liệu định kỳ chỉ vì lý do này.
- Chạy mỗi kịch bản có câu chuyện ít nhất 3 lần trước khi in (Test Plan 5.1).
- Số tiền kịch bản đã chốt theo bảng ở [Test Plan mục 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản) (DEC-61). Link đã điền; nhóm chốt không in liên hệ cá nhân.
- Ảnh chat mẫu kịch bản 7 có sẵn trong app qua nút "Dùng ảnh mẫu demo" (bản gốc ở `data/chat-samples/`), nên giám khảo không cần link tải.
- Số tiền demo tính theo ngưỡng của file seed; sau khi sinh lại seed (đổi tham số engine) phải tính lại theo Test Plan mục 4 và sửa bảng trên.
- Mọi chức năng của engine đến tay giám khảo qua web (web → backend → engine). **Không ghi URL hay khóa của Risk Engine** vào hướng dẫn: mở URL engine bằng trình duyệt chỉ thấy `401` (DEC-38). Bảng đối chiếu: đánh giá giao dịch, ngưỡng cá nhân, mức quen thuộc → màn hình chuyển tiền; đọc đoạn chat bằng LLM → nút "Nhờ AI kiểm tra đoạn chat"; AI đọc câu chuyện cùng hồ sơ → bottom sheet "Kể cho MoGuard nghe"; tóm tắt AI → màn hình người thân; ngưỡng đề xuất → bật chế độ an toàn; số đo tập test → Developer Console; API → Swagger của backend.
- Trước khi in: backend phải gọi engine thật (TC-OPS-06), nếu không giám khảo chỉ thấy kết quả Mock, không có LLM và số đo thật.
- Hướng dẫn tối đa 1 trang A4 ([Giao việc mục 5](05-assignments.md#5-frontend)); nếu tràn, bỏ bảng ngân hàng (đã có trong từng dòng kịch bản) trước, rồi rút gọn kịch bản 5, 6, 8 thành một dòng. Không cắt kịch bản 1–4.
- Mã quản trị khôi phục dữ liệu **không** in vào hướng dẫn.
- Không in liên hệ cá nhân của thành viên; giám khảo liên hệ qua BTC.
