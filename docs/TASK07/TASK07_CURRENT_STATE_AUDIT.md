# BÁO CÁO RÀ SOÁT TASK-07 — NHÂN SỰ VÀ ĐỘI THI CÔNG

- **Dự án:** ConstructionProjectManagement.
- **Ngày tổng hợp:** 25/11/2026.
- **Phương pháp:** Phân tích tĩnh mã nguồn, cấu hình, migration và tài liệu.
- **Phạm vi:** Khảo sát hiện trạng; không triển khai hoặc tự động sửa lỗi.
- **Nguồn:** Báo cáo kiểm toán TASK-07 đã trình bày trong cuộc hội thoại.

> **Kết luận chính:** TASK-07 đã có nền tảng quản lý hồ sơ nhân viên, phòng ban và đội thi công, nhưng chưa đủ cơ sở để nghiệm thu toàn bộ module. Còn lỗi xử lý dữ liệu/xử lý lỗi, thiếu quản trị danh mục phòng ban và thiếu kiểm thử trực tiếp cho nhân sự, đội thi công, phân quyền tám chức vụ.

## Cam kết và giới hạn

- Trong giai đoạn audit: không sửa/tạo/xóa file; không build, test, chạy ứng dụng, migration hoặc seed; không mở hay thay đổi database.
- File báo cáo này được tạo sau audit theo yêu cầu riêng của người dùng. Không thay đổi mã nguồn, cấu hình hay database.
- Không tác động các file SQLite cũ chưa rõ chủ sở hữu.
- Giữ nguyên các thay đổi có sẵn từ lượt sửa ngày thực tế của TASK-05/TASK-06.
- Các số liệu kiểm kê dưới đây mô tả thời điểm audit, **trước khi tạo file báo cáo này**.
- Kết luận tĩnh không thay thế kiểm thử runtime hoặc nghiệm thu nghiệp vụ.

---

# PHẦN I — TỔNG QUAN

## 1. Phạm vi và số liệu

| Hạng mục | Kết quả |
|---|---:|
| File được kiểm kê trong repository | **410** |
| Tài liệu Markdown ở cấp workspace được rà soát bổ sung | **21** |
| Tổng file được kiểm kê | **431** |
| File văn bản thuộc các định dạng được tìm kiếm nội dung | **392** |
| File xác định liên quan bằng nội dung/tham chiếu | **141** |
| Nhóm A — Mã nguồn/giao diện trực tiếp TASK-07 | **16** |
| Nhóm B — Thành phần dùng chung | **28** |
| Nhóm C — Tích hợp TASK khác | **46** |
| Nhóm D — Tài liệu và sơ đồ | **43** |
| Nhóm E — Migration/metadata SQL Server lịch sử | **8** |

Nếu tính cả đặc tả nghiệp vụ trực tiếp: **17 file trực tiếp**, **124 file hỗ trợ/gián tiếp/lịch sử**.

### Cách hiểu số liệu

- “Kiểm kê” không đồng nghĩa đọc kỹ toàn bộ nội dung từng file.
- Các file nghiệp vụ cốt lõi được đọc trực tiếp; tài liệu lớn và metadata sinh tự động được đọc phần liên quan.
- **141 là số file đã xác nhận liên quan**, không khẳng định là giới hạn tuyệt đối: hai PDF tải lên chưa được phân tích nội dung, được liệt kê cuối phần II.
- Không tìm thấy solution file; ứng dụng chính được tổ chức theo project.
- Nội dung tìm kiếm không chỉ giới hạn tên TASK-07 mà bao gồm Employee, ConstructionTeam, TeamMember, nhân sự, nhân công, đội thi công, chấm công, timesheet và payroll.

## 2. Nhóm chức năng phát hiện

1. Hồ sơ nhân viên liên kết Identity.
2. Gắn nhân viên với phòng ban.
3. Đánh dấu nhân viên ngừng hoạt động/nghỉ việc.
4. Danh sách và tạo đội thi công.
5. Thêm nhân viên vào đội.
6. Phân công nhân sự vào dự án, vai trò dự án và lịch sử — chủ yếu trong TASK-02.
7. Phân công công việc cho tài khoản người dùng — TASK-05/TASK-06.
8. Tích hợp gián tiếp với tài liệu, hợp đồng, thiết bị, nhật ký và chất lượng.

**Chưa thấy triển khai:** quản lý công trường độc lập, kỹ năng/chứng chỉ, chấm công, timesheet, bảng lương, lịch sử thành viên đội và phân công cả đội cho công việc.

Đây là kết quả khảo sát, **không mặc định các chức năng chưa có đều thuộc phạm vi phải bổ sung**.

---

# PHẦN II — DANH MỤC FILE

Đường dẫn hiển thị tương đối với thư mục project, trừ bốn tài liệu workspace có tiền tố `../`. Liên kết được đặt tương đối với vị trí file báo cáo này.

## Quy ước

- **Dùng:** có tham chiếu/luồng sử dụng trong mã nguồn hiện tại; chưa xác nhận runtime.
- **TK:** tài liệu tham khảo; không dùng thay bằng chứng hiện trạng.
- **LS:** lịch sử, không biên dịch trong ứng dụng SQLite hiện tại.
- Đuôi `.cs` được phân loại cụ thể theo Controller, Service, Entity, Interface, ViewModel, Migration hoặc Metadata.
- Một số tài liệu nhóm D đồng thời có dấu hiệu lỗi thời/xung đột; không đếm lại trong tổng số file.

## A. File trực tiếp TASK-07 — 16 file

| File / loại | Vai trò thực tế, nghiệp vụ và phụ thuộc | Trạng thái |
|---|---|---|
| [Controllers/EmployeesController.cs](../../Controllers/EmployeesController.cs) — Controller | Danh sách, tạo, sửa nhân viên; phụ thuộc EmployeeService, DbContext, EmployeeViewModels và Views Employees | Dùng |
| [Controllers/TeamsController.cs](../../Controllers/TeamsController.cs) — Controller | Danh sách/tạo đội/thêm thành viên; xử lý trực tiếp qua DbContext | Dùng |
| [Services/EmployeeService.cs](../../Services/EmployeeService.cs) — Service | Lưu hồ sơ, chống trùng, xử lý nghỉ việc và kết thúc phân công dự án | Dùng |
| [Services/Interfaces/IEmployeeService.cs](../../Services/Interfaces/IEmployeeService.cs) — Interface | Hợp đồng đọc/lưu nhân viên và đọc phòng ban | Dùng |
| [Models/Employee.cs](../../Models/Employee.cs) — Entity | Hồ sơ nhân viên; FK Identity và phòng ban | Dùng |
| [Models/Department.cs](../../Models/Department.cs) — Entity | Danh mục phòng ban; liên kết nhiều nhân viên | Dùng một phần |
| [Models/ConstructionTeam.cs](../../Models/ConstructionTeam.cs) — Entity | Tên/mô tả đội và collection thành viên | Dùng |
| [Models/TeamMember.cs](../../Models/TeamMember.cs) — Entity nối | Quan hệ đội–nhân viên | Dùng |
| [ViewModels/EmployeeViewModels.cs](../../ViewModels/EmployeeViewModels.cs) — ViewModel | Dữ liệu danh sách và form hồ sơ | Dùng |
| [ViewModels/TeamViewModels.cs](../../ViewModels/TeamViewModels.cs) — ViewModel | Form tạo đội và thêm thành viên | Dùng |
| [Views/Employees/Index.cshtml](../../Views/Employees/Index.cshtml) — Razor | Danh sách hồ sơ, thông tin Identity/phòng ban | Dùng |
| [Views/Employees/Create.cshtml](../../Views/Employees/Create.cshtml) — Razor | Trang tạo; gọi partial form | Dùng |
| [Views/Employees/Edit.cshtml](../../Views/Employees/Edit.cshtml) — Razor | Trang sửa; gọi partial form | Dùng |
| [Views/Employees/_EmployeeForm.cshtml](../../Views/Employees/_EmployeeForm.cshtml) — Partial | Chọn tài khoản/phòng ban, nhập hồ sơ và trạng thái | Dùng |
| [Views/Teams/Index.cshtml](../../Views/Teams/Index.cshtml) — Razor | Liệt kê đội/thành viên; form thêm nhân viên | Dùng |
| [Views/Teams/Create.cshtml](../../Views/Teams/Create.cshtml) — Razor | Form tạo đội | Dùng |

