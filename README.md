# Construction Project Management System

Hệ thống quản lý dự án thi công xây dựng bằng ASP.NET Core MVC .NET 10, Entity Framework Core,
SQL Server và ASP.NET Core Identity.

## Trạng thái

Giai đoạn hiện tại: **Giai đoạn 2 — Tạo khung dự án và tài liệu thiết kế**.

Dự án mới được tạo độc lập tại `D:\MYPROJECT\ConstructionProjectManagement`. Phạm vi triển khai
chỉ gồm 12 nghiệp vụ và 6 quy trình được mô tả trong Rule.md.

## Chạy dự án

```powershell
dotnet restore
dotnet build
dotnet run
```

Mặc định sử dụng SQLite với connection string trong `appsettings.json`. Có thể thay đổi connection string theo
môi trường triển khai; không commit thông tin xác thực nhạy cảm.

### Migration TASK-06

Ứng dụng không khởi động nếu migration `AddTask06TrackingExtensions` còn chờ và chưa bật
`CPMS_ALLOW_TASK06_MIGRATION=true`. Trước khi bật, xác nhận connection string, sao lưu database và kiểm tra trên
bản sao: ngày kết thúc kế hoạch không trước ngày bắt đầu, phần trăm trong khoảng 0–100, không có phụ thuộc
tự tham chiếu hoặc trùng cặp. Migration tạo lại một số bảng SQLite và sẽ thất bại nếu dữ liệu vi phạm ràng buộc;
không tự sửa dữ liệu cũ. Sau khi xác minh và được phép triển khai, đặt biến môi trường cho lần khởi động cần
migrate. Không bật biến này cho database chính khi chạy kiểm thử.

### Database giả lập TASK-06

Công cụ `tests\Task06FakeData` chỉ tạo database **mới**, có tên
`ConstructionProjectManagement.Task06FakeTest.db`; nó từ chối ghi đè database hoặc bản sao đã tồn tại.
Công cụ kiểm tra database rỗng, tạo và kiểm tra bản sao `.before-migration.bak`, sau đó mới áp dụng
migration với cờ cho phép. Không dùng công cụ này với database chính.

Tạo một bộ mới trong thư mục chưa sử dụng:

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$fakeDb = 'D:\Task 3\task06-demo-moi\ConstructionProjectManagement.Task06FakeTest.db'
$env:TASK06_FAKE_PASSWORD = 'Demo06Test!' # chỉ dành cho tài khoản giả lập
$env:CPMS_ALLOW_TASK06_MIGRATION = 'true'
$env:CPMS_ALLOW_TASK07_MIGRATION = 'true' # chỉ database giả lập mới, đã sao lưu ở công cụ
try {
    dotnet run --project 'tests\Task06FakeData\Task06FakeData.csproj' -- $fakeDb
    if ($LASTEXITCODE -ne 0) { throw 'Không tạo được database giả lập.' }
}
finally {
    Remove-Item Env:\CPMS_ALLOW_TASK06_MIGRATION, Env:\CPMS_ALLOW_TASK07_MIGRATION, Env:\TASK06_FAKE_PASSWORD -ErrorAction SilentlyContinue
}
```

Sau khi tạo thành công, khởi chạy ứng dụng trỏ tới chính file giả lập. Không bật migration trong lệnh này:

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$env:ConnectionStrings__DefaultConnection = 'Data Source=D:\Task 3\task06-demo-moi\ConstructionProjectManagement.Task06FakeTest.db;Pooling=False'
$env:CPMS_ALLOW_TASK06_MIGRATION = 'false'
$env:CPMS_ALLOW_TASK07_MIGRATION = 'false'
$env:CPMS_SEED_SAMPLE_DATA = 'false'
$env:CPMS_SEED_TASK02_TEST_DATA = 'false'
$env:CPMS_REMOVE_TASK02_TEST_DATA = 'false'
$env:CPMS_SEED_TASK03_TEST_DATA = 'false'
Remove-Item Env:\CPMS_ADMIN_EMAIL, Env:\CPMS_ADMIN_PASSWORD -ErrorAction SilentlyContinue
dotnet run --project 'ConstructionProjectManagement.csproj' --no-launch-profile --urls 'http://127.0.0.1:51867'
```

