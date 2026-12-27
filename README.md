# PinyinTelex

Bộ gõ **tiếng Việt** (Telex, kiểu UniKey) và **pinyin có dấu thanh** cho Windows. Gõ `tieesng Vieetj` ra tiếng Việt, gõ `ni3hao3` ra nǐhǎo.

## Tải về

Tải `PinyinTelex.exe` ở mục [Releases](../../releases/latest) rồi mở lên, không cần cài đặt.

Cách gõ, các chế độ và cách xử lý sự cố: xem [hướng dẫn sử dụng](src/Instruction.md). Trong app, bấm chuột phải vào biểu tượng cạnh đồng hồ và chọn **Hướng dẫn sử dụng**.

## Tự build

Cần Windows và [.NET SDK](https://dotnet.microsoft.com/download).

1. Clone repo này về máy.
2. Thoát PinyinTelex nếu đang chạy.
3. Chạy `build.cmd` trong thư mục repo.

`build.cmd` chạy test trước. Test đúng hết thì `PinyinTelex.exe` được tạo ngay trong thư mục repo.

## Cấu trúc mã nguồn

| Đường dẫn | Nội dung |
|---|---|
| `src/Engine` | Xử lý phím, không phụ thuộc Windows |
| `src/KeyboardHook.cs` | Bắt và gửi phím |
| `src/InputMethod.cs` | Đọc trạng thái Anh/Trung của Sogou |
| `src/Program.cs` | Khay hệ thống |
| `src/PanelForm.cs` | Bảng điều khiển |
| `src/HelpForm.cs` | Cửa sổ hướng dẫn |
| `src/Instruction.md` | Nội dung hướng dẫn, được nhúng vào app khi build |
| `tests/telex_golden.txt` | Kết quả lấy từ engine UniKey gốc (ibus-unikey, Simple Telex) |
| `tests/pinyin_cases.txt` | Các ca pinyin và xung đột |

## Sửa hướng dẫn

Sửa `src/Instruction.md` rồi build lại để app hiện nội dung mới. Bảng có cột Gõ và Ra, đứng sau một trong các dấu dưới đây, được chạy thử tự động khi build:

| Dấu | Chế độ chạy thử |
|---|---|
| `<!-- V -->` | Tiếng Việt |
| `<!-- M -->` | Việt + Pinyin |
| `<!-- P -->` | Chỉ Pinyin |

## Giấy phép

Phát hành theo [giấy phép MIT](LICENSE): bạn được thoải mái dùng, sửa và chia sẻ lại. Nếu thấy hữu ích, cho mình xin một sao ⭐ trên GitHub nhé!
