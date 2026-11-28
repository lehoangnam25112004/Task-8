# 02 — Audit code nhật ký hiện có

Phân biệt kết quả đọc code với runtime: không chạy ứng dụng/test, không kết luận dữ liệu hoặc migration đã áp dụng trong DB thật.

| Thành phần | Hiện trạng và bằng chứng |
|---|---|
| Entity | [ConstructionLog](../Models/ConstructionLog.cs) dòng 5–26: Project, người lập, ngày, text thời tiết/nhân lực/công việc/vật tư/thiết bị/vấn đề, một ảnh và `EquipmentId?`. Không thấy TaskId, state, audit, concurrency trong entity. |
| DbContext/migration | [DbContext](../Data/ApplicationDbContext.cs) dòng 98, 692–709: chỉ số ProjectId/LogDate không unique; FK Project, CreatedBy, Equipment `Restrict`. [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs) dòng 24, 52–53; [TASK09 migration](../Migrations/20261127064835_Task09EquipmentManagement.cs) dòng 168–172, 273–276, 303–309 thêm EquipmentId. Không suy diễn DB hiện tại đã áp dụng. |
| Controller | [ConstructionLogsController](../Controllers/ConstructionLogsController.cs) dòng 14–125: `Index`, `Create`, `Edit`; lọc Project tùy chọn, lấy tối đa 100. Không thấy Details, delete/archive, download, search theo ngày, dashboard hay approval trong controller. POST có antiforgery. |
| Service | [ConstructionLogService](../Services/ConstructionLogService.cs) dòng 16–90: dự án chưa archive, lưu text, file tùy chọn; không lọc scope project nhật ký hoặc chặn Completed/Cancelled; kiểm phạm vi riêng khi thay đổi liên kết thiết bị. [Interface](../Services/Interfaces/IConstructionLogService.cs) chỉ có SaveAsync; DI tại [Program](../Program.cs) dòng 58. |
| UI | [Index](../Views/ConstructionLogs/Index.cshtml), [Create](../Views/ConstructionLogs/Create.cshtml), [Edit](../Views/ConstructionLogs/Edit.cshtml), [_Form](../Views/ConstructionLogs/_Form.cshtml): form nhiều ô text, một ảnh, chọn project và thiết bị; danh sách cards và lọc project. Không thấy link xem/tải ảnh hay biểu mẫu duyệt; không có pagination, thông báo khi trống trong view. Menu có link tại [layout](../Views/Shared/_Layout.cshtml) dòng 48, không điều kiện role hiển thị. |
| Scope/RBAC | Attribute cho Admin, PD, PM, SM, SE; Worker/MS/CR đơn vai trò không có quyền qua controller. Query nhật ký và danh sách project không dùng `AccessibleProjectIds`; Edit GET tìm theo ID. `EquipmentActorContext` chỉ điều khiển hiển thị/chọn thiết bị, không lọc nhật ký. Xem [quyền](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md). |
| Dữ liệu ảnh | Extension và kích thước được kiểm; tên lưu ngẫu nhiên trong `App_Data/ConstructionLogs`; không thấy kiểm nội dung MIME/chữ ký, quét mã độc, tải lại hoặc xóa file cũ khi thay. Ghi file trước SaveChanges: lỗi DB có thể để file mồ côi; đây là phân tích code, chưa tái hiện. |
| Test | [Task09EquipmentTests](../tests/ConstructionProjectManagement.Tests/Task09EquipmentTests.cs) dòng 316–341 chứng minh ý định giữ FK thiết bị ẩn ngoài scope khi sửa và chặn thay dự án/thiết bị; đồng thời cho phép sửa phần text trong ca đó. [Task09SeedTests](../tests/ConstructionProjectManagement.Tests/Task09SeedTests.cs) dòng 94–96 kiểm tra seed có log thiết bị. [Task08UiTests](../tests/WbsUi.Tests/Task08UiTests.cs) dòng 454 tạo log làm nền, không chứng minh đầy đủ workflow UI nhật ký. Không tìm thấy test UI chuyên cho nhật ký trong tìm kiếm; chưa chạy test mới. |

## Phát hiện quan trọng

1. Với các role được controller cho phép, đọc/lọc theo project và sửa theo ID không kiểm membership project trong đường đi đã đọc. Không cho rằng mọi người dùng đã khai thác được: kết luận là **rủi ro lộ/sửa ngoài scope theo code**, cần test độc lập và chốt quyền.
2. Với `EquipmentId` cũ ngoài scope, service bảo toàn liên kết nếu POST không đổi project và không gửi thiết bị, nhưng vẫn sửa nội dung text ([service](../Services/ConstructionLogService.cs) dòng 27–45 và test nêu trên). Đây không phải bảo vệ toàn bộ nhật ký.
3. Gắn thiết bị dùng `Any` assignment cùng project, không yêu cầu assignment đang mở hoặc giao vào đúng `LogDate`; không có dữ liệu thời gian sử dụng.
4. `ProjectId` có thể được sửa; chỉ kiểm dự án chưa archive. `DateTime.Date` giữ ngày, không có hạn gửi muộn, kiểm trùng hay phân ca; `[Required]` trên int không thay thế kiểm tồn tại project, service có kiểm.
5. Không thấy lịch sử sửa, updated-by, khóa, token đồng thời hoặc workflow: dữ liệu sửa ghi đè. Không quy kết là vi phạm quy tắc chưa được chốt.