Truy cập `http://127.0.0.1:51867/Progress`. Công cụ in danh sách tài khoản; mật khẩu là
giá trị `TASK06_FAKE_PASSWORD` đã đặt lúc tạo. Sau khi dừng ứng dụng, xóa biến
`ConnectionStrings__DefaultConnection` khỏi phiên PowerShell trước khi chạy ứng dụng ở môi trường khác.

### Ngày thực tế của công việc

Trang tạo và sửa công việc dùng chung bộ chọn ngày cho ngày bắt đầu/kết thúc thực tế.
Ngày được nhập sẽ được lưu; ngày kết thúc thực tế không được trước ngày bắt đầu thực tế.
Khi để trống, cơ chế tự xác định ngày theo vòng đời công việc vẫn được giữ nguyên.

### TASK-07 — Nhân sự, phòng ban và đội thi công

Nguồn đặc tả duy nhất, kết hợp các quyết định làm rõ đã được người dùng phê duyệt:

- [Nghiệp vụ và tích hợp](../c_t_nghi_p_v_li_n_k_t_h_th_ng_task_07.md).
- [Kiến trúc dữ liệu và kiểm thử](../ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md).
- [Ma trận 8 chức vụ](../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_07.md).

`DepartmentService`, `EmployeeService`, `TeamService` kiểm tra tài khoản đang hoạt động và role thực tế
trong Identity DB ở mọi phương thức công khai; Controller kiểm tra lại để chặn cookie cũ. Không nhận role
do bên gọi tự khai báo. Các tên role thực tế có khoảng trắng (`Project Director`, `Project Manager`, ...).

- Admin/Project Director quản trị HR và đội. Project Manager chỉ xem nhân viên active, không nhận
  SĐT/tài khoản/email kể cả cùng dự án; chỉ quản lý đội của dự án mình làm PM chính, xem nhưng không sửa đội cơ động.
- Site Manager/Supervising Engineer chỉ xem đội của dự án đang là thành viên active, không xem đội cơ động.
  Worker chỉ xem đội đang có tư cách thành viên active; Materials Staff/Client Representative không truy cập HR/đội.
- Không mở rộng endpoint/quyền `ProjectMembers` của TASK-02. Thêm người vào đội dự án đòi hỏi
  `ProjectMember` active sẵn; không tự tạo phân công dự án/vai trò. Dự án lưu trữ/Completed/Cancelled
  chặn mọi thao tác ghi đội trực tiếp, kể cả Admin; nghỉ việc vẫn tự đóng tư cách thành viên ở các dự án này.
- Đội mới chưa có đội trưởng; thêm thành viên rồi mới chọn đội trưởng có nhân viên/tài khoản active.
  Rời rồi gia nhập lại tạo giai đoạn mới. Ngừng hoạt động đội đóng các thành viên, bỏ đội trưởng;
  kích hoạt lại đội/nhân viên không tự khôi phục phân công cũ.
- Ngừng phòng ban không làm nhân viên nghỉ việc; hồ sơ hiện hữu được giữ phòng ban inactive,
  nhưng không được gán mới/chuyển sang phòng ban inactive.
- Nghỉ việc dùng ảnh chụp DB không tracking, đóng phân công dự án/PM và đội trong transaction,
  giữ nguyên TaskAssignment, thiết bị, sự cố, nhật ký; không tự khóa Identity User.
  `HrAuditLogs` lưu thay đổi cũ/mới, người thực hiện và tổng số phân công đã đóng; không đổi `TaskAuditLogs`.

#### An toàn migration TASK-07

