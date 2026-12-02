# Đề nghị thêm `data-testid` cho web (phục vụ test Playwright)

> Người đề nghị: nhóm kiểm thử (Triển) · Người thực hiện: Frontend · Ngày: 02/12/2026
> Căn cứ: `main` @ `93347af`. Số dòng ghi bên dưới là vị trí tại commit này, có thể lệch vài dòng nếu file đã sửa tiếp.

## 1. Mục đích

Nhóm sẽ viết bộ test Playwright chạy 8 kịch bản demo P0 trên bản deploy. Bộ test dùng để:

- chạy lại nhanh sau mỗi lần sửa lỗi;
- quan sát từng bước, và dừng đúng lúc cần người nhập PIN;
- quay clip nộp bài.

Hiện web **chưa có** `data-testid` nào, nên test phải tìm phần tử theo chữ hiển thị. Cách này dễ gãy:

- Có nhiều nút trùng chữ. Ví dụ "Hủy giao dịch" xuất hiện cùng lúc ở `TransferPage.tsx:497` và trong sheet `AiStoryVerifyDrawer.tsx:167`; "Tiếp tục" có ở cả `TransferPage.tsx:216` lẫn `AiStoryVerifyDrawer.tsx:174`.
- Đổi câu chữ là test gãy.

`data-testid` là thuộc tính HTML chỉ dùng cho test. Người dùng không thấy, và nó **không đổi logic hay giao diện**.

## 2. Nguyên tắc

1. **Chỉ thêm thuộc tính.** Không đổi chữ, class, logic hay thứ tự phần tử.
2. **Quy ước tên:** chữ thường, nối bằng gạch ngang, dạng `<màn hình>-<phần tử>`, ví dụ `transfer-continue`.
3. **Phần tử lặp** (nút mục đích, phím PIN, persona…): thêm hậu tố là giá trị cố định trong code, ví dụ `story-purpose-GOVERNMENT`, `pin-key-1`, `login-persona-0900000001`. Không dùng hậu tố là chữ hiển thị.
4. **Trạng thái cần kiểm:** ở vài khối kết quả, thêm thuộc tính `data-*` chứa giá trị máy đọc được, để test không phải đọc chữ tiếng Việt. Ví dụ `data-decision="WARN"`, `data-verdict="SCAM_LIKELY"`. Đánh dấu "nên có" ở bảng dưới.
5. **Sheet (`DrawerFrame`):** thêm prop tùy chọn `testId` và gắn vào `Drawer.Content` (mục 3), để test giới hạn tìm kiếm trong đúng sheet đang mở.
6. **Thư viện ngoài:** với `NumericFormat` (ô số tiền) và `OTPInput` (ô PIN), truyền `data-testid` như prop thường; hai thư viện này chuyển thuộc tính lạ xuống thẻ `<input>`. Kiểm lại trên DOM sau khi build.
7. **Trước khi mở pull request:** chạy `npm run lint`, `npm test`, `npm run build` trong `web/`. Nếu có snapshot test thì cập nhật snapshot.

## 3. Thay đổi cho `DrawerFrame`

`web/src/components/transfer/DrawerFrame.tsx`:

```tsx
export function DrawerFrame({ /* … */ nested = false, testId }: {
  /* … */
  nested?: boolean;
  testId?: string;
}) {
  // …
  <Drawer.Content
    data-testid={testId}
    className="mg-drawer …"
    style={{ height }}
  >
```

Nơi gọi truyền `testId` theo bảng ở mục 4, ví dụ `<DrawerFrame testId="warn-drawer" … />`.

## 4. Danh sách `data-testid`

Cột **Ưu tiên**: **P0** là cần cho 8 kịch bản demo; P1 là nên có.

### 4.1 Đăng nhập – `pages/AuthPage.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `login-phone` | Ô số điện thoại | ~92 | P0 |
| `login-pin` | Ô mã PIN | ~135 | P0 |
| `login-submit` | Nút "Đăng nhập" / "Tạo ví MoGuard" | ~188 | P0 |
| `login-quick-toggle` | Nút "Hiện đủ 7 persona" / "Thu gọn" | ~235 | P0 |
| `login-persona-{phone}` | Nút persona trong "Thử nhanh". Hậu tố lấy theo `p.phone` trong `lib/personas.ts`, ví dụ `login-persona-0900000001` (LAN) … `login-persona-0900000007` (TU) | ~218 | P0 |
| `register-full-name`, `register-dob`, `register-pin-confirm` | Các ô của form đăng ký | ~110, ~121, ~161 | P1 |

