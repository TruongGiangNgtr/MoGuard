# 09 · Hướng dẫn cho giám khảo

> Phiên bản 1.1 · 30/11/2026 (số tiền theo ngưỡng thật, không ghi URL hay khóa engine) · Nội dung gốc cho bản PDF 1 trang A4 (Frontend dàn trang ở M4). Mọi số tiền, tài khoản và persona lấy từ [Data Model](02-data-model-persona.md); khi Data Model đổi thì cập nhật file này trước rồi mới xuất PDF. Các mục **[Chưa có]** điền khi deploy xong.

---

## MoGuard – lớp phanh AI trước khi chuyển tiền

MoGuard học thói quen chuyển tiền của chính bạn với từng người nhận. Nó chỉ lên tiếng khi có điều bất thường, và với giao dịch rủi ro cao thì hỏi người thân mà bạn đã chọn từ trước. Đây là **ví giả lập**: mọi tên, số điện thoại, số tài khoản và số tiền đều là dữ liệu giả, không liên quan tới MoMo hay ngân hàng thật.

| | Link |
| --- | --- |
| Ví MoGuard (dùng thử) | **[Chưa có]** |
| Developer Console (API, số đo AI) | **[Chưa có]** |
| Tài liệu API (Swagger) | **[Chưa có]** |

**Rút gọn thời gian cho demo:** khoảng chờ người thân là **1 phút** (thực tế 30 phút / 1 giờ / 2 giờ), lần nhắc ở **giây 30**. Các mốc khác giữ như thiết kế thật.

### Tài khoản có sẵn – PIN chung `111111`

| Persona | Số điện thoại | Vai trò |
| --- | --- | --- |
| Bà Nguyễn Thị Lan, 62 tuổi | 0900000001 | Đã bật chế độ an toàn; người thân: Khang, Hoa |
| Trần Minh Khang, 36 tuổi | 0900000002 | Con trai, người thân của bà Lan |
| Trần Thu Hoa, 33 tuổi | 0900000003 | Con gái, người thân của bà Lan và An |
| Lê Quốc Bảo, 20 tuổi | 0900000004 | Sinh viên, đã bật chế độ an toàn; người thân: Thu |
| Phạm Thị Thu, 48 tuổi | 0900000005 | Mẹ, người thân của Bảo |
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

### 7 kịch bản gợi ý (khoảng 10 phút)

| # | Đăng nhập | Làm gì | Bạn sẽ thấy |
| --- | --- | --- | --- |
| 1 | Bà Lan | Chuyển 3.000.000đ cho ví Khang (0900000002) | Chuyển bình thường, không bị làm phiền |
| 2 | Bà Lan | Chuyển 30.000.000đ cho ví Khang | Chỉ một thẻ lưu ý, không hỏi người thân |
| 3 | Bà Lan + Khang | Chuyển **[số tiền demo]** tới VCB 999901236789, nội dung "nop tien tam giu" | Cần người thân xác nhận; đăng nhập Khang ở tab khác và bấm Từ chối → giao dịch bị hủy. Không ai phản hồi trong 1 phút → bà Lan chọn tự xác nhận hoặc gửi lại yêu cầu |
| 4 | Bảo | Chuyển **[số tiền demo]** tới TCB 999902458812, chọn "Việc làm online", trả lời Có ở câu nạp tiền trước | AI xác minh phát hiện kịch bản → chuyển sang hỏi mẹ (Thu) |
| 5 | An | Chuyển **[số tiền demo]** tới BIDV 999905634218, chọn "Đặt cọc / dịch vụ", trả lời đã xem phòng và có hợp đồng | AI xác minh thấy hợp lý → chỉ lưu ý, An tự quyết |
| 6 | Tú | Chuyển **[số tiền demo]** tới VPB 999906987150 (nhà cung cấp mới) | Không bị làm phiền, vì Tú vốn hay chuyển cho tài khoản mới |
| 7 | Tú | Bấm "Nhờ AI kiểm tra đoạn chat", gửi ảnh chat mẫu **[link ảnh mẫu]**, rồi chuyển **[số tiền demo]** tới MB 999903771045 | Cảnh báo đỏ kèm câu trích từ đoạn chat; Tú vẫn tự quyết |

**AI nằm ở đâu?** Thống kê thói quen của từng user quyết định khi nào can thiệp; LLM đọc đoạn chat và chọn câu hỏi xác minh. LLM không tự ra quyết định cuối: mọi cảnh báo đều có lý do và luật áp dụng, xem ở Developer Console cùng số đo trên tập test.

Đội sẽ khôi phục dữ liệu về trạng thái ban đầu khi cần. Nếu một kịch bản không ra đúng như trên (ví dụ do giám khảo khác vừa thao tác cùng persona), vui lòng thử với tài khoản tự đăng ký hoặc liên hệ đội: **[Chưa có liên hệ]**.

---

## Ghi chú cho đội (không đưa vào PDF)

- Số tiền kịch bản 5 chờ hiệu chỉnh ([Test Plan mục 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản)); không in PDF khi còn **[Chưa có]**.
- Ảnh chat mẫu kịch bản 7 nằm trong `data/chat-samples/`; repo private nên giám khảo không mở được: cần link tải công khai hoặc nút "dùng ảnh mẫu" trong app.
- **[số tiền demo]** tính theo [Test Plan mục 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản) từ ngưỡng thật trong file seed (DEC-35).
- Mọi chức năng của engine đến tay giám khảo qua web (web → backend → engine). **Không ghi URL hay khóa của Risk Engine** vào hướng dẫn: mở URL engine bằng trình duyệt chỉ thấy `401` (DEC-38). Bảng đối chiếu: đánh giá giao dịch, ngưỡng cá nhân, mức quen thuộc → màn hình chuyển tiền; đọc đoạn chat bằng LLM → nút "Nhờ AI kiểm tra đoạn chat"; AI xác minh → bottom sheet khi kết quả là AI xác minh; ngưỡng đề xuất → bật chế độ an toàn; số đo tập test → Developer Console; API → Swagger của backend.
- Trước khi in: backend phải gọi engine thật (TC-OPS-06), nếu không giám khảo chỉ thấy kết quả Mock, không có LLM và số đo thật.
- Hướng dẫn tối đa 1 trang A4 ([Giao việc mục 5](05-assignments.md#5-frontend)); nếu tràn, bỏ bảng ngân hàng (đã có trong từng dòng kịch bản) trước.
- Mã quản trị khôi phục dữ liệu **không** in vào hướng dẫn.
- Liên hệ của đội là thông tin cá nhân: cả nhóm chốt dùng email chung hay số nào trước khi in.
