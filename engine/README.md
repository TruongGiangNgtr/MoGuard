# Guardian Risk Engine

Dịch vụ Python + FastAPI, stateless, không truy cập database. Chỉ backend gọi được, qua header `X-Internal-Key`. Hợp đồng API: [docs/03-api-contract.md mục 5](../docs/03-api-contract.md#5-api-nội-bộ-risk-engine).

> **Trạng thái: scaffold (v0.0.1).** Cả 7 endpoint đã đúng schema và kiểm tra dữ liệu đầu vào, nhưng kết quả trả về là **placeholder**, chưa phải bộ luật thật. Xem mục "Hành vi placeholder" bên dưới.

## Endpoint

Tất cả dùng tiền tố `/internal/v1` và đều cần `X-Internal-Key`.

| Method | Path | Timeout phía backend |
| --- | --- | --- |
| GET | `/health` | 2 giây |
| POST | `/score` | 2 giây |
| POST | `/thresholds/suggest` | 2 giây |
| POST | `/chat/analyze` | 15 giây |
| POST | `/verify/questions` | 8 giây |
| POST | `/verify/evaluate` | 8 giây |
| GET | `/evaluation` | 2 giây |

Lỗi trả về theo định dạng chung `{ "error": { "code", "message", "details" } }`:

| HTTP | `code` | Khi nào |
| --- | --- | --- |
| 400 | `VALIDATION_ERROR` | Sai schema; `details.fields` liệt kê trường lỗi (không lặp lại nội dung đã gửi) |
| 401 | `UNAUTHORIZED` | Thiếu hoặc sai `X-Internal-Key` |
| 404 | `NOT_FOUND` | Sai đường dẫn |
| 500 | `INTERNAL_ERROR` | Lỗi trong engine; backend áp dụng BR-28 như khi quá thời gian chờ |

## Biến môi trường

| Biến | Bắt buộc | Mặc định | Ghi chú |
| --- | --- | --- | --- |
| `INTERNAL_API_KEY` | Có | – | Phải trùng với khóa backend gửi. Thiếu thì engine không khởi động |
| `LLM_PROVIDER` | Không | `mock` | Bản scaffold chỉ có `mock` |
| `ENGINE_DOCS_ENABLED` | Không | `false` | `true` thì bật Swagger tại `/docs`; chỉ dùng khi chạy local |
| `EVALUATION_RESULTS_PATH` | Không | `evaluation/results.json` | File kết quả tập test cho `/evaluation` |
| `PORT` | Không | `8000` | Render tự đặt |

Mẫu ở [.env.example](.env.example). Không commit `.env`.

## Chạy local

Cần Python 3.12.

```powershell
cd engine
py -3.12 -m venv .venv
.venv\Scripts\pip install -r requirements-dev.txt
$env:INTERNAL_API_KEY = "dev-key"; $env:ENGINE_DOCS_ENABLED = "true"
.venv\Scripts\uvicorn app.main:create_app --factory --reload --port 8000
```

Swagger: http://localhost:8000/docs. Thử nhanh:

```powershell
curl.exe -H "X-Internal-Key: dev-key" http://localhost:8000/internal/v1/health
```

Chạy test:

```powershell
.venv\Scripts\python -m pytest
```

## Deploy (cho Backend)

**Docker** (khuyến nghị, Render "Docker" service với Root Directory = `engine`):

```powershell
docker build -t guardian-engine engine
docker run -p 8000:8000 -e INTERNAL_API_KEY=dev-key guardian-engine
```

**Không dùng Docker** (Render "Python" service, Root Directory = `engine`):

- Build command: `pip install -r requirements.txt`
- Start command: `uvicorn app.main:create_app --factory --host 0.0.0.0 --port $PORT`
- Python 3.12 (đặt `PYTHON_VERSION=3.12.10` trên Render)

Cả hai cách đều cần đặt `INTERNAL_API_KEY` trong phần biến môi trường của nền tảng.

**Health check:** `/internal/v1/health` hiện cũng cần `X-Internal-Key` đúng như hợp đồng. Health check của nền tảng hosting hoặc UptimeRobot không gửi được header này thì sẽ nhận 401. Việc có miễn khóa cho `/health` hay không đang chờ chốt.

## Hành vi placeholder (sẽ thay ở các phase sau)

| Endpoint | Bản scaffold trả về |
| --- | --- |
| `/score` | `ALLOW`; chỉ phân biệt `NEW` / `PREVIOUS` (chưa có `FAMILIAR` vì N, D chưa chốt). Có `chatSignals` thì `WARN` + `redWarning = true` |
| `/thresholds/suggest` | Cố định 5.000.000đ / 15.000.000đ; `source = DEFAULT` nếu không có lịch sử, ngược lại `AI`; `personalWeight = 0` |
| `/chat/analyze` | Chữ: dò từ khóa (mock LLM). Ảnh: luôn không có dấu hiệu |
| `/verify/questions` | 2 câu cố định theo mục đích, id `q1`, `q2`; mọi câu đặt sao cho "Có" là câu trả lời rủi ro |
| `/verify/evaluate` | Có câu "Có" hoặc có `chatSignals` → `GUARDIAN_REQUIRED`, ngược lại `WARN` |
| `/evaluation` | Chưa có file kết quả thì trả số 0, `testCases = 0`, `generatedAt = null` |

## Quyền riêng tư

- Không lưu ảnh hay đoạn chat; không log nội dung request.
- Lỗi kiểm tra dữ liệu không lặp lại nội dung đã gửi (BR-34).
- Trường thừa như `scenarioTag` bị bỏ qua, không bao giờ được dùng làm input.
