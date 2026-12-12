# Hệ thống Quản lý Sinh viên (Student Information Management System - SIMS)

Dự án này là hệ thống quản lý sinh viên được xây dựng dựa trên kiến trúc **Clean Architecture** sử dụng ASP.NET Core MVC 8, Entity Framework Core và SQL Server.

## 🛠 Yêu cầu hệ thống (Prerequisites)
Để có thể chạy được mã nguồn này trên máy tính cá nhân, bạn cần cài đặt các phần mềm sau:
1. **.NET 8 SDK**: Bắt buộc phải có để biên dịch mã nguồn C# (Tải tại [dotnet.microsoft.com](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)).
2. **SQL Server**: Phiên bản SQL Server Developer/Express Edition. Hoặc dùng LocalDB.
3. **Visual Studio 2022** (Khuyên dùng) hoặc **Visual Studio Code**.

---

## 🚀 Hướng dẫn Cài đặt & Chạy dự án (Setup Guide)

### Bước 1: Cấu hình chuỗi kết nối Database (Connection String)
Khi copy dự án sang máy mới, môi trường SQL Server của mỗi người sẽ khác nhau. Bạn cần mở file cấu hình để sửa lại:
1. Mở file `SIMS.Web/appsettings.json`.
2. Tìm đến phần `"ConnectionStrings": { "DefaultConnection": "..." }`.
3. Thay đổi thông tin đăng nhập SQL Server cho khớp với máy của bạn.
   - *Ví dụ:* Nếu dùng tài khoản sa: `Server=.;Database=SIMSDb;User Id=sa;Password=Mật_khẩu_của_bạn;TrustServerCertificate=True;`
   - *Ví dụ:* Nếu dùng Windows Authentication (LocalDB): `Server=(localdb)\\mssqllocaldb;Database=SIMSDb;Trusted_Connection=True;MultipleActiveResultSets=true`

### Bước 2: Build & Chạy dự án (Tạo Database tự động)
Hệ thống được lập trình sẵn tính năng **Tự động tạo Database & Sinh dữ liệu mẫu (Auto Migration & Seeding)** mỗi khi khởi động. Do đó, bạn không cần phải gõ lệnh `update-database` thủ công!

**Cách chạy bằng Visual Studio 2022:**
1. Mở file `Project_SIMS.sln`.
2. Click chuột phải vào project **SIMS.Web** trong Solution Explorer -> Chọn **Set as Startup Project**.
3. Bấm nút **Start (mũi tên xanh - Phím F5)** để chạy.
4. Ở lần chạy đầu tiên, màn hình console có thể sẽ load hơi chậm (mất khoảng 5-10 giây) để hệ thống tự động tạo các bảng và chèn 10 bộ dữ liệu mẫu vào SQL Server.

**Cách chạy bằng Terminal/CMD:**
```bash
cd SIMS.Web
dotnet build
dotnet run
```
Sau đó mở trình duyệt và truy cập vào `http://localhost:5187` (hoặc cổng mà console thông báo).

---

## 🔑 Thông tin các Tài khoản mẫu (Test Accounts)

Sau khi hệ thống khởi chạy thành công, database `SIMSDb` đã có sẵn dữ liệu. Dưới đây là các tài khoản mặc định để bạn test các phân hệ chức năng:

| Vai trò (Role) | Email Đăng nhập | Mật khẩu | Chức năng chính |
| :--- | :--- | :--- | :--- |
| **Administrator** | `admin@sims.com` | `Admin@123` | Quản lý User, Sinh viên, Khóa học (CRUD) |
| **Faculty (Giảng viên)** | `faculty@sims.com` | `Faculty@123` | Xem lớp phụ trách, Nhập điểm sinh viên |
| **Student (Sinh viên)** | `student@sims.com` | `Student@123` | Student Portal, Đăng ký môn, Xem điểm (CPA) |

*(Ngoài ra còn có các tài khoản sinh viên khác như `se11111@sims.com`, `ba55555@sims.com`,... với chung mật khẩu `Student@123` để bạn test).*

---

## 📂 Cấu trúc mã nguồn (Clean Architecture)
Khi làm việc với dự án, bạn cần hiểu cấu trúc thư mục để sửa code đúng chỗ:
- **`SIMS.Domain`**: Chứa các Models/Entities lõi (Sinh viên, Lớp học, Điểm...) và các Interfaces. Không phụ thuộc vào thư viện ngoài.
- **`SIMS.Application`**: Chứa các DTOs (Data Transfer Objects) và Services (Business Logic) như `StudentService`, `FacultyService`.
- **`SIMS.Infrastructure`**: (Nếu có) Chứa các cấu hình gửi Email, kết nối hệ thống ngoài.
- **`SIMS.Persistence`**: Chứa `ApplicationDbContext`, cấu hình Entity Framework (Migrations) và cụ thể hóa Repository Pattern (GenericRepository, UnitOfWork).
- **`SIMS.Web`**: Là UI layer (ASP.NET Core MVC), chứa Controllers, Views (Razor), wwwroot (css, js) và cấu hình Program.cs.


## Lớp học phần

