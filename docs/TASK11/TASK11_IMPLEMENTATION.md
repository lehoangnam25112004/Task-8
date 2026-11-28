# TASK-11 — Báo cáo triển khai và kiểm chứng

## 1. Tài liệu tham chiếu và phạm vi đã chốt

Đối chiếu với bốn tài liệu bắt buộc, không sửa nội dung đặc tả:

- [Nghiệp vụ](../../../task_11_business_specification.md).
- [Ma trận 8 chức vụ](../../../task_11_8_role_permission_matrix.md).
- [Schema](../../../task_11_data_model_schema.md).
- [Liên module](../../../task_11_cross_module_integration_notes.md).

Các quyết định bổ sung đã được người dùng xác nhận:

1. Người yêu cầu không tự ghi `Passed`/`Failed` hoặc Acceptance, kể cả Admin và bản ghi legacy. Người được giao khắc phục không tự xác minh đóng Incident/Punch; reporter có thể xác minh khi không phải assignee.
2. MS xem Incident có `Category=Materials`; RFI/Inspection dùng `IsMaterialsRelated`. Worker theo reporter/assignee hoặc `TaskAssignment` phù hợp. CR đơn vai trò không thấy Incident nội bộ; CR đa vai trò hợp quyền trong phạm vi khách hàng đã thu hẹp.
3. Giữ nguyên enum trạng thái cũ. Reopen Incident là `Closed → InProgress`; Clarify RFI là `Answered → Open`; cả hai cần lý do. Close RFI chỉ chấp nhận revision mới nhất. Admin cần lý do cho ngoại lệ Close/Clarify/Acceptance.
4. Acceptance riêng, một lần, không revoke; không trì hoãn việc latest `Passed` chuyển Task sang `Completed/100%`. CR phải được giao qua `AssignedAcceptanceToId`. Biên bản phải là phiên bản tài liệu Approved, cùng dự án và đã liên kết.
5. Punch dùng chung cho Incident/Inspection: `Open → InProgress → Resolved → Verified`. Giao/chuyển giao trước Verified cần người active hợp scope và hạn; Resolve/Verify cần ghi chú. Verified không sửa lại. Punch chưa Verified chặn Incident Closed và Acceptance, không thêm guard vào CompletionService.
6. Lưu UTC, hiển thị/nhập UTC+07. Incident mới bắt buộc OccurredAt không tương lai; giao xử lý cần DueAt; Resolve High/Critical cần RootCause và minh chứng. RFI mới cần DueAt tương lai; legacy giữ nullable.
7. Backfill phản hồi RFI legacy có provenance, không tự bịa actor/thời điểm thiếu. Không triển khai aggregate NCR/CAPA/ITP riêng.
8. Được cập nhật kỳ vọng Quality cũ ở test TASK-05/06 khi bị ma trận mới thay thế; giữ nguyên assert Task/Progress, tăng assert scope và dùng actor kiểm tra độc lập. Fixture migration TASK-07/08 chỉ bổ sung opt-in TASK-11 ở nhánh được phép; giữ kiểm tra từ chối.

## 2. Thành phần và đối chiếu đặc tả

| Nhóm yêu cầu     | Hiện thực và kiểm chứng                                                                                                                                                                                                                                                                       |
| ------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Incident            | Mã tự cấp theo loại, Category/Severity/LocationArea/OccurredAt/DueAt, phân công, khắc phục/RootCause/minh chứng, xác minh đóng độc lập, mở lại có lý do và history.                                                                                                            |
| RFI                 | Nhiều Task cùng dự án, giao người phản hồi hợp lệ, revision append-only, giữ Response cũ để tương thích, Clarify/Close latest và history.                                                                                                                                        |
| Inspection          | Điều phối chung Quality/Task/Progress; giữ RequiresInspection, latest, chặn Pending trùng, TaskLifecycle Passed/Failed, corrective action và lịch sử.                                                                                                                                     |
| Acceptance          | Một lần, tách trách nhiệm, latest Passed, phiên bản biên bản Approved cùng dự án, Punch đã Verified, phân công CR và guard in A4/PDF ở server.                                                                                                                                   |
| RBAC/scope          | Vai trò hiện hành, IsActive và scope lấy DB mỗi request; Admin không CR global; quản lý theo TaskAccess hiện hữu; CR theo thành viên active + tổ chức khách hàng; hợp quyền CR đa vai trò trong scope thu hẹp.                                                               |
| Schema additive     | Giữ PK/enum/cột cũ; bổ sung token Guid concurrency, snapshot và 7 bảng; unique mã theo Project/loại, FK master data mới Restrict, CHECK một parent cho liên kết/Punch.                                                                                                                 |
| History/concurrency | Cùng SaveChanges với thay đổi nghiệp vụ; bảo vệ history/document links chống sửa/xóa và nội dung RFI revision chống ghi đè; token cũ trả thông báo xung đột, không ghi đè phiên thắng.                                                                                  |
| UI                  | Danh sách scoped, tìm kiếm/dự án, phân trang riêng từng bảng; chi tiết/history tiếng Việt; nút theo quyền/trạng thái, tài liệu qua guard Documents, Punch, phân công CR và bản in A4. Form lỗi hiển thị validation và giữ thời điểm UTC+07 người dùng vừa nhập. |
| TASK-01..10         | Không tạo role hệ thống mới, không tự tạo/đổi phân công Task, không trừ/hoàn kho, không đổi thiết bị/WBS, không sinh Incident tự động từ nhật ký. Giữ CompletionService và TaskAccess/TaskLifecycle chung. Dashboard Quality scoped.                                  |

