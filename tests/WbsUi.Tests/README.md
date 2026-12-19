# Kiểm thử UI và phân quyền WBS

Bộ test dùng xUnit, Playwright .NET và Microsoft Edge ở chế độ headless. Cần .NET 10 SDK,
Edge và quyền mở cổng loopback cục bộ. Chạy từ thư mục gốc ứng dụng:

```powershell
dotnet test .\tests\WbsUi.Tests\WbsUi.Tests.csproj -p:UseAppHost=false --logger "trx;LogFileName=wbs-ui.trx" --results-directory .\tests\WbsUi.Tests\TestResults
```

Test tạo SQLite mới trong thư mục tạm, áp dụng migration và tạo tài khoản/dự án giả;
mật khẩu được sinh ngẫu nhiên trong bộ nhớ. Ứng dụng test dùng connection string riêng,
cổng loopback được chọn tự động và các cờ seed TASK-02/TASK-03 được tắt. Không sao chép
hay ghi vào database chính. Trình duyệt có context/cookie riêng cho từng tài khoản.
Fixture dừng đúng tiến trình test và xóa các file SQLite tạm của nó sau khi hoàn tất.
Nếu tiến trình test bị dừng cưỡng bức, file `cpms-wbs-ui-<GUID>.sqlite` cùng WAL/SHM
có thể còn trong thư mục tạm và cần được kiểm tra trước khi xóa thủ công.

Ma trận kiểm tra 8 role gồm tìm kiếm, reset, chi tiết, phạm vi, nút và GET/POST;
thực hiện thao tác được phép, kiểm tra trạng thái SQLite sau các POST bị từ chối,
và thử cả ba trạng thái dự án chỉ đọc. Test riêng kiểm tra tài khoản inactive,
membership inactive với form lỗi và giả mạo ProjectId, Client Representative lệch
tổ chức, default-deny, Admin+PM và Admin+PD. Quyền xem dự án ngoài membership
của Admin là ngoại lệ có chủ ý.

Kết quả TRX được lưu tại `TestResults`; nếu test thất bại, ảnh và log server giả
cũng được lưu tại đó. Thư mục này không được đưa vào git. Nếu chạy lại, tên file
TRX và ảnh/log cùng tên có thể bị ghi đè; file lỗi cũ không chứng minh lượt chạy
gần nhất vẫn lỗi. Chỉ xem log/ảnh đối với dữ liệu test; không dùng fixture này
với connection string hoặc tài khoản thật.

Kiểm tra riêng UI lịch sử và thống kê tài liệu:

```powershell
dotnet test .\tests\WbsUi.Tests\WbsUi.Tests.csproj --no-restore --filter "FullyQualifiedName~DocumentHistory_FiltersPreserveScopePaginationAndReadableLayout|FullyQualifiedName~DocumentDetails_TabsPreserveIndependentSearchAndPaging|FullyQualifiedName~DocumentStatistics_TabsFilterBeforePagingAndKeepSmoothNavigation|FullyQualifiedName~DocumentActions_UseSolidButtonsOnIndexAndStatistics"
```

Các ca này kiểm tra tìm kiếm/lọc trước khi phân trang, cập nhật AJAX không
tải lại trang, chiều cao vùng bảng ổn định, giữ tab qua reload, reset độc lập và xuất
Excel/PDF. Mức tập trung dự án tính trên tổng tài liệu được phép xem trước khi lọc:
Cao từ 50%, Trung bình từ 10% đến dưới 50%, Thấp dưới 10%. Nhóm demo gồm dự án có
`[DEMO]` trong tên hoặc mã bắt đầu bằng `DEMO`.
Ca kiểm tra nút thống kê còn xác nhận cụm Quay lại/Xuất Excel/Xuất PDF cùng hàng
và tỷ lệ cột 50%/25%/25% của cả bốn tab ở màn hình điện thoại, tablet và desktop.

Trong `Tracking_EightRoleUiAndServerMatrix`, nút Thêm phụ thuộc chỉ xuất hiện ở tab
Công việc tiền nhiệm với quyền hiện có; form được mở qua modal và vẫn POST tới
`Progress/AddDependency` với antiforgery. Ca kiểm tra xác nhận Hủy đóng modal, hai
nút bằng kích thước, không cắt chữ và phân trang nằm cuối danh sách. View dùng chung
cho cả `Tasks/Details` và `Progress/Details`, được kiểm tra bởi
`TaskDetails_TabsFilterAndPageIndependentlyOnBothRoutes`.

