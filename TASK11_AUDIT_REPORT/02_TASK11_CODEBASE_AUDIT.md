# 02 — Khảo sát mã nguồn TASK-11

Repository: `D:\Task 3\Task-2-main`. Ngày 28/11/2026. Chỉ đọc source hiện hành, bao gồm thay đổi TASK-10 chưa commit; không dùng Git HEAD thay cho worktree.

## 1. Phạm vi và cách đếm

- Quét nội dung **366 tệp source**: 233 C#, 93 Razor, 21 JavaScript, 18 CSS, 1 Python.
- Trong đó **333 tệp do dự án quản lý**, 33 source thư viện tại `wwwroot/lib` chỉ quét, không audit sâu thư viện.
- **17 tệp lõi trực tiếp** dưới đây được đọc đầy đủ.
- **64 tệp gián tiếp có nội dung liên quan** trong source dự án: tích hợp, metadata migration, UI/fixture và test. Đây là phân loại theo nội dung, không phải 64 nghiệp vụ độc lập.
- Kết quả từ khóa thô: 80 source có match; loại 1 match không liên quan trong jQuery; thêm 2 entity RfiRequest/RfiStatus không khớp từ khóa `\brfi\b` do tên ghép. Tổng phân loại trực tiếp + gián tiếp = **81**.
- Ngoài 81 tệp này, đọc thêm entity/helper/access dùng chung có thể tái sử dụng; không suy rằng source không có match là không có phụ thuộc.
- Semantic search không trả kết quả do timeout; dùng duyệt cấu trúc, tìm nội dung và đọc trực tiếp. Không chạy build/test/app vì đây là audit chỉ đọc.

## 2. Mười bảy file lõi