Migration mới `20261125074638_Task07HrAndTeamsCompletion` không sửa migration lịch sử.
Khi còn pending, startup dừng nếu chưa cho phép `CPMS_ALLOW_TASK07_MIGRATION=true`; nếu TASK-06
cũng pending thì vẫn phải đáp ứng điều kiện TASK-06 trước. Mặc định không bật các cờ này.

Trước triển khai: dừng ghi ứng dụng, xác nhận đúng connection string, tạo bản sao lưu SQLite nhất quán
(bao gồm dữ liệu đang trong WAL), kiểm tra integrity/FK và thử nâng cấp trên **bản sao độc lập**.
Kiểm tra trùng tên phòng ban/đội cơ động theo Trim + Unicode FormC + ToUpperInvariant,
trùng EmployeeCode sau chuẩn hóa; migration sẽ dừng nguyên transaction nếu trùng, không tự gộp/xóa.
Đồng thời kiểm tra độ dài mã NV 50, chức danh 100, điện thoại 20, tên phòng ban/đội 100,
mô tả 500 và dữ liệu liên kết trước khi phê duyệt; không tự cắt dữ liệu cũ.

Migration giữ nguyên ID/liên kết cũ, seed sáu phòng ban chỉ khi bảng trống.
Ngày `CreatedAt`/`JoinedAt` cũ được gán mốc UTC khi nâng cấp, **không phải ngày lịch sử thật**;
thành viên có nhân viên đã nghỉ được đóng tại cùng mốc đó. Không sửa phân công TASK-02..06 trong migration.
Tên chuẩn hóa có unique index, gồm index riêng cho đội cơ động (`ProjectId IS NULL`);
membership chỉ unique khi active và có check constraint vòng đời.

Chỉ sau backup, kiểm thử bản sao và phê duyệt mới bật cờ TASK-07 cho lần khởi động được kiểm soát,
rồi tắt lại. Không bật cho DB chính khi kiểm thử. Rollback ưu tiên khôi phục bản backup đã kiểm chứng:
`Down` xóa trường/lịch sử HR mới và có thể thất bại khi một người có nhiều giai đoạn trong cùng đội,
do index unique cũ không chấp nhận; không coi rollback migration là phương án bảo toàn dữ liệu.

`ApplicationDbContextFactory` của EF tooling chỉ dùng SQLite in-memory để sinh/kiểm tra mô hình mà không
khởi động ứng dụng hay mở DB chính. Không dùng `dotnet ef database update` mặc định để nâng cấp file DB:
context design-time mặc định không lưu dữ liệu. Luồng áp dụng được kiểm soát là startup với connection
string đã xác nhận và các cờ cho phép ở trên. SQL chuẩn hóa dùng các hàm SQLite được DbContext đăng ký;
không chạy SQL migration trực tiếp bằng SQLite CLI thiếu các hàm này.

#### Kiểm thử

```powershell
dotnet build --no-restore
dotnet test 'tests\ConstructionProjectManagement.Tests\ConstructionProjectManagement.Tests.csproj' --no-restore
dotnet test 'tests\WbsUi.Tests\WbsUi.Tests.csproj' --no-restore
```

Test Service/migration dùng SQLite in-memory; kiểm thử tranh chấp dùng file tạm riêng, tự xóa.
UI dùng Edge/Playwright với file SQLite tạm và connection string riêng, tự dừng server và dọn DB/WAL/SHM
do fixture tạo. Không sử dụng DB chính hoặc xóa file SQLite không thuộc fixture.
Các warning NU1902/NU1903 và CS0618 có sẵn ngoài TASK-07 được giữ nguyên, không đổi package/Contract.

#### Seed TASK-07 liên kết DB hiện hành (chạy thủ công, không tự chạy lúc startup)