Bốn tab chi tiết công việc hiển thị bảng responsive, giữ nguyên quyền xóa phụ thuộc,
sửa bình luận và giải quyết vướng mắc. Thêm bình luận mở modal riêng theo tab Trao đổi;
checkbox vướng mắc, action, antiforgery và giới hạn nội dung vẫn được kiểm tra trong
ma trận 8 vai trò. Tìm kiếm/phân trang dùng lại bộ cập nhật AJAX đang có
(`document-tables.js`, cấu hình `data-task-tables`), không tải lại toàn trang và giữ
chiều cao vùng bảng, trạng thái tab, bộ lọc độc lập. Focus được làm nhẹ trong phạm vi
Chi tiết công việc, không thay đổi giao diện của các trang khác.

## Việt hóa hiển thị và nhật ký

[`UiDisplay`](../../Helpers/UiDisplay.cs) là mapper chỉ dùng khi hiển thị: ánh xạ thao tác,
tên trường, vai trò, trạng thái và các loại danh mục chuẩn. Hai dictionary `Actions` và
`Fields` trong helper là danh sách đầy đủ key/nhãn đã ánh xạ. Không đổi enum, giá trị
filter/query, payload kỹ thuật, dữ liệu người dùng hay bản ghi kiểm toán.
Thao tác/tên trường tiếng Anh chưa biết có nhãn tiếng Việt an toàn; nhãn tiếng Việt
cũ được giữ lại. Tiến độ hiển thị `%`, trạng thái/ưu tiên dùng nhãn tiếng Việt, ngày
dùng `dd/MM/yyyy`; tên tệp, mã và nội dung người dùng không bị dịch.

`UiDisplayTests` kiểm tra tìm kiếm tiếng Việt và tương thích tìm bằng raw key, giữ
filter/bản ghi gốc, số thập phân có dấu phẩy, metadata validation và mã lỗi Identity.
Ca `TaskDetails_TabsFilterAndPageIndependentlyOnBothRoutes` còn kiểm tra dropdown
`ProgressUpdated` hiển thị **Cập nhật tiến độ** và nội dung **Tiến độ hoàn thành: 0% → 45%**
trên cả hai route. Có thể chạy:

```powershell
dotnet test .\tests\ConstructionProjectManagement.Tests\ConstructionProjectManagement.Tests.csproj --no-restore --filter "FullyQualifiedName~UiDisplayTests|FullyQualifiedName~AuditPresentation_PreservesLegacyValuesAndFormatsJson|FullyQualifiedName~ExpenseDisplayPreservesCustomAndLegacyCodes"
dotnet test .\tests\WbsUi.Tests\WbsUi.Tests.csproj --no-restore --filter "FullyQualifiedName~TaskDetails_TabsFilterAndPageIndependentlyOnBothRoutes|FullyQualifiedName~Tracking_EightRoleUiAndServerMatrix|FullyQualifiedName~EquipmentCategoryNetworkFailureShowsVietnameseError"
```

Lỗi trình duyệt/mạng được hiển thị bằng thông báo tiếng Việt qua `uiErrorMessage`
trong `site.js`, đồng thời ghi lỗi gốc vào console để chẩn đoán. Ca
`EquipmentCategoryNetworkFailureShowsVietnameseError` chặn request tải modal và xác
nhận UI không rò rỉ thông báo `Failed to fetch`.

Ngoại lệ cần phân biệt với nhãn UI do ứng dụng quản lý:

- Giao diện Identity được ghi đè bằng Razor view cục bộ tại `Areas/Identity/Pages`,
  dùng lại các PageModel công khai của gói Identity UI, không viết lại handler xác thực.
  `IdentityUiDisplay` dịch thông báo có sẵn; `VietnameseIdentityPageFilter` dịch lỗi
  ngay trước khi render, sau khi handler đã hoàn tất, không thay đổi điều kiện xác thực,
  trạng thái hợp lệ hay dữ liệu nhập. Thông báo chưa biết dùng thông báo lỗi tiếng Việt
  và ghi cảnh báo, không hiển thị raw tiếng Anh hay thông báo thành công giả.
