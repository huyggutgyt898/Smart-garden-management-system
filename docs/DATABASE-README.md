# database

Thư mục chứa script tham khảo cho cơ sở dữ liệu SmartFarm (PostgreSQL trên Supabase).

- Ứng dụng kết nối trực tiếp bằng Npgsql; **không** tự tạo/sửa/xóa schema khi chạy.
- Đăng nhập dùng bảng `public."NguoiDung"`. Xem `Scripts/03_AuthUserExamples.sql` để biết cách tạo hash mật khẩu và tài khoản.
- Cấu hình kết nối: biến môi trường `SMARTFARM_DB_CONNECTION` (xem `CHANGELOG-AUTH.md`).
