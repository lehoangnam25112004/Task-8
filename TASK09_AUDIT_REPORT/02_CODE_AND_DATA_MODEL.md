# TASK-09 — Rà soát code và mô hình dữ liệu

## Phạm vi đọc

Đã rà soát entity, enum, ViewModel, service/interface, controller, view, đăng ký DI, `ApplicationDbContext`, migration SQLite/SQL Server, seeder TASK-07/08 và các test có liên quan. Các trích dẫn đường dẫn dưới đây tính từ thư mục gốc `Task-2-main`.

## Mô hình hiện có

- [Equipment.cs](../Models/Equipment.cs#L5): `EquipmentCode`, `Name`, `Category` (chuỗi), `Status`, `Notes`, `IsActive`, navigation tới các lần giao. Không thấy trường/quan hệ riêng cho chủ sở hữu, model/serial, địa điểm, tài liệu hay lịch sử bảo trì.
- [EquipmentStatus.cs](../Models/EquipmentStatus.cs#L5): chỉ có `Available`, `InUse`, `Maintenance`.
- [EquipmentAssignment.cs](../Models/EquipmentAssignment.cs#L6): liên kết Equipment, Project, Task tùy chọn, Identity user nhận, người giao, thời điểm giao, thời điểm/người thu hồi và ghi chú.
- `Equipment` không có `ProjectId`; phạm vi dự án chỉ gắn với một lần bàn giao. Nhân viên và đội thi công không phải FK trực tiếp của lần bàn giao.

## Service

[EquipmentService.cs](../Services/EquipmentService.cs#L10) thực hiện:

1. `SaveAsync`: kiểm tra trùng mã, tạo/sửa danh mục; chặn chuyển `InUse` sang trạng thái khác khi chưa thu hồi (`:43`). Không có actor ID hay kiểm tra quyền/scope ở service.
2. `AssignAsync`: chỉ nhận thiết bị hoạt động/sẵn sàng; xác nhận Project tồn tại và chưa archive, Identity user tồn tại/đang hoạt động (`:72`); nếu có Task thì kiểm tra Task thuộc Project đã chọn (`:81`). Không kiểm tra trạng thái `Completed`/`Cancelled` của Project, membership, nhân viên hoạt động, đội thi công hoặc quyền của người thao tác.
3. Khi giao, chuyển thiết bị sang `InUse`, tạo assignment và lưu (`:88`–`:98`).
4. `ReturnAsync`: từ chối assignment không tồn tại/đã thu hồi; gán `ReturnedAt`, `ReturnedById`, đưa thiết bị về `Available` và giữ dòng assignment (`:110`–`:118`).
5. `SetStatusAsync`: chặn đổi trạng thái khỏi `InUse`, nhưng không nhận actor hay kiểm tra scope (`:133`–`:138`).

## Controller và UI

- [EquipmentController.cs](../Controllers/EquipmentController.cs#L14): quyền controller áp dụng đồng nhất cho `Admin`, `Project Director`, `Site Manager`; các action POST có `[ValidateAntiForgeryToken]`. Không thấy authorization theo dự án tại từng action.
- `Index` nạp toàn bộ Equipment và mọi assignment chưa thu hồi (`:20`–`:34`), không lọc scope người dùng.
- `LoadOptionsAsync` lấy toàn bộ Project chưa archive, Task chưa Cancelled và Identity user hoạt động (`:153`–`:165`). Task dropdown không lọc theo Project đã chọn; service vẫn chặn Task khác project khi submit. Project đã Completed/Cancelled nhưng chưa archive có thể xuất hiện.
- [Index.cshtml](../Views/Equipment/Index.cshtml#L4) hiển thị danh mục, thiết bị đang dùng và nút thu hồi. [Assign.cshtml](../Views/Equipment/Assign.cshtml#L10) là form bàn giao. [\_Form.cshtml](../Views/Equipment/_Form.cshtml#L1) chứa mã/tên/nhóm/trạng thái/ghi chú. Link trang được thêm trong [\_Layout.cshtml](../Views/Shared/_Layout.cshtml#L47).
- `IEquipmentService` được DI đăng ký tại [Program.cs](../Program.cs#L59).

## SQLite và migration

- [ApplicationDbContext.cs](../Data/ApplicationDbContext.cs#L619): unique index trên `EquipmentCode`; các quan hệ assignment tới Equipment, Project, Task và Identity được cấu hình từ dòng 623 trở đi.
- [InitialSqlite.cs](../Migrations/20261111092125_InitialSqlite.cs#L15) tạo bảng `Equipment`; dòng 34 tạo `EquipmentAssignments`; unique index mã thiết bị tại dòng 59. Assignment có FK: Task xóa thì `TaskId` thành null; Project/Equipment/Identity user dùng `RESTRICT`.
- `Migrations.SqlServer/20261111084345_AddEquipmentManagement.cs` là migration nhánh SQL Server riêng, không phải migration đang thể hiện DB SQLite.
- Đọc `__EFMigrationsHistory` qua SQLite URI `mode=ro&immutable=1`: DB đang có 11 migration đến `20261125102506_Task08MaterialsCompletion`; chưa có migration riêng mang tên TASK-09. Bảng Equipment đã nằm trong `InitialSqlite`.

## Ảnh chụp DB chính (chỉ đọc)

Tệp được đọc: `Data/Databases/ConstructionProjectManagement.db`. Kết nối SQLite đặt `mode=ro&immutable=1` và `PRAGMA query_only=ON`.

- Equipment: **2**; cả hai đang `Status=1` (`InUse`).
- Assignment chưa thu hồi: **2/2**; cả hai Project code `T05F26-A`, Task #4 và #20; cả hai có `ReturnedAt = NULL`.
- `T05F26-EQ-01` gắn Worker có Employee `T07-WORKER` đang hoạt động.
- `TASK07-EQ-01` gắn Employee `T07-RETIRED` đã nghỉ (`Employee.IsActive=0`), trong khi Identity user liên kết vẫn `IsActive=1`; đây là tình huống dữ liệu cần chú ý cho vòng đời nghỉ việc.
- Các bảng liên quan được đếm để mô tả bối cảnh: 21 Employees, 8 ConstructionTeams, 14 TeamMembers, 73 ProjectMembers, 23 Tasks, 1 ConstructionLog.
- `integrity_check` trả `ok`, FK check không có vi phạm theo lần kiểm tra đã thực hiện.

## Kết luận

Mô hình đủ cho danh mục đơn giản và bàn giao/thu hồi theo user/project/task; chưa phải mô hình quản lý vòng đời tài sản đầy đủ. Xem [03_CROSS_MODULE_INTEGRATION.md](./03_CROSS_MODULE_INTEGRATION.md) và [06_RISKS_AND_GAPS.md](./06_RISKS_AND_GAPS.md) để biết các liên kết còn thiếu.