- WBS, RFI, Excel/PDF/JSON, UTC, phần mở rộng tệp và mã cấu hình là thuật ngữ hoặc
  định danh kỹ thuật. Chức năng xem JSON kiểm toán gốc giữ key/raw payload để đối chiếu.
- Tên, nhận xét, lý do, danh mục tùy biến và mã dữ liệu do người dùng nhập được giữ nguyên,
  kể cả khi bản thân dữ liệu chứa tiếng Anh. Mapper không sửa dữ liệu trong database.

### Danh sách key thao tác (100)

Nhãn tương ứng được định nghĩa tại `UiDisplay.Actions`; danh sách này bao gồm key
được dùng trong hệ thống cùng các biến thể tương thích và key được yêu cầu:

```text
Created, Updated, Deleted, Archived, Restored, Cancelled, Approved, Rejected,
Submitted, Resubmitted, Reviewed, ApprovedStep1, ApprovedFinal, Confirmed,
Reopened, Deactivated, Submit, Accept, Reject, Responded, Accepted,
DocumentLinked, InspectionLinked, ChecklistChecked, Assign, Resolve, Close,
Reopen, Clarify, RequestRevision, Confirm, ApproveLock, StatusChanged,
ProgressUpdated, MetadataUpdated, ScheduleUpdated, AssigneeChanged, WbsChanged,
ParentChanged, DependencyAdded, DependencyRemoved, CommentAdded, CommentUpdated,
CommentEdited, CommentDeleted, BlockerResolved, VersionUploaded, Uploaded,
Downloaded, Previewed, LockAcquired, LockReleased, AmendmentCreated,
AmendmentApproved, AttachmentLinked, AttachmentUnlinked, RevisionRequested,
ApprovedLocked, Assigned, Returned, Transferred, MaintenanceLogged,
CategoryChanged, MemberAdded, MemberRemoved, RoleAssigned, RoleEnded,
CreateMaterial, UpdateMaterial, ToggleMaterialActive, ToggleCategoryActive,
OpeningReceipt, AdjustStock, CreateRequest, UpdateRequest, ApproveRequest,
RejectRequest, IssueRequest, CurrencySet, BudgetProposed, BudgetUpdated,
BudgetApproved, ExpenseCreated, ExpenseUpdated, ExpenseSubmitted,
ExpenseConfirmed, ExpenseRejected, CorrectionCreated, SupplementCreated,
AcceptanceAssigned, PunchUpdated, CostSnapshotCreated, CostSnapshotPublished,
ProgressSnapshotCreated, ProgressSnapshotPublished, QualitySnapshotCreated,
QualitySnapshotPublished, ResourceSnapshotCreated, ResourceSnapshotPublished,
ProjectArchived
```

### Danh sách key trường/đối tượng (141)

Nhãn tương ứng được định nghĩa tại `UiDisplay.Fields`:

```text
PercentComplete, Status, Priority, Title, Name, Description, StartDate, EndDate,
PlannedStartDate, PlannedEndDate, ActualStartDate, ActualEndDate, ExpectedEndDate,
EffectiveDate, ExpiryDate, ExpirationDate, NewExpirationDate, AssignedTo,
AssignedToId, UserId, ProjectManagerId, ProjectId, TaskId, WorkItemId,
ParentTaskId, PredecessorTaskId, DepartmentId, EmployeeId, TeamId, MemberId,
ProjectRoleId, Role, RoleCode, RoleName, ActorRole, Value, Amount, ContractValue,
ValueAdjustment, Budget, Cost, CurrencyCode, Quantity, Unit, CurrentStock, Stock,
QuantityRequested, QuantityIssued, Category, CategoryId, IsActive, IsArchived,
IsBlocker, RequiresInspection, IsCurrent, IsConfirmed, Reason, ArchiveReason,
RejectionReason, CancelReason, DelayReason, Note, Notes, Content, Comment,
CommentOrReason, ChangeDescription, VersionNumber, ApprovalStatus, Action,
OldValue, NewValue, Detail, CreatedAt, UpdatedAt, PerformedAt, UploadedAt,
FullName, UserName, Password, ConfirmPassword, Email, PhoneNumber, File, FileName,
OriginalFileName, StoredFileName, FileSize, Items, Lines, MaterialId, EquipmentId,
DocumentId, ContractId, MaterialCode, EquipmentCode, DocumentCode, ProjectCode,
ContractNumber, ReceiverName, DocumentReference, HandoverNote, Material,
MaterialRequest, Employee, Department, ConstructionTeam, TeamMember, Version,
Record, MaterialCategory, HandoverCondition, ReturnCondition, MaintenanceType,
ClientName, ClientPartyId, ContractorPartyId, ContractType, Currency,
EmployeeCode, HireDate, Location, ParentWorkItemId, Phone, Position,
ProgressPercentage, ProjectManagerChangeReason, ProjectPhaseId, ScheduleReason,
ScopeOfWork, SequenceOrder, SignedDate, WbsCode, OldPassword, NewPassword,
NewEmail, TwoFactorCode, RecoveryCode, RememberMachine, RememberMe, Code
```

