# TASK-10 — Liên kết TASK-01 đến TASK-09

| Task | Nguồn chính / bằng chứng | Quan hệ hiện có và điều cần xác nhận |
|---|---|---|
| 01 Identity | [RoleNames](../Models/RoleNames.cs#L3), [TaskAccess](../Services/TaskAccess.cs#L10) | Tài khoản User, tám role hiện có; Quality dùng vai trò, active user và project scope. Không tạo hệ quyền thứ hai. Vai trò nghiệp vụ riêng, tính độc lập và multi-role phải chốt; xem [06](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md). |
| 02 Project | [Project](../Models/Project.cs#L5), [TaskAccess](../Services/TaskAccess.cs#L28) | Project là nguồn trạng thái, PM, client, membership. Quality ghi khi không archived và không Completed/Cancelled. `Location` là text, chưa thấy Site riêng; không giả định Project Director toàn cục trong `TaskAccess`. |
| 03 Documents/Contracts | [ProjectDocument](../Models/ProjectDocument.cs#L5), [ProjectDocumentService](../Services/ProjectDocumentService.cs#L251) | Tài liệu có project/contract, phiên bản và log; Quality chưa có FK tài liệu. Cần xác nhận loại bằng chứng, phiên bản cố định hay mới nhất và kiểm tra quyền download riêng; RFI kỹ thuật không tự động là sửa đổi hợp đồng. |
| 04 WBS | [WorkItem](../Models/WorkItem.cs#L5), [Task](../Models/Task.cs#L13) | WBS là nguồn phân rã; Quality liên hệ WBS **gián tiếp** qua Task nếu task có WorkItemId. Chưa có nghiệm thu WBS độc lập trong model Quality. |
| 05 Task | [TaskLifecycle](../Services/TaskLifecycle.cs#L63), [QualityService](../Services/QualityService.cs#L62) | Task sở hữu trạng thái, tiến độ, dependencies và RequiresInspection; kiểm tra Project/Task cùng dự án. Tránh luồng mới đi vòng lifecycle hoặc biến RFI thành Task. |
| 06 Progress | [ProgressService](../Services/ProgressService.cs#L87), [TaskCommentService](../Services/TaskCommentService.cs#L51), [TaskLifecycle](../Services/TaskLifecycle.cs#L85) | Có tạo inspection từ progress; task progress history/audit ghi thay đổi; blocker là comment và không tự động là Incident/RFI. Cần chốt liệu RFI/sự cố có chặn tiến độ, và liên kết hay tái sử dụng blocker. |
| 07 HR/Team | [EmployeeService](../Services/EmployeeService.cs#L221), [ConstructionTeam](../Models/ConstructionTeam.cs) | Employee/Team là nguồn nhân sự; nghỉ việc đếm Incident mở được giao và cảnh báo, không tự chuyển incident theo đoạn đã xem. Chốt điều tra viên, nhân chứng, bàn giao và nhân sự nghỉ việc. |
| 08 Materials | [MaterialRequest](../Models/MaterialRequest.cs#L10), [MaterialTransaction](../Models/MaterialTransaction.cs#L18), [MaterialService](../Services/MaterialService.cs) | Nguồn phiếu, tồn và giao dịch là TASK-08. Không thấy FK Incident/Inspection tới vật tư. Chốt inspection đầu vào/không đạt có ảnh hưởng xuất/tồn không; không tự sửa tồn hay tạo giao dịch giả. |
| 09 Equipment | [EquipmentAssignment](../Models/EquipmentAssignment.cs#L10), [EquipmentService](../Services/EquipmentService.cs#L344), [ConstructionLogService](../Services/ConstructionLogService.cs#L27) | TASK-09 sở hữu trạng thái, bàn giao/trả/bảo trì; maintenance type `Inspection` là kiểm tra thiết bị, không tự đồng nghĩa Quality inspection. Nhật ký cho phép liên kết thiết bị từng được giao cùng project và giữ text legacy; cần chốt Incident thiết bị có tác động trạng thái không. |

## Tích hợp bổ sung: nhật ký và hoàn thành

[ConstructionLog](../Models/ConstructionLog.cs#L8) có `Issues` tự do và ảnh, nhưng chưa thấy FK trực tiếp Quality. [CompletionService](../Services/CompletionService.cs#L31) tạo bàn giao theo task mở; [ArchiveProjectAsync](../Services/CompletionService.cs#L51) còn kiểm tra Incident/RFI/Inspection. Chốt mối quan hệ nghiệm thu công việc, nghiệm thu cấp dự án và hồ sơ bàn giao; không đồng nhất chúng.

## Nguyên tắc đề xuất

Giữ một nguồn chính cho mỗi nghiệp vụ; Quality chỉ tham chiếu ID/phiên bản đã được kiểm tra scope và thống nhất dự án. Không nhân bản dữ liệu tiến độ/tồn/trạng thái thiết bị, không xóa lịch sử các module cũ, không mở rộng quyền tài liệu ngầm. Đây là hướng thiết kế để thảo luận, không thay thế quyết định người dùng.
