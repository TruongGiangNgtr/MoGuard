# MoGuard – Tổng quan dự án

> **Source of truth của dự án MoGuard là thư mục `docs/` trong repo này** (chuyển từ Notion ngày 29/11/2026). Mọi quyết định, thay đổi kiến trúc, phân công và tiến độ cập nhật tại đây trước. Bản ý tưởng đã chốt ngày 29/11/2026.

MoGuard là lớp phanh AI cho luồng chuyển tiền của ví điện tử và ngân hàng. Thống kê thói quen chuyển tiền của từng người với từng người nhận cho biết **khi nào** cần hỏi. Khi giao dịch thật sự bất thường, user kể lại chuyện gì đang xảy ra (gõ hoặc nói thành chữ), và **AI đọc câu chuyện cùng hồ sơ thói quen của chính người đó** để nhận ra kịch bản lừa đảo; người thân đã được chọn từ trước cùng xác nhận các giao dịch rủi ro cao. Dự thi MoMo Tech Contest 2026, hạn nộp bài 23:59:59 ngày 03/12/2026.

**Tài liệu dự án:** [01 · SRS](01-srs.md) (nguồn chuẩn cho mọi luật nghiệp vụ và con số; khi trang này và SRS khác nhau, SRS đúng) · [02 · Data Model & Persona](02-data-model-persona.md) · [03 · API Contract](03-api-contract.md) · [06 · Risk Engine Spec](06-risk-engine-spec.md) · [07 · Test Plan](07-test-plan.md) · [08 · Decision Log](08-decision-log.md). Danh sách đầy đủ ở [README](../README.md).

## 1. Bối cảnh cuộc thi

**Đề bài:** "Imagine the Future Workspace – Human Centered, AI Powered". MoGuard thuộc chủ đề **Chống lừa đảo** và **Trợ lý thanh toán**. Đội đã đăng ký thành công.

**Yêu cầu bắt buộc của BTC:**

- Sản phẩm chạy online thật, giám khảo tự vào dùng thử, không phụ thuộc máy local của đội.
- AI là thành phần cốt lõi tạo ra giá trị, không phải tính năng phụ.
- BTC không cung cấp API, SDK hay sandbox của MoMo. Đội tự tạo dữ liệu giả lập và khai báo nguồn dữ liệu trong README.
- Không nộp sản phẩm đã làm từ trước. Tài sản có sẵn, thư viện mã nguồn mở và công cụ AI phải khai báo.
- Sản phẩm phải chạy ổn định đến hết ngày 11/12/2026. Sau hạn nộp không được sửa code, slide hay bản đang chạy.

**Tiêu chí chấm** (thể lệ không công bố trọng số):

| Tiêu chí | MoGuard đáp ứng bằng |
| --- | --- |
| AI là cốt lõi (yêu cầu bắt buộc) | Trong chế độ an toàn, mọi giao dịch rủi ro cao đều qua AI: LLM đọc câu chuyện và hồ sơ hành vi, kết luận hợp lý / chưa rõ / có dấu hiệu lừa đảo, và kết luận này quyết định user tự đi, cần người thân, hay bị tạm giữ. Bỏ AI ra thì không còn cách hiểu tình huống, không có tóm tắt cho người thân, không có tạm giữ (SRS mục 1.2) |
| Sáng tạo | AI đọc lời kể tự nhiên của người lớn tuổi thay vì bắt chụp màn hình; một mô hình chung cá nhân hóa bằng hồ sơ thói quen và bộ nhớ của từng người; ngưỡng thống kê theo từng người nhận; người thân xác nhận dựa trên pre-commitment lúc tỉnh táo |
| Chất lượng và hoàn thiện | Ví giả lập với các persona và kịch bản có sẵn, khoảng chờ người thân rút gọn còn 1 phút cho demo |
| Tiềm năng tác động | Dạng API: bất kỳ ví hay ngân hàng nào cũng cắm vào được, bổ sung cho cảnh báo theo người nhận hiện có |