- **Admin → Lớp học phần**: tạo lớp theo môn và học kỳ, chọn giảng viên, đặt sĩ số (1–1000), mở/đóng đăng ký; xem danh sách và điểm.
- **Sinh viên → Đăng ký môn học**: chọn lớp, xem sĩ số và giảng viên. Chỉ đăng ký khi lớp mở, học kỳ hoạt động và còn chỗ; một môn chỉ có một lớp trong mỗi học kỳ.
- **Giảng viên → Lớp phụ trách & Điểm**: danh sách và điểm tách riêng từng lớp. Giảng viên chỉ xem/sửa lớp được phân công; Admin xem được tất cả.
- Không xóa lớp đã có sinh viên; có thể đóng đăng ký. Không giảm sĩ số dưới số sinh viên hiện tại. Không hủy đăng ký khi đã có điểm hoặc lớp đã đóng/học kỳ không hoạt động.
- Môn học và học kỳ của lớp không đổi sau khi tạo. Để đổi, tạo lớp khác. Phân công giảng viên trên lớp độc lập với trường giảng viên cũ của môn học.

### Cập nhật database

Dừng phiên web cũ rồi chạy lại bằng Visual Studio hoặc `dotnet run --project SIMS.Web --launch-profile http`. Cơ chế migration khi khởi động sẽ áp dụng `AddCourseSections`.
Migration tạo lớp `LEGACY-...` cho mỗi cặp môn/học kỳ đã có đăng ký, giữ nguyên ID đăng ký, ngày đăng ký và điểm; Admin có thể đổi mã lớp cho dễ đọc. Nếu dữ liệu cũ có đăng ký trùng hoặc hơn 1000 sinh viên cho một cặp môn/học kỳ, migration dừng để dữ liệu được kiểm tra, không tự xóa/gộp điểm.
Các môn chưa có đăng ký cũ cần được Admin tạo lớp trước khi sinh viên đăng ký. Dữ liệu mẫu trên database mới có sẵn lớp; khởi động lại không tự đăng ký lại lớp mà sinh viên đã hủy.

### Kiểm thử lớp học phần (Windows + SQL Server LocalDB)

`dotnet test SIMS.Tests --filter Category=LocalDBIntegration` tạo database `SIMS_SectionTests_<GUID>` riêng và xóa sau kiểm thử. Bao gồm migration giữ dữ liệu, đăng ký đồng thời, giới hạn sĩ số, trùng môn, quyền nhập điểm và hủy lớp.

Script `scripts/Test-CourseSectionsHttp.ps1` chỉ dùng với web QA và database riêng; script tạo lớp và lưu điểm mẫu, không chạy trên database sử dụng thật. Ví dụ trong một terminal riêng:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=SIMS_SectionsUi_QA;Trusted_Connection=True;TrustServerCertificate=True'
dotnet run --project SIMS.Web --no-launch-profile --urls http://localhost:5198
```

Sau đó chạy script ở terminal khác. Chưa bao gồm điểm danh hoặc quản lý đợt đăng ký theo ngày.


## Thời khóa biểu

- Menu **Thời khóa biểu** hiển thị lịch tuần: Admin xem toàn trường, giảng viên xem lớp được phân công, sinh viên chỉ xem lớp đã đăng ký. Có tuần trước/sau, tuần hiện tại và chọn ngày; dùng giờ Việt Nam (UTC+7).
- Admin vào **Lớp học phần → Xếp lịch** để thêm nhiều buổi mỗi tuần, chọn thứ, giờ bắt đầu/kết thúc và phòng. Tối đa 20 buổi/lớp; lịch lặp trong ngày bắt đầu/kết thúc của học kỳ.
- Chặn trùng phòng, giảng viên, giờ của cùng lớp và lịch sinh viên khi đăng ký hoặc thay đổi lịch lớp đã có sinh viên. Hai buổi nối tiếp nhau (ví dụ 08:00–10:00 và 10:00–12:00) được phép. Kiểm tra cả các học kỳ có khoảng ngày chồng nhau.
- Đóng đăng ký không xóa lịch giảng dạy. Lớp chưa xếp lịch vẫn giữ nguyên đăng ký cũ và được đánh dấu để Admin bổ sung. Không tự tạo lịch giả cho dữ liệu cũ.
- Khởi động lại web để áp dụng migration AddSectionTimetable. Migration chỉ bổ sung bảng lịch, không thay đổi điểm/đăng ký hiện có.
- Lịch này là lịch lặp tuần; chưa có ngoại lệ nghỉ lễ, buổi học bù hoặc chuyển lịch riêng từng ngày.
- Kiểm thử: dotnet test SIMS.Tests. Các kiểm thử tích hợp cần Windows/LocalDB và dùng database tạm riêng. Script scripts/Test-TimetableHttp.ps1 chỉ chạy với web QA tại localhost:5199 và database riêng, vì script lưu lịch mẫu cho PRN211-01.

## APDP design patterns update

See [Docs/APDP_Patterns_Update.md](Docs/APDP_Patterns_Update.md) for the implemented Factory Method, Decorator, Strategy, CSV export, refined class diagram, and build/test instructions. Build and test verification on Windows is required.
