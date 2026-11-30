# Định dạng file seed (`data/seed/moguard-seed.json`)

> Bản v1, chờ Giang duyệt các điểm đánh dấu *(Giang chốt)*. Backend đọc file này để thay seed tạm trong `SeedData.cs`, khi nạp lần đầu và khi khôi phục dữ liệu demo (Data Model 7, DEC-32). Backend không chạy Python, không gọi Risk Engine khi nạp.

## Nguyên tắc

- JSON UTF-8, tên trường `camelCase`, tiền là số nguyên VND, như API Contract 1.
- File không chứa `uuid`. Persona tham chiếu bằng `code` (`LAN`…), người nhận bằng `recipientKey` (`W:<phone>` hoặc `B:<bankCode>:<accountNumber>`, Data Model 3.7). Backend tự sinh `id` và ánh xạ.
- Không có thời điểm tuyệt đối. Mỗi giao dịch có `offsetSeconds`: `completed_at = giờ nạp − offsetSeconds` (Data Model 7).
- Không có PIN, khóa hay bí mật. PIN persona vẫn là hằng số trong backend.
- Mọi dòng backend tạo từ file này có `is_seed = true`.
- Chạy lại script sinh ra đúng cùng file (seed ngẫu nhiên cố định); backend có thể so `meta.contentSha256` để biết file đổi.

## Cấu trúc

```jsonc
{
  "meta": {
    "schemaVersion": 1,
    "generatedBy": "data/scripts/build_seed.py",
    "randomSeed": 20261201,
    "engineVersion": "0.2.0",               // phiên bản hàm tính ngưỡng đã dùng (DEC-32)
    "source": { "dataset": "ealaxi/banksim1", "sha256": "e37006f7…", "license": "CC BY-NC-SA 4.0" },
    "contentSha256": "…"                     // băm phần còn lại của file, để phát hiện thay đổi
  },
  "personas": [ /* 7 dòng, mục 1 */ ],
  "guardianLinks": [ /* mục 2 */ ],
  "bankDirectory": [ /* khoảng 40 dòng, mục 3 */ ],
  "transactions": [ /* mục 4 */ ],
  "contextMemories": [ /* mục 5 */ ]
}
```

### 1. `personas`

```jsonc
{
  "code": "LAN",
  "fullName": "Nguyễn Thị Lan",
  "phone": "0900000001",
  "ageYears": 62,                 // backend suy ra date_of_birth như hiện tại
  "accountAgeDays": 1095,         // account_opened_at = giờ nạp − accountAgeDays
  "protection": {
    "safeMode": "ON",             // OFF | ON
    "waitMinutes": 60,
    "thresholdUnusual": 2300000,  // tính bằng chính hàm /thresholds/suggest của engine (DEC-32)
    "thresholdGuardian": 8900000,
    "thresholdSource": "AI",      // AI khi có lịch sử, DEFAULT khi không
    "usualAmountAnswer": null,
    "initialSetupDone": true      // true khi safeMode = ON
  },
  "thresholdBasis": { "basedOnTransactions": 52, "personalWeight": 0.72 }  // chỉ để đối chiếu, backend không cần lưu
}
```

Khi nạp, backend:

- ghi một dòng `threshold_history` cho mỗi persona: `source = SETUP_AI` nếu `safeMode = ON`, `MONTHLY_AI` nếu ở lớp nền. Đây là mốc gốc để áp giới hạn tăng 20% (BR-24);
- đặt `protection_settings.thresholds_recalculated_at = giờ nạp`, để tác vụ tính lại hằng tháng không chạy ngay sau khi nạp.

### 2. `guardianLinks`

```jsonc
{ "protected": "LAN", "guardian": "KHANG", "relationLabel": "Con trai" }
```

Tất cả `status = ACTIVE`. Danh sách theo Data Model 8.1: LAN ← KHANG, HOA; BAO ← THU; **THU ← BAO (mới, kịch bản 8)**; AN ← HOA.

