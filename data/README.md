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

## Tái tạo

Tải `bs140513_032310.csv` từ trang gốc vào `data/raw/`, kiểm tra SHA-256 ở trên, rồi chạy từ gốc repo:

```powershell
python -I data/scripts/survey_banksim.py data/raw/bs140513_032310.csv data/raw/banksim_customers.json
```

## Giả định chưa xác minh

- File không ghi nghĩa của mã `age` (`0`–`6`, `U`). Việc chọn khách hàng nguồn giả định mã tăng dần theo nhóm tuổi (`1` ≈ 19–25, `2` ≈ 26–35, `3` ≈ 36–45, `4` ≈ 46–55, `5` ≈ 56–65). **Chưa xác minh.**
- File không ghi đơn vị tiền. Engine chỉ dùng tỉ lệ so với trung vị nên đơn vị không ảnh hưởng.
