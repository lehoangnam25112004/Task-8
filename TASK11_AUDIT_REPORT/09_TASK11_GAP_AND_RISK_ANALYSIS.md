# 09 — Khoảng trống, rủi ro và mức sẵn sàng

Audit tĩnh + đọc schema ngày 28/11/2026, không thay source/DB, không test runtime mới. Đây là phân tích nghiệp vụ/thiết kế, không phải kiểm thử khai thác bảo mật.

## 1. Kết luận mức sẵn sàng

**Đã có nền tảng, chưa đủ để chốt/triển khai toàn bộ TASK-11 mở rộng.**

- Incident: tạo/xem có scope, schema có status/resolution nhưng thiếu toàn bộ vòng xử lý/đóng.
- RFI: tạo/xem/trả lời, chưa phân công/deadline/revision/close.
- Inspection: có yêu cầu và Passed/Failed, history, latest/legacy và liên thông Task; chưa checklist/punch/formal acceptance/evidence workflow.
- Tám role hiện hành được dùng chung; có active/scope/read-only và test một phần. Không phải chưa có RBAC.
- Dữ liệu/tài liệu/master liên module đủ để tham khảo; thiếu link Quality tới Document/WBS/Diary/Material/Equipment/Team trực tiếp.
- Có **54 câu hỏi nghiệp vụ**, chưa được trả lời thay người dùng.

## 2. Gap/risk register

Mức ưu tiên là đề xuất xử lý trước khi triển khai, không phải điểm CVSS hoặc kết luận runtime.

