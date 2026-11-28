# 05 — Phân tích nghiệp vụ Incident

Chỉ đọc. Phân biệt **hiện có** và **đề xuất chưa chốt**; không mặc định Incident chỉ là CRUD hoặc tất cả loại sự cố đều trong scope.

## 1. Hiện trạng có bằng chứng

Nguồn chính: [Incident.cs, dòng 6–24](../Models/Incident.cs#L6), [CreateIncidentAsync, dòng 12–27](../Services/QualityService.cs#L12), [form](../Views/Quality/CreateIncident.cshtml#L5), [Index, dòng 17–23](../Views/Quality/Index.cshtml#L17).

| Nội dung nghiệp vụ | Mức đáp ứng hiện tại |
|---|---|
| Ghi nhận theo Project và optional Task | Có; kiểm Task cùng Project |
| Mã sự cố | Chỉ PK Id, không IncidentCode nghiệp vụ |
| Tiêu đề/mô tả | Có; Trim; MaxLength chỉ ở Entity |
| Người báo cáo | UserId từ phiên, CreatedAt UTC |
| Thời gian xảy ra, phát hiện, báo cáo | Chỉ CreatedAt, chưa tách các mốc |
| Công trường/vị trí | Không field; chỉ có thể suy Project.Location hoặc mô tả |
| Category và Severity | Không; Priority có bốn giá trị nhưng không tương đương mức hậu quả |
| Người xử lý | AssignedToId nullable; FK User; không server check eligibility/same-project |
| Nhân sự liên quan/đội khắc phục | Không linked entity |
| Equipment/Material/Document/Diary | Không FK; không upload/link/view bằng chứng |
| Phân công lại/điều tra/root cause | Không action/service/history |
| Khắc phục/giải quyết/đóng | Có field Resolution/ResolvedAt và enum, nhưng không luồng ghi |
| Báo cáo | Bảng danh sách tối đa 100; không overdue/severity/category report |

Một Incident ở trạng thái Open được tạo ra nhưng không có nút “Nhận xử lý”, “Giải quyết”, “Xác minh”, “Đóng” hay “Mở lại”. Không coi enum InProgress/Resolved/Closed là quy trình đã triển khai.

## 2. Các loại sự cố cần quyết định phạm vi

| Loại | Ý nghĩa nghiệp vụ | Hướng xử lý đề xuất, không bắt buộc |
|---|---|---|
| An toàn/tai nạn | Sự kiện ảnh hưởng người, tài sản, công trường | Incident theo dõi; xác định giới hạn thông tin nhạy cảm và quy trình bên ngoài |
| Near miss | Chưa gây hậu quả nhưng có nguy cơ | Phân loại riêng nếu đưa vào scope; không mặc định severity thấp |
| Kỹ thuật | Vướng mắc phương pháp/thiết kế/thực địa | Incident có thể tham chiếu RFI; không coi mọi câu hỏi là sự cố |
| Chất lượng | Sai lệch so requirement/tiêu chuẩn | Có thể dẫn NCR; chưa quyết định mọi defect phải thành Incident |
| Thiết bị | Hư hỏng, mất khả năng làm việc | Reference Equipment/MaintenanceLog; trạng thái do TASK-09 xử lý |
| Vật tư | Không phù hợp hoặc sai thông số | Reference vật tư/giao dịch/tài liệu; không trừ/hoàn kho trong Incident |
| Tiến độ | Cản trở thi công hoặc chậm kế hoạch | Reference Task/blocker; không nhân đôi mọi DelayReason |
| Môi trường/khác | Ảnh hưởng công trường ngoài nhóm trên | Chỉ đưa vào sau khi xác nhận phạm vi; không tự xây quy trình báo cáo pháp lý |

Nguồn chỉ chốt “priority và người xử lý” tại [Business 11, dòng 9](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md#L9), chưa chốt tám loại này. Hỏi Q07–09.

## 3. Không đồng nhất Incident, NCR, Defect và Action

- **Incident:** một sự kiện/vấn đề có bối cảnh thời gian/vị trí và cần theo dõi xử lý.
- **NCR:** ghi nhận không đáp ứng một requirement cụ thể; cần tiêu chuẩn/bản vẽ/điều khoản đối chiếu. Không phải mọi tai nạn/vướng mắc đều là NCR.
- **Defect:** lỗi vật lý/kỹ thuật của công việc; có thể là một punch item hoặc phát hiện của inspection, không nhất thiết có điều tra sự cố.
- **Corrective Action:** việc loại bỏ nguyên nhân/khắc phục một vấn đề; không phải hồ sơ sự cố thứ hai.
- **Preventive Action:** hành động phòng ngừa tái diễn/rủi ro; chỉ đưa vào nếu CAPA trong phạm vi.

Hiện chỉ có Incident và CorrectiveAction **text của InspectionRequest**. Không có NCR, Defect, IncidentAction hay CAPA entity trong [Models](../Models). Tên đề xuất không phải bằng chứng đã có.

## 4. Quy trình đề xuất tối thiểu và điểm kiểm soát

Phương án đơn giản để thảo luận:

`Open/Reported → InProgress (triage, giao xử lý, điều tra nếu cần) → Resolved (người xử lý báo xong) → Verified/Closed (người có thẩm quyền xác minh)`

`Closed → Reopened` chỉ nếu được duyệt quyền/lý do/history.

Đây không phải state machine đã chốt. Giữ mapping enum cũ Open/InProgress/Resolved/Closed khi thiết kế additive. UnderReview/Investigating/ActionRequired/Verified có thể là bước con hoặc trạng thái mới, không cần thêm tất cả.

| Bước | Dữ liệu/validation đề xuất | Actor cần chốt |
|---|---|---|
| Ghi nhận | Project, location, occurred time, description; file/reference nếu yêu cầu | Ai được báo: Worker/MS hay chỉ năm Quality role? |
| Triage | Category, severity, priority, owner, due date; đánh giá thông tin đủ chưa | SM/SE/PM tùy scope |
| Điều tra | Findings, requirement, nguyên nhân gốc; chỉ bắt buộc theo severity/type | Investigator có trách nhiệm/đủ quyền |
| Giao hành động | Nhiều action, responsible user/team, hạn, ảnh khắc phục | PM/SM; không gán user chỉ vì có trong dropdown |
| Báo giải quyết | Kết quả và minh chứng, actual completion | Người phụ trách; chưa tự Closed |
| Xác minh/đóng | Kiểm tra hiệu quả, còn action/blocker không, reason | SE/PM hoặc người khác được duyệt; separation of duties chưa chốt |
| Mở lại | Lý do, quyền ngoại lệ, trạng thái cũ/mới, audit | Chưa chốt Admin/PM/PD |

Nếu chọn chỉ bốn status hiện có, bước “xác minh” có thể là dữ liệu/action dẫn Resolved → Closed thay vì tạo Verified enum.

## 5. Điều tra, trách nhiệm và nhân sự

- Reporter, người liên quan, investigator, responsible actor và verifier là các trách nhiệm khác nhau; không tự coi AssignedToId đáp ứng tất cả.
- Có thể một người xử lý nhiều action, hoặc một Incident có nhiều team; quan hệ hiện tại chỉ một assignee.
- [EmployeeService, dòng 226](../Services/EmployeeService.cs#L226) cảnh báo số Incident chưa đóng khi nhân viên nghỉ việc nhưng không reassignment. Cần luồng bàn giao không xóa lịch sử/Identity.
- Lưu snapshot tên/trách nhiệm khi phát hành để thay đổi HR không làm sai lịch sử; không đưa thông tin tài khoản thật hay dữ liệu sức khỏe vào báo cáo.

## 6. Báo cáo và đo lường

Ứng viên: theo project/site/category/severity/status/assignee; unresolved và overdue; aging; elapsed triage/resolution/verification; reopened count; lịch sử xử lý.

Chưa có deadline/occurred/verified/closed time nên **chưa tính được** SLA chuẩn từ CreatedAt/ResolvedAt đơn lẻ. Priority không phải severity; không tạo báo cáo “mức độ tai nạn” từ Priority.

## 7. Liên module và rủi ro

- [CompletionService, dòng 59–66](../Services/CompletionService.cs#L59) coi Resolved **hoặc** Closed là không còn Incident mở. Quy trình mới có Verified/Closed cần giữ hoặc xin thay đổi guard, không tự coi Resolved đã nghiệm thu.
- Issues trong [ConstructionLog](../Models/ConstructionLog.cs#L21) là tường thuật; đề xuất link nhiều diary tới một Incident chính, không tự tạo một Incident cho mỗi ngày.
- TaskComment blocker không có điều tra/closure Incident; có thể link nhưng không tự migrate toàn bộ comment thành Incident.
- Thiếu scope check cho assignee, không enum validation Priority, không concurrency/audit Incident; liệt kê ở [báo cáo 09](09_TASK11_GAP_AND_RISK_ANALYSIS.md), chưa thử khai thác/runtime.

## 8. Câu hỏi cần chốt

Q04–06: vị trí/thời gian, ai được báo, trùng hồ sơ; Q07–09: loại/severity/priority; Q10–12: giao/điều tra/đóng; Q13–15: NCR/CAPA. Quyền Q43–45 và liên module Q46–48 được gom tại [báo cáo câu hỏi](10_TASK11_BUSINESS_QUESTIONS.md), không lặp thành quyết định tự trả lời.