### 4.2 Chuyển tiền – `pages/TransferPage.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `transfer-tab-bank`, `transfer-tab-wallet` | Hai nút "Tài khoản ngân hàng" / "Ví MoGuard (SĐT)" (hậu tố theo `tab`) | ~277 | P0 |
| `transfer-bank-select` | `<select>` ngân hàng | ~297 | P0 |
| `transfer-account-input` | Ô số tài khoản | ~332 | P0 |
| `transfer-phone-input` | Ô số điện thoại ví | ~347 | P0 |
| `transfer-recipient-name` | Dòng tên người nhận sau khi tra cứu | ~378 | P0 |
| `transfer-amount-input` | Ô số tiền (`NumericFormat`) | ~411 | P0 |
| `transfer-note-input` | Ô nội dung | ~448 | P0 |
| `transfer-chat-open` | Nút "Nhờ AI kiểm tra đoạn chat (tùy chọn)" | ~460 | P0 |
| `transfer-continue` | Nút "Tiếp tục" ở chân trang | ~216 | P0 |
| `transfer-back` | Nút "Quay lại" ở chân trang | ~208 | P1 |
| `transfer-pending-cancel` | Nút "Hủy giao dịch" trong thẻ "Giao dịch chưa hoàn tất" | ~497 | P0 |
| `transfer-qr-upload`, `transfer-qr-file` | Nút "Tải ảnh QR" và `<input type="file">` ẩn | ~194, ~239 | P1 |
| `warn-drawer` | `DrawerFrame` "Kiểm tra trước khi chuyển" | ~508 | P0 |
| `warn-cancel` | Nút "Hủy giao dịch" trong sheet `WARN` | ~522 | P0 |
| `warn-proceed` | Nút "Vẫn chuyển" | ~530 | P0 |
| `warn-chat-open` | Nút "Nhờ AI kiểm tra đoạn chat" trong sheet | ~555 | P1 |

### 4.3 Thẻ rủi ro và gợi ý chế độ an toàn

| File | `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- | --- |
| `components/transfer/RiskPreviewCard.tsx` | `risk-preview` (nên có thêm `data-decision={decision}`, `data-red-warning={redWarning}`) | `<section role="status">` của thẻ | ~52 | P0 |
| `components/transfer/RiskPreviewCard.tsx` | `risk-preview-loading` | Khối "Đang kiểm tra giao dịch" | ~34 | P1 |
| `components/transfer/SafeModePrompt.tsx` | `safe-mode-prompt` | Link gợi ý bật chế độ an toàn (BR-33) | ~21 | P0 |

### 4.4 Kể chuyện cho AI – `components/transfer/AiStoryVerifyDrawer.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `story-drawer` | `DrawerFrame` "Kể lại để AI cùng kiểm tra" | ~157 | P0 |
| `story-purpose-{KEY}` | Nút mục đích; `KEY` là `GOODS`, `FAMILY`, `DEPOSIT_SERVICE`, `INVESTMENT`, `GOVERNMENT`, `ONLINE_JOB`, `OTHER` | ~214 | P0 |
| `story-prompts` | Khối "Gợi ý để bạn dễ kể" | ~228 | P0 |
| `story-text` | Ô câu chuyện | ~239 | P0 |
| `story-images` | `<input type="file">` ảnh đoạn chat | ~257 | P0 |
| `story-remaining` | Dòng "Còn N lượt AI hôm nay" | ~311 | P1 |
| `story-consent` | Ô tick đồng ý | ~318 | P0 |
| `story-open-chat` | Nút "Gửi thêm đoạn chat để AI kiểm tra" | ~327 | P1 |
| `story-cancel` | Nút "Hủy giao dịch" ở chân sheet | ~167 | P0 |
| `story-submit` | Nút "Gửi câu chuyện" | ~189 | P0 |
| `story-recover` | Nút "Kiểm tra trạng thái" | ~181 | P1 |
| `story-confirm-dialog` | Khối "Bạn đã kể xong chưa?" | ~374 | P0 |
| `story-confirm-edit` | Nút "Kể tiếp" | ~385 | P1 |
| `story-confirm-send` | Nút "Đã kể xong, gửi" | ~391 | P0 |
| `story-result` (nên có thêm `data-verdict={result.verdict}`, `data-ai-hold={result.aiHold}`) | Khối kết quả AI (N18) | ~343 | P0 |
| `story-result-continue` | Nút "Tiếp tục" sau khi có kết quả | ~174 | P0 |

### 4.5 Kiểm tra đoạn chat – `components/transfer/ChatCheckDrawer.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `chat-drawer` | `DrawerFrame` "Nhờ AI kiểm tra đoạn chat" | ~98 | P0 |
| `chat-tab-images`, `chat-tab-text` | Hai nút "Tải ảnh chụp" / "Dán tin nhắn" (hậu tố theo `tab`) | ~107 | P0 |
| `chat-file-input` | `<input type="file">` ẩn | ~125 | P0 |
| `chat-pick-images` | Nút "Chọn tối đa 3 ảnh…" | ~136 | P1 |
| `chat-use-sample` | Nút "Dùng ảnh mẫu demo" | ~146 | P0 |
| `chat-text` | Ô dán tin nhắn | ~191 | P1 |
| `chat-consent` | Ô tick đồng ý | ~207 | P0 |
| `chat-submit` | Nút gửi kiểm tra | ~224 | P0 |
| `chat-result` (nên có thêm `data-has-signals={result.hasScamSignals}`) | `<div className="mt-4">` bọc kết quả khi `status === "DONE"` | ~247 | P0 |