**Không tìm thấy TeamService, DepartmentController, repository/validator/policy riêng cho TASK-07.**

## B. Thành phần dùng chung — 28 file

Các file dưới đây liên quan **gián tiếp**, trừ những phần cấu hình entity TASK-07 bên trong DbContext/migration.

| File / loại | Vai trò và phụ thuộc | Trạng thái |
|---|---|---|
| [AGENTS.md](../../AGENTS.md) — Hướng dẫn | Quy ước kiến trúc và thực hiện công việc | TK |
| [README.md](../../README.md) — Hướng dẫn | Chạy ứng dụng, SQLite và bảo vệ migration | TK |
| [ConstructionProjectManagement.csproj](../../ConstructionProjectManagement.csproj) — Project | Framework/package; loại bộ migration SQL Server khỏi compile | Dùng |
| [Program.cs](../../Program.cs) — Startup | Đăng ký SQLite, Identity, EmployeeService và initializer | Dùng |
| [appsettings.json](../../appsettings.json) — Cấu hình | Connection string SQLite mặc định | Dùng |
| [appsettings.Development.json](../../appsettings.Development.json) — Cấu hình | Logging Development; không định nghĩa nghiệp vụ nhân sự | Dùng |
| [Data/ApplicationDbContext.cs](../../Data/ApplicationDbContext.cs) — DbContext | DbSet, FK, unique index và quan hệ nhân sự/dự án | Dùng |
| [Data/DbInitializer.cs](../../Data/DbInitializer.cs) — Initializer | Migration guard, khởi tạo Identity/dữ liệu hệ thống | Dùng |
| [Models/ApplicationUser.cs](../../Models/ApplicationUser.cs) — Identity entity | Danh tính, tên, tổ chức, trạng thái đăng nhập | Dùng |
| [Models/RoleNames.cs](../../Models/RoleNames.cs) — Constants | Danh mục tám Identity role | Dùng |
| [Views/Shared/_Layout.cshtml](../../Views/Shared/_Layout.cshtml) — Layout | Điều kiện hiện menu nhân sự/đội theo role | Dùng |
| [Views/Shared/_LoginPartial.cshtml](../../Views/Shared/_LoginPartial.cshtml) — Partial | Hiển thị phiên đăng nhập, không quản lý Employee | Dùng |
| [Views/Shared/_ValidationScriptsPartial.cshtml](../../Views/Shared/_ValidationScriptsPartial.cshtml) — Partial | Nạp thư viện client validation | Dùng chung |
| [Views/_ViewImports.cshtml](../../Views/_ViewImports.cshtml) — Razor config | MVC Tag Helpers | Dùng |
| [Views/_ViewStart.cshtml](../../Views/_ViewStart.cshtml) — Razor config | Chọn layout chung | Dùng |
| [wwwroot/js/site.js](../../wwwroot/js/site.js) — JavaScript | Không có xử lý TASK-07 riêng được tìm thấy | File chung |
| [wwwroot/css/site.css](../../wwwroot/css/site.css) — CSS | Định dạng giao diện chung | Dùng |
| [Migrations/20261111092125_InitialSqlite.cs](../../Migrations/20261111092125_InitialSqlite.cs) — Migration | Tạo bốn bảng nhân sự/đội và các unique index ban đầu | Chuỗi SQLite |
| [Migrations/20261111092125_InitialSqlite.Designer.cs](../../Migrations/20261111092125_InitialSqlite.Designer.cs) — Metadata | Target model của baseline, chứa mô hình TASK-07 | Chuỗi SQLite |
| [Migrations/20261114073018_Task02Phase1ProjectMemberAssignments.cs](../../Migrations/20261114073018_Task02Phase1ProjectMemberAssignments.cs) — Migration | Liên kết Employee–ProjectMember, role/history, backfill và trigger | Chuỗi SQLite |
| [Migrations/20261114073018_Task02Phase1ProjectMemberAssignments.Designer.cs](../../Migrations/20261114073018_Task02Phase1ProjectMemberAssignments.Designer.cs) — Metadata | Mô hình sau tích hợp nhân sự dự án | Chuỗi SQLite |
| [Migrations/20261121073229_Task03ContractsAndDocuments.Designer.cs](../../Migrations/20261121073229_Task03ContractsAndDocuments.Designer.cs) — Metadata | Lưu model nhân sự trong target model tổng thể | Chuỗi SQLite |
| [Migrations/20261121073840_Task03ModelSync.Designer.cs](../../Migrations/20261121073840_Task03ModelSync.Designer.cs) — Metadata | Không tự chứng minh migration sửa nghiệp vụ nhân sự | Chuỗi SQLite |
| [Migrations/20261121075104_Task03VerificationSync.Designer.cs](../../Migrations/20261121075104_Task03VerificationSync.Designer.cs) — Metadata | Target model chứa quan hệ nhân sự | Chuỗi SQLite |
| [Migrations/20261121150000_Task03DocumentManagementCompletion.Designer.cs](../../Migrations/20261121150000_Task03DocumentManagementCompletion.Designer.cs) — Metadata | Target model tiếp tục chứa nhân sự | Chuỗi SQLite |
| [Migrations/20261122070416_Task04WbsLifecycle.Designer.cs](../../Migrations/20261122070416_Task04WbsLifecycle.Designer.cs) — Metadata | Target model WBS và các entity dùng chung | Chuỗi SQLite |
| [Migrations/20261124063831_AddTask06TrackingExtensions.Designer.cs](../../Migrations/20261124063831_AddTask06TrackingExtensions.Designer.cs) — Metadata | Target model TASK-06 có các entity nhân sự dùng chung | Chuỗi SQLite |
| [Migrations/ApplicationDbContextModelSnapshot.cs](../../Migrations/ApplicationDbContextModelSnapshot.cs) — Snapshot | Mô hình EF SQLite hiện tại trong source | Dùng cho EF tooling |

**Không xác minh migration nào đã áp dụng trên database hiện tại.**

## C. File thuộc TASK khác có quan hệ nghiệp vụ — 46 file

Toàn bộ nhóm này liên quan **gián tiếp** và đang có luồng sử dụng trong source, ngoại trừ test/seeder chỉ dùng khi được gọi.

### Controller và seed — 10 file

| File / loại | Vai trò và điểm phụ thuộc TASK-07 |
|---|---|
| [Controllers/AccountController.cs](../../Controllers/AccountController.cs) — Controller | Quản trị tài khoản/role/khóa đăng nhập; tách biệt hồ sơ Employee |
| [Controllers/ProjectMembersController.cs](../../Controllers/ProjectMembersController.cs) — Controller | Chọn Employee, phân vai trò dự án, kết thúc tham gia |
| [Controllers/ProjectsController.cs](../../Controllers/ProjectsController.cs) — Controller | Chọn PM từ Employee, kết nối ProjectService |
| [Controllers/TasksController.cs](../../Controllers/TasksController.cs) — Controller | Danh sách người thực hiện từ Identity và phạm vi dự án |
| [Controllers/ProgressController.cs](../../Controllers/ProgressController.cs) — Controller | Tiến độ theo người dùng/phân công, qua TaskAccess |
| [Controllers/DocumentsController.cs](../../Controllers/DocumentsController.cs) — Controller | Scope tài liệu qua membership đang hoạt động |
| [Controllers/EquipmentController.cs](../../Controllers/EquipmentController.cs) — Controller | Bàn giao thiết bị cho Identity user |
| [Controllers/ConstructionLogsController.cs](../../Controllers/ConstructionLogsController.cs) — Controller | Nhật ký chứa mô tả nhân lực |
| [Controllers/QualityController.cs](../../Controllers/QualityController.cs) — Controller | Người xử lý sự cố/kiểm tra từ người dùng dự án |
| [Data/Task02TestDataSeeder.cs](../../Data/Task02TestDataSeeder.cs) — Seeder | Seed Employee/phòng ban/phân công dự án; chỉ chạy khi bật điều kiện tương ứng |