### Sơ đồ điều phối kiểm tra

```mermaid
flowchart LR
    Q["QualityController"] --> S["QualityService"]
    S --> W["InspectionWorkflow: validation và staging"]
    T["TaskService"] --> W
    P["ProgressService"] --> W
    S --> L["TaskLifecycle và lịch sử Task"]
    T --> L
    P --> L
    W --> D["ApplicationDbContext / SQLite"]
    L --> D
    S --> D
```

Acceptance không thay thế kết quả kiểm tra và không tự ghi lại phần trăm/trạng thái Task. Các tham chiếu nhật ký/WBS hiện dùng Task/WorkItem và tài liệu chung; chưa có action/FK liên kết trực tiếp ConstructionLog–Quality. Đây là khả năng tham chiếu tùy chọn, không phải tự động tạo Incident.

## 3. Migration và an toàn DB

Migration: `20261128111342_Task11QualityCompletion`.

Chỉ áp migration lên bản sao độc lập, tạo bằng SQLite backup để bao gồm dữ liệu WAL nhất quán:

```text
C:\Users\OSAKA\.copilot\session-state\bebc9857-c3df-4cc9-854f-61883355604f\files\ConstructionProjectManagement.Task11Test.db
```

Bản trước migration cùng thư mục: `ConstructionProjectManagement.Task11BeforeMigration.db`.

Kết quả so sánh trước/sau:

- Migration đã áp: **13 → 14**.
- Bảo toàn toàn bộ cột/dữ liệu cũ của **60 bảng / 150 dòng**.
- `PRAGMA foreign_key_check`: **0 lỗi**; `PRAGMA integrity_check`: **ok**.
- Model không có pending changes.
- Hash DB gốc và DB TASK-10 được so sánh với baseline, không thay đổi tại lần kiểm chứng migration và lần kiểm tra cuối sau toàn bộ test. Đối chiếu lại copy cuối vẫn bảo toàn 60 bảng / 150 dòng, FK=0, integrity=ok, đủ 14 migration.
- Không chạy migration hay seeder TASK-11 vào DB gốc hoặc DB TASK-10 người dùng đang chạy.

Lưu ý: design-time factory hiện dùng SQLite `:memory:`. EF CLI phải có `--connection` tuyệt đối; chỉ đặt biến môi trường connection không đủ cho factory này. Không thay đổi factory hoặc cấu hình mặc định của repository.

```powershell
Set-Location 'D:\Task 3\Task-2-main'
dotnet ef database update --no-build --connection 'Data Source=C:\Users\OSAKA\.copilot\session-state\bebc9857-c3df-4cc9-854f-61883355604f\files\ConstructionProjectManagement.Task11Test.db'
dotnet ef migrations has-pending-model-changes --no-build
```

Runtime thêm guard `CPMS_ALLOW_TASK11_MIGRATION=true`, đặt sau guards TASK-06..09 để giữ thứ tự từ chối cũ. EF CLI không đi qua runtime guard: luôn kiểm tra chính xác đường dẫn copy trước khi chạy.