### 4.6 Nhập PIN – `components/transfer/PinDrawer.tsx`

Đây là điểm quan trọng nhất: test sẽ **dừng ở `pin-drawer`** để người chạy tự nhập PIN, hoặc tự điền khi chạy ở chế độ quay clip.

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `pin-drawer` | `DrawerFrame` "Nhập mã PIN ví MoGuard" | ~43 | P0 |
| `pin-input` | `OTPInput` | ~93 | P0 |
| `pin-key-0` … `pin-key-9`, `pin-key-backspace` | Các phím số (hậu tố theo `key`) | ~69 | P0 |
| `pin-error` | Dòng báo lỗi PIN | ~127 | P1 |

### 4.7 Màn chờ người thân – `pages/MoGuardWaitingRelative.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `waiting-pay-now` | Nút "Chuyển ngay (Nhập PIN)" | ~165 | P0 |
| `waiting-resend` | Nút "Gửi lại cho người thân" | ~175 | P0 |
| `waiting-self-confirm-ack` | Ô tick "Tôi hiểu rủi ro và tự chịu trách nhiệm…" | ~194 | P0 |
| `waiting-self-confirm` | Nút "Tự xác nhận giao dịch" | ~201 | P0 |
| `waiting-cancel` | Nút "Hủy giao dịch" | ~212 | P0 |
| `waiting-state` (nên có thêm `data-status={tx.status}`, `data-ai-hold={tx.aiHold}`) | Vùng nội dung chính của màn chờ | ~232 | P0 |
| `waiting-countdown` | Khối đếm ngược khi `GUARDIAN_PENDING` | ~271 | P1 |
| `waiting-hold-times` | Dòng giờ phát hiện / giờ hết tạm giữ (vừa thêm ở PR #26) | – | P1 |

### 4.8 Người thân xem yêu cầu – `pages/MoGuardRelativeApproval.tsx`

| `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- |
| `guardian-reject` | Nút "Từ chối (Hủy giao dịch)" | ~71 | P0 |
| `guardian-approve` | Nút "Duyệt giao dịch" | ~78 | P0 |
| `guardian-reasons` | Khối "Lý do hệ thống cảnh báo" | ~131 | P0 |
| `guardian-ai-summary` | Khối "Tóm tắt AI" | ~141 | P0 |
| `guardian-request-status` | Dòng "Yêu cầu này đã được xử lý / đã hết hạn" | ~175 | P0 |

### 4.9 Các màn khác

| File | `data-testid` | Phần tử | Dòng | Ưu tiên |
| --- | --- | --- | --- | --- |
| `pages/TransferSuccessPage.tsx` | `success-title` | Tiêu đề "Chuyển tiền thành công" | ~35 | P0 |
| `pages/NotificationsPage.tsx` | `notification-item` (nên có thêm `data-template={n.templateCode}`) | Mỗi thông báo | ~80 | P0 |
| `pages/NotificationsPage.tsx` | `notification-open-request` | Nút mở yêu cầu xác nhận từ thông báo | ~123 | P0 |
| `pages/NotificationsPage.tsx` | `invitation-accept`, `invitation-decline` | Nút chấp nhận / từ chối lời mời | ~105, ~112 | P1 |
| `pages/MoGuardDeveloperConsole.tsx` | `console-metrics` | Lưới số đo | ~117 | P1 |
| `pages/MoGuardDeveloperConsole.tsx` | `console-admin-key`, `console-reset`, `console-reset-confirm` | Ô mã quản trị, nút khôi phục, nút xác nhận | ~252, ~273, ~287 | P1 |

## 5. Phạm vi và cách bàn giao

- **Tối thiểu:** các mục **P0**, khoảng 60 thuộc tính trên 11 file. Mỗi mục chỉ thêm `data-testid="…"`, cộng thêm prop `testId` cho `DrawerFrame`.
- **Nhánh đề xuất:** `test/e2e-testids`, tách riêng khỏi các nhánh sửa lỗi, để dễ review và tránh xung đột.
- **Sau khi merge và deploy Vercel,** nhóm kiểm thử sẽ chạy một script đếm các `data-testid` P0 trên từng màn để xác nhận đủ, rồi mới viết test Playwright dựa trên chúng.
- Nếu không kịp trước hạn nộp, Playwright vẫn chạy được bằng cách tìm theo role và chữ hiển thị; chỉ là dễ gãy hơn khi đổi câu chữ.