### Entity/enum — 12 file

| File / loại | Vai trò và quan hệ |
|---|---|
| [Models/Project.cs](../../Models/Project.cs) — Entity | PM chính, thành viên, trạng thái dự án |
| [Models/ProjectStatus.cs](../../Models/ProjectStatus.cs) — Enum | Sáu trạng thái dự án thực tế |
| [Models/ProjectMember.cs](../../Models/ProjectMember.cs) — Entity | Nối Project–User, tùy chọn Employee cho dữ liệu legacy |
| [Models/ProjectRole.cs](../../Models/ProjectRole.cs) — Entity | Catalog vai trò dự án và giới hạn phân công |
| [Models/ProjectRoleCode.cs](../../Models/ProjectRoleCode.cs) — Constants | Mã vai trò dự án, không phải tám Identity role |
| [Models/ProjectMemberRoleAssignment.cs](../../Models/ProjectMemberRoleAssignment.cs) — Entity | Lịch sử hiệu lực vai trò thành viên |
| [Models/ProjectManagerHistory.cs](../../Models/ProjectManagerHistory.cs) — Entity | Lịch sử PM chính |
| [Models/Task.cs](../../Models/Task.cs) — Entity | Công việc nhận phân công, không liên kết trực tiếp Team |
| [Models/TaskAssignment.cs](../../Models/TaskAssignment.cs) — Entity nối | Task–User và thời điểm phân công |
| [Models/EquipmentAssignment.cs](../../Models/EquipmentAssignment.cs) — Entity | Người nhận thiết bị qua UserId |
| [Models/ConstructionLog.cs](../../Models/ConstructionLog.cs) — Entity | Workforce dạng chuỗi, không phải bảng chấm công |
| [Models/Incident.cs](../../Models/Incident.cs) — Entity | Người được giao xử lý sự cố qua Identity |

### Service/interface — 13 file

| File / loại | Vai trò và phụ thuộc |
|---|---|
| [Services/ProjectService.cs](../../Services/ProjectService.cs) — Service | Phân công Employee, PM, role, lịch sử và phạm vi quản lý |
| [Services/Interfaces/IProjectService.cs](../../Services/Interfaces/IProjectService.cs) — Interface | Hợp đồng nghiệp vụ dự án/nhân sự dự án |
| [Services/TaskAccess.cs](../../Services/TaskAccess.cs) — Access helper | Role, user active, membership và dự án được phép đọc/ghi |
| [Services/TaskService.cs](../../Services/TaskService.cs) — Service | Kiểm tra assignee active và thuộc dự án |
| [Services/ProgressService.cs](../../Services/ProgressService.cs) — Service | Tiến độ dựa trên quyền/phân công công việc |
| [Services/WbsService.cs](../../Services/WbsService.cs) — Service | Scope WBS dựa trên người dùng và membership |
| [Services/ContractService.cs](../../Services/ContractService.cs) — Service | Scope hợp đồng qua Identity/membership |
| [Services/ProjectDocumentService.cs](../../Services/ProjectDocumentService.cs) — Service | Tài liệu theo role, membership, tổ chức |
| [Services/EquipmentService.cs](../../Services/EquipmentService.cs) — Service | Bàn giao thiết bị cho tài khoản hoạt động |
| [Services/ConstructionLogService.cs](../../Services/ConstructionLogService.cs) — Service | Lưu nhật ký và Workforce dạng mô tả |
| [Services/QualityService.cs](../../Services/QualityService.cs) — Service | Liên kết người xử lý với sự cố/nghiệm thu |
| [Services/CompletionService.cs](../../Services/CompletionService.cs) — Service | Tổng hợp công việc mở và đóng/lưu trữ dự án |
| [Services/DashboardService.cs](../../Services/DashboardService.cs) — Service | Đếm tài khoản hoạt động; không phải thống kê Employee |

### ViewModel, View và test — 11 file

| File / loại | Vai trò và phụ thuộc |
|---|---|
| [ViewModels/ProjectViewModels.cs](../../ViewModels/ProjectViewModels.cs) — ViewModel | PM, thêm thành viên và role dự án |
| [ViewModels/EquipmentViewModels.cs](../../ViewModels/EquipmentViewModels.cs) — ViewModel | Người nhận thiết bị |
| [ViewModels/ConstructionLogViewModels.cs](../../ViewModels/ConstructionLogViewModels.cs) — ViewModel | Nhập Workforce |
| [Views/ProjectMembers/Index.cshtml](../../Views/ProjectMembers/Index.cshtml) — Razor | Chọn nhân viên/role, xem và kết thúc phân công |
| [Views/Projects/_ProjectForm.cshtml](../../Views/Projects/_ProjectForm.cshtml) — Partial | Chọn PM từ danh sách Employee |
| [Views/Projects/Details.cshtml](../../Views/Projects/Details.cshtml) — Razor | Hiển thị mã nhân viên và vai trò dự án |
| [Views/Tasks/_TaskForm.cshtml](../../Views/Tasks/_TaskForm.cshtml) — Partial | Chọn người phụ trách Task, không chọn Team |
| [Views/Equipment/Assign.cshtml](../../Views/Equipment/Assign.cshtml) — Razor | Chọn người nhận thiết bị từ Identity |
| [Views/ConstructionLogs/Index.cshtml](../../Views/ConstructionLogs/Index.cshtml) — Razor | Hiển thị nhân lực dưới dạng nội dung nhật ký |
| [Views/ConstructionLogs/_Form.cshtml](../../Views/ConstructionLogs/_Form.cshtml) — Partial | Nhập mô tả nhân lực |
| [tests/ConstructionProjectManagement.Tests/Task02ProjectServiceTests.cs](../../tests/ConstructionProjectManagement.Tests/Task02ProjectServiceTests.cs) — Test | Tám test TASK-02; có kiểm tra nghỉ việc Employee và phân công, không phải bộ test đầy đủ TASK-07 |

## D. Tài liệu và sơ đồ — 43 file

Trạng thái chung: **TK**, không chứng minh runtime hiện tại. Riêng Business 07 là đặc tả **trực tiếp**; còn lại hỗ trợ/gián tiếp.

### Nghiệp vụ, thiết kế và kiểm thử — 17 file

| Tài liệu / loại | Nội dung liên quan / phụ thuộc |
|---|---|
| [docs/01_Business_Analysis/Business_07_Human_Resources_and_Teams.md](../01_Business_Analysis/Business_07_Human_Resources_and_Teams.md) — Nghiệp vụ | Phạm vi TASK-07; employee/team; unique tên phòng ban |
| [docs/01_Business_Analysis/Business_01_Accounts_and_Authorization.md](../01_Business_Analysis/Business_01_Accounts_and_Authorization.md) — Nghiệp vụ | Tài khoản và role, khác với hồ sơ nhân sự |
| [docs/01_Business_Analysis/Business_02_Project_Management.md](../01_Business_Analysis/Business_02_Project_Management.md) — Nghiệp vụ | Nhân sự dự án; một số mô tả cũ cần đối chiếu quyết định TASK-02 |
| [docs/01_Business_Analysis/Business_05_Task_Management.md](../01_Business_Analysis/Business_05_Task_Management.md) — Nghiệp vụ | Phân công người thực hiện công việc |
| [docs/01_Business_Analysis/Business_09_Equipment.md](../01_Business_Analysis/Business_09_Equipment.md) — Nghiệp vụ | Người nhận thiết bị |
| [docs/01_Business_Analysis/Business_10_Construction_Logs.md](../01_Business_Analysis/Business_10_Construction_Logs.md) — Nghiệp vụ | Nhân lực trong nhật ký |
| [docs/02_System_Design/Code_Structure.md](../02_System_Design/Code_Structure.md) — Thiết kế | Phân tầng Controller/Service/Data |
| [docs/02_System_Design/System_Architecture.md](../02_System_Design/System_Architecture.md) — Thiết kế | Kiến trúc; còn mô tả SQL Server |
| [docs/02_System_Design/System_Design.md](../02_System_Design/System_Design.md) — Thiết kế | Thiết kế hệ thống và các module |
| [docs/03_Database/Database_Design.md](../03_Database/Database_Design.md) — Thiết kế DB | Provider cũ cần phân biệt |
| [docs/03_Database/Data_Dictionary.md](../03_Database/Data_Dictionary.md) — Từ điển dữ liệu | Chưa bao quát đầy đủ HR |
| [docs/04_Testing/Test_Plan.md](../04_Testing/Test_Plan.md) — Kế hoạch test | Kế hoạch chung, môi trường mô tả cũ |
| [docs/04_Testing/Test_Cases.md](../04_Testing/Test_Cases.md) — Test cases | Chưa có ma trận nghiệp vụ TASK-07 đầy đủ |
| [docs/04_Testing/Bug_Report.md](../04_Testing/Bug_Report.md) — Báo cáo lỗi | Lỗi/cảnh báo lịch sử |
| [docs/05_Project_Management/Implementation_Progress.md](../05_Project_Management/Implementation_Progress.md) — Tiến độ | Trạng thái triển khai cũ; không thay thế nghiệm thu |
| [docs/05_Project_Management/Initial_Project_Plan.md](../05_Project_Management/Initial_Project_Plan.md) — Kế hoạch | Kế hoạch ban đầu, không phải hiện trạng |
| [docs/07_Testing/Integration_Test_Matrix.md](../07_Testing/Integration_Test_Matrix.md) — Ma trận test | Smoke test; chưa chứng minh đầy đủ nghiệp vụ/8 role |

