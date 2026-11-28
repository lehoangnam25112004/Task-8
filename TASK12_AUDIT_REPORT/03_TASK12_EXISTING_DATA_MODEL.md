# 03 — Schema hiện có và phương án mở rộng tham khảo

## Nguồn sự thật

Đây là **schema từ source**, không phải kết quả truy vấn DB triển khai. Provider tại [Program](../Program.cs), dòng 12–16 là SQLite; [csproj](../ConstructionProjectManagement.csproj), dòng 13, 20–21 loại SQL Server migration khỏi compile và dùng EF SQLite.

[InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs), dòng 26–27 đã tạo `ProjectExpenses` và `ProjectHandovers`; không được đề xuất “tạo lần đầu” hai bảng đang có. SQLite lưu decimal theo mapping TEXT ở migration này; `HasPrecision(18,2)` không tự bảo đảm mọi giới hạn decimal ở SQLite. DB đang chạy đã áp migration nào, có dữ liệu/trùng/vi phạm không: **UNKNOWN**.

## Hai entity lõi — EXISTING

| Entity, nhóm | Thuộc tính scalar hiện có | PK/FK, validation, audit |
|---|---|---|
| [ProjectExpense](../Models/ProjectExpense.cs), Cost | Id, ProjectId, Category, Description, Amount, ExpenseDate, RecordedById | PK int Id; FK Project và ApplicationUser; Category max100, Description max300; date default local Today. Người ghi có FK nhưng không có CreatedAt/UpdatedAt/status/history/token |
| [ProjectHandover](../Models/ProjectHandover.cs), Handover | Id, ProjectId, Title, Notes, HandedOverById, ReceivedByName, HandoverDate, IsConfirmed, ConfirmedAt | PK int Id; FK Project và ApplicationUser bên giao; title max200, notes max4000, receiver max200. Receiver text không phải user/party FK; ConfirmedAt không xác định ai xác nhận |

[DbContext](../Data/ApplicationDbContext.cs), dòng 919–933 đặt amount precision(18,2), cả bốn FK `Restrict`. [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs), dòng 91–94 có index ProjectId/actor; không có unique code/source-event, currency, công trường, WBS, task, vật tư, thiết bị, tài liệu hoặc checklist.

## Nguồn tái sử dụng — EXISTING, không tạo lại

| Entity | Khóa, liên kết và dữ liệu hữu ích | Giới hạn |
|---|---|---|
| [Project](../Models/Project.cs), dòng 7–41 | Id, Budget, Status, IsArchived, ClientName, ProjectManagerId, Members/Phases | Budget một giá trị hiện hành; không budget baseline/currency. Không có ParentProjectId trong entity này |
| [ProjectMember](../Models/ProjectMember.cs), dòng 7–28 | Thành viên project/user, IsActive và dữ liệu phân công | Phải kiểm quyền theo nguồn DB; không thay bảng này bằng participant bàn giao |
| [Contract/ContractProject](../Models/ContractModels.cs), dòng 25–38 | ContractProject.Id, ContractId, ProjectId, AllocatedValue | Một hợp đồng liên kết nhiều dự án không đồng nghĩa có cây dự án chính/phụ; contract value không phải actual cost |
| [WorkItem](../Models/WorkItem.cs), dòng 7–37 | Id, ProjectId, ProjectPhaseId, ParentWorkItemId, WbsCode, Status | Không amount/budget allocation; chi phí WBS chưa có FK từ Expense |
| [Task](../Models/Task.cs), dòng 7–57 | Id, ProjectId, WorkItemId, ParentTaskId, Status, PercentComplete, RequiresInspection, ConcurrencyStamp | Không monetary cost; không định giá phần trăm |
| [Employee](../Models/Employee.cs), dòng 7–31; [ConstructionTeam](../Models/ConstructionTeam.cs), dòng 7–24 | Employee.Id/UserId, team project/member | Không đơn giá nhân công/lương trong hai model; không tự mở Payroll |
| [Material](../Models/Material.cs), dòng 7–33; [MaterialTransaction](../Models/MaterialTransaction.cs), dòng 8–41 | Global master stock; transaction MaterialId/ProjectId/TaskId/RequestId, Quantity, before/after, type/time | Không UnitPrice/valuation. `CurrentStock` global không phải chi phí hay tồn riêng từng project |
| [EquipmentAssignment](../Models/EquipmentAssignment.cs), dòng 9–47 | ProjectId/TaskId, handover/return actor/time/condition | Bàn giao thiết bị thuộc TASK-09, không thay thế project handover |
| [EquipmentMaintenanceLog](../Models/EquipmentMaintenanceLog.cs), dòng 7–19 | EquipmentId, nullable ProjectId, nullable Cost, performed/completed dates | Có chi phí bảo trì nhưng không định giá toàn bộ sử dụng/thuê thiết bị; phải quyết định khoản chưa gắn project |
| [ConstructionLogDetails](../Models/ConstructionLogDetails.cs), dòng 23–124 | Task/WorkItem activity, headcount, operating/downtime hours, material quantities/transaction, document FK, history | Số lượng/tường thuật không phải cost. Có snapshot danh tính/nguồn lực để giữ lịch sử, không ghi mới vào nhật ký từ report |
| [ProjectDocument](../Models/ProjectDocument.cs), dòng 5–20; [DocumentVersion](../Models/DocumentModels.cs), dòng 5–35 | Document/version IDs, approval, file metadata | Quyền phiên bản/file độc lập; file đã upload không tự được phép bàn giao/nghiệm thu |
| [InspectionRequest](../Models/InspectionRequest.cs), dòng 8–37 | ProjectId, TaskId, Result, requester/inspector, acceptance actor/time/documentversion, RowVersion | Latest Passed và Acceptance là hai điều kiện khác nhau |
| [PunchListItem](../Models/PunchListItem.cs), dòng 7–23 | IncidentId hoặc InspectionRequestId, assignee, status/resolution/verification/history | Chưa FK ProjectHandover. Suy project qua parent hợp lệ, không trộn punch ngoài project |
| [QualityDocumentLink](../Models/QualityDocumentLink.cs), dòng 7–22 | Parent Incident/RFI/Inspection, ProjectDocumentId, DocumentVersionId, actor/time | Không phải link bàn giao hiện có |

