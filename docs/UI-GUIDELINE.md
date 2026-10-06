# Quy ước UI SmartFarm

- `UI/Helpers/NavigationHelper.cs` định nghĩa 10 mục menu, nhãn, icon và trang đích. `Core/Common/AppRoutes.cs` chỉ chứa khóa ổn định; không dùng nhãn tiếng Việt để điều hướng.
- `AuthorizationService` giữ ma trận quyền hiện có. Sidebar lọc menu bằng `CanAccess`; MainDashboardForm và NavigationHelper kiểm tra quyền trước khi mở trang. View kiểm tra permission trong constructor.
- `MainDashboardForm` quản lý vùng nội dung và giữ mỗi trang đã mở tới khi form đóng. Không đặt SQL hoặc nghiệp vụ vào sidebar.
- `UI/Controls/FeaturePage.cs` tạo tiêu đề, tab và trạng thái đang phát triển. Dùng chung khung này cho các module chưa nối nghiệp vụ. Không đặt số liệu giả và không báo lưu thành công khi chưa có service.
- `ViewLayout` tiếp tục cung cấp bảng, card và các nút chờ. `PendingAction` phải vô hiệu hóa tới khi thao tác nghiệp vụ thật sẵn sàng.
- Sidebar chỉ cuộn vùng menu; logo và tài khoản nằm ngoài vùng cuộn. Kích thước menu, icon và padding phải phù hợp DPI.
- Theme, nút dùng chung và tài nguyên Login giữ nguyên. Khi thay đổi chúng, kiểm tra tất cả nơi sử dụng.
- Trang Nhân viên gồm thông tin nhân viên và tab Tài khoản & phân quyền. Hồ sơ của người đang đăng nhập thuộc Tài khoản cá nhân.
- Garden là module Nhà kính; Planting là module Mùa vụ. Giữ tên thư mục hiện tại. Không thêm ô đất hoặc điều khiển tưới vào UI khi schema chưa hỗ trợ.
- Dữ liệu nhà kính khi triển khai backend phải lọc bằng phạm vi từ phiên đăng nhập. Kỹ thuật viên chưa được phân công không được mặc định truy cập toàn hệ thống.
- Nhật ký nhận ảnh thực tế tùy chọn. Doanh thu/lợi nhuận tính từ sản lượng và giá trung bình phải ghi là ước tính.
- Kiểm tra bố cục, cuộn menu, nhãn dài và chuyển trang trên Windows với DPI 100%, 125%, 150% trước khi phát hành.
