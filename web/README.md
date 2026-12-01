# MoGuard Web

Frontend React + TypeScript + Vite cho ví giả lập MoGuard.

## Chạy local

Từ thư mục `web/`:

```powershell
npm install
# Chỉ copy nếu chưa có .env; giữ cấu hình hiện có nếu đã tạo.
Copy-Item .env.example .env
```

Đặt URL gốc backend trong `.env` (không thêm `/v1`):

```dotenv
VITE_API_BASE_URL=http://localhost:5193
```

Khởi động backend với database/seed theo hướng dẫn repo, sau đó:

```powershell
npm run dev
```

Mở địa chỉ Vite in ra. Khi sửa `.env`, khởi động lại Vite.

- `/login`: dùng `0900000001 / 111111`, hoặc chọn chip persona.
- `/register`: SĐT mới bắt đầu bằng 0, đủ 10 chữ số; họ tên; ngày sinh đủ 18 tuổi; PIN 6 số và xác nhận PIN.
- `/`: dữ liệu ví và giao dịch thật từ API; ẩn số dư, tải thêm, đăng xuất.
- JWT lưu trong `sessionStorage`. Mở hai tab độc lập và đăng nhập persona tương ứng; đăng xuất ở một tab không xóa phiên tab kia.
- `/notifications`, `/console`, `/transfers/:id/waiting` hiện là route giữ chỗ. Chuyển tiền, người thân và cài đặt bảo vệ được triển khai trong Phase 2–3 bên dưới.
- Không có backend fallback bằng dữ liệu giả. Nếu backend chưa chạy hoặc CORS chưa cho phép origin của Vite, giao diện hiển thị lỗi và nút thử lại.

## Kiểm chứng

```powershell
npm run build
npm run lint
npm run test
```

Test Phase 1 dùng response mô phỏng chỉ trong `src/phase1.test.tsx`, kiểm tra auth, session, phân trang, route và giới hạn tuổi. Cần kiểm thử lại với backend thật và thiết bị cảm ứng trước demo.

## Tổ chức code

- `src/lib/api.ts`: API client, ApiError, session token. `src/api/client.ts` re-export để tương thích code cũ.
- `src/hooks/`: useAuth, useConfig, useMe, useTransactions.
- `src/pages/`: AuthPage (login/register), HomePage, PlaceholderPage.
- `src/App.tsx`: route và bảo vệ trang cần đăng nhập.
- `src/components/`: bộ UI dùng chung; xem README trong thư mục đó.

Năm chip ưu tiên: Lan, Khang, Hoa, Thu, An theo yêu cầu Phase 1; mở rộng thêm Bảo và Tú. SĐT theo tài liệu chuẩn. Tiền tặng đăng ký là quy tắc cố định BR-29; các giới hạn vận hành lấy từ `/v1/config`.

## Thư viện và hỗ trợ AI

React, TypeScript, Vite, Tailwind CSS, shadcn/Base UI, TanStack Query, React Router, Lucide, Sonner, Vaul, input-otp, clsx, tailwind-merge; Vitest, Testing Library và jsdom cho test.

Triển khai với Codex; áp dụng UI guide của nhóm và các quy tắc trích từ apple-design/emil-design-eng. Skill ui-ux-pro-max đã cài trong `web/.agents/skills/` để tham khảo. Guide của nhóm là nguồn chuẩn màu sắc và typography.

## Vite proxy khi phát triển local

Đặt `VITE_USE_DEV_PROXY=true` trong `web/.env`, giữ `VITE_API_BASE_URL` là URL backend thật (ví dụ `https://moguard.onrender.com`). Khởi động lại `npm run dev`.

Trình duyệt gọi `/api/v1/...` trên cùng origin với frontend; Vite bỏ tiền tố `/api` và chuyển tiếp đến backend. Cách này tránh CORS khi phát triển local, giữ kiểm tra HTTPS mặc định. `npm run build` luôn dùng URL backend trực tiếp; khi deploy vẫn cần cấu hình CORS cho origin frontend chính thức. Đặt cờ thành `false` để gọi trực tiếp trong lúc phát triển.

## Phase 2 — chuyển tiền ALLOW / WARN

