# 10 · Nội dung AI cho slide và README engine

> Phiên bản 1.2 · 01/12/2026 (AI là cốt lõi theo SRS 1.5: câu chuyện, hồ sơ hành vi, tạm giữ, số đo có/không có hồ sơ; DEC-42 – DEC-52) · Bản 1.1: LLM, vòng cập nhật ngưỡng, BankSim, số đo theo DEC-26, khai báo AI tách hai phần · Chủ sở hữu: Triển. Nội dung gốc để Frontend đưa vào slide (đầu ra M4 của Triển theo [Giao việc mục 3](05-assignments.md#3-risk-engine--triển)) và để chép vào `engine/README.md`. Mọi con số đánh dấu **[Điền sau]** lấy từ `engine/evaluation/result.json` sau khi chạy tập test; **không** đưa số ước đoán lên slide.

## 1. Slide: AI nằm ở đâu (1 trang)

**Tiêu đề:** Thống kê biết khi nào cần hỏi. AI hiểu chuyện gì đang xảy ra.

Sơ đồ đề xuất (trái sang phải):

```
Thói quen của chính bạn ──► Thống kê cá nhân ──► Ma trận: ALLOW / WARN / AI_VERIFY / GUARDIAN_REQUIRED
(180 ngày, từng người nhận)  ngưỡng P90 / 3×P95                      │
                                                    AI_VERIFY / GUARDIAN_REQUIRED (chế độ an toàn)
                                                                     ▼
Bạn kể lại chuyện gì đang xảy ra ──┐
(gõ, hoặc nói thành chữ; kèm ảnh)  ├──► LLM ──► Hợp lý / Chưa rõ / Có dấu hiệu lừa đảo ──► Luật công khai
Hồ sơ thói quen + bộ nhớ của bạn ──┘     (kèm câu trích)                                   │
                                                          tự quyết (WARN) / hỏi người thân / TẠM GIỮ chờ người thân
```

Ba ý chính:

| Thành phần | Làm gì | Vì sao đáng tin |
| --- | --- | --- |
| Thống kê hành vi cá nhân (không phải AI) | Biết mức tiền thường chuyển của từng user và với từng người nhận quen; quyết định **khi nào** cần hỏi | Trung vị và phân vị, chỉ học từ chính user; tất định, test được |
| **AI đọc câu chuyện** (phần cốt lõi) | Đọc lời user tự kể cùng hồ sơ thói quen của chính họ; nhận ra kịch bản lừa đảo (giả công an, việc làm online, đầu tư…) kèm câu trích; viết tóm tắt cho người thân | Kết luận phải kèm bằng chứng; hậu kiểm ép kết luận khớp bằng chứng; chỉ hạ được vùng rủi ro vừa và chỉ khi không có dấu hiệu nào |
| Tạm giữ | AI nhận ra lừa đảo thì giao dịch chỉ đi khi người thân duyệt | Là cam kết user tự chọn khi bật chế độ an toàn; người thân luôn mở được |

Câu chốt: *Bỏ AI ra, MoGuard chỉ còn biết "số tiền này lạ". Có AI, MoGuard hiểu "bà đang bị giả danh công an" và gọi đúng người vào cuộc.*

Ví dụ thật trên demo: bà Lan kể *"bên công an bảo chuyển vào tài khoản tạm giữ để điều tra, dặn không được nói với con cháu"* → AI: giả danh cơ quan nhà nước, có yêu cầu giữ bí mật → tạm giữ, con trai nhận tóm tắt và gọi cho bà.

## 2. Slide: cá nhân hóa ở cả hai tầng (1 trang)

**Tầng AI: cùng câu chuyện, khác người, khác kết luận** (kịch bản 8, DEC-51). Một mô hình LLM chung cho mọi user; cá nhân hóa nằm ở hồ sơ hành vi và bộ nhớ đưa vào prompt, không huấn luyện mô hình riêng (DEC-47).

| Người kể | Câu chuyện | Hồ sơ AI thấy | Kết luận |
| --- | --- | --- | --- |
| Chị Thu, 48 tuổi, buôn bán nhỏ | "Chuyển tiền nhập một lô vải cho xưởng mới quen qua nhóm Zalo buôn bán" | Nhập hàng 3–4 lần/tháng, bộ nhớ có nhiều lần trả nhà cung cấp | Hợp lý → tự quyết |
| Bảo, 20 tuổi, sinh viên | Y hệt | Tiền trọ, ăn uống; chưa từng trả nhà cung cấp | Chưa rõ hoặc lừa đảo → hỏi mẹ |

Bộ nhớ chỉ giữ loại mục đích, quan hệ, có lặp lại không; không giữ nguyên văn. Chỉ ghi từ giao dịch bình thường hoặc được người thân duyệt, nên kẻ gian không "dạy" được bộ nhớ.

**Tầng thống kê: ngưỡng theo từng người.** Dùng 3 persona để minh họa cùng một quy tắc cho ra ngưỡng khác nhau. Số liệu lấy từ file seed chính thức (BR-26 mới).

| Persona | Thói quen | Ngưỡng bất thường | Ngưỡng người thân | Hệ quả |
| --- | --- | --- | --- | --- |
| Bà Lan, 62 tuổi | Ít, đều; 3 triệu/tháng cho con | 3,0 triệu | 9,0 triệu | 30 triệu cho con: chỉ lưu ý. 50 triệu cho tài khoản lạ: hỏi người thân |
| Bảo, 20 tuổi | Nhiều khoản nhỏ | 0,4 triệu | 7,5 triệu | 1,7 triệu cho tài khoản lạ: kể lại cho AI |
| Tú, 27 tuổi | Hay trả nhà cung cấp mới, 2–15 triệu | 14,8 triệu | 68,4 triệu | 7,4 triệu cho nhà cung cấp mới: không làm phiền |

Cold start: tài khoản mới dùng mức mặc định theo nhóm tuổi (giá trị giả lập), rồi chuyển dần sang thói quen cá nhân theo `w = min(1, n / 30)`. Từ 30 giao dịch, ngưỡng hoàn toàn theo thói quen của chính người đó (DEC-55).

**Ngưỡng đi theo thói quen** (DEC-33, [Spec 4.5](06-risk-engine-spec.md#45-ngưỡng-ban-đầu-của-persona-và-vòng-cập-nhật-theo-thói-quen)): ngưỡng ban đầu tính từ 6 tháng lịch sử → mỗi giao dịch mới làm lịch sử dài thêm → mỗi tháng tính lại P90 và 3 × P95 trên 180 ngày gần nhất → tăng tối đa 20%, giảm không giới hạn. Mức quen thuộc, ngưỡng riêng người quen và cộng dồn 24 giờ thì tính lại ngay mỗi lần chấm. Không demo riêng; trên slide trích 2 đoạn code: hàm tính ngưỡng của engine và bước tính lại hằng tháng trong `TimerJob` của backend.

## 3. Slide: đánh giá trung thực (1 trang)

**Tập test:** khoảng 150 kịch bản có nhãn, một nửa lừa đảo (giả công an, việc làm online, đầu tư, giả người thân, đặt cọc, hàng giả, dựng lại từ cảnh báo công khai) và một nửa hợp lệ, gồm cả giao dịch hợp lệ nhưng bất thường. Tập test tách riêng khỏi tập dùng để chỉnh luật.

| Số đo | Ý nghĩa | Kết quả |
| --- | --- | --- |
| Recall | Tỉ lệ vụ lừa đảo bị đưa lên AI xác minh hoặc hỏi người thân | **[Điền sau]** |
| Precision | Khi can thiệp mạnh, bao nhiêu phần trăm là lừa đảo thật | **[Điền sau]** |
| Recall mở rộng | Tỉ lệ vụ lừa đảo có kết quả khác ALLOW (gồm cả WARN) | **[Điền sau]** |
| Tỉ lệ làm phiền | Tỉ lệ giao dịch hợp lệ bị đưa lên trên ALLOW | **[Điền sau]** |
| Tỉ lệ can thiệp mạnh | Tỉ lệ giao dịch hợp lệ phải AI xác minh hoặc hỏi người thân (báo ngang hàng với tỉ lệ làm phiền) | **[Điền sau]** |
| Tỉ lệ làm phiền trên BankSim | Như trên, tính trên khách hàng hợp lệ của BankSim (nguồn: Kaggle `ealaxi/banksim1`; 2.607 khách hàng, 73.736 giao dịch, lịch sử 150 ngày, chấm 30 ngày cuối ở chế độ an toàn) | **12,52%** |
| Tỉ lệ can thiệp mạnh trên BankSim | Như trên | **4,09%** |

**Số đo riêng cho AI** (khoảng 60 câu chuyện có nhãn, gồm ít nhất 10 cặp cùng câu chuyện khác hồ sơ; DEC-50, [Spec 9.2](06-risk-engine-spec.md#92-số-đo)). Đây là bảng quan trọng nhất cho yêu cầu "AI là cốt lõi":

| Số đo | Ý nghĩa | Có hồ sơ | Không có hồ sơ |
| --- | --- | --- | --- |
| Độ đúng của kết luận AI | Lừa đảo ra "lừa đảo", hợp lệ ra "hợp lý" | **[Điền sau]** | **[Điền sau]** |
| AI nhận ra lừa đảo | Tỉ lệ vụ lừa đảo AI kết luận có dấu hiệu | **[Điền sau]** | **[Điền sau]** |
| AI cho qua vụ lừa | Tỉ lệ vụ lừa đảo AI kết luận hợp lý (lỗi nguy hiểm nhất) | **[Điền sau]** | **[Điền sau]** |
| Hợp lệ bị gửi người thân | Mức làm phiền do AI | **[Điền sau]** | **[Điền sau]** |

Chênh lệch giữa hai cột là phần đóng góp của cá nhân hóa. Ghi kèm model (Claude Haiku 5.5) và ngày chạy.

Định nghĩa theo DEC-26 và [Spec 9.2](06-risk-engine-spec.md#92-số-đo); ghi kèm số kịch bản và cách chia tập phát triển / tập test.

Kèm confusion matrix 4 trạng thái × 2 nhãn (ảnh chụp từ Developer Console).

**Engine và AI sai ở đâu** (bắt buộc có, chọn 3–5 ca tiêu biểu từ tập test, gồm cả bỏ sót và báo nhầm, ít nhất một ca do AI kết luận sai nếu có; mỗi ca giải thích vì sao sai):

| Ca | Kết quả engine | Vì sao sai | Hướng cải thiện |
| --- | --- | --- | --- |
| **[Điền sau]** | | | |

**Giới hạn cần nói trên slide:** dữ liệu giao dịch là giả lập, lịch sử persona dựng từ khách hàng BankSim (thanh toán thẻ ở Tây Ban Nha, không phải chuyển tiền cá nhân ở Việt Nam); recall đo trên kịch bản do nhóm viết, vì không có bộ dữ liệu công khai về lừa đảo nạn nhân tự chuyển tiền. Số đo trên BankSim chỉ cho biết chi phí làm phiền (tập này toàn giao dịch hợp lệ): đổi công thức ngưỡng (DEC-55) làm tỉ lệ can thiệp mạnh tăng từ 3,32% lên 4,09%, nhóm chấp nhận để ngưỡng đúng thói quen từng người. Mua hàng lớn ở cửa hàng mới vẫn có thể bị hỏi lại; bản thật sẽ dùng danh sách merchant đã xác minh từ đối tác (DEC-60).

Gợi ý loại ca thường gặp để soi: lừa đảo số tiền nhỏ dưới ngưỡng (không tới bước kể chuyện); câu chuyện quá ngắn hoặc mơ hồ; giao dịch hợp lệ lớn bất thường tới người nhận mới (mua xe, đóng học phí).

**Trade-off:** can thiệp nhiều thì user quen bỏ qua cảnh báo; can thiệp ít thì bỏ sót. MoGuard chọn ít làm phiền ở lớp nền và chỉ chặt khi user tự bật chế độ an toàn. Với AI: cho AI hạ mức thì ít phiền hơn nhưng có rủi ro cho qua vụ lừa, nên AI chỉ hạ được vùng rủi ro vừa và chỉ khi không có dấu hiệu nào.

## 4. Khai báo nguồn dữ liệu và công cụ AI

Thể lệ yêu cầu khai báo nguồn dữ liệu, thư viện mã nguồn mở và công cụ AI. Đưa vào README gốc và một dòng trên slide cuối.

| Mục | Nội dung |
| --- | --- |
| Dữ liệu giao dịch, persona, danh bạ ngân hàng | Giả lập hoàn toàn do đội sinh bằng script trong `data/` (seed cố định); không dùng dữ liệu người thật (BR-31) |
| Kịch bản lừa đảo, ảnh chat mẫu | Đội tự dựng lại từ cảnh báo công khai; mỗi kịch bản trong tập test ghi nguồn tham khảo |
| Dữ liệu tham chiếu ngoài | BankSim (Kaggle `ealaxi/banksim1`, tác giả Edgar Lopez-Rojas, trích dẫn bài EMSS 2014 như `data/README.md`), giấy phép CC BY-NC-SA 4.0: lịch sử giao dịch của persona dựng từ khách hàng BankSim (DEC-58) và đo tỉ lệ làm phiền. Không chứa thông tin cá nhân thật; không commit dữ liệu gốc; file seed phái sinh dùng cùng giấy phép. Bài dự thi có giải thưởng có được coi là phi thương mại hay không: nhóm tự kiểm tra |
| Tập test câu chuyện | Câu chuyện lừa đảo viết lại từ các vụ đã đăng trên báo chí chính thống và cổng thông tin công an; danh sách nguồn (tiêu đề, đơn vị đăng, đường dẫn, ngày đăng) ở `data/testset/story_sources.jsonl` |
| AI trong sản phẩm | Claude Haiku 5.5 (`claude-haiku-5-5`, Anthropic API): đọc câu chuyện user kể và ảnh đoạn chat cùng hồ sơ hành vi, đưa ra kết luận kèm câu trích, viết tóm tắt cho người thân. Kết luận được áp bằng luật công khai trong code (SRS 5.1) |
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
5. Chế độ an toàn, mức AI_VERIFY hoặc GUARDIAN_REQUIRED: LLM đọc câu chuyện user kể cùng hồ sơ hành vi (thống kê + bộ nhớ), kết luận PLAUSIBLE / UNCERTAIN / SCAM_LIKELY; luật áp kết luận thành WARN, hỏi người thân, hoặc tạm giữ.

### Endpoint
| Endpoint | Việc |
| --- | --- |
| `POST /internal/v1/score` | Chấm một giao dịch |
| `POST /internal/v1/thresholds/suggest` | Đề xuất ngưỡng |
| `POST /internal/v1/chat/analyze` | LLM đọc đoạn chat |
| `POST /internal/v1/verify/prompts` | Câu hỏi gợi ý để kể |
| `POST /internal/v1/verify/analyze` | AI đọc câu chuyện cùng hồ sơ hành vi |
| `GET /internal/v1/evaluation` | Số đo trên tập test |
| `GET /internal/v1/health` | Kiểm tra sống |

### Đánh giá
Chạy script đánh giá trên `data/testset/`, kết quả ghi vào `engine/evaluation/result.json`.
Recall: [điền], recall mở rộng: [điền], precision: [điền], tỉ lệ làm phiền: [điền], tỉ lệ làm phiền trên BankSim: [điền].
AI (có hồ sơ / không có hồ sơ): độ đúng [điền] / [điền], AI cho qua vụ lừa [điền] / [điền].
LLM: Claude Haiku 5.5 (`claude-haiku-5-5`), biến môi trường `LLM_PROVIDER`, `LLM_MODEL`, `LLM_API_KEY`. `GET /internal/v1/health` không cần khóa.

### Quyền riêng tư
Không lưu request, không ghi ảnh, nội dung chat hay câu chuyện vào log. Không nhận họ tên, số điện thoại, tên người nhận.

### Dữ liệu
Toàn bộ dữ liệu là giả lập (xem `data/`). Không có thông tin cá nhân thật.
```

## 6. Việc cần làm trước khi gửi Frontend (sáng 03/12)

| Việc | Phụ thuộc |
| --- | --- |
| Chạy tập test, điền số đo mục 3 và README | Tập test và engine bản đủ luật (M2) |
| Viết khoảng 60 câu chuyện có nhãn (có ít nhất 10 cặp), chạy `aiVerdict` có và không có hồ sơ | Khóa API LLM ([Spec 10.1](06-risk-engine-spec.md#101-kết-nối-llm-và-đặt-hạn-mức)) |
| Thay số ngưỡng mục 2 bằng số từ seed chính thức | Script `data/` (M1) |
| Chọn 3–5 ca engine sai | Kết quả tập test |
| Đo tỉ lệ làm phiền trên BankSim | Tải BankSim, kiểm tra giấy phép |
| Bổ sung công cụ AI hỗ trợ làm bài (nếu có ngoài Claude Code), giấy phép BankSim | Cả nhóm; Triển |
| Chụp confusion matrix từ Console | Console chạy trên bản deploy |