`tests\Task07FakeData` có ba lệnh: `backup`, `inspect`, `seed`; luôn yêu cầu đường dẫn tuyệt đối.
`backup` dùng SQLite Backup API trên connection chỉ đọc, kiểm tra integrity và từ chối ghi đè.
`inspect` chỉ đọc và tạo JSON chứa cấu trúc, xung đột chuẩn hóa, tài khoản (không có hash mật khẩu),
dự án và task. Nếu cần bản sao thô DB/WAL/SHM, dừng mọi ứng dụng ghi trước khi sao chép các file
đúng database đang dùng; không trộn WAL/SHM của thời điểm hoặc database khác.
`-shm` là chỉ mục dùng chung có thể được SQLite cập nhật khi đọc. Bản phục hồi chuẩn là snapshot
Backup API đã kiểm chứng; không ghép các sidecar thô vào file snapshot này.

Seed kiểm tra schema đã cập nhật và các đầu mối bắt buộc trước khi tạo dữ liệu. Công cụ không tự
migrate, đổi mật khẩu tài khoản có sẵn, bổ nhiệm lại PM hoặc sửa tiến độ/phân công task cũ.
Bộ mẫu dùng `T05F26-A` và `FAKE-TASK03-P01`, tài khoản fake TASK-03/TASK-05, mã nhân viên `T07-*`
và tên bản ghi `[TASK07] ...`. Chỉ bổ sung `EmployeeId` đúng `UserId` cho membership cũ;
giữ nguyên trạng thái và lịch sử vai trò của các membership này.

Hai dự án `TASK07-COMPLETE`/`TASK07-CANCELLED` được tạo mở, có đội, rồi đóng qua ProjectService.
Không chèn đội trái phép vào dự án cũ đã đóng. Task bàn giao mới được PM tạo ở trạng thái Assigned,
gắn WBS hợp lệ, sau đó cập nhật 10% qua ProgressService; không dùng Admin để vượt quyền gắn WBS.
Nhân viên nghỉ việc được xử lý qua EmployeeService, giữ task/thiết bị mới và lịch sử để kiểm tra bàn giao.
Hai tài khoản ngoại lệ `retired.task07@example.invalid`/`locked.task07@example.invalid` không có mật khẩu:
chỉ là dữ liệu mẫu HR, không dùng đăng nhập; tài khoản thứ hai bị khóa độc lập sau khi tạo hồ sơ.

Ví dụ sau khi đã sao lưu và kiểm tra đầu mối, thay đường dẫn backup/kết quả cho đúng lần chạy:

```powershell
$db = 'D:\Task 3\Task-2-main\Data\Databases\ConstructionProjectManagement.db'
$env:TASK07_BACKUP_PATH = 'D:\Task 3\backups\<ban-backup-da-kiem-tra>.db'
$env:CPMS_SEED_TASK07_DATA = 'true'
try {
    dotnet run --project 'tests\Task07FakeData\Task07FakeData.csproj' -- seed $db 'D:\Task 3\backups\<ket-qua-moi>.json'
    if ($LASTEXITCODE -ne 0) { throw 'Seed thất bại; dừng và kiểm tra, không chạy ứng dụng để ghi thêm.' }
}
finally {
    Remove-Item Env:\TASK07_BACKUP_PATH, Env:\CPMS_SEED_TASK07_DATA -ErrorAction SilentlyContinue
}
```

Trước/sau seed, CLI so sánh fingerprint từng bản ghi gốc với backup và kiểm tra integrity/FK;
chỉ bỏ qua cột `ProjectMembers.EmployeeId` đã được phê duyệt bổ sung. Dấu hoàn tất nằm trong
audit bất biến của phòng ban mẫu. Chạy lại chỉ đọc/báo cáo, không nhân bản và không đặt lại các thay đổi UI.
Nếu seed bị gián đoạn trước dấu hoàn tất, kiểm tra lỗi/dữ liệu và backup trước khi cho chạy lại;
các bước Service đã commit không tự rollback toàn bộ phiên seed.

## Tài liệu

- [Kế hoạch dự án ban đầu](docs/05_Project_Management/Initial_Project_Plan.md)
- [Tài liệu sơ đồ](docs/06_Diagrams/README_Diagrams.md)
- [Rule.md](../BuildManagerMVC/Rule.md)
