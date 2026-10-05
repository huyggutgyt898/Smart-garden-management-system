# Quy ước UI SmartFarm

- Màu và font dùng chung nằm trong `UI/Theme/AppColors.cs` và `AppFonts.cs`.
- `ViewLayout.Page` tạo header, vùng cuộn và hàng nội dung cho mỗi trang. Để tránh che tiêu đề, không đặt nội dung lên trên hàng header hoặc ép chiều rộng form theo số cố định.
- `ViewLayout.Grid` chỉ định nghĩa cột; dữ liệu sẽ được lấy từ service khi nhóm triển khai. Trạng thái trống của bảng, biểu đồ và metric không chứa chỉ số giả.
- `ViewLayout.PendingAction` được vô hiệu hóa cho đến khi chức năng ghi/lưu thật sẵn sàng. Chuyển sang nút có handler và kiểm tra lỗi sau khi nối nghiệp vụ.
- `UiAssets` đọc 3 ảnh được nhúng trong assembly. Không dùng đường dẫn tuyệt đối tới máy phát triển.
- Đánh giá bố cục trên Windows ở nhiều kích thước cửa sổ và DPI; các cột dài có thể cuộn ngang thay vì che nội dung.