SQLite/EF phát cảnh báo khi rebuild bảng và PRAGMA foreign_keys trong migration. Đã kiểm dữ liệu/FK thực tế và test backfill legacy; không tuyên bố migration không có cảnh báo. Triển khai môi trường khác vẫn cần backup, kiểm chứng bản sao và xác nhận thủ công, không tự bật opt-in production.

## 4. Kết quả build/test

Đã nhận đủ kết quả TRX của các lượt tổng cuối: **573 pass / 0 fail / 0 skip**.

| Bộ kiểm tra                                                     | Pass | Fail | Skip |
| ----------------------------------------------------------------- | ---: | ---: | ---: |
| Focused migration + startup TASK-07/08 + print dự án đóng     |    5 |    0 |    0 |
| Focused UI TASK-11 + readonly inspection TASK-06                  |   20 |    0 |    0 |
| Toàn bộ business/integration/hồi quy                           |  387 |    0 |    0 |
| Toàn bộ UI/hồi quy                                             |  186 |    0 |    0 |
| Focused CR đa vai trò, đổi quyền/member, vô hiệu hóa user |    1 |    0 |    0 |

Business gồm 350 test hồi quy và 37 test TASK-11 (35 nghiệp vụ + 2 migration). UI gồm 174 test hồi quy và 12 test TASK-11.

| Nhóm hồi quy                              | Business/integration pass |                                     UI pass |
| ------------------------------------------- | ------------------------: | ------------------------------------------: |
| TASK-02                                     |                         8 |                   Qua fixture scope dự án |
| TASK-03 hợp đồng/tài liệu              |                        17 | Qua fixture, liên kết/xem/tải tài liệu |
| WBS TASK-04                                 |                        22 |                                          14 |
| TASK-05/06 tích hợp + migration TASK-06   |                       139 |                                          73 |
| TASK-07 nhân sự/controller/seed/migration |                        40 |                                          15 |
| TASK-08 vật tư/migration                  |                        54 |                                          18 |
| TASK-09 thiết bị/seed/migration           |                        45 |                                          26 |
| TASK-10 nhật ký                           |                        25 |                                          28 |
| TASK-11                                     |                        37 |                                          12 |

Identity/RBAC TASK-01 được dùng trong các fixture đăng nhập, kiểm tra 8 vai trò và active user/member. Bảng phản ánh phạm vi bộ test hiện có, không tuyên bố phủ mọi chức năng của từng task.

TRX cuối được chuyển ra ngoài source vào thư mục bằng chứng phiên làm việc, giữ cả các báo cáo thất bại trước đó để truy vết:

```text
C:\Users\OSAKA\.copilot\session-state\bebc9857-c3df-4cc9-854f-61883355604f\files\task11-full-business-final.trx
C:\Users\OSAKA\.copilot\session-state\bebc9857-c3df-4cc9-854f-61883355604f\files\task11-full-ui-verified.trx
```

Lượt UI trước: 185 pass / 1 fail / 0 skip. Ca fail kỳ vọng redirect 302 cho Details khi user bị vô hiệu hóa, trong khi contract Details trả 404 để không lộ hồ sơ. Chỉ sửa test sang 404, tăng assert không lộ nội dung, chứng minh hồ sơ truy cập được sau khi bật lại member và trước khi vô hiệu hóa user, đồng thời kiểm tra Index bị redirect AccessDenied. Không sửa guard, không nới quyền, không skip test, không sửa RequestedById của dữ liệu thật.

Build app cuối: thành công, 0 lỗi. Incremental build có 0 warning; các lần compile/test trước vẫn có cảnh báo sẵn có NU1903 SQLitePCLRaw 2.1.11 và Contract.Project/ProjectId obsolete. Không tự nâng dependency ngoài phạm vi.

Các ca TASK-11 bao gồm:

- Ma trận 8 vai trò: tạo/xem/ghi kết quả/Acceptance, nút và URL trực tiếp, in PDF thật, tải tài liệu.
- Active user/member; scope khách hàng và CR đa vai trò; đổi quyền/thành viên trong DB khi cookie vẫn còn.
- Incident Assign/Resolve/Close/Reopen, Severity/RootCause, actor độc lập.
- RFI nhiều Task, revision/Clarify/latest Close, người phản hồi/phân công, lịch sử không ghi đè.
- Shared inspection orchestration, Pending trùng/RequiresInspection/latest, Passed/Failed và tiến độ.
- Biên bản sai dự án/chưa Approved, Acceptance một lần/SoD, Punch chuyển giao/khắc phục/xác minh.
- Hai browser sessions thật với token cũ; concurrency ở DB.
- UTC+07, ngày tương lai và form lỗi không cộng múi giờ thêm lần nữa.
- Backfill RFI legacy, cột/dữ liệu cũ, FK, opt-in migration và model snapshot.
- Không đổi tồn kho/thiết bị; giữ guard hoàn tất/lưu trữ.

