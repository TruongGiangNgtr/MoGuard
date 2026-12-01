# MoGuard data

Dữ liệu demo của MoGuard: lịch sử giao dịch của 7 persona, danh bạ ngân hàng giả lập, bộ nhớ đặc trưng seed và tập test của Risk Engine. Backend chỉ đọc file seed khi nạp hoặc khôi phục dữ liệu demo (DEC-32); không cần chạy Python.

## Nguồn dữ liệu

Lịch sử chi tiêu mua sắm của persona (và dòng nhập hàng của TU) lấy từ khách hàng thật của bộ dữ liệu mô phỏng **BankSim**, sau đó đổi số tiền sang VND theo tỉ lệ so với trung vị và gắn vào danh bạ giả lập.

| Mục | Giá trị |
| --- | --- |
| Bộ dữ liệu | Synthetic data from a financial payment system (BankSim) |
| Trang gốc | https://www.kaggle.com/datasets/ealaxi/banksim1 |
| Tác giả | Edgar Lopez-Rojas |
| File dùng | `bs140513_032310.csv`, 594.643 dòng, SHA-256 `e37006f76d993bfaec3a02d717b4f0bdc1ebfa5d36449e91fb7c07e225278377` |
| Giấy phép | [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) |

Trích dẫn theo yêu cầu của tác giả:

> Lopez-Rojas, Edgar Alonso; Axelsson, Stefan. *BankSim: A bank payments simulator for fraud detection research.* 26th European Modeling and Simulation Symposium (EMSS 2014), Bordeaux, France, pp. 144–152. ISBN 9788897999324.

BankSim là dữ liệu mô phỏng, không chứa thông tin cá nhân thật. Mọi tên, số điện thoại và số tài khoản trong MoGuard là giả (BR-31).

**File seed và mọi tham số rút ra từ BankSim là dữ liệu phái sinh, dùng cùng giấy phép CC BY-NC-SA 4.0**: ghi nguồn, không dùng cho mục đích thương mại, chia sẻ lại theo cùng giấy phép.

Cột `fraud` của BankSim là gian lận thẻ thanh toán, không phải nạn nhân tự chuyển tiền. Vì vậy câu chuyện, nhãn lừa đảo và tài khoản lừa đảo trong kịch bản demo do nhóm tự viết; khách hàng BankSim có giao dịch gian lận không được chọn làm persona.

## Thư mục

| Đường dẫn | Nội dung | Commit |
| --- | --- | --- |
| `raw/` | File BankSim gốc tải từ Kaggle và file trung gian | **Không** (đã ignore) |
| `scripts/survey_banksim.py` | Khảo sát BankSim: số dòng, khách hàng, phân phối số tiền, chỉ số từng khách hàng | Có |
| `seed-schema.md` | Định dạng file seed cho backend | Có |
| `seed/moguard-seed.json` | File seed backend đọc khi nạp và khôi phục dữ liệu demo (dữ liệu phái sinh, CC BY-NC-SA 4.0) | Có |
| `scripts/build_seed.py` | Sinh file seed từ BankSim và Data Model 8.2, seed ngẫu nhiên cố định; ngưỡng tính bằng hàm của engine | Có |
| `scripts/run_scenarios.py` | Chạy `/score` cho kịch bản 1–8 trên file seed | Có |
| `scripts/banksim_interruption.py` | Đo `bankSimInterruptionRate` trên khách hàng hợp lệ ngoài persona, gộp vào `engine/evaluation/result.json` | Có |
| `testset/story_sources.jsonl`, `testset/stories_source.jsonl` | 42 vụ lừa đảo có nguồn báo chính thống và 60 câu chuyện có nhãn cho AI xác minh | Có |
| `scripts/check_stories.py` | Kiểm tập câu chuyện theo tiêu chí nghiệm thu | Có |
| `testset/stories.jsonl`, `scripts/build_story_requests.py` | 60 câu chuyện gắn với hồ sơ persona thật, thành request `/verify/analyze` | Có |
| `testset/transactions.jsonl`, `scripts/build_transaction_testset.py` | 150 kịch bản giao dịch có nhãn (75 SCAM theo vụ thật trong `story_sources.jsonl`, 75 LEGIT), chia dev/test cố định | Có |
| `chat-samples/*.png`, `scripts/make_chat_samples.py` | 3 ảnh đoạn chat tự dựng cho kịch bản 3, 4, 7; không dùng ảnh thật (BR-31) | Có |
| `parity/cases.json`, `scripts/parity.py` | Bộ input đối chiếu Mock của backend với engine (Test Plan 6.3) | Có (kết quả chạy thì không) |