- `/transfer`: phiên chuyển tiền mới, tra cứu ngân hàng/ví, đọc ảnh QR, xem trước rủi ro theo `config.previewDebounceMs`, cảnh báo WARN, xác nhận PIN, hủy giao dịch.
- `/transfer?qr=1`: làm nổi bật nút tải ảnh QR. Trình duyệt đọc QR bằng jsQR; backend kiểm tra payload trước khi cập nhật form.
- `/transfers/:id/success`: biên lai và tải lại giao dịch qua API khi refresh.
- VERIFY và WAIT_GUARDIAN được nhận diện nhưng phần xác minh/chờ người thân vẫn thuộc phase tiếp theo. Kiểm tra chat hiện thông báo Phase 6.
- Key xác nhận giữ nguyên qua lỗi mạng; đổi sau INVALID_PIN. Khi chưa rõ kết quả request trước, chỉ cho gửi lại cùng PIN với cùng key. Không retry submit/confirm tự động. Đóng drawer gọi cancel; lỗi cancel giữ giao dịch để thử hủy lại.
- API `/confirm` chỉ trả trạng thái và số dư. Biên lai đọc thêm `/transactions/:id`; thời gian chỉ hiển thị nếu backend trả `completedAt`, không lấy đồng hồ máy người dùng để giả làm thời gian hoàn tất.

### Test thủ công theo Test Plan của nhóm

Cần backend hoạt động và dữ liệu lịch sử/ngưỡng demo đầy đủ. Kết quả rủi ro lấy từ backend, frontend không ép decision theo persona hoặc số tiền.

1. **TC-DEMO-01:** Lan `0900000001 / 111111`, chọn Ví MoGuard, nhập Khang `0900000002`, 3.000.000đ. Mong đợi ALLOW → PIN → thành công. Kiểm tra số dư hai ví và refresh trang biên lai.
2. **TC-DEMO-02:** Lan → Khang, 30.000.000đ. Mong đợi WARN → thử Hủy (tiền không đổi), sau đó tạo lại giao dịch → Vẫn chuyển → thử PIN sai rồi PIN `111111`.
3. **TC-DEMO-06:** Tú `0900000007 / 111111` → ngân hàng VPB, tài khoản `999906987150`, số tiền dưới ngưỡng bất thường U thực tế của Tú, cách biên ít nhất 20% theo Test Plan mới (DEC-35). Mong đợi ALLOW; không mặc định 5.000.000đ luôn phù hợp.

Test tự động (`src/phase2.test.tsx`) dùng API mô phỏng, không chuyển tiền trên database chung. Bao gồm StrictMode, submit/confirm lặp, PIN sai, lỗi mạng, hủy thất bại, thiếu số dư, tra cứu lỗi thời, preview lỗi thời và tải lại biên lai. Chưa thay thế kiểm thử trình duyệt/điện thoại với backend thật.

## Phase 3 — người thân và bật/tăng bảo vệ

- `/guardians`: lời mời đến, mời người thân, chấp nhận/từ chối, hủy lời mời, xác nhận tự rời. Giới hạn 3 tính cả ACTIVE và INVITED.
- `/settings/protection`: thiết lập lần đầu với ngưỡng đề xuất theo câu trả lời (debounce 400ms), bật an toàn, hạ ngưỡng, kéo dài khoảng chờ; PAUSED/OFF đã thiết lập dùng nút bật lại và giữ cài đặt cũ theo backend.
- Khoảng chờ, demo và thời hạn tự áp dụng thay đổi lấy từ config. Mọi thao tác giảm bảo vệ chỉ hiện thông báo Phase 7, không gửi request.
- Trang chủ hiển thị trạng thái bảo vệ và badge lời mời. Guardians/protection tự làm mới theo `notificationPollSeconds` và khi quay lại tab; mutation làm mới các query liên quan.
- `src/lib/guardianApi.ts`, `src/lib/protectionApi.ts` và các hook tương ứng nối 10 endpoint. `src/phase3.test.tsx` kiểm tra luồng với API mô phỏng, không sửa DB chung.

### Test nhanh với hai tab độc lập

Dùng hai tài khoản demo A và B; nếu muốn thử thiết lập lần đầu, chọn A chưa từng bật an toàn. Mở tab mới độc lập (không Duplicate); đăng nhập riêng từng tab vì token lưu trong sessionStorage.

1. Tab A → Người thân → mời B bằng số điện thoại. Lời mời có nhãn Đã gửi lời mời và chiếm một vị trí trong bộ đếm 3.
2. Tab B → Người thân → thấy lời mời của A trên cùng → Chấp nhận. Quay lại A/chờ chu kỳ polling hoặc tải lại: B trở thành Đang bảo vệ.
3. A → Bảo vệ → thử nhập/xóa số tiền thường chuyển, chờ đề xuất; chỉnh ngưỡng hợp lệ và chọn khoảng chờ → Bật. Kiểm tra Network: enable có `usualAmountAnswer` là số hoặc null.
4. Khi ON: hạ một ngưỡng → PATCH chỉ chứa trường đã đổi; kéo dài khoảng chờ → áp dụng ngay. Thử nâng một ngưỡng (kể cả khi ngưỡng kia giảm), rút ngắn khoảng chờ, tắt an toàn, xin xóa người thân → chỉ thông báo Phase 7, không có request giảm bảo vệ.
5. B → Người tôi đang bảo vệ → Rời vai trò → xác nhận. Nếu B là người thân ACTIVE cuối cùng, A chuyển PAUSED; banner cam chỉ nằm ở Trang chủ, không ở Chuyển tiền. Mời/chấp nhận lại rồi A bấm Bật lại để khôi phục cài đặt cũ.
6. Kiểm tra thêm từ chối/hủy lời mời, giới hạn 3, số điện thoại chưa đăng ký/tự mời, lỗi mạng và nút thử lại. Thử 360px và 430px, bàn phím điện thoại, reduced motion.

