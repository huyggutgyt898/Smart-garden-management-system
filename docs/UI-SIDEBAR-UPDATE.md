# Cập nhật UI và sidebar SmartFarm

## Kết quả

Giữ dự án WinForms `net10.0-windows`, thư mục hiện tại và các package hiện có. Sidebar được tổ chức thành 10 mục, dùng nhãn tiếng Việt và khóa route ổn định. Menu cao 46 đơn vị, icon 22, sidebar rộng 252; vùng menu cuộn riêng, khu vực tài khoản ở cuối.

Các trang được mở một lần và giữ trong Dashboard để không mất tab khi chuyển qua lại. Nhãn trên sidebar, tiêu đề thanh trên và tiêu đề cửa sổ lấy từ cùng định nghĩa menu. ProfileView sẵn có được nối vào Tài khoản cá nhân; đổi mật khẩu và đăng xuất giữ luồng cũ.

## Sidebar và quyền truy cập

| Mục | Khóa | Admin | Kỹ thuật viên |
| --- | --- | --- | --- |
| Tổng quan | overview | Có | Có, phạm vi được giao |
| Nhà kính | greenhouses | Có | Nhà kính được giao; thông báo nếu chưa được phân công |
| Nhân viên | members | Có | Ẩn và bị từ chối tại điểm điều hướng |
| Cây trồng | plants | Có | Xem danh mục |
| Mùa vụ | seasons | Có | Phạm vi được giao |
| Công việc | tasks | Có, gồm tab phê duyệt | Việc của tôi và báo cáo kết quả |
| Thiết bị & cảm biến | iot | Có | Phạm vi được giao |
| Trợ lý AI | ai | Có | Có, lịch sử cá nhân |
| Báo cáo & thống kê | reports | Có | Phạm vi được giao |
| Tài khoản cá nhân | profile | Hồ sơ của mình | Hồ sơ của mình |

`AppRoutes.Accounts` được giữ như bí danh của `Members`. Quản lý tài khoản nằm trong tab của Nhân viên, không có mục menu quản trị trùng.

Những phạm vi dữ liệu nêu trên là yêu cầu chung cho backend; riêng trang **Tổng quan** lọc theo `nguoi_dung.ma_nha_kinh` và tài khoản đang đăng nhập cho cả Admin lẫn Kỹ thuật viên. Các trang nghiệp vụ còn lại vẫn chưa kết nối đầy đủ. Kiểm tra quyền điều hướng không thay thế bộ lọc dữ liệu ở repository.

## Trạng thái chức năng

- **Có mã nghiệp vụ hiện tại được giữ lại:** Login, đăng xuất, hiển thị hồ sơ từ AppSession và dialog đổi mật khẩu. Chưa thực hiện đăng nhập hoặc đổi mật khẩu với database trong đợt kiểm tra này.
- **Tổng quan:** tải mùa vụ/cây trồng, doanh thu ước tính, cảnh báo chưa xử lý, số đo mới nhất của bốn loại cảm biến và tối đa ba công việc Kỹ thuật viên đang làm/sắp tới từ Supabase. Biểu đồ xu hướng lấy số đo thật mới nhất trong từng giờ của 24 giờ qua; khoảng không có phép đo được giữ trống, không nội suy, và thiếu dữ liệu sẽ có trạng thái riêng. Khi số đo vượt ngưỡng, ứng dụng ghi cảnh báo nghiêm trọng vào `canh_bao` trong cùng giao dịch với số đo, tối đa một cảnh báo chưa xử lý cho mỗi cảm biến. Dự báo ba ngày từ ngày mai dùng Open-Meteo và lấy vị trí từ `nha_kinh.vi_tri`; tên địa danh được chuẩn hóa để khớp khác biệt dấu, khoảng trắng và tiền tố hành chính, đồng thời hiển thị địa danh được geocoder xác nhận. Bảng `cong_viec` chỉ có ngày giao/hạn hoàn thành, không có giờ bắt đầu/kết thúc ca nên UI không tự tạo giờ ca.
- **Khung UI đang phát triển:** Nhà kính, Nhân viên/quản lý tài khoản, Cây trồng, Mùa vụ, Công việc, Thiết bị & cảm biến, Trợ lý AI, Báo cáo & thống kê. Có tab, tiêu đề và bảng trống phù hợp schema; các nút ghi/lưu/gửi chưa có backend bị vô hiệu hóa.
- **Đồ thị Tổng quan:** `SimpleLineChart` hỗ trợ các điểm thiếu dữ liệu và chế độ sparkline không lưới, không marker trung gian; các tùy chọn mới không đổi mặc định biểu đồ IoT hiện có.
- **Schema mới đã được phản ánh trên UI:** kết quả và thời gian hoàn thành công việc, người/thời gian duyệt, đơn vị sản lượng. Không thêm migration hoặc thay đổi model/database.
- **Nhóm chức năng đúng schema:** Mùa vụ chứa thông tin mùa vụ, nhật ký, thu hoạch, chi phí; IoT chứa Thiết bị, Cảm biến, Dữ liệu đo, Cảnh báo. Các khung ô đất, tưới tự động và điều khiển thiết bị cũ được bỏ khỏi các trang đang điều hướng.
- Ảnh nhật ký là tùy chọn. Báo cáo hiệu quả dùng nhãn doanh thu/lợi nhuận ước tính. Không thêm trường xử lý cảnh báo ngoài schema.

