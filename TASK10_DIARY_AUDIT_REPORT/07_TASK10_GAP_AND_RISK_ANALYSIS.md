# 07 — Gap và rủi ro

Mức độ dưới đây là đánh giá rủi ro thiết kế theo code, không khẳng định sự cố runtime. Bằng chứng chi tiết tại [audit code](02_TASK10_CODEBASE_AUDIT.md) và [mô hình](03_TASK10_EXISTING_DATA_MODEL.md).

| Mức | Vấn đề | Bằng chứng / hệ quả / hướng cần xác nhận |
|---|---|---|
| Cao | Project scope của nhật ký không đồng nhất với scope thiết bị, task, vật tư | [Controller](../Controllers/ConstructionLogsController.cs) dòng 27–38, 72–75, 112–122; [service](../Services/ConstructionLogService.cs) dòng 20–45. Có nguy cơ đọc/sửa ngoài project và lộ text; xác nhận matrix trước khi thiết kế guard. |
| Cao | Đường POST không thiết bị không thấy kiểm actor DB và quyền project | [service](../Services/ConstructionLogService.cs) dòng 27–32; cookie role có thể không phản ánh thay đổi role/active sau đăng nhập. Cần test an toàn trên fixture riêng. |
| Cao | Sửa ghi đè, không concurrency hay audit | [model](../Models/ConstructionLog.cs), [service](../Services/ConstructionLogService.cs) dòng 66–90. Mất cập nhật và không truy vết sửa; cần quyết định version/audit, lock/sửa sau duyệt. |
| Cao | Ảnh chỉ kiểm extension/size; không thấy kiểm nội dung, vòng đời file và luồng đọc | [service](../Services/ConstructionLogService.cs) dòng 49–53, 79–90; file mồ côi nếu DB lỗi, file cũ không dọn khi thay; không kết luận có lỗ hổng khai thác mà chưa kiểm thử. |
| Cao | Thiếu workflow, người xác nhận/phê duyệt và quy tắc hồ sơ | [model](../Models/ConstructionLog.cs); hiện không có state; cần quyết định có workflow hay không. |
| Trung bình | Project Completed/Cancelled vẫn qua kiểm `!IsArchived` | [service](../Services/ConstructionLogService.cs) dòng 20–21 khác [TaskAccess](../Services/TaskAccess.cs) `IsWritable`; nghiệp vụ log cho dự án đóng cần chốt, không suy luận tự động từ task. |
| Trung bình | Dùng assignment thiết bị lịch sử không theo ngày | [service](../Services/ConstructionLogService.cs) dòng 42–45; không chứng minh thiết bị hiện diện khi thi công. |
| Trung bình | Ghi text tài nguyên/progress/incident | [model](../Models/ConstructionLog.cs); không thể tổng hợp đáng tin cậy, không thay transaction kho/chấm công/inspection. |
| Trung bình | Trùng/lập muộn/sửa project/giờ ca không được quy định | Index không unique; xem [DbContext](../Data/ApplicationDbContext.cs) dòng 692–693. Không tự thêm unique trước khi quyết định. |
| Trung bình | 100 log, chỉ lọc project, không phân trang | [controller](../Controllers/ConstructionLogsController.cs) dòng 27–38. Có nguy cơ người dùng tưởng danh sách đủ. |
| Trung bình | Tích hợp Document và quyền chồng chéo | [ProjectDocumentService](../Services/ProjectDocumentService.cs); nếu link, phải kiểm cả quyền log/document, version và xóa/lưu trữ. |
| Trung bình | Thiếu test nghiệp vụ nhật ký độc lập | Test hiện tìm thấy tập trung FK thiết bị/seed; không kết luận test toàn hệ thống đã fail. |
| Thấp | Tài liệu cũ SQL Server và audit TASK09 nói chưa có FK | [Program](../Program.cs), [migration TASK09](../Migrations/20261127064835_Task09EquipmentManagement.cs); phân biệt lịch sử với hiện tại. |

Các yêu cầu phát triển mới đều phụ thuộc câu trả lời ở [08](08_TASK10_BUSINESS_QUESTIONS.md); không thay đổi schema, role hay dữ liệu trong đợt audit.
