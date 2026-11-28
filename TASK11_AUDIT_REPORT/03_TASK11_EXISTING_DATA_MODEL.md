# 03 — Mô hình dữ liệu hiện có và phương án tham khảo

Audit chỉ đọc, 28/11/2026. Không tạo entity, migration hoặc schema mới.

## 1. SQLite quan sát trực tiếp

Mở năm tệp bằng SQLite URI `mode=ro&immutable=1`, đặt `PRAGMA query_only=ON`; chỉ SELECT/PRAGMA đọc. Tại thời điểm đọc, WAL của cả năm bằng 0 byte hoặc không có. Nếu app khác ghi đồng thời, số lượng bên dưới chỉ là quan sát tại thời điểm audit, không phải chứng nhận backup giao dịch.

| DB | Số bảng ứng dụng/Identity/migration (không sqlite_*) | Incident / RFI / Inspection / History | Migration mới nhất |
|---|---:|---|---|
| [DB test workspace](../ConstructionProjectManagement.Task10Test.db) | 62 | 0 / 0 / 0 / 0 | `20261128065458_Task10ConstructionLogWorkflow` |
| [DB cấu hình mặc định](../Data/Databases/ConstructionProjectManagement.db) | 62 | 0 / 0 / 4 / 3 | Cùng TASK-10 |
| [Backup TASK-09](../backups/task09/ConstructionProjectManagement.db) | 54 | 0 / 0 / 4 / 3 | `20261125102506_Task08MaterialsCompletion` |
| [Snapshot TASK-08](../backups/task08-20261125-183256/ConstructionProjectManagement.snapshot.db) | 53 | 0 / 0 / 4 / 3 | `20261125074638_Task07HrAndTeamsCompletion` |
| [Raw backup TASK-08](../backups/task08-20261125-183256/raw/ConstructionProjectManagement.db) | 53 | 0 / 0 / 4 / 3 | Cùng TASK-07 |

Cả năm có bốn bảng Quality; `foreign_key_check` không có lỗi. Query join Project/Task của Incident/RFI/Inspection không thấy mismatch. **Không có dữ liệu Incident/RFI** trong các DB này; không có căn cứ đánh giá chất lượng dữ liệu thực hay lịch sử xử lý hai nhóm đó.

DB test có dữ liệu diary TASK-10 nhưng không có sample Quality. Không seed bổ sung trong lần audit.

## 2. Bốn entity đã tồn tại

### Incident — hiện có nhưng chưa đủ workflow