Các enum chưa có nhãn cũng được bổ sung `Display(Name=...)`, không đổi tên hoặc giá trị
enum. Điều này Việt hóa cả dropdown `GetEnumSelectList` thay vì chỉ dịch chữ trong bảng.

### File Việt hóa nghiệp vụ

Đường dẫn dưới đây tính từ thư mục gốc ứng dụng. Các view/modal có sẵn từ những lượt
chỉnh UI trước được cập nhật, không được coi là file mới trong lượt Việt hóa này.

**Tạo mới**

- `Helpers/UiDisplay.cs`
- `Helpers/VietnameseIdentityErrorDescriber.cs`
- `Helpers/VietnameseValidationMetadataProvider.cs`
- `wwwroot/js/validation-messages-vi.js`
- `tests/ConstructionProjectManagement.Tests/UiDisplayTests.cs`

**Chỉnh sửa**

- `Program.cs`
- `Controllers/AccountController.cs`, `Controllers/BudgetController.cs`,
  `Controllers/ContractsController.cs`, `Controllers/CostController.cs`,
  `Controllers/CostReportController.cs`, `Controllers/CostSnapshotController.cs`,
  `Controllers/DocumentsController.cs`, `Controllers/HandoverController.cs`,
  `Controllers/HandoverReportController.cs`, `Controllers/ProjectsController.cs`
- `Models/ConstructionLogDetails.cs`, `Models/EnumDisplayExtensions.cs`,
  `Models/MaterialAdjustmentKind.cs`, `Models/MaterialTransactionType.cs`,
  `Models/QualityEnums.cs`, `Models/Task03Enums.cs`, `Models/Task12Models.cs`
- `Services/CompletionService.cs`, `Services/ContractService.cs`,
  `Services/CostSnapshotExportService.cs`, `Services/CostSnapshotService.cs`,
  `Services/HandoverGate.cs`, `Services/HandoverReportExportService.cs`,
  `Services/MaintenanceReportExportService.cs`, `Services/ProgressSnapshotExportService.cs`,
  `Services/ProgressSnapshotService.cs`, `Services/ProjectCostService.cs`,
  `Services/ProjectDocumentService.cs`, `Services/ProjectHandoverService.cs`,
  `Services/ProjectService.cs`, `Services/QualityService.cs`,
  `Services/QualitySnapshotExportService.cs`, `Services/QualitySnapshotService.cs`,
  `Services/ResourceSnapshotService.cs`
- `ViewModels/AccountViewModels.cs`, `ViewModels/ConstructionLogDetailsTables.cs`,
  `ViewModels/EquipmentViewModels.cs`, `ViewModels/MaterialAuditPresentation.cs`,
  `ViewModels/ProjectViewModels.cs`, `ViewModels/TableSearchPaginationViewModel.cs`,
  `ViewModels/Task12ReadViewModels.cs`, `ViewModels/TaskDetailsTables.cs`
- `Views/Account/Index.cshtml`, `Views/Account/_AccountForm.cshtml`
- `Views/Budget/Details.cshtml`, `Views/Completion/Index.cshtml`
- `Views/ConstructionLogs/Details.cshtml`, `Views/ConstructionLogs/Index.cshtml`,
  `Views/ConstructionLogs/_Form.cshtml`
