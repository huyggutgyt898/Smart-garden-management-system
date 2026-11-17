# SmartFarm · giao diện WinForms

Dự án này là khung giao diện C# WinForms `net10.0-windows` dành cho nhóm phát triển.

## Chạy trên Windows

Cài **.NET 10 SDK** (kèm Windows Desktop Runtime), mở thư mục chứa `SmartFarm.sln` trong Visual Studio hỗ trợ .NET 10 hoặc chạy:

```powershell
dotnet restore
dotnet build SmartFarm.sln
dotnet run --project src/SmartFarm/SmartFarm.csproj
```

Nút **Đăng nhập** hiện chỉ mở chế độ xem trước giao diện, chưa xác thực tài khoản. Thanh điều hướng mở được tám trang; các tab hoạt động. Chưa kết nối Service, Repository, cơ sở dữ liệu, API hoặc IoT. Nút ghi/lưu và điều khiển chưa có nghiệp vụ được vô hiệu hóa để tránh thông báo thành công giả.

Màn hình đăng nhập chia hai vùng: ảnh nông trại giữ đúng tỷ lệ ở bên trái, thẻ nhập tài khoản nằm giữa vùng bên phải. Vùng nhập không dùng thanh cuộn và tự căn lại khi thay đổi kích thước cửa sổ.

## Tài nguyên và các trang

Ba ảnh gốc được đóng gói làm embedded resource trong `src/SmartFarm/Assets/`. `LoginBackground.png` làm nền đăng nhập và ảnh cảnh quan trong tiêu đề các trang; `SmartFarmLogo.png` là logo; `SidebarIcons.png` gồm 8 icon theo thứ tự Dashboard, Khu vườn & ô đất, Thành viên, Cây trồng, Công việc, IoT & Điều khiển, Thống kê, Tài khoản & phân quyền. `UiAssets` tải ảnh và tạo icon có độ phân giải cao cho sidebar. Ảnh vẫn dùng được khi chạy từ thư mục khác.

`SmartFarm.ico` được tạo từ logo SmartFarm đính kèm, gồm các kích thước 16–256 px. Project dùng icon này cho file thực thi; cả cửa sổ đăng nhập lẫn Dashboard cũng đặt icon này cho thanh tiêu đề và taskbar.

`MainDashboardForm` dùng `Sidebar` để điều hướng. `ViewLayout` tạo header cảnh quan, bố cục có thể cuộn, thẻ, bảng rỗng, biểu mẫu và tab. Các trang đã bỏ bản ghi, chỉ số, trạng thái và đồ thị minh họa. Để nối dữ liệu thật, bắt đầu tại các lớp trong `Dashboard/Views/` và `Features/*/Views/`, giữ dịch vụ và repository riêng khỏi phần trình bày.

## Trạng thái kiểm tra

Đã kiểm tra tĩnh các tham chiếu trang, tài nguyên ảnh, cấu trúc mã và việc loại bỏ bản ghi minh họa. Môi trường tạo bản ZIP **không có .NET SDK hoặc Windows Forms runtime** nên chưa chạy được `dotnet restore`, `dotnet build`, Visual Studio Designer hay kiểm tra trực quan trên Windows. Trước khi nhóm sử dụng, chạy các lệnh bên trên và kiểm tra từng trang, từng tab ở 1366×768, 1600×900, 1920×1080 với mức hiển thị 100%, 125%, 150%; phản hồi nếu còn trường hợp chữ hoặc control bị cắt.
