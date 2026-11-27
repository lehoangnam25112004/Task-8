# TASK-09 — Rà soát tích hợp liên module

## Sơ đồ quan hệ hiện trạng

```text
Equipment (danh mục toàn cục)
  └── EquipmentAssignment
       ├── Project (bắt buộc)
       ├── Task (tùy chọn; service yêu cầu cùng Project)
       ├── AssignedTo / HandedOverBy / ReturnedBy (Identity user)
       └── HandedOverAt / ReturnedAt / Notes

ConstructionLog.EquipmentUsed = văn bản tự do, không có Equipment FK
Employee / ConstructionTeam = không FK trực tiếp từ EquipmentAssignment
```

## TASK-01 — Identity

Assignment trỏ trực tiếp đến `ApplicationUser` cho người nhận, người bàn giao và người thu hồi. `AssignAsync` xác minh người nhận là Identity user có `IsActive`; nó không xác minh Employee record hoặc vai trò của người nhận. Trong DB snapshot có một Identity user active liên kết với Employee đã nghỉ; xem [02_CODE_AND_DATA_MODEL.md](./02_CODE_AND_DATA_MODEL.md).

## TASK-02 — Project và membership

Assignment có `ProjectId`, nhưng service chỉ từ chối Project không tồn tại hoặc `IsArchived`; chưa kiểm tra trạng thái đóng/hủy hay membership của actor/người nhận. Controller `Index` và form options không áp dụng scope theo PM chính hoặc ProjectMember. Các quyền/scope đã dùng ở module khác không tự động bảo vệ Equipment.

## TASK-03 — Documents/Contracts

`ProjectDocument` có thể gắn Project/Contract, nhưng `Equipment` và `EquipmentAssignment` không có `DocumentId` hoặc collection tài liệu. Không thấy liên kết thiết bị tới hồ sơ mua sắm, bảo hành, chứng nhận hoặc biên bản bàn giao. Việc dùng tài liệu cấp Project chỉ là liên kết gián tiếp, không xác định tài liệu thuộc thiết bị nào.

## TASK-04 — WBS

`EquipmentAssignment` trỏ Task, không trỏ trực tiếp WorkItem/WBS. Task có thể có `WorkItemId`, tạo được đường liên hệ gián tiếp. Service chỉ kiểm tra Task thuộc đúng Project của assignment; không gắn thiết bị vào WBS item.

## TASK-05 — Tasks/Dependencies

Task ID tùy chọn được kiểm tra thuộc cùng Project trước khi tạo assignment. [TaskIntegrationTests.cs](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L219) có kiểm thử liên kết Task cùng Project và từ chối lựa chọn Task khác Project/không tồn tại. Không thấy assignment tham gia vào `TaskDependency` hoặc tự thay đổi trạng thái/tiến độ Task.

Task dropdown ở UI loại Task Cancelled, nhưng kiểm tra trong service chỉ kiểm tra ProjectId; endpoint POST gọi trực tiếp có thể gửi Task Cancelled nếu vẫn thuộc Project. Đây là lệch giữa option list và guard service.

## TASK-06 — Progress/Blocker/Reopen

Không có FK từ Equipment/Assignment tới ProgressHistory, blocker, audit log hoặc lịch sử trạng thái Task. Các trường hợp Task hoàn thành/hủy hoặc blocker phát sinh sau khi giao thiết bị không tự đóng assignment. Việc thiết bị phục vụ Task nào chỉ là thông tin liên kết; không có workflow điều phối tiến độ.

## TASK-07 — Employees/Teams

Assignment nhận Identity user thay vì Employee/TeamMember. [EmployeeService.cs](../Services/EmployeeService.cs#L224) đếm assignment chưa thu hồi như một cảnh báo bàn giao khi nghỉ việc; luồng này không tự thu hồi hoặc chuyển người nhận. [Task07HrAndTeamsTests.cs](../tests/ConstructionProjectManagement.Tests/Task07HrAndTeamsTests.cs#L218) xác minh cảnh báo có thể tồn tại cùng assignment sau nghỉ việc. Không thấy cơ chế bàn giao theo đội hoặc xác nhận người nhận mới.

## TASK-08 — Materials

Vật tư là mô hình tồn kho/giao dịch riêng; Equipment không có liên kết tới MaterialRequest, Receipt/Issue hay giao dịch vật tư. Không nên coi việc xuất vật tư là lịch sử sử dụng thiết bị.

## Nhật ký thi công, sự cố, chi phí

- `ConstructionLog.EquipmentUsed` là chuỗi tự do: không thể đảm bảo mã Equipment hợp lệ, truy vấn lượng sử dụng, hay đồng bộ lịch sử bàn giao.
- `Incident` có Project/Task, nhưng không có `EquipmentId`.
- `ProjectExpense` có Project, Category, Description, Amount và người ghi; không có `EquipmentId`/Assignment FK, nên chi phí thiết bị không được đối chiếu tự động.

## Kết luận

Các FK hiện có nối Equipment với lần giao, Project, Task và Identity. Các luồng vận hành thiết bị, nhân sự/đội, nhật ký, chứng từ và chi phí vẫn độc lập hoặc chỉ liên kết bằng văn bản. Những quyết định tích hợp cần hỏi được liệt kê trong [07_BUSINESS_QUESTIONS.md](./07_BUSINESS_QUESTIONS.md).