## Tái tạo

Tải `bs140513_032310.csv` từ trang gốc vào `data/raw/`, kiểm tra SHA-256 ở trên, rồi chạy từ gốc repo:

```powershell
python -I data/scripts/survey_banksim.py data/raw/bs140513_032310.csv data/raw/banksim_customers.json
engine\.venv\Scripts\python -I data/scripts/build_seed.py
engine\.venv\Scripts\python -I data/scripts/run_scenarios.py
```

`build_seed.py` dừng nếu SHA-256 của file gốc khác giá trị ở trên. Chạy lại luôn ra đúng cùng file seed.

## Cách sinh lịch sử persona

- Dòng mua sắm (`SHOP`) của LAN, KHANG, HOA, BAO, AN và dòng nhập hàng (`SUPPLIER`) của TU lấy từ một khách hàng BankSim mỗi persona: LAN `C1898673978`, KHANG `C2056015074`, HOA `C947315968`, BAO `C1761368684`, AN `C718589253`, TU `C115986226`.
- Lấy mẫu con đều theo thứ tự để còn đúng số lần ở Data Model 8.2 (giữ nhịp, khoảng cách tương đối, tỉ lệ lặp lại). Bỏ dòng số tiền bằng 0.
- Số tiền VND = (số tiền / trung vị của khách hàng gốc) × trung vị neo của dòng đó, làm tròn nghìn đồng.
- Merchant xếp theo số lần xuất hiện, ánh xạ sang tài khoản `SHOP` hoặc `SUPPLIER` trong danh bạ. Tài khoản `SHOP` dùng chung giữa các persona.
- Các dòng còn lại (tiền vào, tiền nhà, điện nước, chuyển ví giữa persona, nhập hàng của THU, bạn bè) phủ thêm theo Data Model 8.2. Mỗi persona có một dòng `INCOME` "So du dau ky" ở mốc 180 ngày để số dư không âm và cuối kỳ ≥ 200.000.000đ.
- THU không có dòng mua sắm trong Data Model 8.2 nên khách hàng `C137986193` đã khảo sát không được dùng.
- Thời điểm giao dịch là số ngày lùi từ lúc nạp cộng tối đa 2 giờ, nên lịch sử giữ giờ trong ngày gần với lúc nạp.

## Ý nghĩa các cột (đã xác minh)

Theo bài báo gốc (Lopez-Rojas & Axelsson, EMSS 2014, [bản PDF](https://www.msc-les.org/proceedings/emss/2014/EMSS2014_144.pdf)):

- `amount`: **euro** ("All prices given are in euro", mục 4 và mục 7).
- `step`: mỗi bước là một ngày giao dịch; 180 bước khoảng 6 tháng.
- `age` (Bảng 2): `0` ≤ 18, `1` 19–25, `2` 26–35, `3` 36–45, `4` 46–55, `5` 56–65, `6` > 65, `U` không rõ.
- `gender` (Bảng 3): `F` nữ, `M` nam, `E` doanh nghiệp (enterprise), `U` không rõ.

## Quy đổi tiền

- **File seed:** mỗi dòng chi tiêu lấy từ BankSim được đưa về trung vị neo của dòng đó ở Data Model 8.2 (tỉ lệ so với trung vị của khách hàng gốc), để khớp mức tiền của persona Việt Nam.
- **Tỉ lệ làm phiền trên BankSim:** một tỷ giá chính thức cho mọi khách hàng, Vietcombank EUR/VND cập nhật lúc 16:23 ngày 01/12/2026, lấy trung bình giá mua chuyển khoản (27.905,20) và giá bán (29.083,15) = 28.494,175 đồng mỗi euro, làm tròn nghìn đồng. Chỉ tính khách hàng cá nhân (bỏ `E`) từ 19 tuổi trở lên (bỏ mã `0`, BR-29).
