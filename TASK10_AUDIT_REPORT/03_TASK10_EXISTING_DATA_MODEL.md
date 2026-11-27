# TASK-10 — Data model và schema hiện hữu

## Cách đối chiếu schema an toàn

- [ApplicationDbContext](../Data/ApplicationDbContext.cs#L100) ánh xạ bốn DbSet; FK tại [mapping](../Data/ApplicationDbContext.cs#L711); [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs#L35) tạo bảng/index. `Program.cs` dùng SQLite, khác với một số tài liệu SQL Server lịch sử.
- Đã đọc **chỉ schema** `Data\Databases\ConstructionProjectManagement.db` bằng SQLite `mode=ro&immutable=1`, `PRAGMA table_info`, `foreign_key_list`, `index_list`; không truy vấn hàng nghiệp vụ hoặc `__EFMigrationsHistory`. WAL có kích thước 0 trước và sau đọc; `-shm` tồn tại. Immutable không xem WAL, và do môi trường có thể dùng chung, không bảo đảm đây là snapshot nhất quán nếu có ghi đồng thời; kết quả phản ánh cấu trúc file chính tại thời điểm đọc. Không chứng nhận migration history hay nội dung thực tế.
- Bốn bảng và các cột/FK/index dưới đây được schema file chính xác nhận. Index FK đều **không unique**; không thấy unique pending-inspection qua danh sách index. Không đánh đồng annotation `MaxLength` với ràng buộc độ dài SQLite.

## Entity đã có nhưng hỗ trợ một phần

| Entity và mục đích | PK, FK, thuộc tính | Enum, ràng buộc, history/tài liệu |
|---|---|---|
| [Incident](../Models/Incident.cs#L6): báo sự cố | `Id` INTEGER PK; `ProjectId` bắt buộc → Projects RESTRICT; `TaskId` tùy chọn → Tasks SET NULL; `AssignedToId` tùy chọn và `ReportedById` bắt buộc → Users RESTRICT. `Title`, `Description`, `Priority`, `Status`, `Resolution`, `CreatedAt`, `ResolvedAt`. | `IncidentPriority`: Low/Medium/High/Critical; `IncidentStatus`: Open/InProgress/Resolved/Closed. Entity có `MaxLength`; service tạo chỉ xác minh project/task. Không thấy entity history/attachment riêng hoặc luồng xử lý/đóng tại Quality. |
| [RfiRequest](../Models/RfiRequest.cs#L6): câu hỏi và một câu trả lời | `Id` PK; project RESTRICT, task tùy chọn SET NULL, `CreatedById` và `RespondedById` → Users RESTRICT. `Subject`, `Question`, `Response`, `CreatedAt`, `RespondedAt`. | `RfiStatus`: Open/Answered/Closed. Mỗi bản ghi chỉ có một response hiện thời; phản hồi lại ghi đè; chưa thấy lịch sử trao đổi hoặc liên kết document/recipient riêng. |
| [InspectionRequest](../Models/InspectionRequest.cs#L6): yêu cầu nghiệm thu task | `Id` PK; Project, Task, RequestedBy, InspectedBy → FK RESTRICT, task/project/requester bắt buộc. `Result`, `ResultNotes`, `CorrectiveAction`, `RequestedAt`, `InspectedAt`. | `InspectionResult`: Pending/Passed/Failed; service kiểm tra task cùng project, yêu cầu inspection, điều kiện lifecycle, kết quả và corrective action. Không có FK checklist/tài liệu/vật tư/thiết bị. |
| [InspectionHistory](../Models/InspectionHistory.cs#L5): ghi nhận kết quả | `Id` PK; `InspectionRequestId` → InspectionRequests CASCADE; `InspectedById` → Users RESTRICT; `Result`, `Notes`, `InspectedAt`. | Lịch sử kết quả, không phải audit mọi trường/thao tác. CASCADE khi xóa request là hành vi schema, không chứng minh đang có UI xóa. |

Tất cả PK là INTEGER; các cột enum lưu INTEGER. Mỗi FK nêu trên có index đơn cột không unique trong schema đã đọc. Không có composite FK buộc `Task.ProjectId == record.ProjectId`; kiểm soát này được thực hiện ở service/controller, tùy luồng. Không có bằng chứng về constraint DB unique cho một Pending inspection/task; code kiểm tra trước khi thêm, task concurrency là cơ chế khác.

## Thực thể và dữ liệu nguồn có thể tham chiếu

- [Project](../Models/Project.cs#L5): PK Id, PM, client, trạng thái, `IsArchived`, `Location` dạng text; chưa thấy entity Site riêng trong model khảo sát. [ProjectMember](../Models/ProjectMember.cs) và [ApplicationUser](../Models/ApplicationUser.cs) là nguồn membership và tài khoản.
- [WorkItem](../Models/WorkItem.cs#L5), [Task](../Models/Task.cs#L9), TaskAssignment, TaskProgressHistory, TaskAuditLog và TaskComment: nguồn WBS, công việc, lịch sử và blocker. Inspection bắt buộc gắn Task; WBS hiện đi gián tiếp qua Task.WorkItemId.
- [ProjectDocument](../Models/ProjectDocument.cs#L5) và DocumentVersion/DocumentAuditLog/DocumentApprovalLog: kho hồ sơ, phiên bản và phê duyệt hiện có; không thấy FK trực tiếp từ ba entity Quality đến tài liệu. Tái sử dụng phải tôn trọng scope/authorization tài liệu.
- Employee/ConstructionTeam/TeamMember: nguồn nhân sự/đội; Incident dùng User ID, không có FK đội/nhân chứng.
- Material/MaterialRequest/MaterialTransaction và Equipment/EquipmentAssignment/EquipmentMaintenanceLog: nguồn tồn/cấp phát và lifecycle thiết bị; chưa thấy FK trực tiếp từ Quality đến các nguồn này.
- [ConstructionLog](../Models/ConstructionLog.cs#L8): Project, `Issues` văn bản, vật tư/thiết bị văn bản và `EquipmentId` tùy chọn; không có FK Incident/RFI/Inspection.

## Thực thể ứng viên — chỉ đề xuất, chưa quyết định

Chưa tìm thấy class Quality chuyên biệt trong `Models` cho IncidentCategory/Severity/Investigation/Action/Attachment/History, RfiResponse/Recipient/Attachment/History, InspectionChecklist/Item/Attachment, AcceptanceRecord, PunchList, NonConformance. `CorrectiveAction` hiện là chuỗi của InspectionRequest, không phải entity. Các tên trên là **ứng viên cần xác nhận**, không mặc định mỗi tên phải thành bảng; cân nhắc dùng liên kết DocumentVersion, Task/blocker hoặc entity riêng theo [08](08_TASK10_BUSINESS_QUESTIONS.md). Không tạo migration trong audit.