Nguồn: [entity, dòng 6–24](../Models/Incident.cs#L6), [DbContext, dòng 801–812](../Data/ApplicationDbContext.cs#L801), [InitialSqlite, dòng 35](../Migrations/20261111092125_InitialSqlite.cs#L35).

- PK: `Id INTEGER` tự tăng.
- Required: `ProjectId`, `Title`, `Description`, `Priority`, `Status`, `ReportedById`, `CreatedAt`.
- Optional: `TaskId`, `AssignedToId`, `Resolution`, `ResolvedAt`.
- Entity MaxLength: Title 200; Description/Resolution 4000.
- FK Project → Restrict; Task → SetNull; AssignedTo/ReportedBy → AspNetUsers Restrict.
- Trạng thái int: Open=0, InProgress=1, Resolved=2, Closed=3. Priority Low=0, Medium=1, High=2, Critical=3.
- Index không unique: ProjectId, TaskId, AssignedToId, ReportedById.
- Chưa có IncidentCode, category, severity riêng, location/site, occurred time riêng, deadline, history, attachment, concurrency token.
- Resolution/ResolvedAt hiện chỉ là khả năng schema; không có service ghi hai field này.

### RfiRequest — hiện có nhưng response chỉ một giá trị

Nguồn: [entity, dòng 6–23](../Models/RfiRequest.cs#L6), [DbContext, dòng 814–825](../Data/ApplicationDbContext.cs#L814), [InitialSqlite, dòng 38](../Migrations/20261111092125_InitialSqlite.cs#L38).

- PK `Id INTEGER` tự tăng.
- Required: ProjectId, Subject, Question, Status, CreatedById, CreatedAt.
- Optional: TaskId, Response, RespondedById, RespondedAt.
- Entity MaxLength: Subject 200; Question/Response 4000.
- FK Project → Restrict; Task → SetNull; CreatedBy/RespondedBy → AspNetUsers Restrict.
- Status Open=0, Answered=1, Closed=2. Không có business code, priority hay deadline.
- Index không unique: ProjectId, TaskId, CreatedById, RespondedById.
- Không có RfiResponse row, revision, assignment/reviewer/history/comment, tài liệu hoặc nhiều Task.

### InspectionRequest — nền tảng kiểm tra Task

Nguồn: [entity, dòng 6–24](../Models/InspectionRequest.cs#L6), [DbContext, dòng 827–838](../Data/ApplicationDbContext.cs#L827), [InitialSqlite, dòng 36](../Migrations/20261111092125_InitialSqlite.cs#L36).

- PK `Id INTEGER` tự tăng; TaskId và ProjectId bắt buộc.
- Required RequestedById, RequestedAt, Result. Optional ResultNotes, CorrectiveAction, InspectedById, InspectedAt.
- Result Pending=0, Passed=1, Failed=2; **Result đồng thời được dùng như trạng thái**, không có workflow status riêng.
- FK Project/Task/RequestedBy/InspectedBy đều Restrict.
- Index không unique: ProjectId, TaskId, RequestedById, InspectedById.
- MaxLength notes/action 4000 ở Entity; input model chưa đồng bộ.
- Không có InspectionCode, scheduled time, checklist, result theo tiêu chí, tiêu chuẩn, vị trí, formal acceptance approver.
- Một Task có nhiều request; app kiểm chỉ một Pending trước tạo mới. Không có unique partial index bảo đảm điều kiện Pending.

### InspectionHistory — lịch sử hạn chế, chưa hồ sơ nghiệm thu hoàn chỉnh

Nguồn: [entity, dòng 5–15](../Models/InspectionHistory.cs#L5), [DbContext, dòng 840–845](../Data/ApplicationDbContext.cs#L840), [InitialSqlite, dòng 42](../Migrations/20261111092125_InitialSqlite.cs#L42).

- PK Id; FK InspectionRequestId Cascade; InspectedById AspNetUsers Restrict.
- Result, Notes (4000), InspectedAt; không có corrective action snapshot, from/to status, actor name snapshot, reason, document version hay full snapshot.
- Hai index FK không unique.
- Collection 1:N có trong model; service hiện chỉ cho ghi khi request Pending nên luồng bình thường tạo một history kết quả cho mỗi request. Nhiều lần kiểm tra thường phải tạo request mới.
- Không có guard chống sửa/xóa history như Document/ConstructionLog; không có UI lịch sử.

**SQLite không tự thực thi giới hạn TEXT từ MaxLength.** Schema quan sát không có CHECK cho độ dài, enum, cùng Project/Task hoặc trạng thái. FK bảo đảm sự tồn tại của hai parent riêng, không bảo đảm Task thuộc Project của hồ sơ.

## 3. Dữ liệu nền có thể dùng lại, không tạo master mới

| Entity / nguồn | PK/FK và dữ liệu | Vai trò cho TASK-11 |
|---|---|---|
| [ApplicationUser](../Models/ApplicationUser.cs#L5), [RoleNames](../Models/RoleNames.cs#L3) | User PK string; FullName/OrganizationName/IsActive; tám role Identity | Actor và tên snapshot; không tạo user/role system riêng |
| [Project](../Models/Project.cs#L5), [ProjectMember](../Models/ProjectMember.cs#L5) | Project PK int; UserId/EmployeeId, membership active, PM chính | Scope và read-only; chưa Site entity |
| [WorkItem](../Models/WorkItem.cs#L5) | ProjectId/ProjectPhaseId, cây WBS, IsArchived | Tham chiếu hạng mục; Quality hiện qua Task.WorkItemId, không FK WorkItem trực tiếp |
| [Task](../Models/Task.cs#L5) | ProjectId, WorkItemId?, RequiresInspection, status/%, Guid token | Công việc bị ảnh hưởng và hiệu lực nghiệm thu |
| [TaskAssignment](../Models/TaskAssignment.cs), [TaskDependency](../Models/TaskDependency.cs) | Task/User và Task/predecessor | Phân công/tiền nhiệm; không mặc định RFI = dependency |
| [TaskProgressHistory](../Models/TaskProgressHistory.cs), [TaskAuditLog](../Models/TaskAuditLog.cs), [TaskComment](../Models/TaskComment.cs) | TaskId, actor/time, before/after hoặc blocker | Tiến độ/bình luận tường thuật; không thay incident register |
| [ProjectDocument](../Models/ProjectDocument.cs#L5), [DocumentVersion](../Models/DocumentModels.cs#L5) | Document PK int, ProjectId?/ContractId?, category, version PK, storage/hash/approval | Tài liệu kỹ thuật/hồ sơ đã có; cần link Quality chưa tồn tại |
| [DocumentAuditLog/ApprovalLog/EditLock](../Models/DocumentModels.cs#L39) | FK Document/version/actor, lịch sử, lock | Tham khảo cơ chế lưu vết, không dùng approval tài liệu thay nghiệm thu |
| [Employee](../Models/Employee.cs), [ConstructionTeam](../Models/ConstructionTeam.cs#L5), [TeamMember](../Models/TeamMember.cs) | UserId, team ProjectId?, leader/member active | Người liên quan/đội khắc phục, chưa FK từ Quality tới employee/team |
| [Material](../Models/Material.cs), [MaterialTransaction](../Models/MaterialTransaction.cs#L6) | Material PK, stock; transaction Material/Project/Task?, signed quantity | Tham chiếu lô/giao dịch; chưa lot/quality quarantine riêng |
| [Equipment](../Models/Equipment.cs), [EquipmentAssignment](../Models/EquipmentAssignment.cs) | Equipment PK, assignment Project/Task/receiver/time | Thiết bị liên quan; không đổi trạng thái ngoài TASK-09 |
| [EquipmentMaintenanceLog](../Models/EquipmentMaintenanceLog.cs#L5) | EquipmentId, ProjectId?, MaintenanceType, thời điểm | Kiểm định/repair đã ở TASK-09; tránh xây lại |
| [ConstructionLog](../Models/ConstructionLog.cs#L5), [detail/history](../Models/ConstructionLogDetails.cs#L23) | Project, SiteArea text, Issue text, activity Task/WBS, attachment Document? | Nhật ký tường thuật/tham chiếu; chưa FK Quality |

## 4. Đề xuất entity mới hoặc mở rộng — NEED BUSINESS CONFIRMATION

Tất cả tên bên dưới là **phương án**, chưa tồn tại, không phải yêu cầu phải tạo đủ.

| Entity/phương án | PK và FK đề xuất | Thuộc tính chính, validation, status/audit |
|---|---|---|
| Mở rộng Incident | Giữ Id/Project/Task/user cũ; optional WorkItem/Equipment/Material theo scope | Code, category, severity, occurred time, SiteArea, due date, RowVersion; giữ giá trị enum cũ; chuyển trạng thái có reason/history |
| IncidentInvestigation (nếu cần) | Id; IncidentId; InvestigatorUserId | Cause, findings, started/completed time; Investigating/Completed; actor snapshot/history; không ghi PII tai nạn không cần thiết |
| IncidentAction hoặc CorrectiveAction | Id; IncidentId hoặc NCRId; ResponsibleUserId/TeamId? | Action, due date, evidence link, verification; Open/InProgress/Verified/Closed; hạn và trách nhiệm bắt buộc khi giao |
| NonConformanceReport (nếu tách NCR) | Id; ProjectId; IncidentId?/InspectionId?; Task/WorkItem? | Requirement violated, finding, disposition, root cause; code unique và workflow riêng; không coi mọi Incident là NCR |
| Mở rộng RfiRequest + RfiResponse | Request giữ Id; Response Id, RfiRequestId, ResponderUserId | Code/priority/deadline, nội dung response có revision; không overwrite phản hồi đã phát hành; approval/time/history |
| RfiAssignment/Reviewer (nếu cần nhiều người) | Id; RfiRequestId; UserId | Responsibility, due/assigned time, active interval; user thuộc project/đúng trách nhiệm; audit phân công |
| RfiTaskLink | Composite RfiRequestId/TaskId hoặc Id + unique pair | Nhiều Task; cùng project; impact note, không tự đổi Task |
| Mở rộng InspectionRequest | Giữ Id/Task/Project; InspectorUserId? | Code, scheduled time, location, stage, standard, workflow status riêng; readiness và kết quả không đồng nghĩa phê duyệt |
| InspectionChecklistItem/ResultItem | Id; InspectionRequestId; template item?; inspector | Criterion, measurement/unit, outcome, note; lưu snapshot tiêu chí; overall theo quy tắc được duyệt |
| PunchListItem | Id; InspectionRequestId; Task/WorkItem?; responsible user/team? | Defect/location/due date/evidence; Open/Corrected/Verified/Closed; không tự đóng theo Task Completed |
| ReinspectionRound (nếu cần) | Id; InspectionRequestId hoặc PunchListItemId; inspector | Round number, scheduled/actual time, result/notes; unique round; lưu mọi lần, không overwrite |
| AcceptanceRecord (nếu nghiệm thu chính thức riêng) | Id; ProjectId; InspectionRequestId?; WorkItem/Task? | Level, scope, decision, approver/time, minutes DocumentVersion; nhiều inspection có thể cần bảng link; khóa sau approval |
| Quality document links | Id hoặc composite pair; FK tới owner Quality và DocumentVersionId | Không generic ownerId thiếu FK nếu có thể tránh; same project + file access; snapshot phiên bản khi phát hành |
| History riêng từng aggregate | Id; FK Incident/Rfi/Inspection/Acceptance; ActorUserId | Action/from-to/reason/time/name snapshot/summary; append-only và concurrency; không dùng một audit thiếu parent FK |
| Cross-reference Diary–Quality | Id/unique pair; ConstructionLogId + Incident/Rfi/InspectionId | Tường thuật tham chiếu hồ sơ chính; chỉ cùng scope/project; không nhân đôi Incident |

Không tự đề xuất Site table bắt buộc: Project.Location và diary SiteArea hiện là text. Lựa chọn site master hay text cần chốt Q04.

## 5. Ràng buộc thiết kế cần giữ

- Không đổi PK/enum/legacy columns hoặc destructive backfill để ép thiết kế mới.
- Mã mới phải có chiến lược unique và cấp số cạnh tranh; unique theo Project hay global chưa được chốt.
- FK Restrict tới master liên module là phương án ưu tiên cho hồ sơ phát hành; hiện Incident/RFI Task SetNull phải được đánh giá tương thích trước khi thay đổi.
- DocumentVersion là ứng viên để giữ bản bằng chứng tại thời điểm phát hành; liên kết current version động có thể không đủ cho hồ sơ nghiệm thu đã khóa.
- Lịch sử tạo/ghi kết quả/phê duyệt phải commit cùng aggregate; file storage cần compensation nếu có upload, không tự xây kho tài liệu mới.
- Chưa chốt bất kỳ quan hệ bắt buộc hoặc cascade mới. Xem [Q49–51](10_TASK11_BUSINESS_QUESTIONS.md#17-database-và-lưu-trữ) và các phân tích riêng.