```powershell
dotnet build ConstructionProjectManagement.csproj --no-restore -v minimal
dotnet test tests\ConstructionProjectManagement.Tests\ConstructionProjectManagement.Tests.csproj --no-restore -v minimal --logger 'trx;LogFileName=task11-full-business-final.trx'
dotnet test tests\WbsUi.Tests\WbsUi.Tests.csproj --no-restore -v minimal --logger 'trx;LogFileName=task11-full-ui-verified.trx'
```

Không build lại app output khi UI fixture đang giữ DLL trên Windows; chạy tuần tự nếu có thay đổi source cần rebuild. UI fixture tự dùng DB/server temp riêng, tự đóng PID nó tạo; không dừng server của người dùng.

## 5. Danh sách file tạo/chỉnh sửa

### Tạo mới

- [Helpers/QualityTime.cs](../../Helpers/QualityTime.cs)
- [Models/QualityEnums.cs](../../Models/QualityEnums.cs)
- [Models/IncidentHistory.cs](../../Models/IncidentHistory.cs)
- [Models/RfiResponse.cs](../../Models/RfiResponse.cs)
- [Models/RfiHistory.cs](../../Models/RfiHistory.cs)
- [Models/RfiTaskLink.cs](../../Models/RfiTaskLink.cs)
- [Models/QualityDocumentLink.cs](../../Models/QualityDocumentLink.cs)
- [Models/PunchListItem.cs](../../Models/PunchListItem.cs)
- [Models/PunchListHistory.cs](../../Models/PunchListHistory.cs)
- [Services/QualityAccess.cs](../../Services/QualityAccess.cs)
- [Services/InspectionWorkflow.cs](../../Services/InspectionWorkflow.cs)
- [Views/Quality/Details.cshtml](../../Views/Quality/Details.cshtml)
- [Views/Quality/Print.cshtml](../../Views/Quality/Print.cshtml)
- [Views/Quality/_RecordToken.cshtml](../../Views/Quality/_RecordToken.cshtml)
- [Views/Quality/_Evidence.cshtml](../../Views/Quality/_Evidence.cshtml)
- [Views/Quality/_PunchList.cshtml](../../Views/Quality/_PunchList.cshtml)
- [Migrations/20261128111342_Task11QualityCompletion.cs](../../Migrations/20261128111342_Task11QualityCompletion.cs)
- [Migrations/20261128111342_Task11QualityCompletion.Designer.cs](../../Migrations/20261128111342_Task11QualityCompletion.Designer.cs)
- [tests/ConstructionProjectManagement.Tests/Task11QualityTests.cs](../../tests/ConstructionProjectManagement.Tests/Task11QualityTests.cs)
- [tests/ConstructionProjectManagement.Tests/Task11MigrationTests.cs](../../tests/ConstructionProjectManagement.Tests/Task11MigrationTests.cs)
- [tests/WbsUi.Tests/Task11UiTests.cs](../../tests/WbsUi.Tests/Task11UiTests.cs)
- Báo cáo này.

### Chỉnh sửa