## Luồng điều hướng

Sidebar phát khóa route. MainDashboardForm kiểm tra phiên và quyền, rồi yêu cầu NavigationHelper tạo trang nếu chưa được mở. NavigationHelper kiểm tra quyền thêm một lần; các view kiểm tra permission trước khi xây dựng nội dung. Khi mở được trang, Dashboard mới cập nhật highlight và tiêu đề. Các trang trước được ẩn và giữ lại tới khi Dashboard đóng.

## File đã thay đổi

Mọi đường dẫn dưới đây tính từ thư mục chứa SmartFarm.sln.

| File | Mục đích |
| --- | --- |
| src/SmartFarm/Core/Common/AppRoutes.cs | Khóa route ổn định, thêm mùa vụ, AI và profile |
| src/SmartFarm/Core/Common/AuthorizationService.cs | Bổ sung ánh xạ route; giữ nguyên ma trận permission và logic phạm vi nhà kính |
| src/SmartFarm/UI/Helpers/NavigationHelper.cs | Định nghĩa 10 mục, factory và kiểm tra quyền |
| src/SmartFarm/UI/Controls/Sidebar.cs | Menu gọn, icon nhỏ, cuộn riêng và footer tài khoản |
| src/SmartFarm/Dashboard/Forms/MainDashboardForm.cs | Điều hướng, giữ các trang đã mở, cập nhật tiêu đề |
| src/SmartFarm/Dashboard/Forms/MainDashboardForm.Designer.cs | Bố cục sidebar, thanh trên và vùng nội dung |
| src/SmartFarm/Dashboard/Views/OverviewView.cs | Khung tổng quan đúng nhóm chức năng |
| src/SmartFarm/Dashboard/Services/DashboardService.cs | Tải dữ liệu tổng quan và dự báo thời tiết |
| src/SmartFarm/Dashboard/Repositories/DashboardRepository.cs | Truy vấn tổng quan theo phạm vi nhà kính được phân công |
| src/SmartFarm/Dashboard/Services/WeatherForecastService.cs | Geocoding địa phương và dự báo Open-Meteo |
| src/SmartFarm/Data/Repositories/SensorDataRepository.cs | Lưu số đo và cảnh báo ngưỡng trong cùng giao dịch |
| src/SmartFarm/Dashboard/Models/DashboardSummary.cs | Mô hình dữ liệu tổng quan |
| src/SmartFarm/Dashboard/Views/StatisticsView.cs | Khung báo cáo, ghi rõ giá trị ước tính |
| src/SmartFarm/Features/Garden/Views/GardenView.cs | Nhà kính thay cho khu vực/ô đất |
| src/SmartFarm/Features/Plants/Views/PlantsView.cs | Danh mục cây theo schema |
| src/SmartFarm/Features/Planting/Views/PlantingView.cs | Khung mùa vụ và các tab liên quan |
| src/SmartFarm/Features/Tasks/Views/TasksView.cs | Thực hiện, báo cáo và phê duyệt theo quyền |
| src/SmartFarm/Features/IoT/Views/IoTDashboardView.cs | Bốn tab thiết bị, cảm biến, dữ liệu, cảnh báo |
| src/SmartFarm/Features/Auth/Views/MembersView.cs | Trang Nhân viên và quản lý tài khoản |
| src/SmartFarm/Features/Auth/Views/AccountsView.cs | Tab tài khoản/phân quyền được nhúng |
| src/SmartFarm/Features/Auth/Forms/ProfileView.cs | Kiểm tra quyền khi mở trực tiếp profile |
| src/SmartFarm/Features/Auth/Forms/Profileview.designer.cs | Khung Tài khoản cá nhân; giữ tên control và handler |
| docs/UI-GUIDELINE.md | Quy ước tổ chức UI cập nhật |