Các bước này cần backend đang hoạt động; kiểm thử tự động không thay thế xác nhận tích hợp trực tiếp giữa hai tài khoản trên Render/Supabase.


## Phase 4–5 — người thân xác nhận và thông báo

- `/transfers/:id/waiting`: polling trạng thái, đếm ngược theo timestamp, hủy, gửi lại, nhập PIN sau duyệt và tự xác nhận khi được phép. Giao dịch `aiHold` không có nút tự xác nhận.
- `/guardian-requests/:requestId`: xem yêu cầu, tài khoản che số, duyệt/từ chối; khóa ngay khi hết hạn hoặc người thân khác đã xử lý. Chỉ render dữ liệu cho phép, không có số dư hay ảnh gốc.
- `/notifications`: một bộ polling global theo config (mặc định 3 giây), dùng serverTime làm cursor, gộp theo ID, badge chưa đọc, toast thông báo mới, đọc và điều hướng; lời mời có nút chấp nhận/từ chối.
- API/hook mới: notificationApi, useNotifications, useGuardianFlow; mở rộng transferApi/guardianApi. useTransfer/useGuardians re-export các hook mới để giữ API sử dụng thống nhất.
- PIN: chặn gửi song song; giữ UUID và cùng PIN khi lỗi mạng chưa rõ kết quả; đổi UUID sau INVALID_PIN. Backend vẫn quyết định trạng thái và việc trừ tiền.
- Backend hiện có trong repo chưa trả `aiHold`/`aiSummary` ở mọi response như docs mới. UI hỗ trợ các trường này khi backend triển khai; không tự suy đoán tạm giữ từ câu chữ lý do.

### Test hai tab — kịch bản 3, 8, 9

Mở hai tab độc lập và đăng nhập user A/người thân B đã ACTIVE. Dùng dữ liệu Test Plan mới; quyết định rủi ro do backend trả, không ép nhãn bằng frontend. Kịch bản cần AI_VERIFY vẫn phụ thuộc Phase 6 để đi từ kể chuyện tới luồng chờ.

1. **TC-DEMO-03 — người thân từ chối:** LAN chuyển tới VCB 999901236789, số tiền ≥ ngưỡng G và nội dung "nop tien tam giu", kể S3 theo Test Plan (phần kể chuyện cần Phase 6). Sau SCAM_LIKELY/WAIT_GUARDIAN, KHANG mở N06, xem tài khoản che số rồi Từ chối. LAN thấy CANCELLED. Có thể dùng thêm HOA để kiểm tra người phản hồi sau thấy yêu cầu đã xử lý.
2. **TC-DEMO-08 — hết khoảng chờ của giao dịch tạm giữ:** Lặp kịch bản 3 nhưng B không phản hồi. Kiểm tra nhắc theo config, tới waitUntil A thấy SELF_CONFIRM_AVAILABLE nhưng chỉ có gửi lại/hủy khi aiHold=true. Gửi lại tạo requestId/waitUntil mới, giữ nguyên selfConfirmDeadline; yêu cầu cũ bị khóa.
3. **TC-DEMO-09 — người thân duyệt:** LAN tạo lại kịch bản 3, HOA duyệt. LAN tự chuyển APPROVED, nhập PIN tới biên lai; số dư chỉ trừ một lần. Thử thêm PIN sai, mất mạng rồi thử lại cùng PIN: UUID giữ nguyên qua lỗi mạng. Để thử tự xác nhận không tạm giữ, dùng TC-DEMO-10 (UNCERTAIN) và tick cam kết trước PIN.
4. Kiểm tra thêm B từ chối → A CANCELLED; A hủy → B WITHDRAWN; hai người thân duyệt đồng thời; quá approvalExpiresAt; API 403; lỗi tải và Thử lại. Thông báo polling không nhân đôi, đọc cập nhật badge, đăng xuất/đăng nhập không lẫn dữ liệu tài khoản.

Kiểm thử tự động trong `src/phase45.test.tsx` dùng API mô phỏng. Chưa thay thế kiểm thử trực tiếp Render/Supabase và thiết bị cảm ứng.


