# 06 — Phân tích RFI: Request for Information

Chỉ đọc hiện trạng. Trong repository, **RFI = yêu cầu thông tin/làm rõ kỹ thuật**, không phải Request for Inspection.

## 1. Bằng chứng và chức năng hiện có

- [RfiRequest, dòng 6–23](../Models/RfiRequest.cs#L6): ProjectId, TaskId?, Subject, Question, Response?, Status, CreatedBy/RespondedBy/time.
- [CreateRfi, dòng 30–44](../Services/QualityService.cs#L30): kiểm scope/read-only và Task cùng Project, lưu Open.
- [RespondRfi, dòng 47–59](../Services/QualityService.cs#L47): cùng quyền ghi Quality; chặn Closed; lưu một Response và Answered.
- [Create form](../Views/Quality/CreateRfi.cshtml#L4) ghi “Tạo yêu cầu làm rõ”; [Respond form](../Views/Quality/RespondRfi.cshtml#L4) chỉ có textarea trả lời.
- [Index](../Views/Quality/Index.cshtml#L24) hiện Subject/Project/Status/link trả lời; không có trang nội dung Question/Response đầy đủ hay register riêng.

| Thành phần nghiệp vụ | Hiện trạng |
|---|---|
| Mã RFI | Chưa business code, chỉ PK |
| Project/công việc | Có Project và một Task tùy chọn; không Site/WBS trực tiếp |
| Người gửi/ngày tạo | Có CreatedBy/CreatedAt UTC; chưa SubmittedAt |
| Chủ đề/câu hỏi | Có, Trim; MaxLength Entity 200/4000 |
| Lý do làm rõ, ưu tiên, hạn | Không field riêng |
| Drawing/spec/reference document | Không FK/version/attachment |
| Công việc bị ảnh hưởng | Một Task; chưa nhiều Task hoặc đánh dấu blocker |
| Người tiếp nhận/người trả lời được giao | Không assignment; bất kỳ role có CanWriteQuality trong scope đều có thể trả lời |
| Phản hồi | Một text và người/thời điểm cuối |
| Review/approve phản hồi | Không workflow hoặc reviewer |
| Clarification/close/cancel | Enum chỉ Open/Answered/Closed; không action Close |
| Thông báo/quá hạn | Chưa deadline, notification/service SLA |

## 2. Vấn đề “đã trả lời” không phải “đã đóng”

Service chỉ từ chối RFI Closed, do đó RFI Answered vẫn có thể Respond. Giá trị Response, RespondedById và RespondedAt cũ bị ghi đè, không tạo response row/history.

Đây là hiện trạng có thể dẫn mất khả năng đối chiếu câu trả lời trước, không phải bằng chứng hai phiên ghi đè đã được chạy thử. Không có concurrency token cho RfiRequest.

[CompletionService, dòng 64–66](../Services/CompletionService.cs#L64) yêu cầu Status Closed khi Archive. Một RFI đã Answered vẫn chặn Archive, nhưng UI/service không có Close; không tự sửa bằng coi Answered là Closed.

## 3. Quy trình đề xuất để thảo luận

Phương án:

`Draft → Submitted → Assigned/UnderReview → Answered → Closed`

`Answered → ClarificationRequired → Answered` với mỗi response revision được giữ.
`Draft/Submitted → Cancelled` theo lý do/quyền được chốt.

- Draft giúp người gửi chuẩn bị nội dung/tài liệu, không tương đương Open legacy.
- Assigned cần owner và deadline; UnderReview có thể chỉ là hoạt động nếu không cần status riêng.
- Answered là trả lời phát hành, không tự chứng minh người gửi chấp nhận hoặc công việc được phép thay đổi.
- Closed là hoàn tất trao đổi hoặc xác nhận câu trả lời đủ; người đóng và điều kiện cần chốt.
- Cancelled không xóa hồ sơ; Archive guard phải biết trạng thái mới nếu được thêm.

Không thêm tất cả trạng thái chỉ vì danh sách mẫu. Có thể giữ Open/Answered/Closed với action phân công/clarification và history, nếu phù hợp phạm vi.

## 4. RFI, thay đổi thiết kế và chỉ đạo thi công

RFI trả lời một câu hỏi kỹ thuật. Nếu câu trả lời làm thay đổi bản vẽ/tiêu chuẩn/phạm vi/chi phí/thời gian, cần reference tài liệu hoặc quy trình change được chấp thuận, không coi thao tác Respond là lệnh tự cập nhật:

- Task metadata/assignment/PercentComplete.
- WBS hoặc predecessor.
- Material.Stock/phiếu xuất.
- Equipment.Status/bàn giao.
- Contract.ContractValue hoặc văn bản thiết kế đã phát hành.

Không tìm thấy workflow DesignChange/VariationOrder riêng cho RFI trong code đã quét; phạm vi change formal **NEED BUSINESS CONFIRMATION**.

## 5. Người gửi, người phản hồi và phân công

Hiện năm role Admin/PD/PM/SM/SE có cùng quyền tạo/trả lời trong phạm vi [TaskAccess, dòng 12–65](../Services/TaskAccess.cs#L12). CR đơn role không xem RFI; CR đa-role có thể hợp quyền Quality trong scope.

Đề xuất phân biệt:

| Trách nhiệm | Dữ liệu/guard cần cân nhắc |
|---|---|
| Người tạo | Actor active/project scope; ai được tạo nháp phải chốt |
| Người gửi | Submit đủ question + reference + due date nếu bắt buộc |
| Người điều phối | Giao responder phù hợp; phải kiểm eligibility trên server |
| Người trả lời | Assigned responder hoặc role chuyên môn được duyệt; không người bất kỳ trong project mặc định |
| Reviewer/approver | Tách phản hồi nháp và phản hồi phát hành nếu nghiệp vụ cần |
| Người đóng | Xác nhận câu trả lời đủ; reopen/clarification có lý do và history |

Không tạo role “Designer/Consultant” thứ chín. Nếu người trả lời ở ngoài tám role hiện tại, cần quyết định dùng CR/SE đúng nghĩa nghiệp vụ hay ghi nhận phản hồi ngoài hệ thống dưới trách nhiệm người dùng hiện có.

## 6. Deadline, quá hạn và SLA

Đề xuất DueAt, SubmittedAt, FirstRespondedAt, FinalRespondedAt/ClosedAt; không suy SLA từ CreatedAt và RespondedAt cuối khi response đã ghi đè.

Cần chốt:

- Ngày làm việc hay giờ liên tục; timezone Asia/Ho_Chi_Minh hay theo dự án.
- Start SLA lúc Submit hay Assign.
- Clarification có reset SLA không; extension phải có reason/history.
- Escalation chỉ trong UI hay notification; không tích hợp email bên ngoài khi chưa yêu cầu.

RFI chưa trả lời có thể ảnh hưởng Task, nhưng hiện không có hard gate [TaskLifecycle](../Services/TaskLifecycle.cs#L58) ngoài dependency/inspection. Mặc định đề xuất cảnh báo/explicit blocker, tránh làm dừng mọi Task có một RFI chưa đóng.

## 7. Dữ liệu đề xuất và validation

Tái sử dụng RfiRequest; ứng viên mở rộng code/priority/deadline/submission/owner; RfiResponse có revision/actor/time; assignment/history và link DocumentVersion/Task nếu được duyệt.

Validation:

- Unique code theo phạm vi đã chốt, server cấp số cạnh tranh.
- Nội dung/độ dài, trạng thái enum, cùng Project của mọi Task/WBS/document.
- Responder active/đúng scope/trách nhiệm; không dùng danh sách UI thay check server.
- Không overwrite response đã phát hành; correction là revision có reason.
- Document access kiểm hai chiều; có quyền RFI không tự có quyền tải bản vẽ.
- Mỗi change/workflow action commit cùng history và token aggregate.

Chi tiết PK/FK là đề xuất ở [báo cáo 03](03_TASK11_EXISTING_DATA_MODEL.md#4-đề-xuất-entity-mới-hoặc-mở-rộng--need-business-confirmation).

## 8. Báo cáo và kiểm thử cần có sau khi duyệt

Register theo Project/site/status/priority/assignee/deadline; pending/overdue/answered/closed; first-response và final-response time riêng; tỷ lệ reopen/clarification.

Chưa có field đủ để tính phần lớn chỉ số. Chưa thấy test trực tiếp CreateRfi/RespondRfi; các test CR visibility chỉ dùng fixture, không chứng minh response/close lifecycle.

Ca đề xuất: draft/submit/assign/respond/clarify/close/cancel; direct ID ngoài scope; responder không active; CR đa-role; version history; hai phiên concurrent; deadline boundary; không tự đổi module khác. Đây là test cần viết sau, không ghi PASS.

Các lựa chọn cụ thể: [Q16–24](10_TASK11_BUSINESS_QUESTIONS.md#6-quản-lý-rfi), Q37–39, Q43–49.