### Sơ đồ — 7 file

| File / loại | Nội dung và điểm cần lưu ý |
|---|---|
| [docs/06_Diagrams/02_System_Architecture.mmd](../06_Diagrams/02_System_Architecture.mmd) — Kiến trúc | Vẫn ghi SQL Server |
| [docs/06_Diagrams/03_Code_Dependencies.mmd](../06_Diagrams/03_Code_Dependencies.mmd) — Phụ thuộc | Chưa mô tả đầy đủ luồng Teams hiện tại |
| [docs/06_Diagrams/04_Database_ERD.mmd](../06_Diagrams/04_Database_ERD.mmd) — ERD | Khác source về Department và cardinality User–Employee |
| [docs/06_Diagrams/05_Use_Case_Diagram.mmd](../06_Diagrams/05_Use_Case_Diagram.mmd) — Use case | HR tổng quát, không phải ma trận tám role |
| [docs/06_Diagrams/07_Process_01_Project_Planning.mmd](../06_Diagrams/07_Process_01_Project_Planning.mmd) — Quy trình | Phân công người vào kế hoạch dự án |
| [docs/06_Diagrams/08_Process_02_Task_Execution.mmd](../06_Diagrams/08_Process_02_Task_Execution.mmd) — Quy trình | Có phân công “nhân sự/đội”, trong khi TaskAssignment chỉ gắn User |
| [docs/06_Diagrams/14_Sequence_Task_Assignment.mmd](../06_Diagrams/14_Sequence_Task_Assignment.mmd) — Sequence | Kiểm tra membership khi giao Task |

### Báo cáo khảo sát/triển khai — 15 file

| File / loại | Vai trò, độ tin cậy đối với hiện trạng |
|---|---|
| [PROJECT_STRUCTURE.md](../../PROJECT_STRUCTURE.md) — Bản đồ source | Đọc các phần HR/phụ thuộc |
| [TASK_FUNCTION_INVENTORY.md](../../TASK_FUNCTION_INVENTORY.md) — Inventory | Sáu chức năng HR; một số nhận định ProjectMembers/EmployeeService đã lỗi thời |
| [TASK_02_BUSINESS_RULES.md](../../TASK_02_BUSINESS_RULES.md) — Quy tắc nghiệp vụ | Phân công, nghỉ việc, tài khoản và vai trò dự án |
| [TASK_02_DATABASE_GAP_ANALYSIS.md](../../TASK_02_DATABASE_GAP_ANALYSIS.md) — Gap analysis | Khoảng trống trước tích hợp Employee–membership |
| [TASK_02_DEEP_AUDIT.md](../../TASK_02_DEEP_AUDIT.md) — Audit | TASK-02 lịch sử; phải đối chiếu code mới |
| [TASK_02_PHASE_1_REPORT.md](../../TASK_02_PHASE_1_REPORT.md) — Báo cáo triển khai | Migration, EmployeeId, role và trigger |
| [TASK_02_PHASE_2_REPORT.md](../../TASK_02_PHASE_2_REPORT.md) — Báo cáo triển khai | Service/controller và xử lý nghỉ việc |
| [TASK_02_TEST_DATA_REPORT.md](../../TASK_02_TEST_DATA_REPORT.md) — Báo cáo seed | Dữ liệu seed và lỗi tracked Employee từng phát hiện |
| [TASK02_Independent_TestCases.md](../../TASK02_Independent_TestCases.md) — Test cases | Phân công/PM/nghỉ việc |
| [TASK02_Independent_TestReport.md](../../TASK02_Independent_TestReport.md) — Báo cáo test | Kết quả lịch sử TASK-02, không phải kết quả chạy lần này |
| [TASK03_CODEBASE_DEPENDENCY_AUDIT.md](../../TASK03_CODEBASE_DEPENDENCY_AUDIT.md) — Audit phụ thuộc | Employee/User/membership với TASK-03 |
| [docs/TASK03_Business_Description.md](../TASK03_Business_Description.md) — Nghiệp vụ | Hợp đồng/tài liệu dùng UserId, không FK trực tiếp Employee |
| [docs/TASK03/TASK03_DOCUMENT_IMPLEMENTATION_REPORT.md](../TASK03/TASK03_DOCUMENT_IMPLEMENTATION_REPORT.md) — Báo cáo triển khai | Scope tài liệu theo role/membership/tổ chức |
| [docs/TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md](../TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md) — Audit | Người thực hiện và quan hệ với HR |
| [docs/TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md](../TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md) — Audit | Phụ thuộc Identity/ProjectMember; không có Task–Team |

### Đặc tả bổ sung ngoài project — 4 file

| Đường dẫn tương đối / loại | Nội dung liên quan |
|---|---|
| [../c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md](../../../c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md) — Kiến trúc/test | Audit thay đổi người phụ trách công việc |
| [../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md](../../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md) — Phân quyền | Scope lựa chọn nhân sự khi giao Task |
| [../ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md](../../../ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md) — Phân quyền | Giới hạn xem audit nhân sự nội bộ |
| [../t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md](../../../t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md) — Dữ liệu/kiến trúc | Assignee active, thuộc dự án; bảo toàn AssignedAt |

## E. File lịch sử/khác provider — 8 file

Các file này liên quan **gián tiếp tới runtime SQLite hiện tại**. Trạng thái: **LS**. Việc còn lưu chúng không tự nó là lỗi; rủi ro là sử dụng nhầm làm mô hình hiện hành.

| File / loại | Vai trò và phụ thuộc |
|---|---|
| [Migrations.SqlServer/20261111082613_AddEmployeesAndTeams.cs](../../Migrations.SqlServer/20261111082613_AddEmployeesAndTeams.cs) — Migration | Tạo bốn bảng HR SQL Server; không phải chuỗi SQLite đang compile |
| [Migrations.SqlServer/20261111082613_AddEmployeesAndTeams.Designer.cs](../../Migrations.SqlServer/20261111082613_AddEmployeesAndTeams.Designer.cs) — Metadata | Metadata migration HR SQL Server |
| [Migrations.SqlServer/20261111083936_AddMaterialsManagement.Designer.cs](../../Migrations.SqlServer/20261111083936_AddMaterialsManagement.Designer.cs) — Metadata | Target model lịch sử chứa HR |
| [Migrations.SqlServer/20261111084345_AddEquipmentManagement.Designer.cs](../../Migrations.SqlServer/20261111084345_AddEquipmentManagement.Designer.cs) — Metadata | Target model lịch sử chứa HR và thiết bị |
| [Migrations.SqlServer/20261111084859_AddConstructionLogs.Designer.cs](../../Migrations.SqlServer/20261111084859_AddConstructionLogs.Designer.cs) — Metadata | Target model lịch sử chứa HR/nhật ký |
| [Migrations.SqlServer/20261111085249_AddQualityAndInspection.Designer.cs](../../Migrations.SqlServer/20261111085249_AddQualityAndInspection.Designer.cs) — Metadata | Target model lịch sử chứa HR/chất lượng |
| [Migrations.SqlServer/20261111085555_AddCompletionAndReporting.Designer.cs](../../Migrations.SqlServer/20261111085555_AddCompletionAndReporting.Designer.cs) — Metadata | Target model lịch sử tổng thể |
| [Migrations.SqlServer/ApplicationDbContextModelSnapshot.cs](../../Migrations.SqlServer/ApplicationDbContextModelSnapshot.cs) — Snapshot | Snapshot provider cũ |