- `Views/Contracts/Details.cshtml`, `Views/Contracts/Index.cshtml`,
  `Views/Contracts/Statistics.cshtml`, `Views/Contracts/_ContractForm.cshtml`
- `Views/Cost/Details.cshtml`, `Views/Cost/Index.cshtml`, `Views/CostReport/Details.cshtml`,
  `Views/CostSnapshot/Details.cshtml`, `Views/CostSnapshot/_CreateModal.cshtml`
- `Views/Departments/Index.cshtml`, `Views/Departments/_DepartmentForm.cshtml`,
  `Views/Employees/_EmployeeForm.cshtml`
- `Views/Documents/Categories.cshtml`, `Views/Documents/Create.cshtml`,
  `Views/Documents/Details.cshtml`, `Views/Documents/Edit.cshtml`,
  `Views/Documents/EditCategory.cshtml`, `Views/Documents/Index.cshtml`,
  `Views/Documents/Statistics.cshtml`
- `Views/Equipment/History.cshtml`
- `Views/Handover/Details.cshtml`, `Views/Handover/Index.cshtml`,
  `Views/Handover/Template.cshtml`, `Views/HandoverReport/Index.cshtml`
- `Views/Home/Index.cshtml`, `Views/Materials/Index.cshtml`, `Views/Materials/_HistoryTabs.cshtml`
- `Views/Progress/Index.cshtml`, `Views/ProgressSnapshot/Details.cshtml`
- `Views/ProjectMembers/Index.cshtml`, `Views/ProjectMembers/_AssignmentModal.cshtml`,
  `Views/Projects/Details.cshtml`, `Views/Projects/Index.cshtml`, `Views/Projects/_ProjectForm.cshtml`
- `Views/Quality/CreateInspection.cshtml`, `Views/Quality/Details.cshtml`,
  `Views/Quality/Index.cshtml`, `Views/QualitySnapshot/Details.cshtml`,
  `Views/ResourceSnapshot/Details.cshtml`
- `Views/Shared/Error.cshtml`, `Views/Shared/_DetailsBackButton.cshtml`,
  `Views/Shared/_LoginPartial.cshtml`, `Views/Shared/_ModuleTabs.cshtml`,
  `Views/Shared/_ReportSnapshotCreateModal.cshtml`, `Views/Shared/_TableSearchBar.cshtml`,
  `Views/Shared/_ValidationScriptsPartial.cshtml`, `Views/_ViewImports.cshtml`
- `Views/Tasks/AdjustSchedule.cshtml`, `Views/Tasks/Details.cshtml`,
  `Views/Tasks/Index.cshtml`, `Views/Tasks/_TaskForm.cshtml`, `Views/Teams/Details.cshtml`
- `Views/Wbs/CreateItem.cshtml`, `Views/Wbs/CreatePhase.cshtml`, `Views/Wbs/EditItem.cshtml`,
  `Views/Wbs/EditPhase.cshtml`, `Views/Wbs/Index.cshtml`, `Views/Wbs/Projects.cshtml`,
  `Views/Wbs/_WorkItemTree.cshtml`
- `wwwroot/js/equipment-categories.js`, `wwwroot/js/handover-detail.js`,
  `wwwroot/js/handover-report.js`, `wwwroot/js/material-categories.js`,
  `wwwroot/js/project-reports.js`, `wwwroot/js/quality-index.js`, `wwwroot/js/site.js`
- `tests/ConstructionProjectManagement.Tests/Task12CostReportTests.cs`,
  `tests/ConstructionProjectManagement.Tests/Task12HandoverExportTests.cs`,
  `tests/WbsUi.Tests/TablePaginationUiTests.cs`, `tests/WbsUi.Tests/Task06UiTests.cs`,
  `tests/WbsUi.Tests/Task09UiTests.cs`, `tests/WbsUi.Tests/Task12HandoverUiTests.cs`,
  `tests/WbsUi.Tests/Task12HandoverReportUiTests.cs`, `tests/WbsUi.Tests/README.md`

Các bộ lọc bàn giao và lịch sử bàn giao kiểm tra cả từ khóa tiếng Việt lẫn key gốc;
giá trị dropdown/query vẫn giữ nguyên để không đổi logic lọc, quyền hoặc phân trang.
Các file xử lý AJAX `task-details.js` / `document-tables.js` đã có thông báo lỗi tiếng Việt
và được giữ nguyên trong lượt Việt hóa này.

