# CHANGELOG – Đăng nhập & Phân quyền

> **Lưu ý build:** môi trường tạo bản này không có .NET SDK/mạng nên **chưa chạy `dotnet build`**.
> Code đã được rà soát thủ công (cân bằng ngoặc, using, kiểu, nullable). Hãy mở `SmartFarm.sln` → Restore → Build; nếu có lỗi biên dịch, gửi lại nội dung lỗi để sửa.

## ⚠️ Bảo mật – làm ngay
Bản cũ từng hard-code thông tin xác thực Supabase và SMTP. Các giá trị này đã nằm trong Git history → hãy **đổi database password trên Supabase** và **thu hồi/đổi SMTP app password**; chỉ cấu hình thông tin mới qua biến môi trường, không commit vào Git.

## File đã sửa
- `Program.cs` – vẫn chạy `LoginForm`; giải phóng pool DB khi thoát.
- `Core/Common/AppSession.cs`, `PasswordHasher.cs`, `Result.cs` – trước đây là class rỗng, nay đã triển khai.
- `Core/Enums/RoleEnum.cs` – chỉ `Admin = 1`, `Technician = 2` (giá trị 0 cố ý để trống: dữ liệu chưa có vai trò không thể thành Admin).
- `Data/DbConnection.cs` – bỏ password hard-code; đọc `SMARTFARM_DB_CONNECTION`, dùng `NpgsqlDataSource`.
- `Data/Database/DatabaseInitializer.cs` – chỉ kiểm tra kết nối, không MessageBox, không đụng schema.
- `Data/Repositories/UserRepository.cs`, `Features/Auth/Models/User.cs`, `Features/Auth/Services/AuthService.cs`.
- `Features/Auth/Forms/LoginForm.cs` (+ `LoginForm.Designer.cs`: chỉ thay dòng "Bản xem trước giao diện / Chưa xác thực tài khoản" bằng nhãn trạng thái `lblStatus`, cùng vị trí, layout không đổi).
- `Features/Auth/Forms/ChangePasswordDialog.cs` – đổi mật khẩu thật.
- `Features/Auth/Views/AccountsView.cs`, `MembersView.cs` – bỏ vai trò "Nhân viên"; chỉ Admin tạo được view.
- `Dashboard/Forms/MainDashboardForm.cs` – chặn route theo quyền, hiển thị họ tên/vai trò, đăng xuất, đổi mật khẩu.
- `UI/Controls/Sidebar.cs` – lọc menu theo quyền; chân sidebar có tên, vai trò, nút *Đổi mật khẩu* / *Đăng xuất*.
- `.gitignore`, `database/README.md`.

## File đã thêm
- `Core/Common/AuthorizationService.cs` – ma trận quyền Admin/Technician, `CanAccess(route)`, `Demand()`, `GetGreenhouseScope()`.
- `Core/Common/AppRoutes.cs` – hằng số route dùng chung (đổi nhãn menu chỉ cần sửa một chỗ).
- `Core/Enums/RoleMapper.cs`, `Core/Common/InvalidRoleException.cs`.
- `Data/DatabaseConfigurationException.cs`.
- `tools/HashPassword/` – công cụ sinh hash mật khẩu (không nằm trong `.sln`).
- `database/Scripts/03_AuthUserExamples.sql` – SQL mẫu (chỉ tham khảo).

## Đăng nhập hoạt động thế nào
`LoginForm` → validate (rỗng thì không gọi DB) → `AuthService.LoginAsync` → `UserRepository.FindByUsernameAsync` (SQL tham số hóa, `vai_tro::text`) → tài khoản khóa? → `PasswordHasher.VerifyPassword` (chạy ở thread pool, không đơ UI) → role hợp lệ? → Technician phải có `ma_nha_kinh` → `AppSession.SignIn` (không giữ hash trong RAM) → `MainDashboardForm`.
- Sai username hoặc sai mật khẩu: cùng một thông báo *"Tên đăng nhập hoặc mật khẩu không chính xác."* (username không tồn tại vẫn tốn thời gian băm tương đương).
- Role lạ trong DB, hoặc hash sai định dạng: **từ chối**, không bao giờ mặc định Admin, không so sánh plaintext.
- Lỗi DB/timeout/thiếu cấu hình: thông báo tiếng Việt thân thiện, log kỹ thuật qua `Debug.WriteLine`, không lộ connection string.
- Đăng xuất: xác nhận → `AppSession.SignOut()` → đóng Dashboard → quay lại LoginForm (xóa ô nhập).

## Cấu hình kết nối Supabase
Host, port, database và username của dự án hiện nằm trong `Data/DbConnection.cs`. Lấy database password trong Supabase Dashboard, rồi đặt thành biến môi trường `SMARTFARM_DB_PASSWORD`. Ứng dụng sẽ ghép password với các thông tin kết nối đó. Không lưu password trong mã nguồn.