**Tài liệu nhóm D cũng có dấu hiệu E**, đặc biệt ERD, tài liệu ghi SQL Server và các báo cáo cũ. Không đếm chúng lần hai.

## File chưa đọc được đầy đủ hoặc không được coi là đặc tả

- `D:\Task 3\BuildManagerMVC\Rule.md` được hướng dẫn repo tham chiếu nhưng **không tồn tại tại đường dẫn đó**.
- Hai PDF tải lên chưa phân tích nội dung, chưa xác định liên quan TASK-07:
  - [433837ccf15941fabed96150b0a51c72.pdf](../../App_Data/Documents/2026/11/433837ccf15941fabed96150b0a51c72.pdf).
  - [e1ba6d6c9da44b74893c96adfd510bfd.pdf](../../App_Data/Documents/2026/11/e1ba6d6c9da44b74893c96adfd510bfd.pdf).
- Các fixture dưới đây được kiểm tra cấu trúc/header ở mức giới hạn. Đây là dữ liệu kiểm thử upload TASK-03, **không phải bộ đặc tả nghiệp vụ HR**:
  - [fake-valid.docx](../../App_Data/Documents/fake-task03/fake-valid.docx): nội dung tài liệu có dấu hiệu FAKE-TASK03.
  - [fake-valid.xlsx](../../App_Data/Documents/fake-task03/fake-valid.xlsx): container kiểm thử tối thiểu.
  - [fake-valid.pdf](../../App_Data/Documents/fake-task03/fake-valid.pdf): header PDF và dấu hiệu FAKE-TASK03.
  - [fake-invalid.pdf](../../App_Data/Documents/fake-task03/fake-invalid.pdf): dữ liệu giả không phải PDF hợp lệ.
  - [fake-oversized.pdf](../../App_Data/Documents/fake-task03/fake-oversized.pdf): file kiểm thử quá kích thước; chỉ đọc header.

---

# PHẦN III — HIỆN TRẠNG NGHIỆP VỤ

## 1. Hồ sơ nhân sự

### Luồng hiện tại

1. Admin/Project Director mở danh sách.
2. Tạo/sửa hồ sơ, chọn Identity user và phòng ban.
3. Controller kiểm tra ModelState.
4. Service chuẩn hóa chuỗi, kiểm tra trùng mã/trùng tài khoản và lưu trong transaction.
5. Khi nghỉ việc, service kết thúc các phân công dự án liên quan.