### File bổ sung cho Identity

**Tạo mới**

- `Helpers/IdentityUiDisplay.cs`, `Helpers/VietnameseIdentityPageFilter.cs`
- `Areas/Identity/Pages/_ViewImports.cshtml`, `Areas/Identity/Pages/_ViewStart.cshtml`,
  `Areas/Identity/Pages/_StatusMessage.cshtml`, `Areas/Identity/Pages/Error.cshtml`
- `Areas/Identity/Pages/Account/AccessDenied.cshtml`,
  `Areas/Identity/Pages/Account/ConfirmEmail.cshtml`,
  `Areas/Identity/Pages/Account/ConfirmEmailChange.cshtml`,
  `Areas/Identity/Pages/Account/ExternalLogin.cshtml`,
  `Areas/Identity/Pages/Account/ForgotPassword.cshtml`,
  `Areas/Identity/Pages/Account/ForgotPasswordConfirmation.cshtml`,
  `Areas/Identity/Pages/Account/Lockout.cshtml`, `Areas/Identity/Pages/Account/Login.cshtml`,
  `Areas/Identity/Pages/Account/LoginWith2fa.cshtml`,
  `Areas/Identity/Pages/Account/LoginWithRecoveryCode.cshtml`,
  `Areas/Identity/Pages/Account/Logout.cshtml`, `Areas/Identity/Pages/Account/Register.cshtml`,
  `Areas/Identity/Pages/Account/RegisterConfirmation.cshtml`,
  `Areas/Identity/Pages/Account/ResendEmailConfirmation.cshtml`,
  `Areas/Identity/Pages/Account/ResetPassword.cshtml`,
  `Areas/Identity/Pages/Account/ResetPasswordConfirmation.cshtml`
- `Areas/Identity/Pages/Account/Manage/_ViewStart.cshtml`,
  `Areas/Identity/Pages/Account/Manage/_Layout.cshtml`,
  `Areas/Identity/Pages/Account/Manage/_ManageNav.cshtml`,
  `Areas/Identity/Pages/Account/Manage/ChangePassword.cshtml`,
  `Areas/Identity/Pages/Account/Manage/DeletePersonalData.cshtml`,
  `Areas/Identity/Pages/Account/Manage/Disable2fa.cshtml`,
  `Areas/Identity/Pages/Account/Manage/DownloadPersonalData.cshtml`,
  `Areas/Identity/Pages/Account/Manage/Email.cshtml`,
  `Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml`,
  `Areas/Identity/Pages/Account/Manage/ExternalLogins.cshtml`,
  `Areas/Identity/Pages/Account/Manage/GenerateRecoveryCodes.cshtml`,
  `Areas/Identity/Pages/Account/Manage/Index.cshtml`,
  `Areas/Identity/Pages/Account/Manage/PersonalData.cshtml`,
  `Areas/Identity/Pages/Account/Manage/ResetAuthenticator.cshtml`,
  `Areas/Identity/Pages/Account/Manage/SetPassword.cshtml`,
  `Areas/Identity/Pages/Account/Manage/ShowRecoveryCodes.cshtml`,
  `Areas/Identity/Pages/Account/Manage/TwoFactorAuthentication.cshtml`
- `tests/WbsUi.Tests/IdentityLocalizationUiTests.cs`

Các ca Identity dùng CSDL cô lập: xác nhận đăng nhập thật qua handler cũ, lỗi đăng nhập
tiếng Việt, đăng ký sai mật khẩu xác nhận không tạo tài khoản, metadata client không có
thông báo tiếng Anh, trang quản lý vẫn chặn người chưa đăng nhập và lưu hồ sơ giữ handler cũ.

```powershell
dotnet test .\tests\WbsUi.Tests\WbsUi.Tests.csproj --no-restore --filter "FullyQualifiedName~IdentityLocalizationUiTests"
```

### Kết quả xác nhận lượt Việt hóa

- `dotnet build --no-restore -p:UseAppHost=false`: thành công, 0 lỗi, 0 cảnh báo
  trong lần build cuối.