Reporting hiện dùng [DashboardViewModel](../ViewModels/DashboardViewModel.cs), dòng 3–17 và query [DashboardService](../Services/DashboardService.cs), dòng 9–57, **không có bảng report tổng hợp riêng trong luồng này**.

## EXISTING NEEDS EXTENSION — chỉ phương án, chưa phê duyệt

| Entity hiện có | Mở rộng có thể cần | Ràng buộc |
|---|---|---|
| ProjectExpense | Code, cost date/currency basis, nguồn/dedup, optional WorkItemId/TaskId, reviewer/confirmed/status nếu cần, UpdatedAt/By, token | Giữ Id và tất cả cột cũ. Không tự gán legacy “Approved”, không bổ sung payment fields |
| ProjectHandover | Code/type/scope, receiver actor/party + snapshot, workflow, reviewer/confirmed actor, token | Giữ IsConfirmed/ConfirmedAt và receiver text cũ; mapping boolean/status cần quyết định |
| Project.Budget | Baseline/version hoặc allocation qua bảng bổ sung | Không đổi Budget thành contract value, không ghi đè budget cũ bằng suy diễn |

FK WBS/task/source phải cùng project ở service, không chỉ kiểm “ID tồn tại”. FK sang master dùng Restrict theo pattern hiện có; cấu hình cascade cho detail/history phải cân nhắc giữ hồ sơ bất biến. Không tạo cột công trường trỏ tới entity chưa xác nhận: Project.Location/diary.SiteArea là text, chưa đủ căn cứ coi là master Site.

## PROPOSED NEW — không phải schema đã triển khai

| Tên tham khảo, nhóm | Mục đích; PK/FK dự kiến | Validation/audit cần quyết định |
|---|---|---|
| CostCategory, Cost | Danh mục nếu bỏ text tự do; int Id/code | Unique normalized code, active; mapping legacy không tự gộp |
| ProjectBudgetVersion / CostAllocation, Cost | Baseline và phân bổ; Id, ProjectId, optional WorkItemId/TaskId, amount/version | Cùng project, tổng allocation, decimal/currency, người duyệt, version bất biến |
| CostSourceLink, Cost | PK Id; FK ExpenseId, source module/key, source version | Unique source-event sau khi chốt quy tắc; không tạo ledger kế toán |
| CostHistory, Cost | PK Id; FK ExpenseId, actor/time/action/reason/old-new snapshot | Correction append-only, bảo vệ sửa/xóa; không bịa audit legacy |
| HandoverItem, Handover | PK Id; FK HandoverId, optional Task/WorkItem, quantity/unit/snapshot | Cùng project, phạm vi nhận không trùng; không tự đổi Task/WBS |
| HandoverParticipant, Handover | PK Id; FK HandoverId, optional User/Party, role/name snapshot | Không thay membership; receiver ngoài hệ thống cần căn cứ xác nhận |
| HandoverChecklistItem, Handover | PK Id; FK HandoverId/template version, outcome/evidence/checker/time | Không mặc định mọi loại cùng checklist; evidence source có quyền |
| ChecklistTemplateVersion, Handover | PK Id; template code/type/version, item definition, effective time | Giữ phiên bản đã phát hành; quản trị/ngày hiệu lực cần chốt |
| HandoverDocumentLink, Handover | PK Id; FK HandoverId/DocumentVersionId, linker/time | Cùng project, có quyền xem, approved/version đúng điều kiện; không sao chép file |
| HandoverInspectionLink, Handover | PK Id; FK HandoverId/InspectionRequestId, linker/time | Cùng project, latest/Acceptance đúng phạm vi; không thay requester/result |
| HandoverHistory, Handover | PK Id; FK HandoverId, actor/time/from-to/reason/version snapshot | Append-only; không sửa requester Quality |
| ReportDefinition, Reporting, **optional** | PK Id; code/template version, filter schema, field policy | Chỉ nếu cần template; không mặc định report builder |
| ReportSnapshot, Reporting, **optional** | PK Id; optional DefinitionId, actor/time/filters/source revision/scope/retention | Chỉ khi cần chốt kỳ/frozen; bảo vệ tải lại, không copy toàn bộ module |

Các PK Id ở bảng đề xuất là khóa kỹ thuật tham khảo, không quyết định kiểu/unique index cuối. Status, CreatedAt/By, UpdatedAt/By và token cần chốt theo vòng đời: link/history giữ actor/time bất biến; master/budget/hồ sơ sửa được mới cần metadata cập nhật và concurrency. Cost/budget/handover status chưa được phê duyệt; report live không cần trạng thái lưu DB.

Các tên/PK/FK trên là phương án thiết kế để hỏi người dùng, không phải yêu cầu tạo tất cả. Báo cáo live ưu tiên query/DTO; chỉ lưu snapshot khi có lý do nghiệp vụ. Xem nhóm 20–21 trong [câu hỏi](10_TASK12_BUSINESS_QUESTIONS.md).
