# Theo dõi 15 điểm backend và engine — cập nhật 02/12/2026

## Kết quả đối chiếu main mới

Đã fetch và fast-forward nhánh làm việc `web/phase-7-reduce-protection-console` từ `a65e542` lên `origin/main` tại **`f21818c`**, không xung đột. Không sửa code backend/engine. Các trạng thái dưới đây phản ánh **mã nguồn**, chưa chứng nhận bản Render đã deploy hoặc migration đã chạy trên Supabase.

| Mã | Trạng thái mã nguồn | Phần mới được bổ sung |
| --- | --- | --- |
| BE01 | Đã bổ sung | Config có `storyMaxChars`, `storyMinChars`, `storyWaitSeconds`, `defaultStoryPrompts`, `aiHoldCarryOverHours`. |
| BE02 | Đã có luồng chính; còn việc | Controller multipart chat, validate, quota chung chat/story, gọi Engine, polling kết quả; gộp chatSignals vào preview/submit và chờ tối đa khi submit. Còn phục hồi job và đồng bộ quota, xem bên dưới. |
| BE03 | Đã có luồng chính; còn việc | `/verification/start`, `/verification/story`, prompts dự phòng, quota/fallback, lưu kết quả; submit rủi ro cao đi VERIFY đúng luồng kể chuyện. Còn xử lý gián đoạn và tiếp tục sau xung đột giao dịch chờ. |
| BE04 | Đã bổ sung | Lưu aiHold/source, carry-over theo người nhận trong 24 giờ; chặn self-confirm bằng AI_HOLD_ACTIVE; giữ thông tin khi resend. |
| BE05 | Đã bổ sung yêu cầu cũ | Response giao dịch/người thân có trạng thái, aiHold, xác minh, aiSummary/chatSignals; N09/N14 mở GUARDIAN_REQUEST; thông báo chờ có biến thể AI_HOLD. Có lưu ý mới về N02/N03 bên dưới. |
| BE06 | Đã bổ sung | Migration verification/context memories; gửi memories sang Engine; lưu đặc trưng sau hoàn tất, loại SCAM_LIKELY/SELF_CONFIRM; mark-scam xóa memory liên quan. |
| BE07 | Đã bổ sung | Loader JSON seed được nhúng vào assembly: personas, ngưỡng, lịch sử, người thân, bank directory, memories. Reset có bổ sung tài khoản ngân hàng còn thiếu từ seed cũ. |
| BE08 | Đã bổ sung | Xin giảm bảo vệ/xóa người thân, đọc yêu cầu, rút lại, duyệt/từ chối; job tự áp dụng sau 48 giờ và thông báo. |
| BE09 | Đã bổ sung | Mark-scam, kiểm tra quyền và trạng thái, không thay số dư, loại memory liên quan. |
| BE10 | Đã bổ sung | Console evaluation proxy và reset demo có kiểm tra admin key. |
| BE11 | Đã bổ sung | Job tính lại ngưỡng theo tháng, giới hạn mức tăng 20%, ghi history và N12 khi phù hợp; giữ ngưỡng khi Engine lỗi. |
| BE12 | Backend và frontend đã nối | Bật lần đầu/bật lại đều yêu cầu tick cam kết trước khi gửi `acknowledged: true`. |
| BE13 | Backend và frontend đã nối | Cursor kép `(before, beforeId)`, frontend dùng `nextBeforeId` khi tải tiếp lịch sử. |
| EN01 | Bổ sung một phần | Có dữ liệu nguồn story và số liệu BankSim; artifact evaluation chính vẫn `testCases: 0`, chưa có đầy đủ KPI/aiVerdict cho Console. |
| OPS01 | Chưa xác minh deployment | Cần xác nhận phiên bản Render, migration, seed, Engine/LLM và test tích hợp trên môi trường demo. |

Tổng hợp: **11 mục đã bổ sung yêu cầu cũ ở mã nguồn**, **3 mục còn một phần** (BE02, BE03, EN01), **1 mục chưa xác minh triển khai** (OPS01). “Đã bổ sung” không đồng nghĩa mọi nhánh lỗi đã được kiểm thử hoặc frontend đã tích hợp xong.

## Việc backend/engine còn cần hoàn thiện hoặc xác nhận

### BE02 — vòng đời job chat và quota đồng thời

- `ChatChecksController` chạy xử lý bằng `Task.Run` trong process. Chưa thấy cơ chế phục hồi hoặc chuyển FAILED cho bản ghi PROCESSING bị bỏ lại khi server restart/lưu kết quả lỗi. Cần đảm bảo polling có trạng thái kết thúc; nếu không lưu ảnh/chữ gốc thì có thể kết thúc FAILED thay vì chạy lại.
- Kiểm tra quota rồi tạo chat-check chưa nằm trong cùng khóa/transaction theo user, trong khi story dùng khóa. Cần kiểm thử và chặn nhiều request đồng thời vượt quota chung.
- Đây là rủi ro nhận diện từ mã nguồn, chưa tái hiện bằng kill-process hoặc kiểm thử tải đồng thời.
- Nguồn: [ChatChecksController](../backend/MoGuard.Api/Features/ChatChecks/ChatChecksController.cs), [AiRules](../backend/MoGuard.Api/Common/Ai/AiRules.cs).