- 38 ca unit/hiển thị/xuất tệp đạt.
- 21 ca UI liên quan đạt khi chạy theo nhóm, gồm 2 ca Identity, ma trận 8 vai trò,
  cả hai route chi tiết công việc, bộ lọc tài liệu/thống kê và bộ lọc bàn giao.
- Bộ so sánh nhật ký kiểm toán giữ raw key và tìm kiếm tiếng Việt đều đạt.
- Các fixture tự dừng máy chủ/trình duyệt và xóa CSDL/storage cô lập.
- Cảnh báo `NU1903` của `SQLitePCLRaw.lib.e_sqlite3 2.1.11` xuất hiện trong lệnh test
  là cảnh báo dependency có sẵn; không cài/nâng cấp/suppress package trong lượt này.
- Không sửa DB/schema chính, không đổi tên/giá trị enum lưu trữ, không stage/commit/push.

## Header Chi tiết nhật ký thi công

Các nút chỉnh sửa, gửi kiểm tra, yêu cầu chỉnh sửa, xác nhận, phê duyệt/khóa và mở lại
nằm cùng cụm Quay lại/In ở header, giữ nguyên các cờ quyền từ controller. Trạng thái
nằm trong card thông tin, cùng hàng 4 cột Người lập/Ngày tạo/Phiên bản/Trạng thái.
Hai form yêu cầu chỉnh sửa và mở lại nằm trong partial modal riêng, giữ nguyên
`Workflow`, `id`, `action`, `reason`, giới hạn lý do và antiforgery. Bootstrap mở/đóng
modal qua `data-bs-*`; không thêm JS hoặc thay đổi 7 tab và cách in.

`Workflow_RequiresReasonsAndRecordsTransitions` kiểm tra modal không gửi khi hủy,
required lý do, token/action và toàn bộ chuỗi trạng thái; các ca RoleScope,
PrintButton và DetailTabs kiểm tra quyền, nút in và bố cục hiện có.

Đã chạy 20 ca chọn lọc của các nhóm trên: đều đạt, bao gồm 8 vai trò và chuỗi
gửi kiểm tra/chỉnh sửa/xác nhận/khóa/mở lại. Build đạt 0 lỗi; các cảnh báo CS0618
và NU1903 là cảnh báo có sẵn, không thay đổi package hay schema để xử lý chúng.

## Các tab Tạo và Sửa nhật ký thi công

`Create` và `Edit` dùng một form multipart với sáu tab; tất cả trường và template dòng vẫn
nằm trong form, không bị tạo lại hoặc vô hiệu hóa khi chuyển tab. Nút Lưu bản nháp
và Hủy nằm cạnh tiêu đề. Tab đang mở được lưu qua hash; banner validation chỉ hiện
khi có lỗi. Các phần bị giới hạn theo vai trò giữ nguyên việc không render trường,
tab tương ứng chỉ giải thích rằng vai trò hiện tại không được nhập nội dung này.
`_FormTabs` dùng chung thanh tab cho hai màn; Edit dùng hash `#log-edit-*`, còn
Create giữ `#log-create-*`. Nút Lưu thay đổi/Hủy của Edit cũng nằm cạnh tiêu đề.
Thanh tab Edit dùng độ rộng tự nhiên, gap nhỏ và chỉ cuộn ngang khi cần; không
tạo thanh cuộn dọc. Tệp đính kèm hiện hành hiển thị tên bằng chữ thường, nút
Xem trước mở tab mới qua route Attachment hiện có và checkbox gỡ liên kết cùng
dòng, xuống dòng gọn trên màn hình nhỏ. Route tải và việc giữ tệp gốc không đổi.

`construction-log-form.js` dùng chung cho Create/Edit, giữ cách lọc liên kết dự án,
thêm/xóa/reindex dòng, gán thiết bị/vật tư, mô tả và xóa tệp, ngưỡng lý do lập muộn.
Cả hai màn dùng nhãn chọn tệp tiếng Việt và validation cả các tab đang ẩn;
lỗi client hoặc lỗi field từ server tự mở tab và focus vào ô lỗi. Trường hidden
kỹ thuật/theo quyền và control disabled không bị client validation thêm điều kiện.
Edit giữ ProjectId hidden cùng trường dự án readonly, RowVersion, ghi chú cũ,
thiết bị liên kết cũ, tệp hiện có và các checkbox gỡ liên kết trong cùng form.
Ô EvidenceFiles tùy chọn không dùng quy tắc required ngầm của Unobtrusive cho
collection không-null; không tải tệp mới vẫn lưu được. Kiểm tra tệp phía server
(loại, kích thước, số lượng và quyền) giữ nguyên.