### 3. `bankDirectory`

```jsonc
{
  "recipientKey": "B:VCB:999901236789",
  "bankCode": "VCB",
  "accountNumber": "999901236789",
  "holderName": "TRAN VAN BINH",
  "category": "INDIVIDUAL",       // UTILITY | LANDLORD | SHOP | SUPPLIER | INDIVIDUAL
  "scenarioTag": "SCAM-POLICE"    // null với tài khoản thường; không bao giờ gửi cho engine hay web
}
```

Khoảng 40 dòng theo Data Model 9, gồm 9 tài khoản kịch bản demo (thêm `SUPPLIER-NEW2`). Số tài khoản 12 chữ số, bắt đầu `9999`.

### 4. `transactions`

```jsonc
{
  "type": "TRANSFER",             // TRANSFER | INCOME
  "sender": "LAN",                // persona code; null khi INCOME
  "recipientKey": "W:0900000002", // ví persona hoặc tài khoản trong bankDirectory
  "amount": 3000000,
  "note": "Gui con",              // có thể null
  "offsetSeconds": 13219200
}
```

- Mọi giao dịch có `status = COMPLETED`, `completed_via = PIN`, `session_id = null`. Đề xuất `final_decision = null` vì dòng seed chưa từng được đánh giá *(Giang chốt)*.
- `recipient_type` suy ra từ tiền tố khóa: `W:` là `WALLET`, `B:` là `BANK`.
- `INCOME` là tiền vào từ bên ngoài (lương, doanh thu); `recipientKey` là ví của persona.
- Sắp xếp theo `offsetSeconds` giảm dần (cũ trước).
- **Số dư đầu kỳ:** dòng đầu tiên của mỗi persona là một `INCOME` có `note = "So du dau ky"`, ở mốc 180 ngày (`offsetSeconds = 15552000`). Script chọn số tiền sao cho số dư không âm tại mọi thời điểm (BR-36) và **số dư cuối ≥ 200.000.000đ** (kịch bản 3 chuyển số tiền ≥ G nhiều lần). Dòng `INCOME` không bao giờ nằm trong lịch sử gửi engine (Data Model 5 chỉ gửi `TRANSFER`).
- Chuyển ví giữa hai persona (THU → BAO, LAN → KHANG…) chỉ ghi một dòng `TRANSFER`; dòng đó làm tăng số dư người nhận như mọi giao dịch nội ví.
- Lịch sử trải khoảng 180 ngày. Tài khoản kịch bản demo không xuất hiện trong lịch sử của persona liên quan (Data Model 9).

### 5. `contextMemories`

```jsonc
{
  "persona": "THU",
  "recipientKey": "B:TCB:999900000123",
  "purpose": "GOODS",
  "relation": "SUPPLIER",
  "isRecurring": true,
  "scenarioType": "NONE"
}
```

Theo Data Model 8.1: LAN (ví KHANG), THU (2 nhà cung cấp quen), AN (chủ nhà hiện tại), BAO (chủ trọ). `source_transaction_id = null`.

## Khác với `SeedData.cs` hiện tại

| Mục | `SeedData.cs` | File seed |
| --- | --- | --- |
| THU | `safeMode = OFF` | `ON`, người thân là BAO (DEC-51) |
| Ngưỡng | Mặc định theo tuổi | Tính từ lịch sử bằng hàm của engine |
| Số dư mở đầu | 50.000.000đ một dòng `INCOME` | Một dòng `INCOME` "So du dau ky" ở mốc 180 ngày, rồi lịch sử 6 tháng; số dư cuối ≥ 200.000.000đ |
| Danh bạ | 8 tài khoản kịch bản | Khoảng 40 tài khoản, thêm `SUPPLIER-NEW2` |
| Bộ nhớ đặc trưng | Chưa có | 4 persona |
