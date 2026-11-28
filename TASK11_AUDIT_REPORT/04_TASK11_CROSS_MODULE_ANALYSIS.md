# 04 — Liên kết TASK-01 đến TASK-10 và phân định trách nhiệm

Chỉ đọc hiện trạng ngày 28/11/2026. “Có liên kết” phân biệt FK trực tiếp, quan hệ suy ra qua Task và chỉ cùng Project; không xem cùng Project là đã tích hợp nghiệp vụ.

## 1. Ma trận từng module

| Module | Entity/FK hiện có và service | Điều đã có | Ranh giới / việc cần xác nhận |
|---|---|---|---|
| TASK-01 Identity | [Incident](../Models/Incident.cs#L6): ReportedBy/AssignedTo; [RFI](../Models/RfiRequest.cs#L6): CreatedBy/RespondedBy; [Inspection](../Models/InspectionRequest.cs#L6): RequestedBy/InspectedBy; đều FK AspNetUsers | [QualityController.CurrentAccess](../Controllers/QualityController.cs#L234) đọc role DB; [TaskAccess](../Services/TaskAccess.cs#L29) kiểm actor active | Dùng tám role và Identity hiện có. Chưa actor name snapshot trong Quality history; không tạo tài khoản/role riêng |
| TASK-02 Project | Ba aggregate Quality có ProjectId; [TaskAccess](../Services/TaskAccess.cs#L43) đọc PM chính/member active | Lọc danh sách/options và chặn ghi dự án archived/completed/cancelled | PD scoped ở Quality, global ở diary: không tự thống nhất thành global. Không có Site/entity liên kết dự án chính–phụ riêng; cần Q04/Q43 |
| TASK-03 Contract/Document | [ProjectDocument](../Models/ProjectDocument.cs#L5), [DocumentVersion](../Models/DocumentModels.cs#L5), ContractProjects, approval/audit/lock | [ProjectDocumentService](../Services/ProjectDocumentService.cs#L627) xem/tải phiên bản đúng scope, quyền và đường dẫn; categories Quality/Acceptance | Quality không có FK Document/Version/Contract. Duyệt PDF không thay nghiệm thu Task; tham chiếu version thay vì sao chép metadata/storage |
| TASK-04 WBS | [Task.WorkItemId](../Models/Task.cs#L13) → [WorkItem](../Models/WorkItem.cs#L5) → Phase/Project | Quality.TaskId có thể truy về WBS | Không direct WorkItemId ở Quality; không thể gắn hồ sơ WBS không có Task. Không tự đổi WBS.Status theo inspection |
| TASK-05 Work | Ba Quality.TaskId, trong đó Inspection bắt buộc; [TaskService](../Services/TaskService.cs#L133) tạo inspection khi Edit chuyển PendingInspection | Kiểm cùng Project, RequiresInspection, latest result; TaskAssignment giữ người thực hiện | Không tự tạo corrective Task hay pause Task khi Incident/RFI. TaskService giữ nguồn quản lý metadata/assignment |
| TASK-06 Tracking | [TaskLifecycle](../Services/TaskLifecycle.cs#L11), [ProgressService](../Services/ProgressService.cs#L89), TaskProgressHistory/TaskAuditLog/TaskComment/Dependency | Gửi inspection từ Progress; Passed → Completed/100, Failed → NeedsRework/<100 nếu cần; ghi lịch sử; dependency chặn tiến độ | Blocker comment là trao đổi, không phải Incident/NCR. RFI chưa có deadline/impact; không dùng RFI unanswered tự động như predecessor |
| TASK-07 HR/Teams | Quality assignee/inspector là User, chưa Employee/Team FK; [EmployeeService](../Services/EmployeeService.cs#L221) cảnh báo Incident đang giao khi nghỉ việc | Employee/User, Team/Project, TeamMember dùng lại được | Nghỉ việc không tự chuyển Incident cho người khác; chưa action reassignment. Nhân sự liên quan sự cố khác người có quyền xử lý |
| TASK-08 Materials | [MaterialTransaction](../Models/MaterialTransaction.cs#L6) có Project/Task/Material; request/item/audit hiện có | Có nguồn giao dịch và chứng từ để đối chiếu | Không Quality.MaterialId/transaction link; chưa lot/quarantine/rejected-stock workflow. Incident/inspection không được tự trừ/hoàn tồn; nghiệp vụ kho thuộc MaterialService |
| TASK-09 Equipment | [EquipmentAssignment](../Models/EquipmentAssignment.cs), [EquipmentMaintenanceLog](../Models/EquipmentMaintenanceLog.cs#L5), [EquipmentService](../Services/EquipmentService.cs#L336) | MaintenanceType `Inspection` ghi kiểm định/bảo trì; bàn giao/thu hồi/status/audit hiện có | Kiểm định thiết bị không phải RFI thông tin hay nghiệm thu Task. Không gọi status update/return từ Quality chưa được chốt |
| TASK-10 Diary | [ConstructionLog.Issues](../Models/ConstructionLog.cs#L21), [Activity/Attachment](../Models/ConstructionLogDetails.cs#L23): Task/WBS, ảnh, ProjectDocument? | Tường thuật theo ngày, ảnh và reference module khác; workflow/audit riêng | Không IncidentId/RfiId/InspectionId trên diary/detail; chỉ text. Không tự chuyển Issues thành Incident độc lập hoặc dùng diary approval thay Quality approval |

## 2. Nguồn chính và dữ liệu tham chiếu

| Loại thông tin | Nguồn chính hiện có/đề xuất | Không được đồng nhất |
|---|---|---|
| Sự cố đang theo dõi | Incident nếu TASK-11 được hoàn thiện | Issues text và TaskComment không phải hồ sơ xử lý thứ hai |
| Câu hỏi kỹ thuật/phản hồi | RfiRequest; response history là đề xuất | Comment/log không thay register RFI; response không tự là change order |
| Kết quả kiểm tra Task | InspectionRequest mới nhất; InspectionHistory giới hạn | Document.ApprovalStatus không phải Passed; diary Confirmed không phải Task accepted |
| Trạng thái/% và lịch sử công việc | Task + TaskLifecycle + ProgressHistory/Audit | Khối lượng diary không tự thành PercentComplete |
| Tệp và phiên bản hồ sơ | ProjectDocument/DocumentVersion | Không tạo DocumentManager mới cho TASK-11 |
| Tồn/biến động vật tư | Material/MaterialTransaction | “Không đạt” không tự đổi tồn, xuất hay Receipt |
| Thiết bị/bàn giao/bảo trì | Equipment/Assignment/MaintenanceLog | Incident thiết bị không tự thu hồi hay chuyển Maintenance |
| Nhân sự/thành viên | Identity/Employee/ProjectMember/TeamMember | Người được nhắc tới trong sự cố không tự có quyền xem hồ sơ |

Các ranh giới diary nêu rõ ở [đặc tả TASK-10, dòng 10–33](../../01_task10_business_specification_md.md#L10). TASK-11 chỉ bổ sung liên kết khi được duyệt, không phá cột text/data legacy TASK-10.

## 3. Mười quan hệ nghiệp vụ cần đánh giá

| Tình huống | Hiện trạng xác minh | Phương án, chưa tạo FK/rule |
|---|---|---|
| 1 Incident → nhiều RFI | Không FK giữa hai entity | IncidentId? trên RFI nếu một nguồn; join table nếu nhiều Incident/RFI, Q17/Q46 |
| 2 RFI → nhiều Task | Chỉ TaskId nullable một Task | RfiTaskLink unique pair; cùng Project |
| 3 Tạo RFI từ Incident | Không action/service | Nút tạo reference có quyền; không copy Incident thành RFI tự động |
| 4 Incident → NCR/action | Chưa NCR/action entity | Tách NCR khi vi phạm requirement, action là việc khắc phục; không tạo NCR cho mọi incident |
| 5 Task → nhiều lần kiểm tra | Có 1:N InspectionRequest | Giữ lịch sử và quy tắc latest; round entity chỉ nếu cần |
| 6 Inspection Failed → nhiều Punch List | Chỉ CorrectiveAction text | PunchListItem N:1 request nếu cần theo dõi từng lỗi |
| 7 Punch List → nhiều reinspection | Chưa PunchList/Reinspection | Round/history độc lập không ghi đè lần cũ |
| 8 Acceptance → nhiều tài liệu | Chưa AcceptanceRecord/Document link | Join table tới DocumentVersion; giữ quyền tải tài liệu |
| 9 Incident ảnh hưởng acceptance | Chưa guard Incident trong RecordInspection | Link scope + cảnh báo hoặc hard gate theo severity, không tự bắt buộc |
| 10 RFI unanswered chặn inspection | Chưa guard RFI trong RecordInspection | Warning/explicit blocker flag; không khóa tất cả RFI mặc định |

Bằng chứng absence: [Incident](../Models/Incident.cs#L6), [RFI](../Models/RfiRequest.cs#L6), [Inspection](../Models/InspectionRequest.cs#L6), [QualityService, dòng 94–165](../Services/QualityService.cs#L94), cộng quét Models/Controllers/Services/ViewModels/Views. “Không tìm thấy” giới hạn ở worktree hiện tại, không phán đoán chức năng ngoài hệ thống.

## 4. Phụ thuộc ngoài TASK-01..10: Completion và Dashboard

- [CompletionService.ArchiveProjectAsync, dòng 52](../Services/CompletionService.cs#L52) chặn nếu Incident chưa Resolved/Closed, RFI chưa Closed hoặc có inspection Pending.
- [CreateHandoverAsync, dòng 33](../Services/CompletionService.cs#L33) chỉ kiểm Task mở; không cùng bộ điều kiện với Archive. Cần quyết định thời điểm nào Quality phải sạch.
- Incident chỉ được tạo Open, RFI chỉ Open → Answered; không có đường đóng hiện hành. Vì vậy UI có thể không đủ bước để hoàn thành Archive mà không can thiệp dữ liệu. Không “fix” bằng nới guard Completion.
- [DashboardService, dòng 39](../Services/DashboardService.cs#L39) đếm pending inspections; không có thống kê incident/RFI overdue/severity/response time.
- Không audit toàn bộ quyền Completion; chỉ ghi nhận phụ thuộc TASK-11. Không tự sửa module này.

## 5. Invariants cho bước triển khai sau khi xác nhận

1. Giữ entry point Quality/Task/Progress cùng một cơ chế hiệu lực nghiệm thu; không tạo hai trạng thái “đã nghiệm thu” mâu thuẫn.
2. Giữ thứ tự latest `(RequestedAt DESC, Id DESC)` và quyền ghi Pending cũ đã chốt; tách legacy correction khỏi workflow bình thường.
3. Kiểm project/scope trên mọi linked ID và file view/download; scope Quality không tự cấp quyền xem tài liệu.
4. Bất kỳ đổi Task %/status phải qua TaskLifecycle và transaction/history phù hợp; liên kết Incident/RFI thông thường chỉ tham chiếu.
5. Chọn nguồn chính cho mỗi issue và cho phép nhiều log tham chiếu cùng hồ sơ; không deduplicate bằng title hoặc text giống nhau.
6. Tái sử dụng user, Project, WBS, team, material, equipment, document hiện có; mọi mở rộng schema phải additive và có kế hoạch migration riêng sau duyệt.

Các lựa chọn được tập trung tại [Q46–48 và câu hỏi liên quan](10_TASK11_BUSINESS_QUESTIONS.md#16-liên-kết-task-01-đến-task-10).
