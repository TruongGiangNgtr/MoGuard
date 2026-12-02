# MoGuard Risk Engine

Dịch vụ FastAPI không lưu trạng thái, chấm rủi ro cho từng giao dịch trước khi tiền rời ví. Không truy cập database. Chỉ backend gọi được (header `X-Internal-Key`). Hợp đồng API: [API Contract mục 5](../docs/03-api-contract.md#5-api-nội-bộ-risk-engine). Thuật toán: [Risk Engine Spec](../docs/06-risk-engine-spec.md).

> **Phiên bản 0.3.1.** Cả 7 endpoint chạy theo Spec. LLM: Claude Haiku 5.5 (`claude-haiku-5-5`).

## Cách engine quyết định

1. Xếp người nhận: Quen thuộc (≥ 3 lần, trải dài ≥ 30 ngày, không tính 24 giờ gần nhất), Từng chuyển, Mới.
2. So số tiền với ngưỡng cá nhân: P90 và 3 × P95 lịch sử 180 ngày; người quen so với max(2 × trung vị, P90) số tiền đã chuyển cho chính người đó; người mới cộng dồn 24 giờ (BR-05).
3. Tra ma trận quyết định, sau đó chỉ nâng mức khi đoạn chat có dấu hiệu lừa đảo hoặc có ≥ 2 tín hiệu phụ (giờ lạ, tần suất cao, nội dung chuyển khoản rủi ro, tài khoản mới). Người quen tối đa `WARN`.
4. Lớp nền chỉ trả `ALLOW` hoặc `WARN`.
5. Chế độ an toàn, mức `AI_VERIFY` hoặc `GUARDIAN_REQUIRED`: LLM đọc câu chuyện user kể cùng hồ sơ hành vi (số thống kê và bộ nhớ đặc trưng), kết luận `PLAUSIBLE` / `UNCERTAIN` / `SCAM_LIKELY`; luật BR-37 áp kết luận thành `WARN`, hỏi người thân, hoặc tạm giữ. LLM chỉ đưa kết luận và dấu hiệu; lý do hiển thị sinh từ mẫu cố định.

## Endpoint

Tiền tố `/internal/v1`. Mọi endpoint cần `X-Internal-Key`, trừ `/health` (DEC-36).

| Method | Path | Timeout phía backend | Gọi LLM |
| --- | --- | --- | --- |
| GET | `/health` | 2 giây | Không. **Không cần khóa** |
| POST | `/score` | 2 giây | Không |
| POST | `/thresholds/suggest` | 2 giây | Không |
| POST | `/chat/analyze` | 15 giây | Có |
| POST | `/verify/prompts` | 2 giây | Không |
| POST | `/verify/analyze` | 15 giây | Có (một lần) |
| GET | `/evaluation` | 2 giây | Không |

Lỗi trả về theo định dạng chung `{ "error": { "code", "message", "details" } }`:

| HTTP | `code` | Khi nào |
| --- | --- | --- |
| 400 | `VALIDATION_ERROR` | Sai schema; `details.fields` liệt kê trường lỗi (không lặp lại nội dung đã gửi) |
| 401 | `UNAUTHORIZED` | Thiếu hoặc sai `X-Internal-Key` |
| 404 | `NOT_FOUND` | Sai đường dẫn |
| 502 | `LLM_UNAVAILABLE` | Chỉ `/chat/analyze`, `/verify/analyze`: chưa có key, LLM lỗi, từ chối (`refusal`), sai schema, hoặc quá 12 giây. Backend coi như `UNCERTAIN` (BR-38) hoặc `chat_checks.status = FAILED` |
| 500 | `INTERNAL_ERROR` | Lỗi trong engine; backend áp dụng BR-28 như khi quá thời gian chờ |

## Biến môi trường

Theo [Spec mục 10](../docs/06-risk-engine-spec.md#10-vận-hành). Mẫu tên biến ở [.env.example](.env.example); không commit `.env`.

| Biến | Bắt buộc | Mặc định | Ghi chú |
| --- | --- | --- | --- |
| `INTERNAL_KEY` | Có | – | Trùng giá trị `INTERNAL_KEY` của backend. Thiếu thì engine không khởi động |
| `LLM_PROVIDER` | Không | – | `anthropic` để bật LLM thật |
| `LLM_MODEL` | Không | `claude-haiku-5-5` | DEC-31 |
| `LLM_API_KEY` | Không | – | Chỉ đặt trên Render (Spec 10.1). Thiếu thì engine vẫn chạy, hai endpoint LLM trả 502, `/health` báo `llmProvider = none` |
| `PORT` | Không | `8000` | Render tự đặt |
| `ENGINE_DOCS_ENABLED` | Không | tắt | `true` thì bật Swagger tại `/docs`; chỉ dùng khi chạy local |

Cấu hình LLM cố định trong code (`app/config.py`): `effort = low` (P-16), timeout 12 giây, không retry, structured outputs qua `output_config.format`, không truyền `temperature`.

## Chạy local

Cần Python 3.12. Chạy từ thư mục `engine`:

```powershell
py -3.12 -m venv .venv
.venv\Scripts\pip install -r requirements-dev.txt
$env:INTERNAL_KEY = "dev-key"; $env:ENGINE_DOCS_ENABLED = "true"
.venv\Scripts\uvicorn app.main:create_app --factory --reload --port 8000 --no-access-log
```

Swagger: http://localhost:8000/docs. Bấm **Authorize**, nhập khóa (ví dụ `dev-key`) để Swagger gửi kèm `X-Internal-Key`.

Chạy test tự động (dùng LLM giả lập, không gọi mạng, không tốn phí):

```powershell
.venv\Scripts\python -m pytest
```

## Script

Chạy từ thư mục `engine`.

| Lệnh | Việc | Tốn phí |
| --- | --- | --- |
| `.venv\Scripts\python -m scripts.llm_smoke_test` | Gọi `/verify/analyze` thật một lần với câu chuyện S4, in kết luận và số token. Chỉ chạy khi có `LLM_API_KEY` | Một lần gọi Haiku |
| `.venv\Scripts\python -m scripts.evaluate_ai_verdict --fake` | Chạy thử số đo `aiVerdict` với câu trả lời cố định, ghi `evaluation/ai_verdict_fake_result.json` (không commit) | Không |
| `.venv\Scripts\python -m scripts.evaluate_ai_verdict --yes` | Số đo `aiVerdict` thật trên tập test (Spec 9.2): mỗi câu chuyện gọi 2 lần, có và không có hồ sơ. Ghi file chạy vào `evaluation/runs/` và gộp vào `evaluation/result.json` | Có, 2 lần gọi mỗi câu chuyện |
| `.venv\Scripts\python -m scripts.evaluate_ai_verdict --from-run <file>` | Tính lại số đo từ file chạy đã ghi, không gọi LLM | Không |
| `.venv\Scripts\python -m scripts.evaluate_testset --split dev` | Số đo trên tập dev của 150 kịch bản giao dịch, chỉ in ra | Không |
| `.venv\Scripts\python -m scripts.evaluate_testset` | Số đo trên tập test, ghi `evaluation/result.json` và các ca sai vào `evaluation/failures.json`. Chạy một lần để báo cáo | Không |

Báo nhóm trước khi chạy bất kỳ lệnh nào tốn phí (Spec 10).

## Deploy (cho Backend)

**Docker** (Render "Docker" service, Root Directory = `engine`):

```powershell
docker build -t moguard-engine engine
docker run -p 8000:8000 -e INTERNAL_KEY=dev-key moguard-engine
```

**Không dùng Docker** (Render "Python" service, Root Directory = `engine`):

- Build command: `pip install -r requirements.txt`
- Start command: `uvicorn app.main:create_app --factory --host 0.0.0.0 --port $PORT --no-server-header --no-access-log`
- Python 3.12 (đặt `PYTHON_VERSION=3.12.10` trên Render)

Cả hai cách đều cần đặt `INTERNAL_KEY`. Kết nối LLM làm theo [Spec 10.1](../docs/06-risk-engine-spec.md#101-kết-nối-llm-và-đặt-hạn-mức).

## Ngưỡng (BR-26)

Ngưỡng bất thường = P90, ngưỡng người thân = 3 × P95 số tiền trong 180 ngày, pha với mức mặc định theo tuổi bằng `w = min(1, n / 30)`. Từ 30 giao dịch, ngưỡng hoàn toàn học từ lịch sử của chính user; mức mặc định theo tuổi là giá trị giả lập, chỉ dùng cho người mới.

## Đánh giá

Tập test ở `data/testset/`: 150 kịch bản giao dịch có nhãn (75 lừa đảo dựng theo vụ thật đã đăng báo, 75 hợp lệ) và 60 câu chuyện có nhãn cho AI xác minh, chia dev / test cố định. Kết quả ghi vào `evaluation/result.json`; `GET /evaluation` chỉ đọc file này. Hai số đo làm phiền báo ngang hàng: `interruptionRate` (khác `ALLOW`, DEC-26) và `strongInterventionRate` (`AI_VERIFY` + `GUARDIAN_REQUIRED`).

| Số đo (tập test, 89 kịch bản, chỉ bước thống kê và luật) | Giá trị |
| --- | --- |
| Recall | 61,4% |
| Recall mở rộng | 68,2% |
| Precision | 84,4% |
| Tỉ lệ làm phiền / can thiệp mạnh | 24,4% / 11,1% |
| Tỉ lệ làm phiền / can thiệp mạnh trên BankSim (2.607 khách hàng) | 12,5% / 4,1% |
| AI xác minh (`aiVerdict`) | Chưa đo với LLM thật |

Mọi vụ lừa đảo bị bỏ sót đều có số tiền dưới ngưỡng bất thường của người gửi: thống kê không thấy bất thường nên không mở bước AI xác minh. Ca sai cụ thể ở `evaluation/failures.json`.

## Quyền riêng tư

- Không lưu câu chuyện, ảnh hay đoạn chat; không ghi nội dung request vào log (BR-34).
- Mỗi request ghi một dòng log: `requestId`, endpoint, mã kết quả, thời gian xử lý, và số token nếu có gọi LLM. Chạy uvicorn với `--no-access-log` để log không có IP.
- Hồ sơ hành vi gửi cho LLM chỉ là số thống kê, không có họ tên, số điện thoại hay số tài khoản (Spec 6.2).
- Lỗi kiểm tra dữ liệu không lặp lại nội dung đã gửi.
- Trường thừa như `scenarioTag` bị bỏ qua, không bao giờ được dùng làm input. Engine không nhận họ tên, số điện thoại, tên người nhận.

## Dữ liệu

Dữ liệu persona dựng từ bộ mô phỏng BankSim (CC BY-NC-SA 4.0) và phần phủ do nhóm tự đặt; không có thông tin cá nhân thật. Xem `data/README.md`.