### BE03 — phục hồi story và áp dụng kết quả đã lưu

- Story lưu `SubmittedAt`/PROCESSING trước khi gọi Engine nhưng dùng cancellation token của HTTP request. Nếu request bị hủy/server restart ở giữa, chưa thấy worker khôi phục; gửi lại bị `STORY_ALREADY_SUBMITTED`. Cần đường đọc/hoàn tất hoặc fallback có kiểm soát, không gọi LLM lặp vô hạn.
- Khi kết quả yêu cầu người thân nhưng đã có giao dịch khác GUARDIAN_PENDING, controller lưu kết quả rồi trả `409 GUARDIAN_PENDING_EXISTS`, giữ giao dịch hiện tại VERIFYING. Chưa thấy đường áp dụng lại kết quả đã lưu sau khi giao dịch kia kết thúc; start/story đều chặn khi đã SubmittedAt. Cần cơ chế tiếp tục không bắt người dùng kể lại.
- Nguồn: [VerificationController](../backend/MoGuard.Api/Features/Verification/VerificationController.cs), [TimerJob](../backend/MoGuard.Api/BackgroundJobs/TimerJob.cs).

### BE05 — lưu ý mới về thông báo chat

N02/N03 được tạo với `actionType = TRANSACTION` nhưng `actionRefId = null` do chat có thể chạy trước khi có transaction. Cần thống nhất thông báo này không có thao tác hoặc dẫn về đúng phiên; không nên quảng bá thao tác mở giao dịch khi chưa có ID. N09/N14 trong yêu cầu cũ đã được sửa.

### EN01 — evaluation chưa đủ để chốt chất lượng

- `engine/evaluation/result.json` có BankSim interruption **0.1252** và strong intervention **0.0409**, trên **73.736** lượt được chấm; đây không phải kết quả recall/precision của tập kiểm thử lừa đảo.
- Artifact vẫn `testCases: 0`, chưa có `generatedAt`, `recall`, `precision`, `interruptionRate`, `confusionMatrix`, `aiVerdict` đầy đủ.
- Có `data/testset/stories_source.jsonl` và script kiểm tra nguồn, nhưng evaluator AI vẫn đọc `data/testset/stories.jsonl` chưa có trong repo. Cần chuyển dữ liệu nguồn thành đúng input evaluator, chạy đánh giá và lưu artifact thật.
- Nguồn: [result.json](../engine/evaluation/result.json), [evaluate_ai_verdict.py](../engine/scripts/evaluate_ai_verdict.py), [check_stories.py](../data/scripts/check_stories.py).

### OPS01 — xác minh môi trường demo

- Xác nhận Render chạy commit mới và các migration ContextMemories, Phase6AiVerification, GapsBatch đã áp dụng.
- Seed loader bỏ qua nếu đã có seed user; chỉ deploy code không tự nâng toàn bộ dữ liệu seed cũ. Cần thống nhất việc reset demo có chủ đích với nhóm trước khi thực hiện.
- Kiểm thử chat/story với Engine thật, fallback, hold/carry-over, giảm bảo vệ sau hạn, mark-scam và reset. Audit này không gọi reset, không sửa DB và không thực hiện giao dịch trên môi trường dùng chung.

## Hai việc tích hợp frontend phát sinh — không chuyển thành yêu cầu backend

1. BE12: đã thêm giao diện cam kết cho bật lần đầu và bật lại; nút bị khóa khi chưa đồng ý. `EnableInput` yêu cầu `acknowledged: true`.
2. BE13: đã bổ sung `nextBeforeId` vào kiểu response và truyền cả `before`/`beforeId` khi lấy trang tiếp theo; dừng phân trang khi không có cursor đầy đủ.

Đã hoàn thành theo yêu cầu nối frontend tiếp theo ngày 02/12. Kiểm chứng: 20 test Phase 1/3 đạt, TypeScript và production build thành công; test lịch sử bao gồm hai giao dịch cùng thời điểm và kiểm tra ID cursor được gửi. Chưa kiểm thử trên backend deploy thật.

## Kiểm chứng lần rà soát 02/12

- `dotnet test backend/MoGuard.Tests/MoGuard.Tests.csproj --verbosity minimal`: **93 passed, 0 failed, 5 skipped**, tổng 98. Năm bài kiểm thử PostgreSQL được bỏ qua vì chưa cấu hình `TEST_PG`; chưa xác minh transaction/row lock trên PostgreSQL thật.
- Build có warning CS0114 tại `RecipientsController.NotFound()` che phương thức của lớp cha. Không sửa trong phạm vi audit.
- Chưa chạy evaluation LLM thật hoặc kiểm thử end-to-end trên Render/Supabase. Không dùng số test pass để khẳng định chất lượng mô hình AI hay trạng thái deployment.

---

## Bản ghi gốc 01/12/2026 — chỉ dùng đối chiếu lịch sử

**Các checkbox và từ “chưa có” bên dưới mô tả commit cũ `a65e542`, không phải trạng thái hiện tại. Dùng bảng cập nhật phía trên để phân công công việc mới.**

# Các phần backend và engine còn thiếu cho MoGuard (baseline)