Nếu muốn cấu hình connection string đầy đủ từ Supabase Dashboard → **Connect** → **Session pooler**, đặt biến `SMARTFARM_DB_CONNECTION` theo định dạng Npgsql dưới đây (không dán URI `postgresql://...` trực tiếp); biến này được ưu tiên hơn `SMARTFARM_DB_PASSWORD`:
```
Host=<POOLER-HOST>;Port=5432;Database=postgres;Username=<USERNAME>;Password=<DATABASE-PASSWORD>;SSL Mode=Require
```
Đặt biến trong môi trường User của Windows hoặc cấu hình chạy riêng trên máy, sau đó khởi động lại ứng dụng/Visual Studio. Không đưa password hoặc connection string vào SQL script, mã nguồn hoặc tệp cấu hình được commit.

## Định dạng hash mật khẩu (cột `MatKhauHash`)
`PBKDF2$<iterations>$<salt-base64>$<hash-base64>` – PBKDF2-HMAC-SHA256, 600.000 vòng, salt 16 byte, hash 32 byte; so sánh bằng `CryptographicOperations.FixedTimeEquals`. Khi xác thực, số vòng đọc từ chuỗi đã lưu (chấp nhận 10.000–10.000.000).

Hash cũ không đúng định dạng (plaintext, MD5, bcrypt…) sẽ **không đăng nhập được** – cần đặt lại mật khẩu:
```
dotnet run --project tools/HashPassword
```
rồi `UPDATE public.nguoi_dung SET mat_khau_hash = '<hash>' WHERE ten_dang_nhap = '<user>';`
(Không có .NET tại máy chạy script? Dùng Python, cùng định dạng:)
```
python -c "import os,base64,hashlib,getpass;p=getpass.getpass().encode();s=os.urandom(16);print('PBKDF2$600000$%s$%s'%(base64.b64encode(s).decode(),base64.b64encode(hashlib.pbkdf2_hmac('sha256',p,s,600000,32)).decode()))"
```

## Phân quyền Admin / Kỹ thuật viên
Hai lớp: (1) **Sidebar** chỉ hiện menu được phép; (2) **`MainDashboardForm.Navigate`** gọi `AuthorizationService.CanAccess(route, user)` trước khi tạo View (route lạ cũng bị từ chối), và `AccountsView`/`MembersView` tự `Demand()` quyền trong constructor.

| Route | Admin | Kỹ thuật viên |
|---|:-:|:-:|
| Dashboard, Nhà kính, Cây trồng, Công việc, IoT, Thống kê | ✔ | ✔ |
| Thành viên, Tài khoản & phân quyền | ✔ | ✘ |

Ma trận quyền chi tiết (enum `Permission`: giao/duyệt việc, CRUD nhà kính/cây/thiết bị/cảm biến, ngưỡng, xóa dữ liệu quan trọng, báo cáo toàn hệ thống… chỉ Admin) nằm tập trung trong `AuthorizationService`. Các module sau dùng:
- `AuthorizationService.HasPermission(Permission.X)` / `Demand(Permission.X)`
- `AuthorizationService.GetGreenhouseScope()` → `(IsUnrestricted, GreenhouseId)` lấy từ session, dùng trong SQL: `WHERE @isAdmin OR "NhaKinhID" = @greenhouseId` (KTV không tự truyền được nhà kính khác).
- `AppSession.CurrentGreenhouseId`, `AppSession.IsAdmin/IsTechnician`.

## Chưa triển khai / lưu ý
- Lọc dữ liệu theo nhà kính mới có **nền móng** (`GetGreenhouseScope`, `CanAccessGreenhouse`); các Repository khác vẫn là placeholder nên chưa có query để lọc.
- `AccountsView`/`MembersView` vẫn là giao diện tĩnh (nút bị vô hiệu); CRUD tài khoản, khóa/mở khóa, phân quyền qua UI chưa làm.
- `ProfileView` chưa có màn hình riêng; họ tên/vai trò hiển thị ở chân sidebar và tiêu đề cửa sổ.
- Sidebar vẫn ghi "Khu vườn & ô đất" (đổi tại `AppRoutes.Greenhouses` + tiêu đề `GardenView` khi bỏ module ô đất).
- Không giới hạn số lần đăng nhập sai (rate-limit/lockout) – cần thêm ở phía server/DB nếu muốn.
- Thứ tự kiểm tra theo đặc tả: tài khoản khóa được báo trước khi kiểm tra mật khẩu (tiết lộ trạng thái khóa của username tồn tại). Muốn kín hơn, đảo lại ở `AuthService.LoginAsync`.
- Package `Supabase` 8.2.0 trong `.csproj` hiện không được dùng (app kết nối bằng Npgsql); có thể gỡ.
