# SmartFarm · giao diện WinForms

Dự án này là khung giao diện C# WinForms `net10.0-windows` dành cho nhóm phát triển.

## Chạy trên Windows

Cài **.NET 10 SDK** (kèm Windows Desktop Runtime), mở thư mục chứa `SmartFarm.sln` trong Visual Studio hỗ trợ .NET 10 hoặc chạy:

```powershell
dotnet restore
dotnet build SmartFarm.sln
dotnet run --project src/SmartFarm/SmartFarm.csproj
```

Trang **Tổng quan** tải dữ liệu thật từ Supabase. Admin chỉ xem nhà kính được gán trong `nguoi_dung.ma_nha_kinh`; Kỹ thuật viên chỉ xem nhà kính được gán cho tài khoản đó. Trang hiển thị mùa vụ/cây trồng, doanh thu mùa vụ ước tính, cảnh báo chưa xử lý, số đo mới nhất của bốn loại cảm biến và tối đa ba công việc Kỹ thuật viên đang làm/sắp tới. Biểu đồ cảm biến dùng số đo thật theo từng khung giờ trong 24 giờ; giờ thiếu dữ liệu được để trống, không nội suy hoặc tạo số mẫu, và khi chưa đủ điểm sẽ hiện trạng thái thiếu dữ liệu. CSDL công việc chỉ có ngày giao và hạn hoàn thành, chưa có giờ bắt đầu/kết thúc ca. Khi lưu số đo vượt ngưỡng cảm biến, ứng dụng ghi cảnh báo nghiêm trọng vào `canh_bao` trong cùng giao dịch; mỗi cảm biến chỉ có một cảnh báo chưa xử lý tại một thời điểm. Doanh thu ước tính được tính từ sản lượng thu hoạch nhân giá bán trung bình của mùa vụ; hệ thống chưa lưu giao dịch bán hàng. Dự báo ba ngày bắt đầu từ ngày mai dùng Open-Meteo, lấy vị trí từ `nha_kinh.vi_tri` và chỉ gửi các thành phần địa phương ở mức khái quát để tìm tọa độ. Tên địa danh được so khớp sau khi chuẩn hóa dấu, khoảng trắng và tiền tố hành chính phổ biến; giao diện hiển thị địa danh do dịch vụ geocoding xác nhận. Các trang nghiệp vụ khác chưa được kết nối đầy đủ. Trang **Thiết bị & cảm biến** vẫn dùng số liệu minh họa; công tắc, lịch đèn và cấu hình còi chỉ đổi trạng thái trong giao diện, không gửi lệnh tới phần cứng. Tab **Thiết kế bố cục** cho phép sắp xếp các control WinForms thật trên canvas, chỉnh tên/vị trí/kích thước và lưu bố cục cục bộ tại `%LOCALAPPDATA%\SmartFarm\iot-layout.json`. Các nút ghi/lưu nghiệp vụ khác được vô hiệu hóa để tránh thông báo thành công giả.

Màn hình đăng nhập chia hai vùng: ảnh nông trại giữ đúng tỷ lệ ở bên trái, thẻ nhập tài khoản nằm giữa vùng bên phải. Vùng nhập không dùng thanh cuộn và tự căn lại khi thay đổi kích thước cửa sổ.

## Tài nguyên và các trang

Ba ảnh gốc được đóng gói làm embedded resource trong `src/SmartFarm/Assets/`. `LoginBackground.png` làm nền đăng nhập và ảnh cảnh quan trong tiêu đề các trang; `SmartFarmLogo.png` là logo; `SidebarIcons.png` gồm 8 icon theo thứ tự Dashboard, Khu vườn & ô đất, Thành viên, Cây trồng, Công việc, IoT & Điều khiển, Thống kê, Tài khoản & phân quyền. `UiAssets` tải ảnh và tạo icon có độ phân giải cao cho sidebar. Ảnh vẫn dùng được khi chạy từ thư mục khác.

`SmartFarm.ico` được tạo từ logo SmartFarm đính kèm, gồm các kích thước 16–256 px. Project dùng icon này cho file thực thi; cả cửa sổ đăng nhập lẫn Dashboard cũng đặt icon này cho thanh tiêu đề và taskbar.

`MainDashboardForm` dùng `Sidebar` để điều hướng. `ViewLayout` tạo header cảnh quan, bố cục có thể cuộn, thẻ, bảng rỗng, biểu mẫu và tab. Ngoại lệ là trang IoT có dữ liệu và biểu đồ minh họa để xem trước bố cục; không dùng các giá trị này như dữ liệu vận hành. Để nối dữ liệu thật, bắt đầu tại các lớp trong `Dashboard/Views/` và `Features/*/Views/`, giữ dịch vụ và repository riêng khỏi phần trình bày.

## Trạng thái kiểm tra

Đã chạy `dotnet build src/SmartFarm/SmartFarm.csproj --no-restore` thành công; còn một cảnh báo nullable tại `UI/Controls/AppDataGridView.cs`. Bố cục Tổng quan đã được xem trong cửa sổ preview tạm với dữ liệu mẫu đại diện; chưa kiểm tra qua đăng nhập hoặc kết nối Supabase. Trước khi nhóm sử dụng, kiểm tra từng trang ở 1366×768, 1600×900, 1920×1080 với mức hiển thị 100%, 125%, 150%; phản hồi nếu còn trường hợp chữ hoặc control bị cắt.