Ngày rà soát: **01/12/2026**. Mốc mã nguồn: **`a65e542`**, trùng `origin/main` tại lúc kiểm tra.

File bàn giao cho thành viên phụ trách **backend và Risk Engine**, nhằm nối đầy đủ các màn frontend Phase 1–7. Chỉ liệt kê phần server còn thiếu, sai khác hợp đồng hoặc cần xác nhận triển khai; không phải danh sách việc sửa giao diện. “Thiếu” bên dưới được xác định từ source trong repo, không suy ra rằng bản Render chắc chắn chạy cùng phiên bản.

**P0:** chặn luồng AI/demo chính hoặc thiếu thực thi luật bảo vệ. **P1:** chặn tính năng còn lại của M2. **P2:** cần sửa để dữ liệu hiển thị đầy đủ. Các mục có thể đánh dấu hoàn tất sau khi đạt điều kiện nghiệm thu và gửi mẫu response cho frontend.

## Danh sách phân công nhanh

| Mã | Ưu tiên | Phụ trách | Phần cần bổ sung |
| --- | --- | --- | --- |
| BE01 | P0 | Backend | Config kể chuyện và thời hạn tạm giữ |
| BE02 | P0 | Backend, phối hợp Engine | API chat, quota, chạy nền và ghép tín hiệu vào score |
| BE03 | P0 | Backend, phối hợp Engine | API kể chuyện và sửa nhánh submit rủi ro cao |
| BE04 | P0 | Backend | Lưu và thực thi tạm giữ, bao gồm giữ theo người nhận |
| BE05 | P0/P1 | Backend | Response giao dịch/người thân và thông báo có đường dẫn đúng |
| BE06 | P1 | Backend, phối hợp Engine | Bộ nhớ đặc trưng và migration theo mô hình mới |
| BE07 | P0 | Backend, phối hợp người phụ trách dữ liệu | Nạp file seed đầy đủ thay seed tạm |
| BE08 | P1 | Backend | Giảm bảo vệ, xin xóa người thân, duyệt và tự áp dụng |
| BE09 | P1 | Backend | Đánh dấu giao dịch lừa đảo và loại dữ liệu học |
| BE10 | P1 | Backend | API Console và reset demo |
| BE11 | P1 | Backend | Tính lại ngưỡng hằng tháng và phát thông báo |
| BE12 | P1 | Backend | Kiểm tra cam kết khi bật Chế độ an toàn theo BR-41 |
| BE13 | P2 | Backend | Cursor lịch sử không bỏ sót giao dịch cùng thời điểm |
| EN01 | P1 | Engine, phối hợp người phụ trách dữ liệu | Tập test và kết quả evaluation thật cho Console |
| OPS01 | P0 trước demo | Backend và Engine | Xác nhận cấu hình, phiên bản deploy và kiểm thử tích hợp |

## Các phần backend cần bổ sung

### BE01 Cấu hình kể chuyện và tạm giữ

- [ ] Bổ sung vào `GET /v1/config`: `storyMaxChars`, `storyMinChars`, `storyWaitSeconds`, `defaultStoryPrompts`, `aiHoldCarryOverHours` theo API Contract 3.1.
- **Hiện trạng:** ConfigController mới có giới hạn chat, chưa có các trường trên. Drawer kể chuyện khóa gửi khi thiếu ba trường `storyMaxChars`, `storyMinChars`, `storyWaitSeconds`.
- **Nghiệm thu:** GET config trả đúng kiểu và giá trị thống nhất với giới hạn server; frontend mở được bước kể chuyện. Không chỉ thêm config mà bỏ qua validate tương ứng ở BE03.
- **Đối chiếu:** [ConfigController](../backend/MoGuard.Api/Features/Config/ConfigController.cs), [config frontend](src/api/config.ts), [drawer kể chuyện](src/components/transfer/AiStoryVerifyDrawer.tsx).

### BE02 Kiểm tra đoạn chat và đưa kết quả vào đánh giá chuyển tiền

- [ ] Triển khai `POST /v1/transfer-sessions/{sessionId}/chat-checks` và `GET /v1/chat-checks/{chatCheckId}`. Chưa có controller/service phục vụ hai API này.
- [ ] Nhận multipart `images` **hoặc** `text`, `consent=true`; kiểm tra chủ phiên, MIME, số ảnh, kích thước và độ dài. Trả `202 { chatCheckId, status: "PROCESSING", remainingToday }`, sau đó `DONE` với `hasScamSignals`, `signals[{type,quote}]`, `summary`, hoặc `FAILED`.
- [ ] Nối `IRiskEngineClient`/`HttpRiskEngineClient` tới `/internal/v1/chat/analyze`. Engine đã có implementation; phần thiếu là cầu nối và vòng đời xử lý phía backend.
- [ ] Tính quota chung chat và story theo BR-08. Chat hết lượt trả `429 CHAT_DAILY_LIMIT`; quá số ảnh trả `422 CHAT_TOO_MANY_IMAGES`; ảnh quá lớn trả `413 FILE_TOO_LARGE`. Lượt xử lý thất bại không hoàn lại.
- [ ] Lấy tín hiệu chat thuộc **đúng session** để gửi `/internal/v1/score` ở cả preview và submit. Hiện `TransferService.AssessAsync` luôn truyền `chatSignals = []` và không nhận sessionId để tra tín hiệu.
- [ ] Khi submit gặp chat đang xử lý, chờ tối đa theo `chatSubmitWaitSeconds`, rồi tiếp tục đúng BR-09. Xóa chữ/ảnh khi có kết quả hoặc lỗi; không lưu dữ liệu gốc vào DB/log. Xử lý đóng/hủy phiên và kết quả đến muộn.
- **Nghiệm thu:** gửi chat, đóng drawer vẫn nhập chuyển tiền được; DONE làm thay đổi preview phù hợp; FAILED không làm hỏng luồng; không dùng nhầm tín hiệu giữa hai phiên.
- **Đối chiếu:** [TransferService](../backend/MoGuard.Api/Features/Transfers/TransferService.cs), [client engine](../backend/MoGuard.Api/RiskEngine/IRiskEngineClient.cs), [API frontend](src/lib/transferApi.ts), [chat engine](../engine/app/chat.py).

