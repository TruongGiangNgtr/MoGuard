# 10 · Nội dung AI cho slide và README engine

> Phiên bản 1.1 · 30/11/2026 (LLM, vòng cập nhật ngưỡng, BankSim, số đo theo DEC-26, khai báo AI tách hai phần) · Chủ sở hữu: Triển. Nội dung gốc để Frontend đưa vào slide (đầu ra M4 của Triển theo [Giao việc mục 3](05-assignments.md#3-risk-engine--triển)) và để chép vào `engine/README.md`. Mọi con số đánh dấu **[Điền sau]** lấy từ `engine/evaluation/result.json` sau khi chạy tập test; **không** đưa số ước đoán lên slide.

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

**Ngưỡng đi theo thói quen** (DEC-33, [Spec 4.5](06-risk-engine-spec.md#45-ngưỡng-ban-đầu-của-persona-và-vòng-cập-nhật-theo-thói-quen)): ngưỡng ban đầu tính từ 6 tháng lịch sử → mỗi giao dịch mới làm lịch sử dài thêm → mỗi tháng tính lại P90 và 3 × P95 trên 180 ngày gần nhất → tăng tối đa 20%, giảm không giới hạn. Mức quen thuộc, ngưỡng riêng người quen và cộng dồn 24 giờ thì tính lại ngay mỗi lần chấm. Không demo riêng; trên slide trích 2 đoạn code: hàm tính ngưỡng của engine và bước tính lại hằng tháng trong `TimerJob` của backend.

## 3. Slide: đánh giá trung thực (1 trang)

**Tập test:** khoảng 150 kịch bản có nhãn, một nửa lừa đảo (giả công an, việc làm online, đầu tư, giả người thân, đặt cọc, hàng giả, dựng lại từ cảnh báo công khai) và một nửa hợp lệ, gồm cả giao dịch hợp lệ nhưng bất thường. Tập test tách riêng khỏi tập dùng để chỉnh luật.

| Số đo | Ý nghĩa | Kết quả |
| --- | --- | --- |
| Recall | Tỉ lệ vụ lừa đảo bị đưa lên AI xác minh hoặc hỏi người thân | **[Điền sau]** |
| Precision | Khi can thiệp mạnh, bao nhiêu phần trăm là lừa đảo thật | **[Điền sau]** |
| Recall mở rộng | Tỉ lệ vụ lừa đảo có kết quả khác ALLOW (gồm cả WARN) | **[Điền sau]** |
| Tỉ lệ làm phiền | Tỉ lệ giao dịch hợp lệ bị đưa lên trên ALLOW | **[Điền sau]** |
| Tỉ lệ làm phiền trên BankSim | Như trên, tính trên khách hàng hợp lệ của BankSim (nguồn: Kaggle `ntnu-testimon/banksim1`) | **[Điền sau]** |

Định nghĩa theo DEC-26 và [Spec 9.2](06-risk-engine-spec.md#92-số-đo); ghi kèm số kịch bản và cách chia tập phát triển / tập test.

Kèm confusion matrix 4 trạng thái × 2 nhãn (ảnh chụp từ Developer Console).

**Engine sai ở đâu** (bắt buộc có, chọn 3–5 ca tiêu biểu từ tập test, gồm cả bỏ sót và báo nhầm, mỗi ca giải thích vì sao luật sai):

| Ca | Kết quả engine | Vì sao sai | Hướng cải thiện |
| --- | --- | --- | --- |
| **[Điền sau]** | | | |

**Giới hạn cần nói trên slide:** dữ liệu giao dịch là giả lập, hiệu chỉnh từ BankSim; recall đo trên kịch bản do nhóm viết, vì không có bộ dữ liệu công khai về lừa đảo nạn nhân tự chuyển tiền.

Gợi ý loại ca thường gặp để soi: lừa đảo số tiền nhỏ dưới ngưỡng và không gửi đoạn chat; giao dịch hợp lệ lớn bất thường tới người nhận mới (mua xe, đóng học phí).

**Trade-off:** can thiệp nhiều thì user quen bỏ qua cảnh báo; can thiệp ít thì bỏ sót. MoGuard chọn ít làm phiền ở lớp nền và chỉ chặt khi user tự bật chế độ an toàn.

## 4. Khai báo nguồn dữ liệu và công cụ AI

Thể lệ yêu cầu khai báo nguồn dữ liệu, thư viện mã nguồn mở và công cụ AI. Đưa vào README gốc và một dòng trên slide cuối.

| Mục | Nội dung |
| --- | --- |
| Dữ liệu giao dịch, persona, danh bạ ngân hàng | Giả lập hoàn toàn do đội sinh bằng script trong `data/` (seed cố định); không dùng dữ liệu người thật (BR-31) |
| Kịch bản lừa đảo, ảnh chat mẫu | Đội tự dựng lại từ cảnh báo công khai; mỗi kịch bản trong tập test ghi nguồn tham khảo |
| Dữ liệu tham chiếu ngoài | BankSim (Kaggle `ntnu-testimon/banksim1`): hiệu chỉnh phân phối số tiền, tần suất, tỉ lệ lặp người nhận cho persona và đo tỉ lệ làm phiền. Không chứa thông tin cá nhân thật; không commit dữ liệu gốc. **[Ghi giấy phép sau khi kiểm tra trên Kaggle]** |
| AI trong sản phẩm | Claude Haiku 5.5 (`claude-haiku-5-5`, Anthropic API): đọc ảnh và chữ đoạn chat, chọn 2 câu hỏi xác minh. Quyết định cuối do luật trong code |
| Thư viện chính của engine | FastAPI, Pydantic, NumPy, pytest (cập nhật theo `engine/requirements.txt`) |
| AI hỗ trợ làm bài | Claude Code: hỗ trợ viết code và tài liệu. **[Cả nhóm bổ sung nếu dùng công cụ khác]** |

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
Recall: [điền], recall mở rộng: [điền], precision: [điền], tỉ lệ làm phiền: [điền], tỉ lệ làm phiền trên BankSim: [điền].
LLM: Claude Haiku 5.5 (`claude-haiku-5-5`), biến môi trường `LLM_PROVIDER`, `LLM_MODEL`, `LLM_API_KEY`. `GET /internal/v1/health` không cần khóa.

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
| Chọn 3–5 ca engine sai | Kết quả tập test |
| Đo tỉ lệ làm phiền trên BankSim | Tải BankSim, kiểm tra giấy phép |
| Bổ sung công cụ AI hỗ trợ làm bài (nếu có ngoài Claude Code), giấy phép BankSim | Cả nhóm; Triển |
| Chụp confusion matrix từ Console | Console chạy trên bản deploy |