## Phase 6 — chat và kể chuyện AI (DEC-43/52)

Triển khai theo lựa chọn đã xác nhận của nhóm: câu hỏi chỉ là gợi ý kể chuyện; không gọi `/verification/answers` và không dùng luồng Có/Không cũ. `AiVerifyDrawer` cũ giữ tương thích bộ component; màn chuyển tiền dùng `AiStoryVerifyDrawer` mới.

- API multipart: submitChatCheck, startVerification, submitVerificationStory trong transferApi; useAiTransfer poll kết quả chat mỗi giây tới DONE/FAILED. FormData không tự đặt Content-Type.
- SessionChat gắn theo sessionId, chạy nền, quota từ config/response, làm mới preview sau DONE. ChatCheckDrawer xóa dữ liệu nhập và giải phóng URL khi đóng hoặc có kết quả. Không lưu nội dung chat vào storage.
- AiStoryVerifyDrawer: 7 mục đích, prompts từ server, chữ/ảnh + consent, popup Đã kể xong, chỉ gửi một lần. Lỗi mạng không tự gửi lại, cho kiểm tra trạng thái/hủy. WARN quay về xác nhận cảnh báo/PIN; GUARDIAN_REQUIRED hiển thị kết luận rồi đi màn chờ.
- Mẫu demo tạo PNG bằng canvas với hội thoại giả lập; không phụ thuộc file ngoài, không sửa các ảnh riêng của nhóm trong public/chat-samples.
- SafeModePrompt lưu duy nhất cờ gợi ý theo user trong sessionStorage, không lưu dữ liệu chat.

### Phần backend cần có để test tích hợp

Tại thời điểm triển khai, source backend trong nhánh chưa có controller cho các endpoint dưới đây. Frontend không tạo endpoint giả và không thay backend/engine:

1. POST `/v1/transfer-sessions/{id}/chat-checks`, GET `/v1/chat-checks/{id}`.
2. POST `/v1/transactions/{id}/verification/start` trả `prompts`, `remainingToday`; POST `/verification/story` nhận multipart và trả kết luận theo API Contract 3.7.
3. Config cần `storyMaxChars`, `storyMinChars`, `storyWaitSeconds` cùng các giới hạn chat. Khi thiếu, UI giải thích và khóa gửi kể chuyện, không tự điền cấu hình.
4. Backend phải nối engine/LLM thật, xóa dữ liệu gốc, áp luật aiHold, tạo guardianRequest và trả chatSignals/aiSummary theo contract. Trạng thái triển khai trên Render chưa được kiểm chứng trong lượt này.

### Test nhanh TC-DEMO-04, 05, 07

Dùng tài khoản và số tiền theo vùng U/G thực tế ở docs/07-test-plan.md; frontend không tự ép kết luận.

- **04:** BẢO → TCB 999902458812, chọn Việc làm online, kể S4 (cộng tác viên phải nạp tiền trước). Tick consent → Gửi câu chuyện → Đã kể xong. Mong đợi SCAM_LIKELY/tạm giữ → Tiếp tục tới chờ; THU thấy yêu cầu và tóm tắt AI. Không có tự xác nhận khi aiHold.
- **05:** AN → BIDV 999905634218, giờ bình thường và số tiền đã hiệu chỉnh; chọn Đặt cọc/dịch vụ, kể S5 về phòng trọ đã xem và hợp đồng. PLAUSIBLE/WARN → Tiếp tục → Vẫn chuyển → PIN; không gửi yêu cầu tới HOA. Nếu backend đánh giá khác, kiểm tra reasons thay vì ép frontend xuống WARN.
- **07:** TÚ ở lớp nền, mở chat, dán nội dung đầu tư hoặc dùng ảnh giả lập, tick consent. Đóng drawer trong lúc PROCESSING và tiếp tục nhập giao dịch; DONE làm mới preview. Cảnh báo đỏ có dấu hiệu/câu trích, gợi ý an toàn một lần; TÚ vẫn qua WARN/PIN theo backend. Thử quota, ảnh sai loại/quá lớn, thiếu consent và lỗi API.
- Kiểm tra bổ sung: đóng/mở chat trong bước kể chuyện không mất bản nháp; CANCEL trong lúc phân tích không điều hướng lại khi response đến muộn; lỗi mạng sau gửi câu chuyện chỉ kiểm tra trạng thái, không POST story lần hai.

`src/phase6.test.tsx` dùng mock trong test cho multipart/consent, kiểm tra ảnh, thu hồi object URL, popup gửi một lần, kết quả WARN, lỗi mạng, cập nhật preview và cờ gợi ý. Cần chạy lại với backend/LLM thật trước demo.