### BE03 AI xác minh bằng câu chuyện và nhánh submit

- [ ] Thêm `POST /v1/transactions/{id}/verification/start` và `POST /v1/transactions/{id}/verification/story`. Frontend dùng **kể chuyện**, không dùng endpoint `/verification/answers` cũ.
- [ ] Start nhận `{ purpose }`, trả `{ prompts: [{ id, text }], remainingToday }`; nối `/internal/v1/verify/prompts`. Khi engine quá thời gian chờ, trả gợi ý dự phòng theo contract.
- [ ] Story nhận multipart `text`, `images`, `consent=true`, cho phép chữ kèm ảnh; nối `/internal/v1/verify/analyze` với lịch sử 180 ngày, score, chatSignals và memories đúng user.
- [ ] Gửi story một lần mỗi transaction bằng trạng thái lưu server (`submitted_at`), xử lý gọi đồng thời; lần gửi sau trả `409 STORY_ALREADY_SUBMITTED`. Không gọi LLM lại chỉ vì client mất response.
- [ ] Áp fallback BR-38: hết quota → `FALLBACK_LIMIT`; chữ quá ngắn và không có ảnh → `FALLBACK_TOO_SHORT`; lỗi/timeout → `FALLBACK_ERROR`/`FALLBACK_TIMEOUT`. Các nhánh này trả kết quả `UNCERTAIN`, không biến thành lỗi chat quota hay HTTP 500 chung.
- [ ] Lưu kết quả xác minh, assessment và chuyển trạng thái; trả đủ `verdict`, `verdictSource`, `scenarioType`, `signals`, `outcome`, `aiHold`, `redWarning`, `status`, `reasons`, `nextAction`, `guardianRequest`. Xóa chữ/ảnh sau xử lý.
- [ ] **Sửa submit:** theo contract mới, cả `AI_VERIFY` và `GUARDIAN_REQUIRED` thông thường đều đi `VERIFYING / VERIFY`. Hiện `TransfersController` và `Transaction.NewTransfer` đưa `GUARDIAN_REQUIRED` thẳng tới người thân. Chỉ nhánh tạm giữ theo người nhận mới đi thẳng `GUARDIAN_PENDING / WAIT_GUARDIAN` như BE04.
- [ ] Giữ luật một giao dịch chờ người thân; kiểm tra lại khi story dẫn đến `GUARDIAN_REQUIRED`. Nếu đã hủy trong lúc LLM chạy, kết quả đến muộn không được làm sống lại giao dịch.
- **Nghiệm thu:** `PLAUSIBLE` đủ điều kiện → WARN → proceed → PIN; `UNCERTAIN` → chờ người thân, không tạm giữ; `SCAM_LIKELY` → chờ người thân và tạm giữ. Mất response có thể đọc trạng thái bằng GET transaction.
- **Đối chiếu:** [TransfersController](../backend/MoGuard.Api/Features/Transfers/TransfersController.cs), [Entities](../backend/MoGuard.Api/Common/Persistence/Entities.cs), [verification engine](../engine/app/verification.py), [API Contract 3.6–3.7](../docs/03-api-contract.md).

### BE04 Tạm giữ phải được lưu và thực thi trên server

- [ ] Bổ sung model/migration và logic `ai_hold`, `ai_hold_source`, kết luận xác minh và snapshot người thân theo Data Model mới. Entities hiện chưa có các trường này.
- [ ] `POST .../self-confirm` phải từ chối giao dịch tạm giữ bằng `AI_HOLD_ACTIVE`. Hiện endpoint chỉ kiểm tra cam kết, trạng thái và thời hạn, chưa có kiểm tra tạm giữ.
- [ ] Resend phải giữ nguyên tạm giữ, snapshot AI và deadline ban đầu. Không mất tạm giữ khi hết khoảng chờ, hết người thân ACTIVE hoặc service khởi động lại.
- [ ] Thực thi tạm giữ theo người nhận BR-39: cùng user và người nhận có kết luận SCAM_LIKELY còn hiệu lực, giao dịch mới thuộc diện áp luật không được tránh tạm giữ bằng cách hủy rồi tạo lại. Trả `aiHoldCarryOver` theo contract ở preview/detail.
- **Nghiệm thu:** thử self-confirm trực tiếp trên API của giao dịch tạm giữ vẫn bị từ chối; hủy/tạo lại cùng người nhận, resend và restart không làm mất trạng thái. Người thân duyệt hợp lệ vẫn hoàn tất bằng PIN theo luật.
- **Đối chiếu:** [TransactionsController](../backend/MoGuard.Api/Features/Transfers/TransactionsController.cs), [GuardianRequests](../backend/MoGuard.Api/Common/Guardians/GuardianRequests.cs), [Data Model](../docs/02-data-model-persona.md).