| File | Bằng chứng / chức năng |
|---|---|
| [Incident.cs](../Models/Incident.cs#L6) | Project, Task tùy chọn, priority/status, assignee, resolution, reporter |
| [IncidentPriority.cs](../Models/IncidentPriority.cs#L5) | Low/Medium/High/Critical |
| [IncidentStatus.cs](../Models/IncidentStatus.cs#L5) | Open/InProgress/Resolved/Closed |
| [RfiRequest.cs](../Models/RfiRequest.cs#L6) | Question và một Response hiện hành |
| [RfiStatus.cs](../Models/RfiStatus.cs#L5) | Open/Answered/Closed |
| [InspectionRequest.cs](../Models/InspectionRequest.cs#L6) | Task bắt buộc, result/notes/corrective action, người yêu cầu/kiểm tra |
| [InspectionResult.cs](../Models/InspectionResult.cs#L5) | Pending/Passed/Failed |
| [InspectionHistory.cs](../Models/InspectionHistory.cs#L5) | Kết quả, notes, người và lúc kiểm tra |
| [QualityViewModels.cs](../ViewModels/QualityViewModels.cs#L6) | Năm model input, model Index |
| [QualityController.cs](../Controllers/QualityController.cs#L15) | Authorize, scope, GET/POST/form, Index query |
| [QualityService.cs](../Services/QualityService.cs#L10) | Năm phương thức ghi nghiệp vụ |
| [IQualityService.cs](../Services/Interfaces/IQualityService.cs#L6) | Năm hợp đồng service; không có edit/close Incident hay close RFI |
| [Index.cshtml](../Views/Quality/Index.cshtml#L17) | Ba bảng, form ghi kết quả, CR chỉ xem inspection |
| [CreateIncident.cshtml](../Views/Quality/CreateIncident.cshtml#L5) | Project/Task/assignee/priority/text |
| [CreateRfi.cshtml](../Views/Quality/CreateRfi.cshtml#L5) | Project/Task/subject/question |
| [RespondRfi.cshtml](../Views/Quality/RespondRfi.cshtml#L4) | Chỉ textarea phản hồi, không hiển thị câu hỏi trong form |
| [CreateInspection.cshtml](../Views/Quality/CreateInspection.cshtml#L5) | Chỉ chọn Task |

## 3. Từng luồng đang chạy theo code

| Luồng | Controller → Service | Quy tắc đã có | Thiếu hoặc giới hạn |
|---|---|---|---|
| Danh sách `/Quality` | [Index, dòng 21](../Controllers/QualityController.cs#L21) → DbContext trực tiếp | Actor active; project scope; consistency Project/Task của inspection; CR đơn role không thấy Incident/RFI | Mỗi bảng lấy 100, không paging/search/filter; không Details, empty-state rõ ràng hay history view |
| Tạo Incident | [CreateIncident, dòng 54/63](../Controllers/QualityController.cs#L54) → [dòng 12](../Services/QualityService.cs#L12) | ModelState, role/scope/read-only, Project/Task cùng dự án, reporter từ phiên | Assignee nullable; không xác minh assignee thuộc đúng project/active/đúng role ở server; không loại/severity độc lập, ảnh hay mã |
| Tạo RFI | [CreateRfi, dòng 79/88](../Controllers/QualityController.cs#L79) → [dòng 30](../Services/QualityService.cs#L30) | Actor/scope, Project/Task cùng dự án, Trim | Không deadline, người nhận, phân công, version câu hỏi hay draft/submit |
| Phản hồi RFI | [RespondRfi, dòng 111/121](../Controllers/QualityController.cs#L111) → [dòng 47](../Services/QualityService.cs#L47) | Chặn ngoài scope hoặc dự án đóng; chặn Closed ở service | Open và Answered đều có thể trả lời; ghi đè Response/actor/time cũ; chưa lịch sử/duyệt/close |
| Tạo yêu cầu kiểm tra | [CreateInspection, dòng 137/146](../Controllers/QualityController.cs#L137) → [dòng 62](../Services/QualityService.cs#L62) | RequiresInspection, không Cancelled/Completed/100%, không còn Pending; TaskLifecycle → PendingInspection/100 | Không ngày hẹn, checklist, vị trí, tiêu chuẩn hay phân công inspector |
| Ghi kết quả | [RecordInspection, dòng 175](../Controllers/QualityController.cs#L175) → [dòng 94](../Services/QualityService.cs#L94) | Passed/Failed, Failed cần khắc phục; chỉ Pending; latest theo RequestedAt/Id; history + TaskLifecycle trong một SaveChanges | Không tách inspect/verify/approve; không cấm người yêu cầu tự ghi; không evidence bắt buộc |

Các GET Create/Respond và POST đều kiểm quyền tại server. POST có `[ValidateAntiForgeryToken]`. Các tuple thất bại được chuyển thành ModelState/TempData, không mô tả thành thành công.

### Luồng tạo inspection ngoài `/Quality`

[TaskService.UpdateAsync, dòng 133–148](../Services/TaskService.cs#L133) và [ProgressService.UpdateAsync, dòng 89–105](../Services/ProgressService.cs#L89) cũng tạo InspectionRequest khi chuyển sang PendingInspection. Đường Progress yêu cầu `CanWriteQuality`. Không được thiết kế một register nghiệm thu mới bỏ qua hai nguồn này.

### Latest và legacy

[QualityService, dòng 114–158](../Services/QualityService.cs#L114) chỉ thay đổi Task nếu request là mới nhất. Pending cũ vẫn được ghi kết quả/lịch sử; nhánh này đổi Task.ConcurrencyStamp để xung đột với ghi Task đồng thời, nhưng không đổi %/status. Đây là quyết định tương thích legacy đã được ghi trong [báo cáo TASK-05, dòng 63](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md#L63), không coi là bug cần bỏ.

## 4. Authorization: đã có và không nên suy diễn

[TaskAccess, dòng 12–65](../Services/TaskAccess.cs#L12):

- QualityRoles = Admin/PD/PM/SM/SE. Worker/MS không xem Quality; CR đơn role chỉ xem inspection.
- Admin có scope global **trừ** khi kèm CR. PD không global trong Quality.
- Các role không Admin: PM chính hoặc ProjectMember active. CR, kể cả đa-role, cần membership active + OrganizationName khớp ClientName.
- CR đa-role **hợp quyền chức năng** với role Quality khác trong scope bị thu hẹp; không áp CR read-only tuyệt đối như TASK-10.
- Dự án archived/completed/cancelled không được ghi; Draft/Planning/OnHold không bị loại chỉ vì không InProgress.
- Controller lấy role DB ở [CurrentAccessAsync, dòng 234](../Controllers/QualityController.cs#L234). TaskAccess/service nhận collection role từ caller; service không tự đọc role DB lần nữa. Đây là ranh giới tin cậy nội bộ cần giữ rõ.
- Không có quyền theo entity Site hay theo TaskAssignment riêng cho Quality; role SE trong scope không cần được giao Task để ghi inspection.

Ma trận hiện trạng và đề xuất chưa chốt: [báo cáo 08](08_TASK11_ROLE_PERMISSION_PRELIMINARY.md).

## 5. Database/migration/concurrency

- [DbContext, dòng 106–112](../Data/ApplicationDbContext.cs#L106) khai báo bốn DbSet; [dòng 801–845](../Data/ApplicationDbContext.cs#L801) cấu hình FK.
- SQLite tạo bảng Quality ngay trong [InitialSqlite, dòng 35/36/38/42](../Migrations/20261111092125_InitialSqlite.cs#L35). Migration SQL Server [AddQualityAndInspection](../Migrations.SqlServer/20261111085249_AddQualityAndInspection.cs#L12) là lịch sử riêng.
- [Program, dòng 12–16](../Program.cs#L12) dùng SQLite; [csproj](../ConstructionProjectManagement.csproj) loại source Migrations.SqlServer khỏi build chính.
- Không có mã nghiệp vụ unique, check enum hoặc concurrency token riêng trên bốn bảng Quality.
- Task.ConcurrencyStamp là token ở [DbContext, dòng 392](../Data/ApplicationDbContext.cs#L392). Hai luồng inspection bắt DbUpdateConcurrencyException. Đây là bảo vệ Task khi SaveChanges cạnh tranh, **không phải token gửi từ form inspection**, không bảo vệ ghi đè RFI.
- [DbContext, dòng 949–966 và 1007–1025](../Data/ApplicationDbContext.cs#L949) bảo vệ lịch sử Document/ConstructionLog/Material; không có append-only guard tương ứng cho InspectionHistory.
- Chưa có unique partial index “một Pending mỗi Task”; hiện bảo vệ bằng query và cập nhật token Task. Không kết luận race đã tái hiện khi chưa chạy thử.

## 6. Validation và UI

- Quality input model có Required nhưng không đồng bộ MaxLength với Entity; `[Required]` trên int không tự loại 0. Project/Task tồn tại được service xác minh.
- Priority Incident chưa `Enum.IsDefined`; assignee được nạp theo **hợp các project có quyền ghi**, không theo Project đã chọn và không được kiểm lại tại service. FK chỉ chứng minh user tồn tại.
- Result chỉ Passed/Failed được kiểm rõ ở service; Failed bắt buộc CorrectiveAction, có % mới dưới 100 khi cần.
- Không upload/action tải tệp Quality; không hình ảnh, modal bằng chứng, export A4/PDF hay bảng lịch sử riêng.
- [Menu, dòng 49](../Views/Shared/_Layout.cshtml#L49) hiện link Quality cho cả role bị từ chối. Đây là độ rõ UX, không có nghĩa bypass server.
- Respond form thiếu subject/question/context; Index không hiển thị Response/Resolution/CorrectiveAction hay Inspector/time/history đầy đủ.

## 7. Kiểm thử hiện có — chỉ đọc, không chạy lại

| File/ca | Bằng chứng được phủ |
|---|---|
| [TaskIntegrationTests, dòng 843](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L843) | Tám role tạo inspection |
| [dòng 1175](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1175) | Tám role ghi inspection |
| [dòng 1204 và 1224](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1204) | Dự án đóng, outside scope, inactive, CR đa-role mismatch |
| [dòng 1031 và 1077](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1031) | TaskLifecycle across modules; Failed ở 100 cần % mới và history |
| [dòng 1102](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1102) | Pending cũ ghi kết quả nhưng không đổi Task |
| [dòng 1266](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1266) | CR chỉ inspection; multi-role hợp quyền trong scope |
| [Task05UiTests, dòng 93 và 315](../tests/WbsUi.Tests/Task05UiTests.cs#L93) | UI role matrix, CR chỉ đọc/không thấy Incident/RFI |
| [Task06UiTests, dòng 588 và 666](../tests/WbsUi.Tests/Task06UiTests.cs#L588) | Tám role nghiệm thu qua Progress và chặn ghi dự án đóng |

Không tìm thấy test trực tiếp gọi CreateIncidentAsync/CreateRfiAsync/RespondRfiAsync trong các test C# đã quét. Có fixture Incident/RFI để kiểm scope, không đồng nghĩa đã test lifecycle/validation ba service này.

Không có file Task11 test riêng. Không ghi PASS/FAIL mới; chưa đánh giá đầy đủ UI tám role cho Incident/RFI, race hai request thực, audit bất biến hay đính kèm Quality.

## 8. Phân nhóm 64 source gián tiếp

- **Migration/metadata: 26** source trong Migrations/Migrations.SqlServer có schema Quality, gồm InitialSqlite, các Designer kế thừa và snapshot; không tính mỗi Designer là một feature mới.
- **Controller/Data: 5**: DocumentsController, TasksController, ApplicationDbContext, Task07TestDataSeeder, Task08TestDataSeeder.
- **Models: 3**: Task, Task03Enums, TaskStatus.
- **Services: 9**: CompletionService, ContractService, DashboardService, EmployeeService, EquipmentService, ProgressService, ProjectDocumentService, TaskLifecycle, TaskService.
- **Test/fixture/script: 11**: TaskIntegrationTests, Task06MigrationTests, Task07HrAndTeamsTests, Task08MigrationTests, Task09EquipmentTests, Task05UiTests, Task06UiTests, Task08UiTests, Task06FakeData/Program, Task10SeedTool/Program, task04_fake_data.py.
- **ViewModels: 3**: DashboardViewModel, EmployeeViewModels, TaskViewModels.
- **Views: 7**: ConstructionLogs/_Form và Details, Dashboard/Index, Equipment/Maintenance, Progress/Index, Shared/_Layout, Tasks/_TaskForm.

Các entity dùng chung và access không chứa từ khóa (Project, ProjectMember, WorkItem, DocumentVersion, ConstructionLogDetails, TaskAccess...) vẫn đã được đối chiếu tại [báo cáo 03](03_TASK11_EXISTING_DATA_MODEL.md) và [04](04_TASK11_CROSS_MODULE_ANALYSIS.md). Số đếm gián tiếp trên không phải số lượng tất cả tệp có thể phải sửa khi triển khai.
