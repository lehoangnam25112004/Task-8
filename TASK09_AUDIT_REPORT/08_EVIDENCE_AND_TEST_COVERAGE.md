# TASK-09 — Bằng chứng và phạm vi kiểm thử hiện có

## Cách khảo sát

- Tìm kiếm toàn workspace theo `Equipment`, `EquipmentAssignment`, `EquipmentUsed`, từ khóa tiếng Việt liên quan; xác định được 42 file `.cs`, 8 `.cshtml`, 4 sơ đồ `.mmd` có kết quả.
- Đọc trực tiếp entity/enum/ViewModel/service/interface/controller/view/DbContext/DI/migrations, test TASK-05..08 có nhắc đến Equipment, `EmployeeService`, ConstructionLog và các entity Task/Project/Employee/Team/Expense/Incident/Document.
- DB chính được mở bằng SQLite immutable URI `mode=ro&immutable=1`, đặt `PRAGMA query_only=ON`; đọc schema, migration history, số lượng record, trạng thái assignment, Integrity/FK.
- Rà soát tài liệu TASK-09 và tài liệu tích hợp được liệt kê trong [01_DOCUMENTATION_REVIEW.md](./01_DOCUMENTATION_REVIEW.md).

## Test source hiện có

1. [TaskIntegrationTests.cs](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L219) có test `EquipmentAssignment_RequiresTaskInSameProject`: kiểm tra selection Task cùng Project, Task khác Project và Task không tồn tại, đồng thời kiểm tra assignment được tạo và trạng thái Equipment.
2. [Task07HrAndTeamsTests.cs](../tests/ConstructionProjectManagement.Tests/Task07HrAndTeamsTests.cs#L218) tạo EquipmentAssignment cho Employee sắp nghỉ; test xác minh số assignment đang mở được đưa vào handover warning và assignment vẫn còn.
3. [Task07SeedTests.cs](../tests/ConstructionProjectManagement.Tests/Task07SeedTests.cs#L107) kiểm tra dữ liệu seeder có một cảnh báo assignment thiết bị.

Đây là coverage trong source test đã tìm thấy, không phải kết quả chạy test trong audit. Không thấy test controller/UI riêng cho authorization Equipment, project scope, Project đóng, Employee inactive, trạng thái return/bảo trì, concurrency hoặc audit lịch sử trong các file đã kiểm tra.

## Những gì chưa được kiểm chứng bằng test/runtime trong đợt này

- Không chạy `dotnet test`, `dotnet build` hoặc UI/browser test: yêu cầu là audit chỉ đọc, không thay source/database; không cần biên dịch để hoàn tất việc lập báo cáo.
- Không thử request endpoint trực tiếp dưới từng role.
- Không kiểm thử race/concurrency bằng nhiều request.
- Không trích xuất nội dung PDF/DOCX/XLSX; nội dung các file này chưa xác minh.
- Không suy diễn tác động production từ fixture/test account.

## Kết quả kiểm tra DB (snapshot)

- Integrity check: `ok`.
- FK violations: 0.
- Equipment: 2; assignment mở: 2; assignment đã trả: 0.
- Cả hai Equipment đang `InUse`; cả hai assignment cùng Project `T05F26-A`.
- Một assignment gắn với Employee inactive nhưng Identity user active.
- Migration history gồm 11 dòng đến TASK-08; Equipment table xuất hiện trong migration SQLite `InitialSqlite`.

## Kết luận về độ tin cậy

Bằng chứng source và schema đủ để xác định luồng hiện hữu cùng các thiếu sót chính. Chưa có bằng chứng test toàn diện cho quyền/scope hoặc trường hợp dữ liệu biên; trạng thái này được trình bày là “chưa kiểm chứng”, không ghi nhận là pass.