### BE05 Bổ sung dữ liệu đọc lại và đường dẫn thông báo

Các trường sau cần lấy từ dữ liệu đã lưu, để refresh trang không làm mất kết quả AI hoặc dấu lừa đảo.

| Response | Phần thiếu trong source hiện tại | Tác động đến frontend |
| --- | --- | --- |
| `GET /v1/transactions/{id}` | `aiHold`, `verification { verdict, scenarioType }`, `redWarning`; `aiHoldCarryOver` theo contract mới | Không khôi phục đủ trạng thái sau kể chuyện hoặc khi mở lại màn chờ |
| `GET /v1/transactions/{id}` | `completedAt`, cờ đánh dấu lừa đảo | Biên lai thiếu giờ hoàn tất; dấu lừa đảo không giữ được sau tải lại |
| `GET /v1/guardian-requests/{requestId}` | `aiHold`, `aiSummary { summary, scenarioType, signals }`; cần ghi `chatSignalsSnapshot` thực tế khi tạo request | Người thân không thấy đầy đủ bằng chứng và tóm tắt AI |
| `GET /v1/guardian-requests/{requestId}` | ID và trạng thái giao dịch, cờ đánh dấu lừa đảo | Chưa hiện được nút đánh dấu sau COMPLETED |

- [ ] **Chốt tên trường mở rộng:** frontend hiện dùng `isScam` ở detail/biên lai và `transactionId`, `transactionStatus`, `isScam` ở guardian-request. Đây là đề xuất tương thích frontend, chưa phải JSON đã được backend xác nhận. Nếu chọn tên khác, bàn giao schema để đồng bộ.
- [ ] N09/N14 phải có `action: { type: "GUARDIAN_REQUEST", refId: requestId }` hoặc một đích có quyền tương đương đã thống nhất. **Hiện code gọi `NotifyRequestTargetsAsync` không truyền action, nên action là null**; frontend bấm chỉ quay về danh sách thông báo. Không gán transactionId vào route requestId; GET transaction hiện chỉ cho người gửi xem.
- [ ] Bổ sung biến thể tạm giữ cho N06/N08. N08 hiện luôn nói có thể tự xác nhận, không phù hợp với `aiHold=true`.
- [ ] Khi tạo/resend request, chép dữ liệu AI theo contract và quyền riêng tư; không trả số dư, ảnh hay toàn bộ câu chuyện của người gửi.
- **Nghiệm thu:** người thân mở N14 sau khi giao dịch hoàn tất thấy đúng giao dịch và nút đánh dấu; mở lại request vẫn có dấu hiệu/tóm tắt; tạm giữ không có thông báo hướng dẫn tự xác nhận.
- **Đối chiếu:** [GET giao dịch](../backend/MoGuard.Api/Features/Transfers/TransactionsController.cs), [GET người thân](../backend/MoGuard.Api/Features/GuardianRequests/GuardianRequestsController.cs), [hàm phát thông báo](../backend/MoGuard.Api/Common/Guardians/GuardianRequests.cs), [template thông báo](../backend/MoGuard.Api/Common/Notifications/NotificationText.cs), [routing thông báo frontend](src/lib/notificationApi.ts).

### BE06 Migration và bộ nhớ đặc trưng cho AI

- [ ] Thay mô hình verification cũ còn `Questions`/`Answers` bằng các trường cần cho story trong Data Model 3.10: mốc gửi/hoàn tất, verdict/source, scenario, tóm tắt, tín hiệu, memoryFeatures và trạng thái tạm giữ; không lưu nội dung gốc.
- [ ] Thêm bảng/model/migration `context_memories`. Hiện AppDbContext chưa có bảng này, trong khi engine đã nhận `memories` và tạo hồ sơ từ chúng.
- [ ] Khi gọi verify/analyze, lấy tối đa 50 memories gần nhất theo contract; không trộn user.
- [ ] Chỉ ghi memory khi giao dịch hoàn tất và đủ điều kiện BR-40: PIN sau WARN hoặc người thân duyệt; không ghi với SCAM_LIKELY, self-confirm, từ chối, hủy hay hết hạn. Mark-scam phải xóa memory liên quan.
- **Nghiệm thu:** hai giao dịch nối tiếp thể hiện memories đủ điều kiện ở request nội bộ; giao dịch bị hủy/self-confirm/đánh dấu không xuất hiện trong bộ nhớ học. Migration chạy được trên database demo có dữ liệu.
- **Đối chiếu:** [Entities](../backend/MoGuard.Api/Common/Persistence/Entities.cs), [AppDbContext](../backend/MoGuard.Api/Common/Persistence/AppDbContext.cs), [hồ sơ engine](../engine/app/profile.py), [Data Model 3.16](../docs/02-data-model-persona.md).

