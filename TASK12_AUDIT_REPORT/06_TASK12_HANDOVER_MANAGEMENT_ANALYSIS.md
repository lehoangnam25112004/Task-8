# 06 — Phân tích Handover Management

## Luồng thực tế

[ProjectHandover](../Models/ProjectHandover.cs), dòng 5–18 chỉ có project/title/notes/người giao/người nhận text/ngày/boolean/time xác nhận.

1. [CreateHandover](../Services/CompletionService.cs), dòng 33–41: project chưa archived; không task nào khác Completed/Cancelled; tạo hồ sơ.
2. [Confirm](../Services/CompletionService.cs), dòng 44–50: theo ID, chưa confirmed; đặt boolean và UTC time.
3. [Archive](../Services/CompletionService.cs), dòng 53–78: kiểm guard dự án, rồi Completed/IsArchived.

Không có giao diện chi tiết/chỉnh sửa/checklist/bên nhận xác thực/review/reject/revision/partial/conditional/history/document links/print bàn giao trong controller/view hiện có. [Index](../Views/Completion/Index.cshtml), dòng 8 hiển thị hai trạng thái “Chờ xác nhận/Đã xác nhận”; không có receive action riêng.

## Các loại bàn giao cần phân biệt

| Loại cần khảo sát | Hiện trạng | Phương án phạm vi, chưa quyết định |
|---|---|---|
| Hoàn thành dự án/công trình cho khách hàng | Có hồ sơ project đơn giản, chưa biết loại bên nhận | MVP có thể hoàn thiện loại này trước, không coi confirm hiện tại là chữ ký khách hàng |
| Công việc/Task | TaskId chưa có trên Handover | Nếu cần, link Task cùng project và gate đúng latest/SoD |
| Hạng mục WBS | WorkItemId chưa có | Cần định nghĩa tập task/item thuộc phạm vi; không tự đổi WBS |
| Nội bộ giữa đội | Team/participant/scope chưa có | Tách bàn giao trách nhiệm với nghiệm thu cuối |
| Giữa công trường | Không có master Site trong entity lõi | Cần xác định site/project relationship, không dùng Location text làm FK |
| Thiết bị | Có [EquipmentAssignment](../Models/EquipmentAssignment.cs), dòng 23–47 ở TASK-09 | Tham chiếu luồng đó; không tạo lại hoặc tự thu hồi |
| Vật tư | Có [MaterialRequest](../Models/MaterialRequest.cs), dòng 39–43 | Tham chiếu phiếu; không tự trừ/hoàn kho |
| Hồ sơ | Có Document Management/version | Link phiên bản đã phép xem; không tạo hệ thống file thứ hai |

Không mặc định cả tám loại đều thuộc MVP. Nhóm 8 trong [10](10_TASK12_BUSINESS_QUESTIONS.md) cần quyết định.

## Hồ sơ/checklist có thể cần

Code/type/project/site/scope WBS-task; bên giao/nhận và participant; ngày; item/asset; kết quả kiểm tra; tập tài liệu hoàn công/kỹ thuật/vận hành/bảo trì/biên bản/ảnh; tồn tại và deadline; trạng thái/version.

Hiện chỉ project, title, notes, người giao, tên người nhận, ngày và boolean có sẵn. Các thành phần khác là khoảng trống, không gọi text Notes là checklist đủ kiểm soát.

Checklist nên **theo loại/phạm vi**, có template version và outcome/evidence. Không mặc định điều kiện “phải có hồ sơ vận hành” cho mọi Task nhỏ.

## Điều kiện và ranh giới archive

| Điều kiện | Source hiện tại | Kết luận |
|---|---|---|
| Task hoàn thành | Create loại Completed/Cancelled khỏi open tasks | Có gate cơ bản; all-cancelled/no-task cũng thỏa. Ý nghĩa bàn giao cần xác nhận |
| Latest inspection Passed | [TaskLifecycle](../Services/TaskLifecycle.cs), dòng 69–80 | Gate khi hoàn thành Task RequiresInspection; create/confirm Handover không kiểm trực tiếp |
| Acceptance chính thức | [QualityService](../Services/QualityService.cs), dòng 376–410 | Latest Passed + độc lập + punch Verified + approved version/cùng project/quyền/link; Handover chưa liên kết |
| Incident/RFI tồn đọng | Archive kiểm mọi incident chưa Resolved/Closed, mọi RFI chưa Closed | Create/confirm không kiểm; severity/importance không được dùng để nới archive |
| Inspection Pending | Archive kiểm bất kỳ pending, kể cả lịch sử | Không thay bằng latest-only âm thầm |
| Punch Verified | Acceptance kiểm punch của inspection | Handover/archive chưa kiểm riêng toàn bộ punch của project |
| Hồ sơ bắt buộc/WBS/tài sản | Không có trong gate Handover | Cần template/type/scope và nguồn tham chiếu rõ |
| Điều kiện không đổi lúc xác nhận | Confirm không kiểm task/project/Quality lại | Có check-then-write/race; cần tái kiểm và concurrency khi triển khai |

[TASK11 integration](../../task_11_cross_module_integration_notes.md), dòng 16 yêu cầu **giữ archive guard hiện có**. Bổ sung gate bàn giao khác hoặc thay guard phải có quyết định rõ; audit không sửa các quy tắc này.

## Quy trình và bên nhận — chưa chốt

Có thể chọn quy trình ngắn `Draft → Submitted → Accepted` có reject/revision, hoặc thêm Prepared/UnderReview/Completed/Archived khi có trách nhiệm khác nhau. Đây là phương án, không enum đã có.

Phải xác định người lập, bên giao, người review kỹ thuật, bên nhận, người confirm và người duyệt cuối; không để người lập tự giả định hai bên đã đồng ý. CR được phân công có thể đại diện khách hàng **nếu được chốt**, không suy quyền confirm từ tên người nhận.

Không sửa `Inspection.RequestedById` để thỏa SoD. Confirm bàn giao không tự Acceptance, Passed, Completed task hoặc archive dự án.

## Partial/conditional và tồn đọng

**NEED BUSINESS CONFIRMATION**:

- Partial cần tập item/quantity phạm vi, chống nhận trùng và quy tắc rollup; không dùng một boolean project cho tất cả.
- Conditional cần tồn tại cụ thể, mức nghiêm trọng, assignee/deadline/evidence, người chấp nhận rủi ro và người xác minh khép lại.
- Tham chiếu Punch/Incident/RFI hiện có; không tạo bản sao rồi hai nơi cập nhật độc lập.
- Conditional/partial không tự được archive khi guard toàn dự án còn fail; không tự đóng Quality, thu hồi thiết bị hay hoàn kho.

## Lịch sử, tài liệu và in

Dùng [DocumentVersion](../Models/DocumentModels.cs), dòng 5–35, link scope/approval/version, giữ hồ sơ đã phát hành; không lấy “current version” thay phiên bản đã ký. Mọi tải/xuất phải kiểm lại quyền document và handover, không đưa private storage path vào HTML/report.

Cần token và history actor/time/reason/version immutable theo pattern [DbContext](../Data/ApplicationDbContext.cs), dòng 1015–1051. In A4/PDF bàn giao chưa có; ClosedXML/QuestPDF đã tồn tại nhưng không tự triển khai export hay ký điện tử.