## File mới

| File | Mục đích |
| --- | --- |
| src/SmartFarm/UI/Controls/FeaturePage.cs | Khung trang/tab/trạng thái đang phát triển dùng chung |
| src/SmartFarm/UI/Controls/SidebarIcons.cs | Tái sử dụng icon cũ và vẽ icon mùa vụ/AI |
| src/SmartFarm/Features/AI/Views/AiAssistantView.cs | Khung trợ lý AI |
| tests/NavigationChecks/NavigationChecks.csproj | Kiểm tra quyền không phụ thuộc UI hoặc database |
| tests/NavigationChecks/Program.cs | 73 kiểm tra quyền, phạm vi và phiên |
| docs/UI-SIDEBAR-UPDATE.md | Tài liệu thay đổi và kết quả kiểm tra |

## Kiểm tra thực tế

- Build bản gốc và bản chỉnh đều thành công. Bản chỉnh: **0 lỗi, 1 cảnh báo CS8602 có sẵn** trong `AppDataGridView.cs`. Không phát sinh cảnh báo mới.
- Lệnh đã chạy trong môi trường Linux có .NET 10 SDK: `dotnet build SmartFarm.sln -p:EnableWindowsTargeting=true --nologo -v:minimal`.
- Đã chạy `dotnet run --project tests/NavigationChecks/NavigationChecks.csproj`: **PASS: 73 authorization/session checks**.
- Kiểm tra gồm 10 route cho Admin/Kỹ thuật viên, người dùng vô hiệu hóa, chưa đăng nhập, vai trò không hợp lệ, route không đăng ký, nhà kính khác, chưa được phân công, Demand, SignOut và loại hash mật khẩu khỏi phiên.
- Đối chiếu từng byte: LoginForm, AuthService, ChangePasswordDialog, AppSession, PasswordHasher, UserRepository, cấu hình kết nối, package/project, Program và tài nguyên/theme Login giữ nguyên. Phần Auth UI được sửa chỉ gồm MembersView, AccountsView và ProfileView.
- Đã đối chiếu đủ 10 định nghĩa menu, các view có kiểm tra quyền và khung đang dùng không còn nhãn ô đất/điều khiển tưới.
- Đã xem bố cục Tổng quan trong cửa sổ preview tạm ở 1040×650 với dữ liệu mẫu đại diện, gồm cảnh báo vượt ngưỡng và cảm biến thiếu lịch sử. Chưa kiểm tra qua đăng nhập/Supabase hoặc ở nhiều DPI; build và kiểm tra quyền không thay thế kiểm tra UI trên dữ liệu thật.

## Chạy dự án trên Windows

1. Giải nén, mở `SmartFarm.sln` bằng Visual Studio hoặc mở thư mục chứa solution bằng VS Code.
2. Dùng .NET 10 SDK và cấu hình kết nối hiện có của dự án.
3. Từ thư mục solution, chạy `dotnet build SmartFarm.sln`, rồi `dotnet run --project src/SmartFarm/SmartFarm.csproj`.
4. Kiểm tra Login/đăng xuất, 10 mục với Admin và 9 mục với Kỹ thuật viên, đổi mật khẩu, cửa sổ thường/phóng to, cuộn menu khi cửa sổ thấp và DPI 100/125/150%.

Gói chứa mã nguồn và tài nguyên cần thiết. Các thư mục build, file cấu hình cá nhân của IDE và .NET SDK dùng để kiểm tra không được đưa vào gói.