### BE07 Nạp dữ liệu demo đầy đủ thay seed tạm

- **Hiện trạng:** `SeedData.cs` vẫn tạo bảy persona với tiền đầu kỳ 50 triệu, không có lịch sử chuyển 180 ngày; THU còn OFF và thiếu liên kết THU được BAO bảo vệ. File `data/seed/moguard-seed.json` đã tồn tại nhưng backend chưa đọc.
- [ ] Thống nhất seed-schema, đọc file seed khi nạp và reset; ánh xạ persona code/recipientKey sang ID, dùng offset thời gian, nạp lịch sử, ngưỡng, nguồn ngưỡng, liên kết, danh bạ và memories.
- [ ] Đóng gói file seed vào artifact/deploy. Dockerfile backend hiện chỉ copy/publish `MoGuard.Api`, chưa mang file `data/seed/` vào image.
- [ ] Có quy trình cập nhật database đã từng nạp seed tạm. `RunAsync` hiện thoát ngay khi có bất kỳ user `IsSeed`, nên redeploy hoặc bật SEED_ON_START không tự bổ sung dữ liệu đầy đủ.
- **Nghiệm thu:** đối chiếu API `/me`, `/me/transactions`, `/protection`, `/guardians` với seed cho cả bảy persona; kiểm tra ngưỡng U/G, mức quen thuộc và số dư khớp ledger. Không xóa dữ liệu chung để thử nếu nhóm chưa thống nhất reset.
- **Đối chiếu:** [SeedData](../backend/MoGuard.Api/Common/Persistence/SeedData.cs), [seed-schema](../data/seed-schema.md), [seed JSON](../data/seed/moguard-seed.json), [Dockerfile backend](../backend/Dockerfile).

### BE08 Luồng giảm bảo vệ và xin xóa người thân

- [ ] Triển khai năm endpoint còn thiếu:

| Method | Endpoint |
| --- | --- |
| POST | `/v1/protection/disable` |
| GET | `/v1/protection/change-requests/{requestId}` |
| POST | `/v1/protection/change-requests/{requestId}/withdraw` |
| POST | `/v1/protection/change-requests/{requestId}/decision` |
| POST | `/v1/guardians/links/{linkId}/removal-request` |

- [ ] Sửa PATCH protection để trả `{ applied?, changeRequest? }`: tăng bảo vệ áp dụng ngay, giảm bảo vệ thành yêu cầu chờ. Hiện toàn bộ PATCH có chiều giảm bị từ chối HTTP 400 và GET protection luôn trả pendingChangeRequest null.
- [ ] Áp BR-19/20: một yêu cầu pending; người bị xin xóa không tự duyệt khi còn người thân khác; người cuối cùng chuyển thành DISABLE_SAFE_MODE gửi chính người đó. Giữ cài đặt cũ trong lúc chờ; xử lý approve/reject/withdraw cạnh tranh bằng trạng thái server.
- [ ] Thêm tác vụ tự áp dụng theo `autoApplyAt`, tồn tại qua restart; phát N10/N16 và action CHANGE_REQUEST đúng người. TimerJob hiện chỉ quét giao dịch chờ người thân.
- [ ] Trả rõ `CHANGE_REQUEST_PENDING_EXISTS`, `FORBIDDEN`, `REQUEST_ALREADY_DECIDED`, `INVALID_STATE` theo tình huống.
- [ ] **Chốt schema GET chi tiết:** contract mới liệt kê endpoint nhưng chưa mô tả đủ response người gửi/giá trị thay đổi. Frontend đang dự kiến `protectedUser { id?, name }`, `payload { thresholdUnusual?, thresholdGuardian?, waitMinutes?, guardianName?, linkId? }`, `canDecide?`, cùng `requestId/changeType/status/autoApplyAt`. Cần backend xác nhận hoặc gửi schema thay thế trước khi test; thiếu chi tiết thì frontend không cho duyệt.
- **Nghiệm thu:** hai tài khoản gửi/duyệt/rút/từ chối thành công; thử người bị xin xóa, hai người trả lời đồng thời, hết hạn và restart. PATCH trộn hai chiều chỉ áp dụng ngay phần tăng bảo vệ.
- **Đối chiếu:** [ProtectionController](../backend/MoGuard.Api/Features/Protection/ProtectionController.cs), [TimerJob](../backend/MoGuard.Api/BackgroundJobs/TimerJob.cs), [kiểu frontend](src/lib/protectionApi.ts).

### BE09 Đánh dấu giao dịch lừa đảo

- [ ] Thêm `POST /v1/transactions/{id}/mark-scam`, chỉ cho giao dịch COMPLETED và người gọi là người gửi hoặc người thân từng nhận yêu cầu của giao dịch theo BR-27.
- [ ] Ghi `MarkedScamAt`/`MarkedScamBy`, xử lý gọi lặp hợp lý, phản ánh cờ trong response BE05; xóa context memory liên quan.
- [ ] Bảo đảm giao dịch đã đánh dấu bị loại khỏi dữ liệu học ngưỡng/hồ sơ. Engine đã lọc `markedScam`; backend đã có trường lưu và đưa cờ vào ScoreHistoryAsync, nhưng chưa có endpoint cập nhật cờ.
- **Nghiệm thu:** đánh dấu từ hai vai trò đúng quyền; refresh vẫn thấy dấu; user khác bị từ chối; lịch sử dùng để học không còn giao dịch bị đánh dấu. Không thay đổi số dư chỉ vì đánh dấu.
- **Đối chiếu:** [TransactionsController](../backend/MoGuard.Api/Features/Transfers/TransactionsController.cs), [Ledger](../backend/MoGuard.Api/Common/Persistence/Ledger.cs), [history engine](../engine/app/history.py).