| ID | Ưu tiên | Hiện trạng / bằng chứng | Ảnh hưởng và hướng quyết định |
|---|---|---|---|
| G01 | Cao | [QualityService, dòng 12–44](../Services/QualityService.cs#L12) chỉ create Incident/RFI; [Completion, dòng 59–66](../Services/CompletionService.cs#L59) cần Incident Resolved/Closed và RFI Closed | Không đủ đường UI để archive dự án có hồ sơ này; bổ sung lifecycle sau chốt Q12/Q18, không nới guard |
| G02 | Cao | [RespondRfi, dòng 51–57](../Services/QualityService.cs#L51) cho Answered trả lời tiếp, overwrite text/actor/time; [RfiRequest](../Models/RfiRequest.cs#L6) không history/token | Mất đối chiếu phản hồi; cần immutable issued response + revision/audit Q16/Q49 |
| G03 | Cao | [CreateIncident, dòng 24](../Services/QualityService.cs#L24) lưu AssignedToId trực tiếp; [LoadOptions, dòng 219](../Controllers/QualityController.cs#L219) lấy user trên hợp scope nhiều project | FK không bảo đảm assignee active/thuộc project được chọn; cần eligibility server Q10 |
| G04 | Cao | [TaskAccess, dòng 12–65](../Services/TaskAccess.cs#L12) cấp cùng quality rights cho năm role; [RecordInspection, dòng 94–165](../Services/QualityService.cs#L94) không self-inspection guard | Không tách kiểm tra/chấp nhận/duyệt; quyền quá rộng hay không phụ thuộc quyết định Q30/Q33/Q45 |
| G05 | Cao | [InspectionResult](../Models/InspectionResult.cs#L5) chỉ Pending/Passed/Failed; [TaskLifecycle, dòng 69–77](../Services/TaskLifecycle.cs#L69) latest Passed để Completed | Nếu thêm conditional/comments mà coi như Passed tùy ý có thể phá hiệu lực Task; cần Q29/Q32 |
| G06 | Cao | [TaskService, dòng 133](../Services/TaskService.cs#L133), [ProgressService, dòng 89](../Services/ProgressService.cs#L89) đều tạo inspection ngoài Quality | Thiết kế register riêng có thể trùng request/trạng thái; phải giữ nguồn chung Q46 |
| G07 | Trung bình–cao | [Models Quality](03_TASK11_EXISTING_DATA_MODEL.md#2-bốn-entity-đã-tồn-tại) không token riêng; inspection chỉ bắt Task concurrency | Có thể xử lý form stale như hiện hành; race RFI/aggregate chưa được bảo vệ đầy đủ. Cần token + test thật Q49; chưa tuyên bố đã tái hiện |
| G08 | Trung bình–cao | [DbContext, dòng 949–1025](../Data/ApplicationDbContext.cs#L949) không guard InspectionHistory; [History model](../Models/InspectionHistory.cs#L5) thiếu corrective/actor snapshot | Lịch sử chưa append-only đầy đủ và thiếu context; cần Q39/Q42/Q51 |
| G09 | Trung bình | [IncidentPriority](../Models/IncidentPriority.cs#L5), [Quality input](../ViewModels/QualityViewModels.cs#L6) và [CreateIncident](../Services/QualityService.cs#L12) không Enum.IsDefined/độ dài server | Invalid enum hoặc text quá dài có thể được lưu trên SQLite; cần validation chặt, không chỉ dropdown |
| G10 | Trung bình | [DbContext FK, dòng 801–845](../Data/ApplicationDbContext.cs#L801) chỉ hai parent FK; SQLite không composite/check cùng Project | Dữ liệu nhập ngoài service có thể mismatch; query inspection che mismatch nhưng không sửa data. Q51 |
| G11 | Trung bình | [ValidateProjectTask, dòng 168](../Services/QualityService.cs#L168) chỉ kiểm Project/Task; writable dựa không closed/archive | Business 11 “đang hoạt động” chưa rõ Draft/Planning/OnHold; Task Cancelled có thể được gửi trực tiếp khi create Incident/RFI dù dropdown loại | 
| G12 | Trung bình | [Controller Index, dòng 31/44/48](../Controllers/QualityController.cs#L31) Take(100) | Không register đầy đủ/paging/filter/aging; hồ sơ cũ ngoài 100 không có Details URL để tra. Q52–54 |
| G13 | Trung bình | [Quality views](02_TASK11_CODEBASE_AUDIT.md#2-mười-bảy-file-lõi) không details/evidence/history; Respond chỉ textarea | Người trả lời thiếu câu hỏi/context; người xem không thấy response, resolution, corrective details. Cần UX theo workflow |
| G14 | Trung bình | [Quality entity](03_TASK11_EXISTING_DATA_MODEL.md#2-bốn-entity-đã-tồn-tại) không code/deadline/category/location | Chưa trùng mã vì chưa có mã nghiệp vụ; không tính overdue/SLA hoặc thống kê severity đúng. Q04/Q07–09/Q22/Q50 |
| G15 | Trung bình–cao | [Quality model](../Models/InspectionRequest.cs#L6) chỉ CorrectiveAction text | Chưa theo dõi owner/hạn/lỗi/tái kiểm tra; chưa được phép coi mọi corrective text là PunchList/NCR. Q13–15/Q34–36 |
| G16 | Trung bình | [ProjectDocument](../Models/ProjectDocument.cs#L5) + [GetFile, dòng 627](../Services/ProjectDocumentService.cs#L627) có hệ thống file/approval riêng; Quality chưa link | Link file không đúng version/scope có thể làm sai hồ sơ; reuse hai chiều Q37–39. Không audit qua endpoint download vì có ghi audit |
| G17 | Trung bình | [ConstructionLog.Issues](../Models/ConstructionLog.cs#L21) và [TaskComment](../Models/TaskComment.cs) không FK Quality | Có nguy cơ tạo hai hồ sơ cùng vấn đề nếu tự chuyển text → Incident; cần nguồn chính/link Q47 |
| G18 | Trung bình | [EquipmentMaintenance](../Services/EquipmentService.cs#L336) đã có Inspection; [MaterialTransaction](../Models/MaterialTransaction.cs#L6) là nguồn kho | Không tự làm trùng kiểm định, điều chỉnh kho/status thiết bị hoặc tạo quarantine thiếu đặc tả. Q48 |
| G19 | Trung bình | [TaskAccess](../Services/TaskAccess.cs#L43) PD scoped + CR union; [DiaryAccess](../Services/ConstructionLogAccessService.cs#L126) PD global + CR hạn chế | Ma trận module khác không đồng nhất có chủ đích; không coi là lỗi và tự áp một helper lên tất cả. Q43/Q44 |
| G20 | Trung bình | [EmployeeService, dòng 226](../Services/EmployeeService.cs#L226) cảnh báo Incident khi nghỉ việc, không reassignment | Chưa bàn giao trách nhiệm issue/action; phải giữ identity/history Q10/Q51 |
| G21 | Cần làm rõ | [Business 11, dòng 31–35](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md#L31) và [System Architecture](../docs/02_System_Design/System_Architecture.md#L3) dùng SQL Server lịch sử | Không áp migration SQL Server lên SQLite; ưu tiên schema quan sát/source provider |
| G22 | Giới hạn bằng chứng | [Hai PDF thật](01_TASK11_DOCUMENTATION_INVENTORY.md#4-bảy-tài-liệu-nhị-phân-không-suy-diễn-nội-dung), Rule.md không có | Chưa đọc được hai PDF và chưa có Rule đầy đủ; không kết luận mọi tài liệu nghiệp vụ đã đối chiếu hoàn toàn |

G11 không coi linked Task Cancelled là bug nghiệp vụ đã chốt: có thể cần báo Incident của công việc đã hủy; phải hỏi thay vì tự chặn.

## 3. Rủi ro cần test sau khi được duyệt triển khai

| Nhóm | Test hiện có đọc được | Chưa phủ hoặc cần thêm |
|---|---|---|
| Identity/scope | TaskIntegrationTests và Task05/06 UI cho inspection, CR và read-only | Incident/RFI create/respond tám role, direct ID, user/assignee mất active, stale role |
| Workflow | Latest/older Pending, Failed ở 100, TaskHistory | Incident closure/reopen, RFI clarify/close/cancel, separation of duties |
| Data/concurrency | Task concurrency token, service validation inspection | Hai session RFI/inspection form stale thực; pending race; mã số race; aggregate append-only |
| File | Documents/diary có test module riêng | Quality link same-project và quyền file, version pin, compensation nếu upload mới |
| UI | Một số Quality interactions trong Task05/06 | Ba register tìm/lọc/paging, empty data, details/history/export, checklist/punch |
| Cross-module | TaskLifecycle/inspection integration | Không trừ kho/đổi thiết bị khi link Quality; warning vs hard gate; archive sau closure mới |

Không chạy test ở lần này, không có PASS/FAIL/SKIP mới. Không dùng “chưa có test” để xóa test cũ hoặc hạ assert ở bước triển khai.

## 4. Thứ tự quyết định đề xuất

1. Chốt phạm vi ba nhóm, nghĩa RFI, cấp nghiệm thu và nguồn Rule/tài liệu còn thiếu.
2. Chốt ma trận tám role/scope/đa-role, các action và separation of duties.
3. Chốt Incident/RFI closure và ảnh hưởng Completion, giữ latest/legacy Task.
4. Chốt document version, checklist/punch/NCR, deadline và tác động liên module.
5. Sau đó mới thiết kế schema additive, migration test copy, service/validation/history/concurrency và test.

Các bước là khuyến nghị, chưa bắt đầu triển khai. Mọi câu hỏi tập trung trong [báo cáo 10](10_TASK11_BUSINESS_QUESTIONS.md).

## 5. Xác nhận phạm vi read-only

Không chạy app/build/test/EF update, không seed, không cài package, không chỉnh source/Identity/role/database, không commit/push. Chỉ SELECT/PRAGMA immutable SQLite và đọc source/tài liệu. Mười Markdown báo cáo là deliverable duy nhất trong repository.

Đối chiếu SHA-256 của **516 tệp có trước khảo sát**, gồm source/tài liệu và các DB/sidecar trong phạm vi: không có tệp bị sửa hoặc mất. Các đường dẫn mới trong phạm vi chỉ là mười Markdown báo cáo. Kiểm tra cấu trúc đủ 10 file, Q01–Q54 duy nhất/đúng thứ tự và đường dẫn bằng chứng; không đưa mật khẩu hoặc dữ liệu tài khoản vào báo cáo.
