# SmartFarm · giao diện WinForms

Dự án này là khung giao diện C# WinForms `net10.0-windows` dành cho nhóm phát triển.

## Chạy trên Windows

Cài **.NET 10 SDK** (kèm Windows Desktop Runtime), mở thư mục chứa `SmartFarm.sln` trong Visual Studio hỗ trợ .NET 10 hoặc chạy:

```powershell
dotnet restore
dotnet build SmartFarm.sln
dotnet run --project src/SmartFarm/SmartFarm.csproj
```

Nút **Đăng nhập** hiện chỉ mở chế độ xem trước giao diện, chưa xác thực tài khoản. Thanh điều hướng mở được tám trang; các tab hoạt động. Chưa kết nối Service, Repository, cơ sở dữ liệu, API hoặc IoT. Trang **Thiết bị & cảm biến** dùng số liệu minh họa; công tắc, lịch đèn và cấu hình còi chỉ đổi trạng thái trong giao diện, không gửi lệnh tới phần cứng. Tab **Thiết kế bố cục** cho phép sắp xếp các control WinForms thật trên canvas, chỉnh tên/vị trí/kích thước và lưu bố cục cục bộ tại `%LOCALAPPDATA%\SmartFarm\iot-layout.json`. Các nút ghi/lưu nghiệp vụ khác được vô hiệu hóa để tránh thông báo thành công giả.

Màn hình đăng nhập chia hai vùng: ảnh nông trại giữ đúng tỷ lệ ở bên trái, thẻ nhập tài khoản nằm giữa vùng bên phải. Vùng nhập không dùng thanh cuộn và tự căn lại khi thay đổi kích thước cửa sổ.

## Tài nguyên và các trang

Ba ảnh gốc được đóng gói làm embedded resource trong `src/SmartFarm/Assets/`. `LoginBackground.png` làm nền đăng nhập và ảnh cảnh quan trong tiêu đề các trang; `SmartFarmLogo.png` là logo; `SidebarIcons.png` gồm 8 icon theo thứ tự Dashboard, Khu vườn & ô đất, Thành viên, Cây trồng, Công việc, IoT & Điều khiển, Thống kê, Tài khoản & phân quyền. `UiAssets` tải ảnh và tạo icon có độ phân giải cao cho sidebar. Ảnh vẫn dùng được khi chạy từ thư mục khác.

`SmartFarm.ico` được tạo từ logo SmartFarm đính kèm, gồm các kích thước 16–256 px. Project dùng icon này cho file thực thi; cả cửa sổ đăng nhập lẫn Dashboard cũng đặt icon này cho thanh tiêu đề và taskbar.

`MainDashboardForm` dùng `Sidebar` để điều hướng. `ViewLayout` tạo header cảnh quan, bố cục có thể cuộn, thẻ, bảng rỗng, biểu mẫu và tab. Ngoại lệ là trang IoT có dữ liệu và biểu đồ minh họa để xem trước bố cục; không dùng các giá trị này như dữ liệu vận hành. Để nối dữ liệu thật, bắt đầu tại các lớp trong `Dashboard/Views/` và `Features/*/Views/`, giữ dịch vụ và repository riêng khỏi phần trình bày.

## Trạng thái kiểm tra

Đã chạy `dotnet build src/SmartFarm/SmartFarm.csproj --no-restore` thành công; còn một cảnh báo nullable tại `UI/Controls/AppDataGridView.cs`. Ứng dụng mở được tới màn hình đăng nhập. Chưa kiểm tra trực quan dashboard sau đăng nhập; trước khi nhóm sử dụng, kiểm tra từng trang ở 1366×768, 1600×900, 1920×1080 với mức hiển thị 100%, 125%, 150%; phản hồi nếu còn trường hợp chữ hoặc control bị cắt.
