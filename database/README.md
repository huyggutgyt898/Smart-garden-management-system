# database

Thư mục chứa script tham khảo cho cơ sở dữ liệu SmartFarm (PostgreSQL trên Supabase).

- Ứng dụng kết nối trực tiếp bằng Npgsql; **không** tự tạo/sửa/xóa schema khi chạy.
- Đăng nhập và đăng ký dùng `public.nguoi_dung`, theo các cột trong CSDL: `ma_nguoi_dung`, `ten_dang_nhap`, `mat_khau_hash`, `ma_nha_kinh`, `ho_va_ten`, `email`, `vai_tro`, `so_dien_thoai`, `trang_thai`.
- Mật khẩu mới được băm bằng PBKDF2; đăng nhập cũng xác minh hash BCrypt. Tài khoản cũ lưu mật khẩu dạng rõ được nâng cấp sang PBKDF2 ngay sau lần đăng nhập thành công.
- Ứng dụng chỉ chấp nhận hai giá trị `vai_tro`: `admin` và `ktv`. Các vai trò khác bị từ chối khi đăng nhập.
- Ứng dụng ánh xạ các cột cần cho xác thực sang model C# `User`; `so_dien_thoai` hiện không dùng trong luồng xác thực.
- Nếu đang khởi tạo database mới, mở **SQL Editor** trong đúng dự án Supabase và chạy `Scripts/01_CreateTables.sql`. Script chỉ tạo bảng tài khoản và các chỉ mục duy nhất.
- Nếu database đã có bảng `nguoi_dung` với các cột cũ `mat_khau_ma_hoa` hoặc `ho_ten`, chạy `Scripts/05_AlignNguoiDungColumns.sql` trong Supabase SQL Editor để đổi tên theo đặc tả (`mat_khau_hash`, `ho_va_ten`) mà không xóa dữ liệu.
- Để tài khoản kỹ thuật viên được đăng ký trước khi phân công nhà kính, chạy `Scripts/04_AllowUnassignedTechnicians.sql` một lần trên database hiện tại. Tài khoản chưa có `ma_nha_kinh` vẫn không đăng nhập được; ứng dụng yêu cầu quản trị viên phân công nhà kính trước.
- Xem `Scripts/03_AuthUserExamples.sql` để biết cách tạo hash mật khẩu và tài khoản.
- Script SQL chỉ tạo/cập nhật cấu trúc dữ liệu; **không chứa và không cấu hình** thông tin kết nối.
- Host, port, database và username của dự án được cấu hình trong `DbConnection.cs`. Đặt database password lấy từ Supabase vào biến môi trường `SMARTFARM_DB_PASSWORD`; hoặc đặt toàn bộ connection string trong `SMARTFARM_DB_CONNECTION` để ghi đè cấu hình. Không commit password vào mã nguồn. Xem `CHANGELOG-AUTH.md` để biết thêm chi tiết.
