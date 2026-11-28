# 03 — Mô hình dữ liệu

Nguồn schema là code và migrations, **không** phải schema DB đang vận hành. [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs) dòng 24, 52–53 và [TASK09 migration](../Migrations/20261127064835_Task09EquipmentManagement.cs) dòng 168–172, 303–309.

## Entity hiện có

| Entity / PK, FK | Trường và quan hệ | Giới hạn/validation |
|---|---|---|
| [ConstructionLog](../Models/ConstructionLog.cs) `Id` | `ProjectId→Project`, `CreatedById→ApplicationUser`, `EquipmentId?→Equipment`; `LogDate`, `CreatedAt`; text `Weather`, `Workforce`, `WorkPerformed`, `MaterialsUsed`, `EquipmentUsed`, `Issues`; một cặp `AttachmentFileName`/`AttachmentStorageName`. | MaxLength lần lượt 100, 2000, 4000, 4000, 4000, 4000, 260, 500; VM yêu cầu Weather và WorkPerformed. `(ProjectId, LogDate)` index **không unique**, cho phép nhiều record theo code/migration. Không có status, version, updated-by, Task hoặc site. |
| [Project](../Models/Project.cs), [ProjectMember](../Models/ProjectMember.cs) | Project có `Location` text, `Status`, `IsArchived`, PM; membership có user, employee tùy chọn và active. | Chưa thấy entity site độc lập trong model nhật ký; `Location` không mô hình hóa nhiều công trường. Không mặc định thực tế dự án chỉ có một công trường. |
| [Task](../Models/Task.cs), [WorkItem](../Models/WorkItem.cs), [TaskProgressHistory](../Models/TaskProgressHistory.cs) | Task→Project, WorkItem?, assignments, ngày, %, status, concurrency; history trước/sau và lý do. | Nhật ký chưa nối Task hay WorkItem; history không phải nhật ký. |
| [Employee](../Models/Employee.cs), [ConstructionTeam](../Models/ConstructionTeam.cs), [TeamMember](../Models/TeamMember.cs) | Employee→Identity; team→Project?, leader?; membership nhân viên có `JoinedAt`, `LeftAt`, `IsActive`. | Không có FK sang nhật ký; membership không chứng minh có mặt trong ngày. |
| [MaterialTransaction](../Models/MaterialTransaction.cs), [Material](../Models/Material.cs) | Transaction→Material, Project, request?, Task?, người thực hiện; quantity và before/after. | Xuất kho không đồng nghĩa tiêu thụ; không suy ra số tiêu thụ từ giao dịch. |
| [EquipmentAssignment](../Models/EquipmentAssignment.cs), [Equipment](../Models/Equipment.cs) | Assignment→Equipment, Project, Task?, người nhận; thời điểm giao/trả và condition. | Nhật ký nối Equipment, **không** nối một assignment; link không chứng minh hoạt động trong ngày. |
| [ProjectDocument](../Models/ProjectDocument.cs), [DocumentVersion](../Models/DocumentModels.cs) | ProjectDocument có Project?/Contract?, versions, upload, audit, approval; preview/download ở [DocumentsController](../Controllers/DocumentsController.cs) dòng 363–391. | Chưa có FK giữa document và log; quyền tài liệu khác quyền nhật ký. |
| [Incident](../Models/Incident.cs), [InspectionRequest](../Models/InspectionRequest.cs) | Sự cố→Project/Task?; nghiệm thu→Project/Task và history. | Nhật ký chỉ có `Issues` text, không phải incident hay kết quả nghiệm thu. |

## Phác thảo cần chốt — không phải migration

| Phân loại | Đề xuất khái niệm, PK/FK và bất biến cần xác nhận |
|---|---|
| Mở rộng `ConstructionLog` | Giữ `Id` PK và legacy text; cân nhắc site/shift, state, updated-by/time, concurrency token. FK site chỉ nếu chốt site model; project và state kiểm trong service. Không đoán state cũ. |
| Mới `DiaryActivity` | PK Id, FK LogId, TaskId?/WorkItemId?, vị trí, khoảng thời gian, kết quả, quantity/unit nếu chốt; Task/WBS cùng project, thời gian hợp lệ; audit snapshot khi thay. Không tự cập nhật Task. |
| Mới `DiaryWorkforce` | PK Id, FK LogId/activity?, TeamId?/EmployeeId?, số lượng, vai trò/tình trạng nếu cần; kiểm membership theo thời điểm và trùng. Không thay chấm công; xác định lưu snapshot lịch sử. |
| Mới `DiaryEquipmentUsage` | PK Id, FK LogId/activity?, EquipmentId, AssignmentId?; thời gian hoạt động/ngừng, tình trạng và nguyên nhân nếu chốt; kiểm cùng dự án và khoảng ngày giao/trả theo quyết định. Không đổi lifecycle thiết bị. |
| Mới `DiaryMaterialUsage` | PK Id, FK LogId/activity?, MaterialId, quantity/unit, loại ghi nhận, liên kết transaction?; quantity và đơn vị hợp lệ; không tự xuất kho. |
| Mới `DiaryEvidenceLink` | PK Id, FK LogId và DocumentId/version?, mô tả, ngày/chụp, người ghi nhận; cùng project, kiểm quyền cả hai module; chính sách legacy image chưa chốt. |
| Mới `DiaryHistory` | PK Id, FK LogId, actor, action, thời điểm, before/after/reason; append-only; quyền xem và lưu trữ cần chốt. Workflow có thể cần transition history riêng; không dùng history tài liệu để giả mạo phê duyệt nhật ký. |
| Mới tùy chọn `ProjectSite` | PK Id, FK ProjectId, mã/tên/địa điểm/trạng thái; ràng buộc unique và lịch sử chỉ sau khi xác nhận nhiều công trường. |

Không có quyết định bắt buộc tạo tất cả bảng trên; mỗi đề xuất cần ma trận quyền, validation và migration/backfill được phê duyệt. Xem [17 nhóm câu hỏi](08_TASK10_BUSINESS_QUESTIONS.md).