Các ca `CreateTabs_*`, `EditTabs_*` kiểm tra giữ dữ liệu/dòng/tệp khi chuyển tab, khôi phục tab
khi reload, không tràn trang ở màn hình nhỏ, lỗi ở tab khác không gửi POST, lỗi
server mở đúng tab và giới hạn trường của Công nhân. `FormTabs_*` chạy cho cả
Create/Edit, gồm lỗi client ở tab khác và POST lỗi binding trả lại đúng tab.
`EditTabs_*` còn kiểm tra dữ liệu có sẵn, model binding sau thêm/xóa/reindex,
giữ tệp gốc khi gỡ liên kết, tải tệp mới và lưu được bằng Công nhân/Nhân viên vật tư.
Ca giữ tệp còn kiểm tra tên không phải link/không điều hướng, nút preview có đúng
href/target, cả URL xem và tải trả 200, và các control cùng hàng ở màn hình rộng.
Các ca DynamicRows,
Form_SavesMultipleRowsAndUploadsWithoutChangingOtherModules, Form_LateAndFutureDates,
EditLegacyLog và Form_LinksAndUnlinksProjectDocument kiểm tra model binding,
ngày Việt Nam, dữ liệu và tệp cũ của Edit.

Lỗi server chỉ focus sau khi trang tải xong,
tránh trình duyệt làm mất focus đã đặt trong lúc điều hướng.

Đã chạy 22 ca chọn lọc cho Create/Edit: đều đạt, gồm 8 vai trò, validation hai
màn, giữ dòng/tệp/liên kết, lưu khi không tải tệp mới, lưu theo quyền giới hạn,
model binding và các ca hồi quy hiện có. Build đạt 0 lỗi.

Sau chỉnh tên tệp/nút Xem trước và thanh tab Edit, đã chạy lại 3 ca liên quan:
giữ dòng/tệp khi sửa, gỡ liên kết tài liệu không xóa tệp gốc, và hồi quy tab Create.
Cả 3 ca đạt; URL xem/tải trả 200 và thanh tab Edit không có cuộn dọc.

## Bảng danh sách nhật ký thi công

Theo phạm vi người dùng xác nhận, chỉ Index được trả về bản trước lần làm gọn
bảng: tám cột, nội dung ô nguyên bản, nguồn lực hai dòng dùng đầy đủ tên thiết
bị/vật tư, Lập muộn trong cột Trạng thái, nút Sửa primary và Tạo nhật ký success.
Bỏ toàn bộ CSS thu nhỏ font/padding hoặc chỉnh layout riêng của bảng Index.
Cỡ chữ theo trang mặc định (16px trên desktop, 14px trên mobile), padding cell
Bootstrap mặc định, bảng table-hover/align-middle trong table-responsive.

Không thay đổi các tab/header/modal ở Details, Create và Edit. Không thay đổi
model, truy vấn, bộ lọc, phân trang, quyền hoặc antiforgery. Không giữ lại fixed
layout, min-width, ellipsis, giới hạn dòng hay màu badge tùy chỉnh của lần làm gọn.

`Index_OriginalLayoutPreservesFiltersPaginationAndActions` kiểm tra tám cột,
nội dung nguồn lực nguyên bản, badge cũ, font và padding mặc định tại
375/1024/1280/1366/1920px, nút, phân trang 20/5 dòng, giữ năm bộ lọc/từ khóa khi
đổi trang, empty state colspan 8 và reset sạch. Ma trận RoleScope kiểm tra lại
đủ tám vai trò.

Đã chạy 9 ca chọn lọc cho bản khôi phục nguyên trạng: đều đạt, gồm ca Index và
8 ca RoleScope. Build thông thường với `--no-restore -p:UseSharedCompilation=false`
đạt 0 lỗi, còn 7 cảnh báo CS0618 có sẵn về Contract.Project/ProjectId.
Lượt test có cảnh báo NU1903 có sẵn của SQLitePCLRaw.lib.e_sqlite3; không đổi package.
