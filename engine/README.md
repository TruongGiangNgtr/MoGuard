# MoGuard Risk Engine

Dịch vụ Python + FastAPI, stateless, không truy cập database. Chỉ backend gọi được, qua header `X-Internal-Key`. Hợp đồng API: [API Contract mục 5](../docs/03-api-contract.md#5-api-nội-bộ-risk-engine). Thuật toán: [Risk Engine Spec](../docs/06-risk-engine-spec.md).

> **Trạng thái: scaffold (v0.0.1).** Cả 7 endpoint đúng schema và kiểm tra dữ liệu đầu vào. `/verify/questions` và `/verify/evaluate` đã chạy theo luật của Spec mục 6. `/score`, `/thresholds/suggest` và `/chat/analyze` vẫn là **placeholder**, xem mục "Hành vi placeholder".

## Endpoint

Tất cả dùng tiền tố `/internal/v1` và đều cần `X-Internal-Key`, kể cả `/health` (API Contract mục 1).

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

Theo [Spec mục 10](../docs/06-risk-engine-spec.md#10-vận-hành). Mẫu tên biến ở [.env.example](.env.example); không commit `.env`.

| Biến | Bắt buộc | Mặc định | Ghi chú |
| --- | --- | --- | --- |
| `INTERNAL_KEY` | Có | – | Trùng giá trị `INTERNAL_KEY` của backend. Thiếu thì engine không khởi động |
| `LLM_PROVIDER` | Không | `mock` | Bản scaffold chỉ có `mock` (không gọi mạng, không tốn phí) |
| `LLM_MODEL` | Không | – | Dùng khi có LLM thật (SRS OPEN-06) |
| `LLM_API_KEY` | Không | – | Dùng khi có LLM thật |
| `PORT` | Không | `8000` | Render tự đặt |
| `ENGINE_DOCS_ENABLED` | Không | tắt | `true` thì bật Swagger tại `/docs`; chỉ dùng khi chạy local |

File kết quả tập test cố định ở `engine/evaluation/result.json` (Spec mục 9.2).

## Chạy local

Cần Python 3.12. Chạy từ thư mục `engine`:

```powershell
py -3.12 -m venv .venv
.venv\Scripts\pip install -r requirements-dev.txt
$env:INTERNAL_KEY = "dev-key"; $env:ENGINE_DOCS_ENABLED = "true"
.venv\Scripts\uvicorn app.main:create_app --factory --reload --port 8000 --no-access-log
```

Swagger: http://localhost:8000/docs. Bấm **Authorize**, nhập khóa (ví dụ `dev-key`) để Swagger gửi kèm `X-Internal-Key`. Thử nhanh:

```powershell
curl.exe -H "X-Internal-Key: dev-key" http://localhost:8000/internal/v1/health
```

Chạy test tự động:

```powershell
.venv\Scripts\python -m pytest
```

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

Cả hai cách đều cần đặt `INTERNAL_KEY` trong phần biến môi trường của nền tảng.

**Health check:** `/internal/v1/health` cần `X-Internal-Key` đúng như API Contract mục 1. Spec mục 1 lại ghi miễn khóa cho `/health`; vì API Contract được ưu tiên hơn Spec nên engine đang theo API Contract. Nếu nhóm đổi API Contract, chỉ cần thêm `/internal/v1/health` vào `exempt_paths` trong `app/main.py`.

## Hành vi placeholder (sẽ thay ở các phase sau)

| Endpoint | Bản scaffold trả về |
| --- | --- |
| `/score` | `ALLOW`; chỉ phân biệt `NEW` / `PREVIOUS` (chưa áp luật quen thuộc Spec 5.2). Có `chatSignals` thì `WARN` + `redWarning = true` |
| `/thresholds/suggest` | Cố định 5.000.000đ / 15.000.000đ; `source = DEFAULT` nếu không có lịch sử, ngược lại `AI`; `personalWeight = 0` |
| `/chat/analyze` | Chữ: dò từ khóa (mock LLM). Ảnh: luôn không có dấu hiệu |
| `/evaluation` | Chưa có `evaluation/result.json` thì trả số 0, `testCases = 0`, `generatedAt = null` |

Đã theo Spec:

| Endpoint | Hành vi |
| --- | --- |
| `/verify/questions` | Ngân hàng câu hỏi Spec 6.1, id dạng `OJ1`, `G1`. Chưa có LLM nên luôn dùng thứ tự mặc định (Spec 6.2 bước 3): 2 câu đầu của mục đích; `OTHER` dùng `G1`, `G2` |
| `/verify/evaluate` | Luật E1–E4 (Spec 6.3). Câu hỏi có id ngoài ngân hàng → `400 VALIDATION_ERROR` |

## Quyền riêng tư

- Không lưu ảnh hay đoạn chat; không ghi nội dung request vào log.
- Mỗi request ghi một dòng log: `requestId`, endpoint, mã kết quả, thời gian xử lý (Spec mục 1). Chạy uvicorn với `--no-access-log` để log không có IP.
- Lỗi kiểm tra dữ liệu không lặp lại nội dung đã gửi (BR-34).
- Trường thừa như `scenarioTag` bị bỏ qua, không bao giờ được dùng làm input.