**Bằng chứng:** [EmployeesController, dòng 13](../../Controllers/EmployeesController.cs#L13) và [EmployeeService.SaveAsync, dòng 23](../../Services/EmployeeService.cs#L23).

**Đã có:** mã nhân viên, chức danh tự do, điện thoại, ngày vào làm, trạng thái, liên kết phòng ban/tài khoản.

**Chưa có:** trang chi tiết riêng, tìm kiếm/lọc/phân trang, lịch sử chỉnh sửa hồ sơ, optimistic concurrency.

Không có thao tác xóa cứng hồ sơ — phù hợp quy tắc dùng trạng thái hoạt động.

## 2. Tài khoản khác hồ sơ nhân viên

| Khái niệm | Ý nghĩa |
|---|---|
| Identity role | Quyền sử dụng chức năng hệ thống |
| ProjectRole | Vai trò được phân công trong từng dự án |
| Employee.Position | Chức danh/chuyên môn dạng văn bản |

**Worker không tự động đồng nghĩa có Employee hoặc là thành viên đội.** “Deputy Project Manager” trong catalog dự án cũng **không phải Identity role thứ chín**.

Theo [quy tắc TASK-02](../../TASK_02_BUSINESS_RULES.md), khóa đăng nhập và nghỉ việc là hai nghiệp vụ khác nhau. Không thể kết luận việc nghỉ việc không tự khóa Identity là lỗi.

FullName đến từ Identity; điện thoại Employee là trường riêng với Identity.PhoneNumber. Đây là các nguồn thông tin cần phân biệt khi hoàn thiện đặc tả.

## 3. Nghỉ việc

### Luồng bình thường hiện có

- Đóng các role assignment đang hiệu lực.
- Đặt membership không hoạt động.
- Bỏ PM chính nếu nhân viên đang giữ vị trí này.
- Giữ dữ liệu/lịch sử dự án.
- Thực hiện trong transaction.

**Bằng chứng:** [EndAssignmentsForTerminatedEmployeeAsync, dòng 119](../../Services/EmployeeService.cs#L119).

### Chưa tự xử lý

- Thành viên đội.
- Thiết bị đang nhận.
- TaskAssignment.
- Sự cố được giao.

Những liên kết này có thể cần giữ lịch sử; chưa có căn cứ để yêu cầu tự động xóa hoặc tự động chuyển người.

Luồng nghỉ việc có rủi ro phụ thuộc trạng thái tracking của entity đầu vào, trình bày tại H-01.

## 4. Phòng ban

Có entity và dropdown, nhưng chỉ có hàm đọc danh sách.

- Chưa có màn hình quản trị.
- Chưa tìm thấy seed phòng ban nghiệp vụ mặc định.
- Có seed phòng ban phục vụ TASK-02.
- Yêu cầu tên phòng ban duy nhất **chưa được bảo đảm trong schema source**.

## 5. Đội thi công

### Đã có

- Danh sách đội và thành viên.
- Tạo đội.
- Thêm nhân viên khi Employee và tài khoản đều hoạt động.
- Chống trùng cặp đội–nhân viên.

### Chưa có

- Sửa/xóa/lưu trữ đội.
- Gỡ/kết thúc thành viên.
- Trưởng đội, vai trò trong đội.
- Ngày tham gia/kết thúc và lịch sử điều chuyển.
- Liên kết đội với dự án/công trường.

Một nhân viên có thể thuộc nhiều đội theo schema hiện tại. Chưa có quy định đủ rõ để coi điều này đúng hay sai nghiệp vụ.

## 6. Phân công dự án/công trường

Phân công dự án đã được phát triển trong TASK-02:

- Nguồn là Employee.
- Nhiều vai trò cho một membership.
- Kết thúc/tái tham gia có lịch sử.
- Một số vai trò có giới hạn số dự án đồng thời.

Không có entity công trường độc lập; `Project.Location` chỉ là thông tin địa điểm. Vì vậy **chưa có cơ sở nói hệ thống đã quản lý nhân sự theo công trường**.

## 7. Các nghiệp vụ khác

Không tìm thấy triển khai chuyên biệt cho:

- Công nhân nội bộ/nhà thầu phụ như các loại hồ sơ riêng.
- Kỹ năng, nghề, chứng chỉ.
- Attendance/timesheet/payroll.
- Thông báo thay đổi nhân sự.
- Điều chuyển đội có lịch sử.

Đây là các nội dung **cần xác nhận phạm vi**, không tự động trở thành yêu cầu phát triển.

---

# PHẦN IV — DATABASE VÀ ENTITY RELATIONSHIPS

**Đây là mô hình xác minh từ source, không phải kết quả kiểm tra database đang chạy.**

| Quan hệ | Cardinality và ràng buộc hiện tại |
|---|---|
| Identity User — Employee | User có 0..1 Employee; Employee bắt buộc có một User. Unique UserId; FK Restrict |
| Department — Employee | Một phòng ban có nhiều nhân viên; Employee.DepartmentId nullable; xóa phòng ban đặt FK null |
| ConstructionTeam — Employee | Nhiều–nhiều qua TeamMember |
| Team — TeamMember | Một–nhiều; xóa đội cascade bản ghi nối |
| Employee — TeamMember | Một–nhiều; FK Restrict |
| Project — ProjectMember | Một–nhiều |
| Employee — ProjectMember | Một–nhiều; EmployeeId nullable để giữ dữ liệu legacy |
| ProjectMember — RoleAssignment | Một–nhiều, có StartedAt/EndedAt |
| Project — PMHistory | Một–nhiều; tối đa một kỳ hiện hành theo filtered unique index |
| Task — User | Nhiều–nhiều qua TaskAssignment; không FK Employee/Team |
| Team — Project/Site/Leader | Chưa có quan hệ |
| Employee — Site | Chưa có quan hệ |

**Bằng chứng tập trung:** [cấu hình HR, dòng 452](../../Data/ApplicationDbContext.cs#L452) và [cấu hình thành viên dự án, dòng 211](../../Data/ApplicationDbContext.cs#L211).

## 1. Ràng buộc đáng chú ý

- Unique EmployeeCode.
- Unique Employee.UserId.
- Unique `(TeamId, EmployeeId)`.
- Unique membership theo `(ProjectId, UserId)` và `(ProjectId, EmployeeId)` khi EmployeeId khác null.
- Unique role đang hiệu lực trong một membership.
- Kiểm tra khoảng thời gian hiệu lực role/history.
- Trigger kiểm tra giới hạn vai trò dự án và ngăn vô hiệu hóa membership còn role hiệu lực.

**Bằng chứng trigger:** [migration TASK-02, dòng 242](../../Migrations/20261114073018_Task02Phase1ProjectMemberAssignments.cs#L242).

## 2. Những điểm chưa được bảo đảm đầy đủ

1. **Department.Name chưa unique:** [snapshot Department, dòng 590](../../Migrations/ApplicationDbContextModelSnapshot.cs#L590) chỉ có khóa Id.
2. Tính nhất quán `ProjectMember.UserId == Employee.UserId` dựa chủ yếu vào service, không thấy ràng buộc DB tương đương đầy đủ.
3. TeamMember không có thời gian hiệu lực hoặc lịch sử.
4. Hồ sơ Employee và Team chưa có concurrency token/audit chuyên biệt.
5. Không thể suy ra dữ liệu hiện có hay migration đã áp dụng từ snapshot.

## 3. Migration và dữ liệu hiện tại

- Runtime được cấu hình SQLite.
- Baseline SQLite tạo các bảng HR.
- Migration TASK-02 bổ sung quan hệ Employee–membership, lịch sử và trigger.
- Các Designer về sau chứa mô hình HR vì lưu target model tổng thể, không có nghĩa từng migration đó đều thay đổi HR.
- Bộ SQL Server là lịch sử và bị loại khỏi compile.
- **Chưa xác minh schema thực tế, dữ liệu thực tế, integrity, FK hiện tại hoặc danh sách migration đã áp dụng.**

**Không đề xuất thay đổi schema trong giai đoạn audit này.**

---

# PHẦN V — PHÂN QUYỀN TÁM CHỨC VỤ

## 1. Quyền thực tế theo source

| Chức vụ | Employees / Teams | Phân công nhân sự dự án | Phạm vi |
|---|---|---|---|
| **Admin** | Xem/tạo/sửa Employee; xem/tạo đội/thêm thành viên | Có | HR toàn hệ thống; dự án chưa archived |
| **Project Director** | Như Admin | Có | HR toàn hệ thống; quản lý thành viên mọi dự án chưa archived |
| **Project Manager** | Không được vào controller HR/Teams | Có điều kiện | Chỉ dự án có ProjectManagerId là chính mình |
| **Site Manager** | Không | Không có quyền quản lý ProjectMembers | Chức vụ hiện trường không tự cấp quyền HR |
| **Supervising Engineer** | Không | Không | Quyền nghiệp vụ khác không đồng nghĩa quyền TASK-07 |
| **Worker** | Không | Không | TaskAssignment không cấp quyền xem hồ sơ HR |
| **Materials Staff** | Không | Không | Không có ngoại lệ TASK-07 |
| **Client Representative** | Không | Không | Khớp tổ chức dự án cũng không cấp quyền HR |

### Bằng chứng

- [EmployeesController — role gate, dòng 13](../../Controllers/EmployeesController.cs#L13).
- [TeamsController — role gate, dòng 10](../../Controllers/TeamsController.cs#L10).
- [Menu — điều kiện hiển thị, dòng 33](../../Views/Shared/_Layout.cshtml#L33).
- [ProjectMembersController — role và kiểm tra scope, dòng 104](../../Controllers/ProjectMembersController.cs#L104).
- [ProjectService.CanManageMembersAsync, dòng 81](../../Services/ProjectService.cs#L81).

## 2. Phân biệt tài liệu, UI và backend

- **Tài liệu:** quy định rõ Admin/Project Director quản lý đội; chưa có ma trận tám role TASK-07 đầy đủ.
- **UI:** menu HR chỉ hiện cho Admin/Project Director.
- **Controller:** có `[Authorize]`, không chỉ ẩn nút.
- **EmployeeService:** không nhận actor/role/scope; quyền hiện dựa vào caller.
- **Teams:** business logic và ghi dữ liệu nằm trong controller.
- **Runtime:** chưa kiểm thử HTTP cho tám tài khoản ở lần audit này; không gán kết quả Pass/Fail.

## 3. Phạm vi cần làm rõ

- Query HR toàn hệ thống là hành vi hiện tại của Admin/Project Director. **Chưa có căn cứ kết luận đây là truy cập trái phép.**
- Bộ chọn thành viên dự án cung cấp danh sách Employee hoạt động toàn hệ thống. Cần xác nhận PM có được xem toàn bộ nguồn nhân lực hay phải giới hạn theo tổ chức/đơn vị.
- Không có mô hình công trường nên chưa thể thực thi scope nhân sự theo công trường.
- HR controller chưa chủ động kiểm tra lại `ApplicationUser.IsActive` như TaskAccess; hành vi thu hồi phiên đăng nhập cần kiểm chứng riêng, **chưa kết luận có thể vượt quyền**.
- Việc cho phép phân công Employee còn làm việc nhưng tài khoản bị khóa phù hợp quyết định nghiệp vụ TASK-02 hiện có; không coi đây là lỗi chỉ vì khác bộ chọn Team.

---

# PHẦN VI — TÍCH HỢP VỚI CÁC TASK KHÁC

| Thành phần | Tích hợp thực tế | Nguy cơ/giới hạn |
|---|---|---|
| TASK-01 — Tài khoản | Employee liên kết Identity | Khóa login khác nghỉ việc; thông tin điện thoại có hai nguồn |
| TASK-02 — Dự án | Employee → membership → role/history | Nghỉ việc ảnh hưởng quyền dự án và PM; cần hồi quy rất kỹ |
| TASK-03 — Hợp đồng/tài liệu | Dùng UserId và membership active | Kết thúc membership làm thay đổi khả năng truy cập; không FK trực tiếp Employee |
| TASK-04 — WBS | Scope dựa người dùng/membership | Thay đổi nhân sự ảnh hưởng danh sách WBS nhìn thấy |
| TASK-05 — Công việc | Assignee là User active thuộc dự án | Chưa giao việc cho Team; assignment cũ được giữ |
| TASK-06 — Tiến độ | Dựa TaskAccess và TaskAssignment | Không quản lý danh sách đội; không tự tính tiến độ đội |
| TASK-09 — Thiết bị | Người nhận là Identity user | Nghỉ việc chưa có luồng rà soát bàn giao thiết bị |
| TASK-10 — Nhật ký | Workforce là chuỗi mô tả | Không phải attendance/timesheet; không đối chiếu roster |
| Chất lượng | Incident có AssignedToId | Chưa có quy trình HR xử lý người phụ trách nghỉ việc |
| Dashboard | Đếm Users.IsActive | Không được diễn giải thành tổng nhân sự đang làm việc |
| Audit/Notification | Task có audit riêng | Chưa có audit/notification nhân sự và đội tương đương |

## Hai tích hợp cần xác nhận scope

- [EquipmentService, dòng 75](../../Services/EquipmentService.cs#L75) kiểm tra người nhận active nhưng chưa thấy kiểm tra người nhận thuộc dự án được chọn.
- [ConstructionLogsController](../../Controllers/ConstructionLogsController.cs) và [ConstructionLogService](../../Services/ConstructionLogService.cs) chưa có membership scope tương đương TaskAccess trong các luồng đã đọc.

Đây là **hành vi source đã quan sát**, nhưng cần đối chiếu chính sách riêng TASK-09/TASK-10 trước khi kết luận vi phạm quyền. Không tự chuyển ma trận TASK-06 sang mọi module.

## Nguyên tắc bảo toàn khi hoàn thiện sau này

- Không đồng nhất Employee.IsActive với trạng thái đăng nhập.
- Không tự xóa TaskAssignment hoặc lịch sử dự án khi nhân viên nghỉ.
- Không đổi quan hệ Task–Project–WBS, dependency hoặc quyền TaskAccess chỉ để phục vụ quản lý đội.
- Các thay đổi nhân sự có thể ảnh hưởng quyền đọc tài liệu, WBS và công việc qua membership; phải kiểm thử hồi quy.

---

# PHẦN VII — ĐÁNH GIÁ MỨC ĐỘ HOÀN THIỆN

`COMPLETE` dưới đây chỉ áp dụng cho **quy tắc hẹp có đủ bằng chứng tĩnh**, không có nghĩa đã nghiệm thu runtime.

| Nhóm chức năng | Yêu cầu tài liệu / hiện trạng | Đánh giá |
|---|---|---|
| Hồ sơ nhân viên | Có tạo/sửa/danh sách; thiếu một số validation và kiểm thử trực tiếp | **PARTIAL** |
| Một tài khoản–một hồ sơ | Service kiểm tra và DB unique | **COMPLETE — tĩnh** |
| Mã nhân viên duy nhất | Service kiểm tra và DB unique | **COMPLETE — tĩnh** |
| Không xóa cứng Employee | Dùng IsActive, không có delete hồ sơ | **COMPLETE — phạm vi hiện có** |
| Nghỉ việc | Có transaction và kết thúc phân công; còn rủi ro tracked entity | **PARTIAL** |
| Gắn phòng ban | Có FK và dropdown | **COMPLETE — thao tác gắn** |
| Quản trị phòng ban | Chỉ có danh mục đọc; chưa có luồng quản trị | **PARTIAL** |
| Tên phòng ban duy nhất | Tài liệu yêu cầu, schema source không có unique | **CONFLICT** |
| Tạo/xem đội | Đã có luồng nhưng còn validation/error handling hạn chế | **PARTIAL** |
| Thêm thành viên đội | Có điều kiện active/unique; lỗi xử lý đầu vào và thông báo | **PARTIAL** |
| Kết thúc/điều chuyển thành viên đội | Không có luồng | **NOT IMPLEMENTED**, cần xác nhận phạm vi |
| Lịch sử phân công dự án | Có assignment/history và trigger TASK-02 | Đã triển khai; runtime **NEEDS VERIFICATION** |
| Lịch sử thành viên đội | Không có trường/luồng | **NOT IMPLEMENTED** |
| Phân công cả đội cho Task | Sơ đồ đề cập, source chỉ giao User | **CONFLICT / cần chốt yêu cầu** |
| Nhân sự theo công trường | Không có Site entity/scope | **NOT IMPLEMENTED**, chưa xác nhận là yêu cầu |
| Kỹ năng/chứng chỉ/chấm công/lương | Không thấy triển khai | **NOT IMPLEMENTED**, chưa xác nhận phạm vi |
| Ma trận tám role TASK-07 | Source có role gate, thiếu đặc tả và test đầy đủ | **PARTIAL** |
| Audit/concurrency hồ sơ và đội | Chưa có cơ chế riêng | **NOT IMPLEMENTED**, cần xác nhận yêu cầu |
| Schema/dữ liệu DB hiện tại | Không mở DB | **NEEDS VERIFICATION** |
| Build/dependency hiện tại | Không chạy build/restore | **NEEDS VERIFICATION** |

---

# PHẦN VIII — DANH SÁCH VẤN ĐỀ

## Critical

**Chưa xác lập vấn đề Critical bằng bằng chứng hiện có.**

## High

### H-01 — Có thể bỏ qua xử lý nghỉ việc nếu đầu vào là entity đang được theo dõi

**Bằng chứng:** [EmployeeService.SaveAsync, dòng 34](../../Services/EmployeeService.cs#L34) truy vấn lại entity rồi xác định chuyển trạng thái tại [dòng 75](../../Services/EmployeeService.cs#L75):

```csharp
var employeeTerminated = existing is { IsActive: true } && !employee.IsActive;
```

Nếu caller lấy entity tracked trong cùng DbContext, đổi `IsActive=false`, rồi truyền chính entity đó vào service, `existing` có thể chính là instance đã bị đổi. Điều kiện chuyển trạng thái trở thành false, nên bỏ qua kết thúc membership/PM.

- Seeder đang chủ động dùng bản sao `AsNoTracking` để tránh tình huống này: [đoạn xử lý nghỉ việc trong seeder, dòng 292](../../Data/Task02TestDataSeeder.cs#L292).
- Controller hiện chuyển ViewModel thành entity riêng, nên **không kết luận luồng UI hiện tại chắc chắn mắc lỗi**.
- Đây là rủi ro ở hợp đồng service dùng chung, có thể để lại phân công đang hiệu lực cho người đã nghỉ.
- Chưa chạy test tái hiện trong audit này.

## Medium

| Mã | Vấn đề và tác động | Bằng chứng |
|---|---|---|
| **M-01** | **Department.Name không unique**, trái quy tắc tài liệu | [Business 07, dòng 20](../01_Business_Analysis/Business_07_Human_Resources_and_Teams.md#L20), [snapshot, dòng 590](../../Migrations/ApplicationDbContextModelSnapshot.cs#L590) |
| **M-02** | **AddMember không kiểm tra ModelState hoặc team tồn tại.** Employee hợp lệ + TeamId không tồn tại sẽ chạm FK và không có xử lý lỗi nghiệp vụ tại action | [TeamsController.AddMember, dòng 56](../../Controllers/TeamsController.cs#L56) |
| **M-03** | **Nhánh thất bại im lặng** khi employee không hợp lệ/trùng thành viên; luôn redirect mà không báo nguyên nhân | [TeamsController, dòng 63](../../Controllers/TeamsController.cs#L63) |
| **M-04** | **Race thêm thành viên:** precheck không thay thế unique index; DB bảo vệ dữ liệu nhưng exception do cạnh tranh chưa được chuyển thành thông báo | [TeamsController.SaveChangesAsync, dòng 73](../../Controllers/TeamsController.cs#L73) |
| **M-05** | **Sửa hồ sơ liên kết tài khoản inactive có nguy cơ mất lựa chọn hiện tại:** dropdown chỉ nạp active user; service lại cho giữ user tồn tại | [EmployeesController.LoadOptions, dòng 98](../../Controllers/EmployeesController.cs#L98), [partial chọn UserId, dòng 17](../../Views/Employees/_EmployeeForm.cshtml#L17). Chưa kiểm thử trình duyệt |
| **M-06** | **Giới hạn độ dài chưa đồng bộ ở đầu vào:** entity có MaxLength nhưng ViewModel không có StringLength tương ứng; SQLite TEXT không tự áp dụng giới hạn này như validation nghiệp vụ | [EmployeeViewModels, dòng 6](../../ViewModels/EmployeeViewModels.cs#L6), [TeamViewModels, dòng 5](../../ViewModels/TeamViewModels.cs#L5) |
| **M-07** | **Chưa có audit/history hồ sơ và thành viên đội:** không truy được ai đổi dữ liệu hoặc trạng thái thành viên theo thời gian | [Employee](../../Models/Employee.cs), [TeamMember](../../Models/TeamMember.cs), [EmployeeService](../../Services/EmployeeService.cs) |
| **M-08** | **Khoảng trống kiểm thử trực tiếp TASK-07:** chưa tìm thấy test EmployeesController/TeamsController, CRUD đội và ma trận tám role | [Bộ test TASK-02 hiện có](../../tests/ConstructionProjectManagement.Tests/Task02ProjectServiceTests.cs) chỉ bao phủ phần giao nhau |

## Low

| Mã | Vấn đề | Bằng chứng |
|---|---|---|
| **L-01** | Logic tạo đội/thêm thành viên đặt trong controller; khó tái sử dụng và kiểm thử độc lập | [TeamsController, dòng 36](../../Controllers/TeamsController.cs#L36) |
| **L-02** | Danh sách nhân viên/đội chưa có tìm kiếm, lọc, phân trang | [Employees Index](../../Views/Employees/Index.cshtml), [Teams Index](../../Views/Teams/Index.cshtml) |
| **L-03** | Thành viên đội đang nghỉ việc vẫn được liệt kê nhưng chưa có nhãn phân biệt rõ | [TeamsController.Index, dòng 13](../../Controllers/TeamsController.cs#L13), [Teams Index](../../Views/Teams/Index.cshtml) |
| **L-04** | Section Scripts đặt trong partial Employee thay vì trang cha; có rủi ro không nạp client validation theo dự định | [Partial form, dòng 43](../../Views/Employees/_EmployeeForm.cshtml#L43). Chưa xác minh runtime |
| **L-05** | ERD, tài liệu provider và inventory cũ không thống nhất với source hiện tại | [ERD](../06_Diagrams/04_Database_ERD.mmd), [inventory](../../TASK_FUNCTION_INVENTORY.md) |

## Những rủi ro cần xác nhận, chưa kết luận là lỗi

### 1. Dự án đã Completed/Cancelled nhưng chưa archived

Quản lý ProjectMembers chủ yếu kiểm tra `!IsArchived`, khác với quy tắc writable của TaskAccess.

**Bằng chứng:** [ProjectService, dòng 81](../../Services/ProjectService.cs#L81) và [TaskAccess.IsWritable, dòng 103](../../Services/TaskAccess.cs#L103).

### 2. PM nhìn thấy nguồn Employee toàn hệ thống

Có thể là chủ đích điều phối nguồn lực; cần chính sách được duyệt trước khi kết luận sai phạm vi.

### 3. Nhân viên nghỉ việc vẫn còn đội/thiết bị/task cũ

Cần phân biệt giữ lịch sử với phân công đang hiệu lực; không tự xóa hoặc chuyển các liên kết.

### 4. Chưa kiểm tra active user trực tiếp trong HR controller

Cần kiểm chứng vòng đời cookie/security stamp và hành vi thay đổi role/khóa tài khoản trước khi kết luận.

### 5. Scope thiết bị/nhật ký

Cần ma trận riêng của module tương ứng; không dùng ma trận TASK-07 hoặc TASK-06 làm yêu cầu mặc định cho mọi module.

## Build và dependency

Không có kết quả kiểm tra mới. Các cảnh báo NuGet trong báo cáo cũ không được coi là kết quả xác minh dependency hiện tại. Không chạy restore, build hoặc nâng/hạ package trong audit này.

---

# PHẦN IX — ĐỀ XUẤT HƯỚNG HOÀN THIỆN

**Chỉ là đề xuất; chưa thực hiện.**

## Ưu tiên 1 — Chốt quy tắc và bảo vệ dữ liệu

1. Xác nhận hợp đồng đầu vào EmployeeService và xử lý chuyển trạng thái nghỉ việc không phụ thuộc trạng thái tracking.
2. Làm rõ nguồn quản trị phòng ban và quy tắc duy nhất của tên.
3. Hoàn thiện validation/error handling cho thêm thành viên đội.
4. Quy định quyền thay đổi nhân sự trên dự án đã đóng/hủy.
5. Chốt phạm vi nguồn Employee mà PM được xem.

## Ưu tiên 2 — Đặc tả lifecycle nhân sự/đội

Cần quyết định:

- Nghỉ việc có bắt buộc rà soát bàn giao Task, thiết bị và sự cố không?
- Thành viên đội ngừng hoạt động được giữ như lịch sử hay phải có thao tác kết thúc riêng?
- Một người có thể đồng thời thuộc nhiều đội không?
- Đội có thuộc dự án/công trường và có trưởng đội không?
- Có cần điều chuyển với ngày hiệu lực, lý do và người phê duyệt không?
- “Giao việc cho cả đội” có thực sự thuộc phạm vi được duyệt không?
- Ai được quản trị phòng ban, audit và xem thông tin liên hệ nhân viên?
- Các trường hồ sơ Employee và Identity có cần đồng bộ không; nguồn nào là chuẩn?

## Ưu tiên 3 — Kiểm thử riêng TASK-07 trên DB tạm

Sau khi được phê duyệt:

- CRUD hồ sơ, trùng mã/trùng tài khoản, FK/độ dài.
- Nghỉ việc với entity detached **và tracked**.
- Sửa hồ sơ có Identity inactive.
- Thêm thành viên đội hợp lệ/không tồn tại/trùng/đồng thời.
- Đối chiếu tám role: menu, GET, POST trực tiếp và scope.
- Hồi quy TASK-02, TaskAccess, assignment, tài liệu và WBS.
- Tự khởi tạo/dọn SQLite tạm; không dùng DB chính.
- Không dùng các kết quả test lịch sử làm kết quả nghiệm thu cho lần triển khai mới.

## Ưu tiên 4 — Đồng bộ tài liệu

- Chuẩn hóa ERD và provider hiện hành.
- Tách tài liệu lịch sử khỏi nguồn đặc tả chuẩn.
- Cập nhật inventory đã lỗi thời.
- Bổ sung tiêu chí nghiệm thu và ma trận tám role TASK-07.
- Xác minh hai PDF chưa đọc nếu chúng được xác nhận là tài liệu nghiệp vụ có liên quan.

---

# PHẦN X — KẾT LUẬN

## 1. TASK-07 hiện đã có những gì?

Có hồ sơ Employee liên kết Identity/phòng ban; danh sách–tạo–sửa hồ sơ; trạng thái hoạt động; danh sách–tạo đội; thêm nhân viên vào đội; tích hợp phân công dự án và lịch sử qua TASK-02.

## 2. Những phần nào đã hoàn thiện?

Các ràng buộc hẹp như unique mã nhân viên, unique tài khoản–hồ sơ, unique thành viên đội và liên kết FK đã có bằng chứng source. Luồng nghỉ việc, phân công dự án và bảo vệ controller đã được triển khai, nhưng **chưa được nghiệm thu runtime trong lần này**.

Không đánh giá toàn bộ TASK-07 COMPLETE chỉ vì đã có Controller, Model và View.

## 3. Những phần nào còn thiếu?

Quản trị phòng ban, xử lý đầy đủ lỗi thêm thành viên đội, lifecycle/lịch sử đội, audit/concurrency hồ sơ, ma trận tám role được đặc tả và kiểm thử trực tiếp.

Các chức năng công trường, kỹ năng, chấm công/lương chưa có bằng chứng triển khai và cần xác nhận phạm vi, không tự động xem là yêu cầu phải bổ sung.

## 4. Những vấn đề nào cần giải quyết trước?

Ưu tiên rủi ro nghỉ việc với tracked entity; lỗi validation/xử lý lỗi đội; xung đột unique tên phòng ban; sau đó chốt scope và lifecycle trước khi mở rộng.

## 5. Đã đủ cơ sở hoàn thiện đặc tả TASK-07 chưa?

**Đủ để xây dựng bản dự thảo đặc tả dựa trên hiện trạng. Chưa đủ để chốt đặc tả và nghiệm thu**, vì còn các quyết định nghiệp vụ về scope nhân sự, đội–dự án/công trường, điều chuyển và xử lý khi nghỉ việc.

---

**Trạng thái cuối:** Đã tổng hợp kết quả audit. Ngoài việc tạo file báo cáo theo yêu cầu, chưa sửa lỗi, triển khai hoặc thực hiện bước tác động dữ liệu nào. Chờ người dùng xem xét và phê duyệt bước tiếp theo.
