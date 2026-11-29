# 10 · Nội dung AI cho slide và README engine

> Phiên bản 1.0 · 30/11/2026 · Chủ sở hữu: Triển. Nội dung gốc để Frontend đưa vào slide (đầu ra M4 của Triển theo [Giao việc mục 3](05-assignments.md#3-risk-engine--triển)) và để chép vào `engine/README.md`. Mọi con số đánh dấu **[Điền sau]** lấy từ `engine/evaluation/result.json` sau khi chạy tập test; **không** đưa số ước đoán lên slide.

## 1. Slide: AI nằm ở đâu (1 trang)

**Tiêu đề:** AI quyết định khi nào lên tiếng, không quyết định thay bạn.

Sơ đồ đề xuất (trái sang phải):

```
Thói quen của chính bạn ──► Thống kê cá nhân ──┐
(180 ngày, từng người nhận)  ngưỡng P90 / 3×P95 │
                                                ├──► Bộ luật minh bạch ──► ALLOW / WARN / AI_VERIFY / GUARDIAN_REQUIRED
Đoạn chat bạn gửi (tùy chọn) ──► LLM đọc dấu hiệu ┤        (ma trận + nâng mức)          kèm lý do và luật đã áp dụng
Câu trả lời xác minh ──────────► luật chấm Có/Không ┘
```

Ba ý chính:

| Thành phần AI | Làm gì | Vì sao đáng tin |
| --- | --- | --- |
| Thống kê hành vi cá nhân | Học mức tiền thường chuyển của từng user, và riêng với từng người nhận quen | Dùng trung vị và phân vị, không dùng trung bình nên một khoản lớn hiếm gặp không kéo lệch; chỉ học từ chính user |
| LLM đọc đoạn chat | Nhận ra 7 nhóm dấu hiệu lừa đảo (giả danh cơ quan, hối thúc, giữ bí mật, "tài khoản an toàn", nạp tiền trước, hứa lãi, xin OTP) kèm câu trích làm bằng chứng | Chỉ được nâng mức rủi ro, không bao giờ hạ; ảnh xóa ngay sau khi đọc |
| AI xác minh | LLM chọn 2 câu hỏi Có/Không phù hợp tình huống từ ngân hàng câu hỏi viết sẵn | Câu trả lời được chấm bằng luật nên kết quả lặp lại được; chỉ hạ được một bậc |

Câu chốt: *LLM không tự ra quyết định cuối. Mọi cảnh báo đều truy ngược được tới tín hiệu và luật.*

## 2. Slide: cá nhân hóa thay vì một ngưỡng chung (1 trang)

Dùng 3 persona để minh họa cùng một quy tắc cho ra ngưỡng khác nhau. Số liệu dưới đây là **mô phỏng**; thay bằng số từ seed chính thức trước khi in.

| Persona | Thói quen | Ngưỡng bất thường | Ngưỡng người thân | Hệ quả |
| --- | --- | --- | --- | --- |
| Bà Lan, 62 tuổi | Ít, đều; 3 triệu/tháng cho con | ~2,3 triệu | ~8,9 triệu | 30 triệu cho con: chỉ lưu ý. 50 triệu cho tài khoản lạ: hỏi người thân |
| Bảo, 20 tuổi | Nhiều khoản nhỏ | ~0,4 triệu | ~6,0 triệu | 2 triệu cho tài khoản lạ: AI xác minh |
| Tú, 27 tuổi | Hay trả nhà cung cấp mới, 2–15 triệu | ~11,9 triệu | ~35 triệu | 5 triệu cho nhà cung cấp mới: không làm phiền |

Cold start: tài khoản mới dùng mức mặc định theo nhóm tuổi, rồi chuyển dần sang thói quen cá nhân theo `w = n / (n + 20)`. Ví dụ sau 20 giao dịch, ngưỡng dựa một nửa vào thói quen cá nhân.

## 3. Slide: đánh giá trung thực (1 trang)

**Tập test:** khoảng 150 kịch bản có nhãn, một nửa lừa đảo (giả công an, việc làm online, đầu tư, giả người thân, đặt cọc, hàng giả, dựng lại từ cảnh báo công khai) và một nửa hợp lệ, gồm cả giao dịch hợp lệ nhưng bất thường. Tập test tách riêng khỏi tập dùng để chỉnh luật.

| Số đo | Ý nghĩa | Kết quả |
| --- | --- | --- |
| Recall | Tỉ lệ vụ lừa đảo bị đưa lên AI xác minh hoặc hỏi người thân | **[Điền sau]** |
| Precision | Khi can thiệp mạnh, bao nhiêu phần trăm là lừa đảo thật | **[Điền sau]** |
| Tỉ lệ làm phiền | Tỉ lệ giao dịch hợp lệ bị đưa lên trên ALLOW | **[Điền sau]** |

Kèm confusion matrix 4 trạng thái × 2 nhãn (ảnh chụp từ Developer Console).

**Engine sai ở đâu** (bắt buộc có, chọn 2–3 ca từ kết quả thật):

| Ca | Kết quả engine | Vì sao sai | Hướng cải thiện |
| --- | --- | --- | --- |
| **[Điền sau]** | | | |

Gợi ý loại ca thường gặp để soi: lừa đảo số tiền nhỏ dưới ngưỡng và không gửi đoạn chat; giao dịch hợp lệ lớn bất thường tới người nhận mới (mua xe, đóng học phí).

**Trade-off:** can thiệp nhiều thì user quen bỏ qua cảnh báo; can thiệp ít thì bỏ sót. MoGuard chọn ít làm phiền ở lớp nền và chỉ chặt khi user tự bật chế độ an toàn.

## 4. Khai báo nguồn dữ liệu và công cụ AI

Thể lệ yêu cầu khai báo nguồn dữ liệu, thư viện mã nguồn mở và công cụ AI. Đưa vào README gốc và một dòng trên slide cuối.

| Mục | Nội dung |
| --- | --- |
| Dữ liệu giao dịch, persona, danh bạ ngân hàng | Giả lập hoàn toàn do đội sinh bằng script trong `data/` (seed cố định); không dùng dữ liệu người thật (BR-31) |
| Kịch bản lừa đảo, ảnh chat mẫu | Đội tự dựng lại từ cảnh báo công khai; mỗi kịch bản trong tập test ghi nguồn tham khảo |
| LLM trong sản phẩm | **[Điền sau khi chốt PEND-01]**: nhà cung cấp, model |
| Thư viện chính của engine | FastAPI, Pydantic, NumPy, pytest (cập nhật theo `engine/requirements.txt`) |
| Công cụ AI hỗ trợ phát triển | **[Cả nhóm khai báo]**: công cụ trợ lý lập trình và viết tài liệu đã dùng |

## 5. README engine (chép vào `engine/README.md`)

> Bản dưới là phần mô tả; phần cài đặt, chạy, deploy giữ theo `engine/README.md` hiện có trên nhánh engine. Khi gộp, không xóa hướng dẫn deploy đã viết.

```markdown
## MoGuard Risk Engine

Dịch vụ FastAPI không lưu trạng thái, chấm rủi ro cho từng giao dịch trước khi tiền rời ví.
Chỉ backend gọi được (header `X-Internal-Key`). Đặc tả đầy đủ: `docs/06-risk-engine-spec.md`.

### Cách engine quyết định
1. Xếp người nhận: Quen thuộc (≥ 3 lần, trải dài ≥ 30 ngày), Từng chuyển, Mới.
2. So số tiền với ngưỡng cá nhân (P90 và 3 × P95 lịch sử 180 ngày; người quen so với chính người đó).
3. Tra ma trận quyết định, sau đó chỉ nâng mức khi có dấu hiệu lừa đảo trong đoạn chat hoặc ≥ 2 tín hiệu phụ.
4. Lớp nền chỉ trả ALLOW hoặc WARN.

### Endpoint
| Endpoint | Việc |
| --- | --- |
| `POST /internal/v1/score` | Chấm một giao dịch |
| `POST /internal/v1/thresholds/suggest` | Đề xuất ngưỡng |
| `POST /internal/v1/chat/analyze` | LLM đọc đoạn chat |
| `POST /internal/v1/verify/questions` · `/verify/evaluate` | AI xác minh |
| `GET /internal/v1/evaluation` | Số đo trên tập test |
| `GET /internal/v1/health` | Kiểm tra sống |

### Đánh giá
Chạy script đánh giá trên `data/testset/`, kết quả ghi vào `engine/evaluation/result.json`.
Recall: [điền], precision: [điền], tỉ lệ làm phiền: [điền].

### Quyền riêng tư
Không lưu request, không ghi ảnh hay nội dung chat vào log. Không nhận họ tên, số điện thoại, tên người nhận.

### Dữ liệu
Toàn bộ dữ liệu là giả lập (xem `data/`). Không có thông tin cá nhân thật.
```

## 6. Việc cần làm trước khi gửi Frontend (sáng 03/12)

| Việc | Phụ thuộc |
| --- | --- |
| Chạy tập test, điền số đo mục 3 và README | Tập test và engine bản đủ luật (M2) |
| Thay số ngưỡng mục 2 bằng số từ seed chính thức | Script `data/` (M1) |
| Chọn 2–3 ca engine sai | Kết quả tập test |
| Điền LLM và công cụ AI mục 4 | PEND-01; cả nhóm khai báo |
| Chụp confusion matrix từ Console | Console chạy trên bản deploy |