### BE10 Console và khôi phục demo

- [ ] Thêm public `GET /v1/console/evaluation`, nối GET `/internal/v1/evaluation` bằng client nội bộ. Không yêu cầu JWT ví; trả dữ liệu đo thật, giữ giá trị null khi chưa có số liệu.
- [ ] Thêm `POST /v1/admin/demo-reset`, xác thực `X-Admin-Key` ở server; sai khóa trả `403 ADMIN_KEY_INVALID`. Trả `{ resetAt, deleted: { transactions, notifications } }` như contract.
- [ ] Reset theo phạm vi Data Model 7: dọn dữ liệu phát sinh và khôi phục dữ liệu persona/quan hệ/ngưỡng/memories từ seed, bảo đảm toàn vẹn ledger và khóa ngoại. Không chỉ xóa bảng transactions.
- **Hiện trạng:** chưa có controller của hai endpoint; client engine cũng chưa expose evaluation. API key attribute tồn tại không đồng nghĩa endpoint reset đã được triển khai.
- **Nghiệm thu:** Console đọc được dữ liệu khi chưa đăng nhập; reset sai khóa không đổi DB; reset đúng trên môi trường demo đã thống nhất trả số lượng/thời điểm và số dư khớp seed. Backend không bao giờ trả giá trị Admin Key cho frontend.
- **Đối chiếu:** [IRiskEngineClient](../backend/MoGuard.Api/RiskEngine/IRiskEngineClient.cs), [Console API frontend](src/lib/consoleApi.ts), [Data Model 7](../docs/02-data-model-persona.md).

### BE11 Tính lại ngưỡng hằng tháng

- [ ] Thêm tác vụ tính lại `/thresholds/suggest` từ lịch sử 180 ngày theo BR-24, cập nhật `thresholds_recalculated_at`/`threshold_history`, giới hạn tăng 20%, giảm không giới hạn; giữ ngưỡng khi engine lỗi.
- [ ] Phát N12 khi phù hợp cho user chế độ an toàn; thống nhất việc xử lý ngưỡng USER với quy tắc nhóm trước khi áp dụng.
- **Hiện trạng:** TimerJob mới chạy GuardianTimers; chưa có tác vụ tính lại. Engine đã có thuật toán thresholds thật, không cần viết lại thuật toán vì README engine còn mô tả placeholder cũ.
- **Nghiệm thu:** test với đồng hồ giả qua mốc tháng, lịch sử thay đổi và giao dịch bị đánh dấu; lần chạy lặp không tăng thêm ngoài giới hạn; notification chứa số tiền trước/sau đúng.
- **Đối chiếu:** [TimerJob](../backend/MoGuard.Api/BackgroundJobs/TimerJob.cs), [ProtectionService](../backend/MoGuard.Api/Features/Protection/ProtectionService.cs), [thresholds engine](../engine/app/thresholds.py).

### BE12 Kiểm tra cam kết khi bật bảo vệ

- [ ] Bổ sung `acknowledged` và validate `true` trong `POST /v1/protection/enable` theo API Contract 3.10, FR-SAFE-01, BR-41. `EnableInput` server hiện chưa có trường này.
- **Phối hợp hợp đồng:** frontend Phase 3 cũng chưa gửi trường này; cần báo schema/thời điểm bật validation để đồng bộ, không triển khai validator mới rồi coi request hiện tại của frontend là đã tương thích. File này chỉ giao phần kiểm tra phía backend.
- **Nghiệm thu:** thiếu/false bị từ chối; true với các điều kiện còn lại hợp lệ mới bật bảo vệ. Kiểm tra cả lần đầu và bật lại theo luật đã chốt.
- **Đối chiếu:** [ProtectionController](../backend/MoGuard.Api/Features/Protection/ProtectionController.cs), [API Contract](../docs/03-api-contract.md).

### BE13 Phân trang lịch sử không bỏ sót giao dịch cùng timestamp

- **Hiện trạng:** GET `/v1/me/transactions` sắp xếp chỉ bằng CompletedAt, cursor chỉ có `nextBefore`, trang sau lọc `CompletedAt < before`. Nếu ranh giới trang cắt giữa nhiều giao dịch cùng timestamp, các dòng còn lại ở timestamp đó sẽ bị bỏ qua. Đây là lỗi suy ra trực tiếp từ truy vấn, chưa tái hiện trên DB chung.
- [ ] Chốt cursor ổn định có khóa phụ ID hoặc giải pháp tương đương; bàn giao schema cursor để frontend đồng bộ, không tự đổi response mà không báo.
- **Nghiệm thu:** tạo dữ liệu test có hơn một trang giao dịch chung thời điểm; tải hết trang phải đủ số dòng, không trùng hoặc mất, thứ tự ổn định.
- **Đối chiếu:** [MeController](../backend/MoGuard.Api/Features/Wallet/MeController.cs), [hook phân trang frontend](src/hooks/useTransactions.ts).