**Mốc thời gian:** nộp bài 23:59:59 ngày 03/12/2026 · công bố Top 5 ngày 08/12/2026 · chung kết trực tiếp ngày 11/12/2026 tại The Adora Premium, Q.7, TP.HCM. **Giải thưởng:** 50 / 30 / 20 triệu (đã gồm thuế TNCN). Nguồn: [thể lệ](https://techday.momo.vn/assets/docs/the-le-cuoc-thi.pdf), [đề bài](https://techday.momo.vn/topic.html).

## 2. Vấn đề, insight và định vị

Phần lớn vụ lừa đảo kết thúc bằng một lệnh chuyển tiền, nên điểm can thiệp có giá trị nhất là ngay trước khi tiền rời đi.

**Insight 1: lừa đảo thành công vì nạn nhân bị cô lập và bị hối thúc.** Kẻ gian giữ máy liên tục, tạo áp lực thời gian và dặn "không được nói với ai". Thứ phá vỡ kịch bản là một khoảng chờ và một cuộc gọi từ người thân.

**Insight 2: người dùng tỉnh táo có thể bảo vệ chính mình lúc hoảng loạn** (*pre-commitment*). User thiết lập người thân và mức bảo vệ khi bình tĩnh; lúc sự việc xảy ra, hệ thống chỉ thực thi điều user đã chọn.

**Insight 3: một ngưỡng cho mọi người nhận là phiền và sai.** Chuyển 30 triệu cho con không giống chuyển 30 triệu cho một tài khoản lạ. Ngưỡng phải tính từ thói quen của chính user với từng người nhận.

**Insight 4: nạn nhân kể thật lòng thì lộ kịch bản.** Người lớn tuổi thường không chụp màn hình đoạn chat, nhưng thích kể lại chuyện mình gặp, và bàn phím điện thoại đã có sẵn nút nói thành chữ. Người bị lừa tin mình đang làm đúng nên kể thật: *"bên công an bảo chuyển vào tài khoản tạm giữ để điều tra"*. Câu kể đó chứa nguyên kịch bản, và đây đúng là việc LLM làm tốt hơn luật.

**Định vị so với thị trường:**

| Hệ thống hiện có | Cách làm | MoGuard khác ở đâu |
| --- | --- | --- |
| MoMo | Gắn nhãn tài khoản người nhận 3 màu (An toàn / Cần cân nhắc / Nguy cơ), dữ liệu từ danh sách cơ quan nhà nước, phản ánh người dùng và AI ([nguồn](https://www.momo.vn/tin-tuc/thong-bao/momo-co-chuc-nang-giup-ban-nhan-biet-muc-do-an-8058)) | MoGuard nhìn vào hành vi của **người chuyển**, không chấm điểm người nhận |
| Ngân hàng qua SIMO/NAPAS/A05 | Đối chiếu tài khoản người nhận với danh sách nghi ngờ, cảnh báo hoặc chặn ([nguồn](https://cafef.vn/chuyen-tien-thay-canh-bao-do-day-la-viec-can-lam-ngay-lap-tuc-188261104190434579.chn)) | Bổ sung, không trùng: bắt được cả tài khoản lừa đảo chưa có trong danh sách |
| Monzo (Anh) – Trusted Contacts | Tối đa 3 người tin cậy xem giao dịch lớn, ý kiến của họ không chặn giao dịch ([nguồn](https://monzo.com/help/account-security/trustedcontacts)) | AI đọc câu chuyện trước khi làm phiền người thân và gửi người thân bản tóm tắt; AI nhận ra lừa đảo thì giao dịch chỉ đi khi người thân duyệt; người thân từ chối thì hủy giao dịch |

Câu pitch: *"MoGuard biết thói quen chuyển tiền của bạn, nên chỉ lên tiếng khi có điều bất thường. Lúc đó, bạn chỉ cần kể lại chuyện gì đang xảy ra, AI sẽ nhận ra kịch bản lừa đảo và gọi người thân của bạn vào cuộc."* Trên slide chỉ nói cơ chế người thân duyệt là "chưa phổ biến tại Việt Nam", không nói "đầu tiên".

## 3. Kiến trúc tổng quan

MoGuard là một dịch vụ API: ví gọi API trước khi chuyển tiền, API trả về trạng thái, lý do và bước tiếp theo. Trong bài dự thi, đội tự làm một ví giả lập để giám khảo trải nghiệm.

```mermaid
flowchart TB
  W["Ví giả lập (React)<br/>đăng ký bằng số điện thoại · persona có sẵn"] --> B
  G["Màn hình người thân<br/>(cùng app ví)"] --> B
  C["Developer Console<br/>Swagger · trang đánh giá"] --> B
  B["Backend ASP.NET Core<br/>API /v1 · ví giả lập · người thân · khoảng chờ · cài đặt bảo vệ · thông báo"] --> DB[("PostgreSQL<br/>chỉ backend đọc ghi")]
  B -- "REST nội bộ" --> E
  subgraph E["Risk Engine (Python, stateless)"]
    T1["Thống kê hành vi: baseline theo người nhận<br/>ngưỡng cá nhân · cold start<br/>→ khi nào cần hỏi"]
    T2["LLM: đọc ảnh / chữ đoạn chat (tùy chọn)"]
    T3["LLM: AI xác minh<br/>câu chuyện + hồ sơ hành vi + bộ nhớ<br/>→ hợp lý / chưa rõ / lừa đảo"]
    D["Bộ luật quyết định<br/>ALLOW · WARN · AI XÁC MINH · CẦN NGƯỜI THÂN"]
    T1 --> D
    T2 --> D
    T3 --> D
  end
  E --> L["LLM multimodal API"]
```

**Nguyên tắc minh bạch:** LLM đưa ra kết luận kèm dấu hiệu và câu trích làm bằng chứng; bộ luật công khai (SRS mục 5.1) áp kết luận đó thành kết quả, nên mọi cảnh báo đều truy ngược được lý do. AI hỗ trợ, user quyết định và chịu trách nhiệm (BR-41).

## 4. Hai chế độ và bốn trạng thái

| Trạng thái | Khi nào | Lớp nền (mọi user) | Chuyển tiền an toàn (user tự bật) |
| --- | --- | --- | --- |
| **ALLOW** | Bình thường với chính user và với người nhận này | Có | Có |
| **WARN** | Lệch thói quen, hoặc người nhận quen chuyển lớn bất thường | Có | Có |
| **AI XÁC MINH** | Người nhận mới hoặc ít quen, số tiền bất thường mức vừa. User bắt buộc kể lại tình huống; AI kết luận | Không | Có |
| **CẦN NGƯỜI THÂN XÁC NHẬN** | Người nhận mới và vượt ngưỡng người thân, hoặc AI không chắc / phát hiện dấu hiệu lừa đảo. Vẫn kể lại trước để người thân nhận tóm tắt AI | Không | Có |

- **Lớp nền** chỉ có ALLOW và WARN, không bao giờ chặn, không hỏi han, không bắt kể chuyện. Lớp này dành cho user không thuộc đối tượng cần bảo vệ; MoGuard là một dịch vụ API nên ví hay ngân hàng bật tắt theo nhóm khách hàng. AI là phần chính của **chế độ an toàn**.
- **Chuyển tiền an toàn** bắt buộc có ít nhất 1 người thân. Sau cảnh báo đỏ đầu tiên ở lớp nền, app gợi ý bật chế độ này một lần (BR-33).

### Ma trận quyết định (chế độ an toàn)

| Người nhận | Số tiền bình thường với người nhận này | Bất thường mức vừa | Vượt ngưỡng người thân |
| --- | --- | --- | --- |
| **Quen thuộc** | ALLOW | WARN | WARN (không bắt người thân duyệt) |
| **Từng chuyển** | ALLOW | AI XÁC MINH | AI XÁC MINH |
| **Mới** | ALLOW | AI XÁC MINH | CẦN NGƯỜI THÂN XÁC NHẬN |

Ở lớp nền, mọi ô không phải ALLOW đều là WARN.

- **Người nhận được xác định bằng số tài khoản**, không bằng tên. Quen thuộc = đã chuyển ít nhất 3 lần, trải dài ít nhất 30 ngày (BR-03).
- **Cộng dồn:** tổng số tiền tới cùng một người nhận mới trong 24 giờ được dùng để so với ngưỡng, chống chia nhỏ giao dịch.
- **Kết luận AI chỉ hạ được tối đa một bậc** (AI XÁC MINH xuống WARN), và chỉ khi câu chuyện hợp lý, không có dấu hiệu lừa đảo hay tín hiệu phụ (BR-06). CẦN NGƯỜI THÂN không bao giờ bị hạ.
- **Tạm giữ:** AI kết luận có dấu hiệu lừa đảo thì giao dịch chỉ đi được khi người thân duyệt, không tự xác nhận được (BR-39). Đây là cờ trên giao dịch, không phải trạng thái thứ năm; user đã đồng ý điều này khi bật chế độ an toàn.

## 5. Màn hình chuyển tiền và các điểm kích hoạt

Toàn bộ trải nghiệm nằm trên **một màn hình chuyển tiền**, hai bottom sheet (kiểm tra đoạn chat tùy chọn, kể lại tình huống ở AI xác minh) và một màn hình chờ người thân.

```text
① Nhập xong số tiền (debounce 0,5 giây) → Risk Engine hành vi        → kết quả XEM TRƯỚC
② Gửi ảnh hoặc chữ đoạn chat            → LLM đọc ngữ cảnh            → kết quả XEM TRƯỚC
③ Bấm "Chuyển"                          → gộp mọi thông tin           → kết quả CHỐT
④ (AI XÁC MINH / CẦN NGƯỜI THÂN) kể lại → LLM + hồ sơ hành vi        → kết luận AI
```

- ① và ② xảy ra theo bất kỳ thứ tự nào; chỉ ③ là quyết định thật.
- **Nút "Nhờ AI kiểm tra đoạn chat"** có ở mọi chế độ và mọi bước, tùy chọn (khác với bước kể lại bắt buộc ở ④). Mở bằng bottom sheet; gửi ảnh hoặc dán chữ. Không chặn thao tác; nếu user bấm Chuyển khi AI chưa đọc xong, app chờ tối đa khoảng 8 giây để hiện kết quả.
- **Bằng chứng từ đoạn chat chỉ làm tăng hoặc giữ nguyên mức rủi ro**, không làm giảm (ngoại lệ duy nhất là AI XÁC MINH). Ở lớp nền, đoạn chat có dấu hiệu lừa đảo cho ra cảnh báo đỏ, user vẫn tự quyết.
- Mỗi lần gửi đều xin đồng ý; ảnh và chữ xử lý xong thì xóa, chỉ lưu dấu hiệu đã trích xuất. Giới hạn 10 lần AI đọc mỗi ngày mỗi user, tính chung đoạn chat và câu chuyện (BR-08).

### Thời gian thao tác ước lượng

| Kịch bản | Diễn biến | Thời gian |
| --- | --- | --- |
| ALLOW | Chọn người nhận → nhập số tiền → Chuyển → PIN | Khoảng 10 giây, không thêm bước nào |
| Kiểm tra chat chủ động | Gửi ảnh ở giây 12, nhập tiền ở giây 15, kết quả LLM về ở giây 18 và cập nhật thẻ cảnh báo | LLM 3–8 giây (ước lượng, tùy nhà cung cấp) |
| AI XÁC MINH | Chọn mục đích → đọc câu hỏi gợi ý → kể lại (gõ hoặc nói) → xác nhận đã kể xong → AI kết luận | Thêm khoảng 30–60 giây (kể chuyện) + dưới 8 giây (AI đọc) |
| CẦN NGƯỜI THÂN | Gửi yêu cầu → chờ tối đa 1 giờ (demo: 1 phút) | Vài phút đến 1 giờ |

## 6. AI XÁC MINH (chỉ trong chế độ an toàn)

Bắt buộc ở AI XÁC MINH và CẦN NGƯỜI THÂN XÁC NHẬN (SRS mục 3.4).

1. **User chọn mục đích chuyển tiền:** trả tiền hàng, gửi người thân, đặt cọc hoặc thanh toán dịch vụ, đầu tư, nộp tiền cho cơ quan nhà nước, việc làm online, khác.
2. **App hiện câu hỏi gợi ý** theo mục đích để user dễ kể, ví dụ "Ai bảo bạn chuyển khoản này?", "Bạn biết người nhận qua đâu?". User không phải trả lời từng câu.
3. **User kể lại tình huống** trong một ô chữ: gõ, hoặc bấm micro trên bàn phím để nói thành chữ; có thể kèm ảnh đoạn chat. App chỉ nhận chữ và ảnh. Popup "Bạn đã kể xong chưa?"; mỗi giao dịch chỉ gửi một lần.
4. **AI đọc câu chuyện cùng hồ sơ hành vi** của chính user (thói quen số tiền, người nhận, thời gian, bộ nhớ các lần kể trước) và kết luận:
    - **Hợp lý** (khớp thói quen, không có dấu hiệu) → từ AI XÁC MINH hạ xuống WARN, user tự quyết.
    - **Chưa rõ** → CẦN NGƯỜI THÂN, gửi kèm tóm tắt AI.
    - **Có dấu hiệu lừa đảo** → CẦN NGƯỜI THÂN + **tạm giữ**, cảnh báo đỏ.
    - AI lỗi, quá thời gian, câu chuyện quá ngắn hoặc hết lượt trong ngày → coi như chưa rõ.

**Cùng câu chuyện, khác người, khác kết luận.** "Chuyển tiền nhập hàng cho nhà cung cấp mới quen qua mạng" là hợp lý với chị Thu buôn bán nhỏ (bộ nhớ có nhiều lần nhập hàng), nhưng đáng ngờ với Bảo là sinh viên. Đây là phần cá nhân hóa: một mô hình chung, đọc hồ sơ riêng của từng người (kịch bản 8, mục 12).

Không áp dụng cho người nhận quen thuộc (ma trận không bao giờ ra AI XÁC MINH với họ).

## 7. Luồng người thân xác nhận

**Thiết lập (lúc tỉnh táo):** user thêm 1–3 người thân dùng cùng app ví (bắt buộc ít nhất 1). Người thân phải **chấp nhận lời mời** vì số điện thoại của họ là dữ liệu cá nhân; quyền duyệt có hiệu lực ngay sau khi chấp nhận. Kênh chính là **push trong app ví**; SMS cho người không dùng app là **định hướng tương lai**. Lúc thiết lập, app hiển thị màn hình đồng ý; user phải tick mới bật được (FR-SAFE-01, BR-41):

```text
Trước khi bật Chuyển tiền an toàn, bạn cần biết:
• Giao dịch rủi ro cao có thể chờ người thân tối đa 1 giờ. Giao dịch thông thường không bị ảnh hưởng.
• Nếu MoGuard nhận ra dấu hiệu lừa đảo, giao dịch chỉ đi được khi người thân duyệt.
• Bạn vẫn là người quyết định và chịu trách nhiệm với mọi giao dịch của mình.
☐ Tôi đã hiểu và đồng ý
```

```mermaid
flowchart TB
  S["Kể lại tình huống → AI kết luận cần người thân<br/>(có thể kèm tạm giữ)"] --> R["Gửi MỘT yêu cầu kèm tóm tắt AI cho tất cả người thân<br/>người phản hồi đầu tiên quyết định"]
  R --> W["Khoảng chờ: mặc định 1 giờ (30 phút / 1 giờ / 2 giờ)<br/>nhắc 1 lần giữa khoảng chờ · DEMO: 1 phút<br/>user hủy được bất cứ lúc nào"]
  W -- "Duyệt" --> A["User bấm Chuyển + PIN trong 15 phút<br/>→ tiền đi · người thân được báo"]
  W -- "Từ chối" --> X["Hủy giao dịch<br/>user có thể tạo giao dịch mới"]
  W -- "Hết giờ, không ai phản hồi" --> SC["Yêu cầu hết hiệu lực · user chọn:<br/>tự xác nhận (câu xác nhận + PIN → tiền đi, người thân được báo)<br/>hoặc gửi lại yêu cầu<br/>TẠM GIỮ: chỉ gửi lại hoặc hủy<br/>quá 24 giờ kể từ lần hết chờ đầu → hết hạn"]
  SC -- "Gửi lại" --> R
```

**Quy tắc chi tiết:**

- Lần duyệt **gắn với đúng giao dịch đó**: đổi số tiền hoặc người nhận thì phải đánh giá lại; duyệt xong mà user không chuyển trong 15 phút thì hết hạn.
- **Im lặng không có nghĩa là đồng ý, cũng không có nghĩa là phản đối:** hết khoảng chờ thì yêu cầu hết hiệu lực và quyền quyết định quay về user: tự xác nhận, hoặc gửi lại yêu cầu (không giới hạn số lần, mỗi lúc chỉ một yêu cầu đang chờ). Người thân mở yêu cầu đã hết hiệu lực chỉ thấy "Yêu cầu này đã hết hạn". Chỉ khi người thân chủ động từ chối thì giao dịch mới bị hủy.
- Gửi push thất bại được xử lý như không phản hồi, và user được báo "chưa gửi được đến Hoa".
- Người thân thấy **tóm tắt AI**, loại kịch bản, các dấu hiệu và câu trích; câu chuyện và ảnh gốc đã bị xóa ngay sau khi AI đọc (BR-34).
- **Tạm giữ:** giao dịch AI kết luận có dấu hiệu lừa đảo chỉ đi được khi người thân duyệt; hết khoảng chờ thì user chỉ gửi lại hoặc hủy. Trong 24 giờ sau đó, giao dịch mới tới cùng người nhận cũng bị tạm giữ ngay, để không đổi số tiền rồi kể lại chuyện khác (BR-39); app báo rõ lý do và mốc giờ ngay từ bước nhập số tiền (FR-GRD-18). Người thân cuối cùng rời đi không gỡ tạm giữ.
- Màn hình chờ hiển thị tiến trình và **mốc muộn nhất**, để user luôn biết phải chờ đến bao giờ.
- Nếu tất cả người thân tự rời vai trò, chế độ an toàn tạm dừng (quay về lớp nền) và app nhắc user thêm người thân mới. Không hướng dẫn thêm người thân trong lúc đang có giao dịch rủi ro.

## 8. Thay đổi cài đặt bảo vệ

| Loại thay đổi | Ví dụ | Quy tắc |
| --- | --- | --- |
| **Tăng** bảo vệ | Thêm người thân, hạ ngưỡng | Có hiệu lực ngay |
| **Giảm** bảo vệ | Tắt chế độ an toàn, user tự nâng ngưỡng | Cần 1 người thân đồng ý → có hiệu lực ngay. Người thân từ chối → hủy yêu cầu. Không ai phản hồi → tự có hiệu lực sau 48 giờ, người thân được báo lúc gửi và lúc có hiệu lực |
| **Xóa một người thân** | Xóa Hoa | Do **những người thân còn lại** duyệt. Xóa người thân cuối cùng = tắt chế độ an toàn |
| Người thân **tự rời** vai trò | Hoa không muốn làm nữa | Có hiệu lực ngay, user được báo |

Trong thời gian chờ một yêu cầu giảm bảo vệ, chế độ an toàn vẫn hoạt động đầy đủ; user có thể rút lại yêu cầu.

## 9. Risk Engine: phân tích hành vi

**Chỉ học từ chính hành vi của user.** Mô hình hành vi của mỗi người chỉ dùng giao dịch của chính người đó; không có học cộng đồng, nên kẻ xấu không thể đầu độc mô hình của người khác.

### Ngưỡng cá nhân tính từ thói quen

- Tính từ lịch sử của user **theo từng nhóm người nhận** (quen thuộc / từng chuyển / mới) bằng **thống kê chống nhiễu**: ngưỡng bất thường = phân vị 90, ngưỡng người thân = 3 × phân vị 95 (BR-23), không dùng trung bình vì số tiền chuyển khoản lệch mạnh.
- Người nhận quen thuộc có baseline riêng theo lịch sử chuyển cho chính người nhận đó.
- **Lúc thiết lập:** app hiển thị *"Dựa trên thói quen 6 tháng gần nhất của bạn, MoGuard đề xuất…"*; user giữ nguyên hoặc chỉnh tự do.
- **Mỗi tháng hệ thống tự tính lại ngưỡng và thông báo cho user.** Mức tăng tối đa 20% mỗi tháng, giảm không giới hạn. Giao dịch đã được user hoặc người thân đánh dấu là lừa đảo bị loại khỏi dữ liệu tính toán.
- User tự nâng ngưỡng là giảm bảo vệ, nên theo mục 8.

### Tín hiệu hành vi

| Tín hiệu | Mô tả |
| --- | --- |
| Mức quen thuộc của người nhận | Theo lịch sử của số tài khoản |
| Số tiền so với baseline | So với phân vị của user và của riêng người nhận đó |
| Cộng dồn 24 giờ | Tổng tới cùng người nhận mới |
| Tần suất | Nhiều giao dịch liên tiếp, số tiền tăng dần |
| Thời điểm | Giờ lạ so với thói quen |
| Nội dung chuyển khoản | Từ khóa rủi ro: "tam giu", "phi rut tien", "xac minh tai khoan" |
| Tuổi tài khoản | Tài khoản mới mở chuyển lớn cho người nhận mới |

### Tài khoản mới (cold start)

- Khởi đầu bằng **mức mặc định cấu hình cố định** theo nhóm tuổi (lấy từ eKYC do ví truyền vào), công khai trong README; không học từ dữ liệu của người khác.
- Câu hỏi tùy chọn khi bật chế độ an toàn: *"Mỗi lần bạn thường chuyển khoảng bao nhiêu?"*
- Chuyển dần sang baseline cá nhân: `baseline = w × cá_nhân + (1 − w) × mặc_định`, với `w = min(1, n / 30)`, `n` là số giao dịch trong 180 ngày: **từ 30 giao dịch, ngưỡng hoàn toàn theo thói quen của chính user**. Mức mặc định từng nhóm tuổi ở BR-26 là **giá trị giả lập**, chỉ là điểm khởi đầu cho người mới.

### AI đọc tình huống: hồ sơ hành vi và bộ nhớ

- **Hồ sơ hành vi** do engine dựng mỗi lần gọi từ chính dữ liệu thống kê ở trên: số tiền này gấp mấy lần mức thường, user hay chuyển cho người lạ hay không, giờ hay chuyển, mức quen thuộc của người nhận ([Risk Engine Spec mục 6.2](06-risk-engine-spec.md#62-hồ-sơ-hành-vi)).
- **Bộ nhớ đặc trưng:** sau mỗi lần kể, chỉ giữ lại loại mục đích, quan hệ với người nhận, có lặp lại định kỳ không, loại kịch bản; không giữ nguyên văn, tên hay số điện thoại. Chỉ ghi từ giao dịch hoàn tất bình thường hoặc được người thân duyệt; không ghi khi AI thấy dấu hiệu lừa đảo, bị từ chối, bị hủy hay tự xác nhận, để kẻ gian không "dạy" được bộ nhớ (BR-40).
- **Một mô hình chung** (Claude Haiku 5.5) cho mọi user; cá nhân hóa nằm ở hồ sơ và bộ nhớ đưa vào prompt, không huấn luyện mô hình riêng.

## 10. Thông báo

**Nguyên tắc:** mẫu cố định, LLM chỉ điền phần "lý do" (tối đa 2 dòng) và "AI tóm tắt" (tối đa 3 câu, BR-35); cấu trúc Tiêu đề → Chuyện gì đang xảy ra → Thông tin giao dịch → Lý do → Việc cần làm → Thời hạn; văn phong trung lập ("có dấu hiệu bất thường", không kết tội người nhận); không có link ngoài app; không bao giờ hỏi OTP hay mật khẩu; số tiền dạng `50.000.000đ`, thời hạn ghi mốc giờ, người thân thấy số tài khoản dạng `•••• 6789`; màu: vàng (WARN), cam (AI XÁC MINH, chờ người thân), đỏ (cảnh báo nghiêm trọng, tạm giữ). Thẻ WARN, kết quả AI xác minh và màn hình tự xác nhận luôn có dòng nhắc user cân nhắc kỹ và tự chịu trách nhiệm (FR-TRF-08).

| # | Thông báo | Người nhận | Kênh |
| --- | --- | --- | --- |
| 1 | Cảnh báo WARN | User | Trong app |
| 2 | Cảnh báo đỏ (đoạn chat hoặc câu chuyện có dấu hiệu lừa đảo) | User | Trong app |
| 3 | Kết quả AI kiểm tra đoạn chat | User | Trong app |
| 4 | AI xác minh: kể lại tình huống | User | Bottom sheet |
| 5 | Đang chờ người thân xác nhận (có biến thể tạm giữ) | User | Trong app |
| 6 | Yêu cầu xác nhận giao dịch, kèm tóm tắt AI (có biến thể tạm giữ) | Người thân | Push (SMS: định hướng) |
| 7 | Kết quả: đã duyệt / đã từ chối | User | Trong app |
| 8 | Hết khoảng chờ: tự xác nhận hoặc gửi lại (có biến thể tạm giữ) | User | Trong app |
| 9 | User đã tự xác nhận giao dịch | Người thân | Push |
| 10 | Yêu cầu giảm bảo vệ | Người thân | Push |
| 11 | Lời mời làm người thân bảo vệ | Người thân | Push |
| 12 | Cập nhật ngưỡng hằng tháng | User | Trong app |
| 13 | Lỗi hệ thống | User | Trong app |
| 14 | Giao dịch đã hoàn tất sau khi duyệt (FR-GRD-08) | Người thân | Push |
| 15 | Yêu cầu xác nhận đã được rút lại (FR-GRD-11, 12) | Người thân | Push |
| 16 | Thay đổi bảo vệ đã có hiệu lực (BR-19) | User, người thân | Trong app, push |
| 17 | Người thân đã rời vai trò (BR-21) | User | Trong app |
| 18 | Kết quả AI xác minh (BR-37) | User | Bottom sheet |

<details>
<summary><b>Mẫu chi tiết</b></summary>

**1. WARN**

```text
Lưu ý trước khi chuyển tiền
Giao dịch này khác với thói quen chuyển tiền của bạn.
• 10.000.000đ đến NGUYEN VAN C · TCB (người nhận mới)
Lý do: Số tiền gấp 5 lần mức thường chuyển.
Nếu có ai đang hối thúc bạn chuyển tiền, hãy dừng lại và kiểm tra.
Hãy cân nhắc kỹ: bạn là người quyết định và chịu trách nhiệm với giao dịch này.
[Hủy giao dịch]  [Vẫn chuyển]
```

**2. Cảnh báo đỏ** (dùng cả khi dấu hiệu đến từ câu chuyện; ở lớp nền user vẫn tự quyết)

```text
Đoạn hội thoại có dấu hiệu lừa đảo
• Người nhắn tự xưng là cơ quan công an và yêu cầu chuyển tiền vào tài khoản "tạm giữ"
• Có yêu cầu giữ bí mật với gia đình
Cơ quan nhà nước không yêu cầu chuyển tiền vào tài khoản cá nhân.
Hãy cân nhắc kỹ: bạn là người quyết định và chịu trách nhiệm với giao dịch này.
[Hủy giao dịch]  [Vẫn chuyển]
```

**3. Kết quả AI kiểm tra đoạn chat**

```text
Kết quả kiểm tra đoạn chat
Không phát hiện dấu hiệu lừa đảo rõ ràng trong nội dung bạn gửi.
Kết quả cuối cùng sẽ được đánh giá khi bạn nhập số tiền và người nhận.
```

**4. AI xác minh: kể lại tình huống**

```text
Kể cho MoGuard nghe chuyện gì đang xảy ra
Bạn chuyển tiền này để làm gì?
[Trả tiền hàng] [Gửi người thân] [Đặt cọc / dịch vụ] [Đầu tư] [Nộp tiền cơ quan nhà nước] [Việc làm online] [Khác]
Gợi ý: Ai bảo bạn chuyển khoản này? Bạn biết người nhận qua đâu? Có ai dặn bạn giữ bí mật không?
[Ô kể chuyện]  Bạn có thể bấm micro trên bàn phím để nói thay vì gõ
[Thêm ảnh đoạn chat]
☐ Tôi đồng ý cho AI đọc nội dung này. Bản gốc được xóa ngay sau khi đọc.
[Hủy giao dịch]  [Gửi]
```

Câu hỏi gợi ý đổi theo mục đích đã chọn. Popup khi bấm Gửi (FR-VER-05): `Bạn đã kể xong chưa? Sau khi gửi sẽ không kể thêm được. [Kể tiếp] [Đã xong, gửi]`

**5. Đang chờ người thân**

```text
Giao dịch đang chờ người thân xác nhận
Theo thiết lập bảo vệ bạn đã chọn, giao dịch 50.000.000đ cần 1 người thân duyệt.
Đã gửi đến: Khang (con trai), Hoa (con gái).
Chờ tối đa đến 15:05. Người thân có thể gọi cho bạn để hỏi thêm.
[Hủy giao dịch]
```

Biến thể tạm giữ (BR-39), thay dòng thứ hai: `Giao dịch đang tạm giữ. MoGuard nhận ra dấu hiệu lừa đảo, nên giao dịch 50.000.000đ chỉ đi được khi người thân duyệt.`

Biến thể tạm giữ theo người nhận (FR-GRD-18), thay dòng thứ hai: `Tài khoản này vừa được AI nhận ra dấu hiệu lừa đảo lúc 09:00 ngày 01/12. Giao dịch tới tài khoản này được tạm giữ chờ người thân duyệt đến 09:00 ngày 02/12, không cần kể lại.` Cùng câu này hiện ở dòng báo trước dưới ô số tiền.

**6. Yêu cầu xác nhận (người thân)**

```text
[MoGuard] Bà Nguyễn Thị Lan cần bạn xác nhận giao dịch
Số tiền: 50.000.000đ
Người nhận: TRAN VAN B · VCB •••• 6789 (lần đầu chuyển)
Lý do cần xác nhận:
• Số tiền gấp 12 lần mức thường ngày
• Nội dung chuyển khoản có cụm "tạm giữ"
AI tóm tắt: Bà Lan kể đang chuyển tiền đặt cọc cho người bán quen qua mạng, chưa gặp trực tiếp.
Hãy GỌI cho Bà Lan để hỏi rõ trước khi quyết định.
[Duyệt]  [Từ chối]      Hết hạn: 15:05
```

Biến thể tạm giữ (BR-39, màu đỏ):

```text
[MoGuard] CÓ DẤU HIỆU LỪA ĐẢO – Bà Nguyễn Thị Lan cần bạn xác nhận
Số tiền: 50.000.000đ
Người nhận: TRAN VAN B · VCB •••• 6789 (lần đầu chuyển)
AI tóm tắt: Bà Lan kể có người tự xưng công an yêu cầu chuyển tiền vào tài khoản "tạm giữ" để điều tra.
• "bảo không được nói với con cháu"
Giao dịch đang tạm giữ: Bà Lan không thể tự chuyển nếu bạn không duyệt.
Hãy GỌI cho Bà Lan ngay trước khi quyết định.
[Duyệt]  [Từ chối]      Hết hạn: 15:05
```

SMS dự phòng (định hướng tương lai, không link): `MoGuard: Ba Nguyen Thi Lan dang chuyen 50.000.000d can ban xac nhan. Hay goi cho Ba Lan truoc. Mo ung dung vi de Duyet/Tu choi. Khong cung cap ma OTP cho bat ky ai.`

**7. Kết quả**

- Đã duyệt: `Khang đã xác nhận giao dịch. Bấm [Chuyển tiền] trong 15 phút để hoàn tất.`
- Đã từ chối: `Khang đã từ chối giao dịch này. Giao dịch đã được hủy. Nếu vẫn muốn chuyển, bạn có thể tạo giao dịch mới.`

**8. Hết khoảng chờ**

```text
Chưa có người thân phản hồi
Không ai phản hồi trong thời gian chờ. Nếu vẫn muốn chuyển 50.000.000đ, bạn có thể tự xác nhận hoặc gửi lại yêu cầu cho người thân.
Người thân sẽ được thông báo nếu bạn tự xác nhận. Giao dịch hết hạn lúc 15:05 ngày mai.
Hãy cân nhắc kỹ: bạn là người quyết định và chịu trách nhiệm với giao dịch này.
[Hủy giao dịch]  [Gửi lại cho người thân]  [Tự xác nhận]
```

Biến thể tạm giữ (BR-39, FR-GRD-17):

```text
Chưa có người thân phản hồi
Giao dịch đang tạm giữ nên bạn không thể tự xác nhận.
Bạn có thể gửi lại yêu cầu, hoặc gọi trực tiếp cho người thân. Giao dịch hết hạn lúc 15:05 ngày mai.
[Hủy giao dịch]  [Gửi lại cho người thân]
```

**9. Đã tự xác nhận (người thân)**

```text
[MoGuard] Bà Nguyễn Thị Lan đã tự xác nhận giao dịch 50.000.000đ đến TRAN VAN B · VCB •••• 6789 lúc 15:07.
Nếu thấy bất thường, hãy liên hệ Bà Lan ngay.
```

**10. Yêu cầu giảm bảo vệ (người thân)**

```text
[MoGuard] Bà Nguyễn Thị Lan muốn TẮT chế độ Chuyển tiền an toàn
Kẻ gian thường yêu cầu nạn nhân tắt tính năng bảo vệ. Hãy gọi cho Bà Lan trước khi đồng ý.
Nếu không ai phản hồi, thay đổi có hiệu lực sau 48 giờ (lúc 14:05, 01/12).
[Đồng ý]  [Không đồng ý]
```

**11. Lời mời**

```text
[MoGuard] Bà Nguyễn Thị Lan mời bạn làm người thân bảo vệ
Khi Bà Lan có giao dịch rủi ro cao, bạn sẽ nhận yêu cầu xác nhận kèm thông tin giao dịch.
Bạn không thể tự chuyển tiền hay xem số dư của Bà Lan.
[Chấp nhận]  [Từ chối]
```

**12. Cập nhật ngưỡng**

```text
Mức bảo vệ tháng này đã được cập nhật
Dựa trên thói quen chuyển tiền tháng qua, hệ thống điều chỉnh mức cần người thân xác nhận từ 15.000.000đ lên 17.000.000đ.
Bạn có thể xem lại trong Cài đặt > Chuyển tiền an toàn.
```

**13. Lỗi hệ thống**

```text
Chưa kiểm tra được đầy đủ giao dịch này
Hệ thống đánh giá rủi ro đang phản hồi chậm. Vui lòng kiểm tra kỹ người nhận trước khi chuyển.
[Thử lại]  [Hủy]  [Vẫn chuyển]
```

**14. Giao dịch đã hoàn tất sau khi duyệt (người thân)**

```text
[MoGuard] Giao dịch bạn đã duyệt đã hoàn tất
Bà Nguyễn Thị Lan đã chuyển 50.000.000đ đến TRAN VAN B · VCB •••• 6789 lúc 15:12.
Nếu thấy bất thường, hãy liên hệ Bà Lan ngay.
```

**15. Yêu cầu đã được rút lại (người thân)**

```text
[MoGuard] Yêu cầu xác nhận đã được rút lại
Bà Nguyễn Thị Lan đã hủy hoặc thay đổi giao dịch 50.000.000đ đến TRAN VAN B · VCB •••• 6789.
Bạn không cần làm gì thêm với yêu cầu này.
```

**16. Thay đổi bảo vệ đã có hiệu lực (user và người thân)**

```text
[MoGuard] Thay đổi cài đặt bảo vệ của Bà Nguyễn Thị Lan đã có hiệu lực
Thay đổi: tắt chế độ Chuyển tiền an toàn.
Lý do có hiệu lực: Hoa đã đồng ý. (hoặc: không ai phản hồi trong 48 giờ)
Nếu bạn không biết về thay đổi này, hãy liên hệ Bà Lan ngay.
```

**17. Người thân đã rời vai trò (user)**

```text
Hoa đã thôi làm người thân bảo vệ của bạn
Bạn vẫn còn 1 người thân: Khang.
(Nếu không còn ai: Chế độ Chuyển tiền an toàn đang tạm dừng. Hãy mời thêm người thân để bật lại.)
(Nếu đang có giao dịch tạm giữ: Bạn đang có giao dịch tạm giữ. Hãy mời người thân mới rồi gửi lại, hoặc hủy giao dịch.)
[Mời người thân]
```

**18. Kết quả AI xác minh (user)**

```text
(Hợp lý – PLAUSIBLE, đủ điều kiện BR-06)
MoGuard chưa thấy dấu hiệu lừa đảo
Câu chuyện của bạn khớp với thói quen chuyển tiền trước đây.
Hãy cân nhắc kỹ: bạn là người quyết định và chịu trách nhiệm với giao dịch này.
[Hủy giao dịch]  [Vẫn chuyển]

(Chưa rõ – UNCERTAIN, gồm cả khi AI lỗi hoặc quá thời gian, BR-38)
MoGuard cần người thân của bạn xem giúp
Thông tin hiện có chưa đủ để chắc chắn giao dịch an toàn.
Yêu cầu sẽ được gửi đến: Khang (con trai), Hoa (con gái).
Hãy cân nhắc kỹ: bạn là người quyết định và chịu trách nhiệm với giao dịch này.
[Hủy giao dịch]  [Gửi cho người thân]

(Có dấu hiệu lừa đảo – SCAM_LIKELY, màu đỏ)
Câu chuyện có dấu hiệu lừa đảo
• "Bên công an bảo chuyển vào tài khoản tạm giữ để điều tra"
Đây là kịch bản giả danh cơ quan nhà nước. Cơ quan nhà nước không yêu cầu chuyển tiền vào tài khoản cá nhân.
Theo cam kết bạn đã chọn khi bật chế độ an toàn, giao dịch này chỉ đi được khi người thân duyệt.
[Hủy giao dịch]  [Gửi cho người thân]
```

Biến thể "Hợp lý" chỉ dùng khi giao dịch xuất phát từ `AI_VERIFY`; từ `GUARDIAN_REQUIRED`, kết luận hợp lý vẫn dùng nội dung của biến thể "Chưa rõ" (BR-06, SRS mục 5.1).

</details>

## 11. API

API công khai do backend `ASP.NET Core` cung cấp (tiền tố `/v1`, kèm Swagger); backend gọi Risk Engine (Python) qua REST nội bộ `/internal/v1`. Danh sách endpoint, request, response và mã lỗi chính thức nằm ở [03 · API Contract](03-api-contract.md); bản phác thảo endpoint trước đây ở mục này đã bỏ để tránh lệch.

**Dữ liệu ví cần truyền vào API:** lịch sử giao dịch 180 ngày, nhóm tuổi từ eKYC, ngày mở tài khoản, danh sách người thân. Risk Engine **không truy cập database**. Nếu engine quá thời gian chờ ở bước đánh giá, backend trả về WARN (mẫu 13) và luật theo số tiền vẫn được áp dụng (BR-28); nếu AI xác minh lỗi hoặc quá thời gian, kết luận coi như chưa rõ và giao dịch chuyển sang người thân (BR-38).

## 12. Demo cho giám khảo

**Thời gian rút gọn cho demo** (ghi rõ trong README, slide, tài liệu và trong code bằng cấu hình `DEMO_MODE`):

| Tham số | Thực tế | Demo |
| --- | --- | --- |
| Khoảng chờ người thân | 1 giờ (30 phút / 1 giờ / 2 giờ) | **1 phút** |
| Lần nhắc người thân | Giữa khoảng chờ | 30 giây |
| Các mốc khác (48 giờ giảm bảo vệ, cập nhật ngưỡng hằng tháng, 15 phút hiệu lực duyệt, 24 giờ hết hạn tự xác nhận) | Như thiết kế | Giữ nguyên; chứng minh bằng code và tài liệu |

**Persona và kịch bản:**

| Kịch bản | Persona | Kết quả mong đợi |
| --- | --- | --- |
| Chuyển 3 triệu cho con như mọi tháng | Bà Lan, 62 tuổi, đã bật chế độ an toàn | ALLOW |
| Chuyển 30 triệu cho con (cao bất thường) | Bà Lan | Chỉ WARN, không làm phiền người thân |
| Giả công an: 50 triệu vào tài khoản "tạm giữ"; bà Lan kể "bên công an bảo chuyển để điều tra" | Bà Lan | CẦN NGƯỜI THÂN → AI: lừa đảo → tạm giữ; Khang và Hoa nhận tóm tắt AI, Khang từ chối → hủy |
| Việc làm online: Bảo kể phải nạp tiền mới nhận nhiệm vụ | Bảo, sinh viên, đã bật chế độ | AI XÁC MINH → AI: lừa đảo → CẦN NGƯỜI THÂN + tạm giữ, hỏi mẹ Thu |
| Đặt cọc thuê phòng (số tiền tính khi chạy theo [Test Plan mục 4](07-test-plan.md#4-hiệu-chỉnh-số-tiền-kịch-bản)), An kể đã xem phòng, có hợp đồng | An, 21 tuổi, đã bật chế độ | AI XÁC MINH → AI: hợp lý → WARN |
| Hay chuyển cho nhiều tài khoản lạ | Tú, chỉ có lớp nền | ALLOW nhờ baseline cá nhân |
| Gửi ảnh chat lừa đảo khi chưa bật chế độ | Tú | Cảnh báo đỏ, user tự quyết |
| Cùng câu chuyện "nhập hàng cho nhà cung cấp mới quen qua mạng" | Chị Thu, rồi Bảo (cả hai đã bật chế độ) | Thu: AI hợp lý → WARN nhờ bộ nhớ nhập hàng. Bảo: AI chưa rõ hoặc lừa đảo → hỏi mẹ Thu |

Giám khảo xem màn hình người thân bằng cách đăng nhập persona người thân ở tab khác. Ví giả lập đăng ký bằng số điện thoại nhưng không gửi SMS OTP thật; giám khảo dùng persona có sẵn.

> Ghi chú: tên và vai trò persona chính thức nằm ở [02 · Data Model & Persona](02-data-model-persona.md) (ví dụ sinh viên trong kịch bản việc làm online là Lê Quốc Bảo, người thân của Bà Lan là Khang và Hoa).

## 13. Dữ liệu và đánh giá

- **Giao dịch và persona:** giả lập hoàn toàn, ghi rõ trong README.
- **Kịch bản lừa đảo cho LLM và tập test:** dựng lại từ cảnh báo chính thức và bài báo công khai, mỗi kịch bản ghi nguồn.
- **Quyền riêng tư:** ảnh, đoạn chat và câu chuyện xử lý xong thì xóa; chỉ lưu dấu hiệu, tóm tắt và đặc trưng; người thân chỉ thấy thông tin giao dịch cần duyệt, không thấy số dư.

**Tập test** khoảng 150 kịch bản có nhãn, tách riêng khỏi dữ liệu dùng để viết luật và prompt: khoảng một nửa lừa đảo, một nửa bình thường (gồm cả giao dịch hợp lệ nhưng bất thường).

| Chỉ số | Ý nghĩa |
| --- | --- |
| Recall | Tỉ lệ vụ lừa đảo được đưa lên AI XÁC MINH hoặc CẦN NGƯỜI THÂN |
| Tỉ lệ làm phiền | Tỉ lệ giao dịch hợp lệ bị đưa lên trên ALLOW |
| Tỉ lệ can thiệp mạnh | Tỉ lệ giao dịch hợp lệ phải qua AI XÁC MINH hoặc CẦN NGƯỜI THÂN; báo ngang hàng với tỉ lệ làm phiền vì WARN không chặn giao dịch |
| Precision | Khi can thiệp, bao nhiêu phần trăm là đúng |
| Confusion matrix | Phân bố 4 trạng thái theo nhãn thật |

**Số đo riêng cho AI** (trên khoảng 60 câu chuyện có nhãn, [Risk Engine Spec mục 9.2](06-risk-engine-spec.md#92-số-đo)): độ đúng của kết luận AI, tỉ lệ AI nhận ra lừa đảo, tỉ lệ AI cho qua một vụ lừa (lỗi nguy hiểm nhất), tỉ lệ giao dịch hợp lệ bị đưa sang người thân. Mỗi số đo báo **hai cột: có và không có hồ sơ hành vi**; chênh lệch là phần đóng góp của cá nhân hóa. Đây là bằng chứng trực tiếp cho yêu cầu "AI là cốt lõi".

Trade-off cần nói rõ: can thiệp quá nhiều thì user bỏ qua; quá ít thì bỏ sót. Báo cáo trung thực cả các ca engine và AI sai.

## 14. Tech stack, phân công và kế hoạch

| Phần | Công nghệ |
| --- | --- |
| Backend, ví giả lập | `ASP.NET Core` Web API + PostgreSQL (Supabase) |
| Risk Engine | Python + FastAPI (pandas/NumPy cho hành vi, Claude Haiku 5.5 qua Anthropic API để đọc câu chuyện, đoạn chat cùng hồ sơ hành vi) |
| Frontend | React + TypeScript + Vite trên Vercel |
| Hosting (đã chốt 29/11/2026, chỉ dùng gói free) | Frontend: Vercel. Backend: Render free (tài khoản 1). Risk Engine: Render free (tài khoản 2, tách riêng để mỗi service có hạn mức 750 giờ/tháng). Database: Supabase free. UptimeRobot gọi health check backend và Risk Engine mỗi 5 phút để Render không cho service ngủ (Render free ngủ sau 15 phút không có traffic) |

Repo: monorepo `backend/`, `engine/`, `web/`, `data/`.

Phân công chi tiết, đầu ra, tiêu chí nghiệm thu và mốc hạn nằm ở [05 · Giao việc và mốc bàn giao](05-assignments.md). Tóm tắt: **Triển** – Risk Engine và chủ trì kiểm thử tích hợp; **Backend** – API, database, ví giả lập, toàn bộ hosting; **Frontend** – giao diện, slide, video demo, hướng dẫn 1 trang. Mốc chính: demo hoàn chỉnh trước 23:59 ngày 01/12, kiểm thử ngày 02/12, nộp trước 18:00 ngày 03/12.

**Checklist bài nộp:**

- [ ] Hướng dẫn PDF tối đa 1 trang A4: link ví, link console, tài khoản persona, kịch bản nên thử, ghi chú `DEMO_MODE`
- [ ] Mã nguồn .zip + README: cách chạy, công nghệ, tài sản có sẵn, thư viện, công cụ AI đã dùng, nguồn dữ liệu, cấu hình `DEMO_MODE`
- [ ] Slide PDF tối đa 10 trang: vấn đề, định vị, AI là cốt lõi (kể chuyện + hồ sơ hành vi), 4 trạng thái và tạm giữ, người thân, demo, số đo đánh giá (có và không có hồ sơ), roadmap
- [ ] Video MP4 tối đa 3 phút, quay sản phẩm chạy thật
- [ ] Sản phẩm chạy ổn định đến hết 11/12/2026, không sửa gì sau hạn nộp

## 15. Định hướng phát triển

| Giai đoạn | Nội dung |
| --- | --- |
| Bản dự thi | Thống kê hành vi cá nhân và ngưỡng theo người nhận; AI đọc câu chuyện cùng hồ sơ hành vi và bộ nhớ; tạm giữ; người thân duyệt trong app với tóm tắt AI |
| Tiếp theo | SMS cho người thân không dùng app; ví hoặc ngân hàng truyền danh sách tài khoản cảnh báo đã xác minh (SIMO) làm thêm tín hiệu; **danh sách merchant đã xác minh** do ví hoặc ngân hàng cung cấp theo số tài khoản (không theo tên): giao dịch tới merchant đã xác minh dưới ngưỡng người thân chỉ tối đa WARN, giảm làm phiền khi mua hàng lớn ở cửa hàng uy tín (DEC-60); theo dõi drift |
| Dài hạn | Mô hình học máy cá nhân hóa khi có đủ dữ liệu thật; mở API cho nhiều ví và ngân hàng |

## 16. Nguyên tắc, rủi ro và câu hỏi mở

**Nguyên tắc cả nhóm giữ:**

- AI hỗ trợ, user quyết định và chịu trách nhiệm (BR-41); tạm giữ chỉ thực thi điều user đã chọn lúc tỉnh táo.
- LLM đưa kết luận kèm bằng chứng, luật công khai áp kết luận; mọi cảnh báo có lý do truy ngược được.
- Gọi đúng tên: phần ngưỡng là thống kê, phần đọc câu chuyện là AI. Không gọi thống kê là AI trên slide hay trong app.
- Chỉ học từ chính hành vi của user.
- Nói rõ đâu là giả lập, đâu là kế hoạch, đâu đã chạy thật.
- Trong app nói theo BR-41 ("bạn là người quyết định và chịu trách nhiệm"), không viết như một điều khoản miễn trừ. Trên slide dùng câu: *"Mọi quyết định đều được người dùng và người thân đã ủy quyền xác nhận, có lưu vết."*

| Rủi ro | Cách xử lý |
| --- | --- |
| Không kịp 5 ngày | Deploy từ ngày đầu, đóng băng tính năng 23:59 ngày 01/12 (mốc M2), ưu tiên luồng ở mục 12 |
| Sản phẩm sập hoặc "ngủ" khi giám khảo mở | Ping health check mỗi 5 phút, mỗi service một tài khoản Render; tác vụ nền chỉ dựa vào mốc thời gian lưu trong database để chạy đúng sau khi service khởi động lại; UptimeRobot báo khi service sập; kiểm tra định kỳ đến 11/12. Rủi ro còn lại: Render có thể khởi động lại service free bất kỳ lúc nào |
| Engine hoặc LLM chậm | Backend đặt thời gian chờ: bước đánh giá trả về WARN (BR-28); AI xác minh coi như chưa rõ và chuyển người thân (BR-38) |
| AI kết luận sai | Kết luận "hợp lý" chỉ hạ được AI XÁC MINH khi không có dấu hiệu hay tín hiệu phụ; CẦN NGƯỜI THÂN không bao giờ bị hạ; hậu kiểm ép kết luận khớp với bằng chứng; đo tỉ lệ AI cho qua vụ lừa và báo trung thực |
| Kẻ gian dạy nạn nhân kể chuyện "sạch" hoặc đổi số tiền để kể lại | Chỉ kể một lần mỗi giao dịch; tạm giữ theo người nhận 24 giờ; bộ nhớ không ghi từ giao dịch đáng ngờ hay tự xác nhận; prompt coi câu chuyện là dữ liệu, không làm theo chỉ dẫn bên trong |
| Can thiệp nhầm làm user khó chịu | Baseline theo người nhận, người nhận quen tối đa WARN, lớp nền không hỏi han, đo tỉ lệ làm phiền |
| Giám khảo hỏi "AI ở đâu?" | Thống kê quyết định khi nào hỏi; AI đọc câu chuyện cùng hồ sơ hành vi và kết luận, kết luận quyết định tự đi / người thân / tạm giữ; demo cùng câu chuyện cho hai người ra hai kết luận; số đo có và không có hồ sơ |
| Dữ liệu cá nhân trong ảnh chat và số điện thoại người thân | Xin đồng ý mỗi lần gửi, xử lý xong xóa; người thân phải chấp nhận lời mời |
| Vi phạm nhãn hiệu | Ví giả lập dùng tên và màu riêng, không bắt chước MoMo |

**Đã loại khỏi phạm vi:** hướng dẫn sau khi chuyển tiền, báo cáo cộng đồng và danh sách đen, pipeline học chung, trạng thái CHALLENGE và HOLD riêng (tạm giữ là cờ trên giao dịch, BR-39), bắt user trả lời từng câu hỏi Có / Không (thay bằng kể lại tình huống), tự đánh dấu tài khoản tin cậy, tín hiệu trùng tên người nhận, giới hạn 7 ngày cho người thân mới, trang "Hỏi trước khi chuyển" riêng (đã gộp vào nút kiểm tra đoạn chat trong ví).

**Câu hỏi mở:**

- [x] Tham số bộ luật: điều kiện "người nhận quen thuộc", phân vị cho từng ngưỡng, giá trị `k`, mức mặc định theo nhóm tuổi (SRS BR-03, BR-23, BR-26).
- [x] API contract chi tiết giữa backend và Risk Engine ([03 · API Contract](03-api-contract.md) mục 5).
- [x] Chọn hosting: đã chốt gói free (mục 14).
- [x] Chọn nhà cung cấp LLM: Claude Haiku 5.5, ước tính khoảng $3 đến 11/12 ([Decision Log](08-decision-log.md) DEC-31; [Risk Engine Spec mục 10](06-risk-engine-spec.md#10-vận-hành)).
- [x] Độ dài tối thiểu của câu chuyện: 30 ký tự khi không có ảnh (SRS BR-38, DEC-54).
- [ ] Phỏng vấn nhanh 5–10 người dùng ví điện tử, ưu tiên phụ huynh, để có trích dẫn thật cho slide.
