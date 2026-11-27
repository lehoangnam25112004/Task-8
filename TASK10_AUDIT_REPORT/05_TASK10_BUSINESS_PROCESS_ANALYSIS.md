# TASK-10 — Phân tích ba quy trình nghiệp vụ

Các luồng dưới đây mô tả **code hiện tại**, không khẳng định đã đầy đủ với thực tiễn xây dựng. Người thực hiện là user hoạt động có role và scope theo [06](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md).

## 1. Incident — báo cáo và xử lý sự cố

| Bước | Hiện có | Điều kiện / đầu ra |
|---|---|---|
| Bắt đầu | Người có quyền Quality vào form [CreateIncident](../Views/Quality/CreateIncident.cshtml) | Chọn dự án được ghi, task tùy chọn, tiêu đề, mô tả, priority và người xử lý tùy chọn. |
| Lưu | [CreateIncidentAsync](../Services/QualityService.cs#L12) | Scope ghi + project hợp lệ; nếu có task phải cùng project. Lưu Open, người báo cáo, thời điểm và assigned user theo input. |
| Xử lý/đóng | Enum có InProgress/Resolved/Closed và entity có Resolution/ResolvedAt, nhưng [IQualityService](../Services/Interfaces/IQualityService.cs#L6) không có phương thức cập nhật hoặc đóng | Chưa xác định điều tra viên, xác nhận hay phê duyệt; chưa thấy UI chuyển trạng thái. Không có kênh cảnh báo khẩn cấp trong các luồng đã kiểm tra. |
| Đầu ra/tích hợp | Bảng Incident tại Quality; cảnh báo nhân sự nghỉ việc; kiểm tra archive | Incident chưa Resolved/Closed chặn archive; người xử lý không được service xác minh đang hoạt động/cùng project. |

Chưa thấy phân loại tai nạn/near miss/chất lượng/vật tư/thiết bị, thời gian/địa điểm sự kiện riêng, nhân chứng, nguyên nhân, phòng ngừa, hạn xử lý, ảnh/bằng chứng hoặc lịch sử điều tra có cấu trúc. `Priority` không tự chứng minh là severity. Nhu cầu báo cáo sự cố nghiêm trọng/cảnh báo khẩn cần quyết định, không đưa ra hướng dẫn xử lý hiện trường thay thế quy trình an toàn.

## 2. RFI — yêu cầu thông tin/làm rõ

| Bước | Hiện có | Điều kiện / đầu ra |
|---|---|---|
| Bắt đầu | [CreateRfi](../Views/Quality/CreateRfi.cshtml), [service](../Services/QualityService.cs#L30) | Chọn project, task tùy chọn cùng project, chủ đề/câu hỏi; lưu Open và người tạo. |
| Phản hồi | [RespondRfiAsync](../Services/QualityService.cs#L47) | User có quyền ghi trong project có thể trả lời nếu không Closed; ghi Answered. Không thấy recipient hay phân công người trả lời. |
| Bổ sung / đóng | Có thể trả lời lại Answered, ghi đè response trước; không thấy endpoint đóng trong controller/interface | Chưa có cơ chế xác nhận, yêu cầu làm rõ thêm, audit response, hạn/overdue hay liên kết tài liệu. Answered vẫn chặn archive vì chưa Closed. |
| Ảnh hưởng công việc | TaskId tùy chọn chỉ là quan hệ | Không thấy quy tắc RFI tự dừng tiến độ trong [TaskLifecycle](../Services/TaskLifecycle.cs#L63). Có blocker comment riêng nhưng chưa thấy FK RFI. |

RFI là yêu cầu thông tin kỹ thuật; không mặc định là Incident, yêu cầu tài liệu, task khắc phục hoặc contract change. Có cần liên kết hay ảnh hưởng tiến độ là câu hỏi [08.D–E,J](08_TASK10_BUSINESS_QUESTIONS.md).

## 3. Inspection và acceptance

| Bước | Hiện có | Điều kiện / đầu ra |
|---|---|---|
| Yêu cầu | [CreateInspectionAsync](../Services/QualityService.cs#L62), hoặc tạo từ [ProgressService](../Services/ProgressService.cs#L87)/[TaskService](../Services/TaskService.cs#L133) | Task phải RequiresInspection; project ghi được; validate trạng thái, progress, dependency; tạo Pending, cập nhật task PendingInspection và 100% trong cùng lần lưu. Luồng service riêng từ chối task đã 100% hoặc Completed và kiểm tra Pending tồn tại. |
| Kiểm tra | [RecordInspectionAsync](../Services/QualityService.cs#L94) | Chỉ Pending; Passed/Failed, Failed cần CorrectiveAction; request mới nhất Failed khi task 100% cần % mới từ 0 đến dưới 100 và có thể cần lý do chậm. Lưu inspector, thời gian, ghi chú, InspectionHistory. |
| Kết quả mới nhất | [TaskLifecycle](../Services/TaskLifecycle.cs#L68) | Passed → task Completed/100; Failed → NeedsRework/dưới 100. Các ràng buộc quá hạn và dependency vẫn áp dụng. Legacy task Completed có nhánh điều chỉnh riêng. |
| Yêu cầu pending cũ | [QualityService](../Services/QualityService.cs#L114) | Vẫn ghi kết quả và history, nhưng không đổi trạng thái/progress task; cập nhật concurrency stamp của task. Đây là hành vi tương thích dữ liệu cũ đã có test, không tự loại bỏ. |
| Xác nhận / nghiệm thu nhiều cấp | Chưa thấy người xác nhận/phê duyệt độc lập, checklist theo tiêu chí, punch list, accepted-with-comments, acceptance record hay chữ ký | Chưa đủ cơ sở kết luận các loại nghiệm thu này bắt buộc. Inspection hiện hành cho task không mặc định là nghiệm thu dự án hay hồ sơ bàn giao. |

Không có kiểm tra phân tách requester/inspector trong service hiện hành; việc tự kiểm tra có cho phép hay không phải chốt. Không khẳng định vì thế là vi phạm quy tắc đã được xác nhận. Cần xác định điều kiện nghiệm thu WBS/giai đoạn/vật tư/thiết bị, kiểm tra lại, xử lý tồn tại và quan hệ bàn giao.