## Các phần engine và triển khai cần hoàn thiện

### EN01 Dữ liệu đo và artifact evaluation

- **Hiện trạng:** `/internal/v1/evaluation` đã có route nhưng chỉ đọc `engine/evaluation/result.json`; thư mục hiện chỉ có `.gitkeep`. Chưa có kết quả đo đầy đủ để Console hiển thị KPI và ma trận.
- [ ] Bổ sung tập test đầu vào, gồm `data/testset/stories.jsonl` mà script evaluate_ai_verdict đang tham chiếu; file này hiện chưa có trong checkout/nguồn Git được rà.
- [ ] Bổ sung pipeline đánh giá đầy đủ để tạo `generatedAt`, `testCases`, `recall`, `recallExtended`, `precision`, `interruptionRate`, `bankSimInterruptionRate`, `confusionMatrix`. Script hiện có chỉ gộp `aiVerdict`; script chạy scenario/parity chưa tạo toàn bộ kết quả Console.
- [ ] Chạy đo AI có/không có hồ sơ bằng bộ test đã chốt, lưu provenance của lần chạy. Kết quả `--fake` chỉ kiểm tra pipeline, không dùng làm số liệu demo thật. Việc gọi LLM tính phí do nhóm thống nhất trước khi chạy.
- [ ] Đưa result.json hợp lệ vào artifact deploy engine và kiểm tra API đọc được; giữ trạng thái “chưa có dữ liệu” nếu chưa đo, không điền số giả.
- **Nghiệm thu:** số KPI và từng ô ma trận trên Console đối chiếu được với output đánh giá; generatedAt đúng lần đo; đọc Console không gọi LLM lại.
- **Phân định công việc:** source engine đã có score, thresholds, chat/analyze, verify/prompts và verify/analyze thực tế. Không giao lại các phần này như “chưa viết”; cần nối backend ở BE02/BE03 và kiểm chứng chạy thật ở OPS01. Mô tả placeholder trong README engine chưa phản ánh code hiện hành.
- **Đối chiếu:** [route engine](../engine/app/main.py), [đọc evaluation](../engine/app/placeholders.py), [script aiVerdict](../engine/scripts/evaluate_ai_verdict.py), [schema evaluation](../engine/app/schemas.py), [Dockerfile engine](../engine/Dockerfile).

### OPS01 Các xác nhận triển khai còn cần trước demo

Các mục này là **chưa xác minh cấu hình/triển khai**, không kết luận rằng server đang cấu hình sai.

- [ ] Backend dùng `RISK_ENGINE_URL` thật và `INTERNAL_KEY` khớp engine. Program.cs hiện tự dùng MockRiskEngineClient khi thiếu URL; frontend nhận được nhãn rủi ro chưa đủ chứng minh engine thật đang chạy.
- [ ] Engine cấu hình provider/model/key và gọi chat/story thật thành công. Khi provider/key chưa có, code dùng UnconfiguredClient và endpoint LLM trả lỗi; health “ok” không chứng minh một lần gọi LLM đã thành công.
- [ ] Deploy migration và seed tương thích cùng bản API; gửi commit/version và danh sách endpoint đã sẵn sàng cho frontend. Không suy trạng thái DB chỉ từ việc đã có tài khoản trong bảng users.
- [ ] Xác nhận origin frontend trên `CORS_ORIGINS`, gồm origin deploy chính thức; kiểm tra preflight với Authorization, Content-Type, Idempotency-Key và X-Admin-Key. Code hiện đã AllowAnyHeader/AllowAnyMethod, nên không ghi CORS là tính năng còn thiếu trong source.
- [ ] Kiểm thử trên hai tài khoản: chat → preview/submit → story → WARN hoặc người thân → PIN; thêm tạm giữ/resend, giảm bảo vệ, đánh dấu và Console. Frontend test mô phỏng không thay thế chuỗi này.
- **Đối chiếu:** [Program backend](../backend/MoGuard.Api/Program.cs), [LLM factory](../engine/app/llm/factory.py), [Test Plan](../docs/07-test-plan.md).

## Thứ tự bàn giao đề nghị

1. **Mở luồng demo AI:** BE01–BE04, BE07; backend và engine chốt request/response nội bộ, kiểm chứng OPS01.
2. **Giữ dữ liệu đúng khi mở lại màn hình:** BE05–BE06; gửi mẫu JSON người gửi/người thân và kiểm thử thông báo.
3. **Hoàn tất Phase 7:** BE08–BE10 cùng EN01; bàn giao schema change-request và các trường đánh dấu trước khi chạy test tích hợp.
4. **Hoàn tất luật còn lại:** BE11–BE13 và các kiểm chứng OPS01 chưa đạt.

Khi trả một mục, gửi: **commit triển khai, endpoint liên quan, mẫu request/response đã bỏ bí mật, migration/config cần áp dụng và kết quả nghiệm thu**. Không gửi khóa Admin/Internal/LLM trong file bàn giao hoặc response API.