- [Models/Incident.cs](../../Models/Incident.cs)
- [Models/RfiRequest.cs](../../Models/RfiRequest.cs)
- [Models/InspectionRequest.cs](../../Models/InspectionRequest.cs)
- [Models/InspectionHistory.cs](../../Models/InspectionHistory.cs)
- [Data/ApplicationDbContext.cs](../../Data/ApplicationDbContext.cs)
- [Data/DbInitializer.cs](../../Data/DbInitializer.cs)
- [Migrations/ApplicationDbContextModelSnapshot.cs](../../Migrations/ApplicationDbContextModelSnapshot.cs)
- [Services/QualityService.cs](../../Services/QualityService.cs)
- [Services/Interfaces/IQualityService.cs](../../Services/Interfaces/IQualityService.cs)
- [Services/TaskService.cs](../../Services/TaskService.cs)
- [Services/ProgressService.cs](../../Services/ProgressService.cs)
- [Controllers/QualityController.cs](../../Controllers/QualityController.cs)
- [ViewModels/QualityViewModels.cs](../../ViewModels/QualityViewModels.cs)
- [Services/DashboardService.cs](../../Services/DashboardService.cs)
- [ViewModels/DashboardViewModel.cs](../../ViewModels/DashboardViewModel.cs)
- [Views/Dashboard/Index.cshtml](../../Views/Dashboard/Index.cshtml)
- [Views/Quality/Index.cshtml](../../Views/Quality/Index.cshtml)
- [Views/Quality/CreateIncident.cshtml](../../Views/Quality/CreateIncident.cshtml)
- [Views/Quality/CreateRfi.cshtml](../../Views/Quality/CreateRfi.cshtml)
- [Views/Quality/CreateInspection.cshtml](../../Views/Quality/CreateInspection.cshtml)
- [Views/Quality/RespondRfi.cshtml](../../Views/Quality/RespondRfi.cshtml)
- [tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs](../../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs)
- [tests/ConstructionProjectManagement.Tests/Task07HrAndTeamsTests.cs](../../tests/ConstructionProjectManagement.Tests/Task07HrAndTeamsTests.cs)
- [tests/ConstructionProjectManagement.Tests/Task08MigrationTests.cs](../../tests/ConstructionProjectManagement.Tests/Task08MigrationTests.cs)
- [tests/WbsUi.Tests/Task05UiTests.cs](../../tests/WbsUi.Tests/Task05UiTests.cs)
- [tests/WbsUi.Tests/Task06UiTests.cs](../../tests/WbsUi.Tests/Task06UiTests.cs)

Không có thay đổi hiệu lực ở migration TASK-10, CompletionService, TaskAccess, TaskLifecycle, Program, design-time factory, cấu hình connection mặc định hoặc các seeder hiện hành. Các file DB WAL/SHM của server người dùng không phải source TASK-11 và không được xóa.

## 6. Kiểm tra UI thủ công trên copy TASK-11

Không thay đường dẫn DB đang chạy ở cổng 51879. Mở PowerShell mới, dùng copy riêng và cổng khác:

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$env:ConnectionStrings__DefaultConnection = 'Data Source=C:\Users\OSAKA\.copilot\session-state\bebc9857-c3df-4cc9-854f-61883355604f\files\ConstructionProjectManagement.Task11Test.db'
$env:CPMS_ALLOW_TASK11_MIGRATION = 'true'
$env:CPMS_SEED_TASK10 = 'false'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:51880'
dotnet run --no-build --no-launch-profile
```

Nếu cổng 51880 đang được dùng, chọn cổng trống; không dừng process không thuộc thử nghiệm này. Copy giữ các tài khoản TASK-10 hiện có, không tạo/tự reset mật khẩu. Bộ UI tự động dùng tài khoản/DB fixture riêng.

1. Mở `/Quality`, đăng nhập lần lượt 8 vai trò, kiểm tra danh sách scoped, tìm kiếm, phân trang, nút tạo và URL ngoài scope.
2. PM/SM tạo Incident, giao Worker active + DueAt; Worker Resolve; manager khác assignee xác minh Close; thử Reopen thiếu/có lý do.
3. PM hoặc CR tạo RFI, giao người hợp lệ; phản hồi, Clarify, phản hồi revision tiếp theo; Close latest. MS chỉ được phản hồi vật tư khi được giao; Worker không thấy RFI.
4. Chuẩn bị Task trong dự án active với RequiresInspection, chưa Completed/Cancelled. SM yêu cầu kiểm tra; SM không có nút tự ghi kết quả. SE độc lập ghi Passed hoặc Failed + corrective action/% hợp lệ.
5. Liên kết phiên bản biên bản Approved; tạo/giao/Resolve/Verify Punch bằng actor độc lập. Thử Acceptance khi Punch chưa Verified; sau Verified, PM/PD/SE hoặc CR được giao nghiệm thu. Admin phải có lý do.
6. Sau Accepted/latest Passed, kiểm tra In/Xuất PDF A4; Worker/MS/SM không được in. Trên dự án đóng, chỉ đọc và in hồ sơ hợp lệ, mọi action ghi bị chặn.
7. Mở cùng RFI ở hai browser contexts, phản hồi phiên A rồi phiên B; phiên B báo xung đột, dữ liệu/history phiên A giữ nguyên.

**Không commit hoặc push trong đợt triển khai này.**
