# Phân hệ Bàn giao dự án

Báo cáo dưới đây dựa trên **mã nguồn hiện tại**, không khẳng định dữ liệu nào đang có trong database thực tế.

## 1. Kiến trúc và màn hình

### Controller và Service chính

| Thành phần | Chức năng |
|---|---|
| [HandoverController](Controllers/HandoverController.cs) | Danh sách, chi tiết, tạo/sửa phiếu, phát hành mẫu và các thao tác trên phiếu. |
| [ProjectHandoverService](Services/ProjectHandoverService.cs) | Kiểm tra quyền, lưu phiếu, checklist, liên kết hồ sơ và chuyển trạng thái. |
| [HandoverGate](Services/HandoverGate.cs) | Xác định phạm vi WBS/công việc; kiểm tra điều kiện trước nghiệm thu. |
| [HandoverReportController](Controllers/HandoverReportController.cs) | Xem và tải báo cáo bàn giao. |
| [HandoverReportService](Services/HandoverReportService.cs) | Đọc dữ liệu báo cáo theo dự án, kỳ và quyền. |
| [HandoverReportExportService](Services/HandoverReportExportService.cs) | Xuất XLSX/PDF. |
| [CompletionController](Controllers/CompletionController.cs) và [CompletionService](Services/CompletionService.cs) | Tổng hợp hoàn thành và lưu trữ dự án. |

Các controller yêu cầu đăng nhập bằng `[Authorize]`. Quyền nghiệp vụ và phạm vi dự án được kiểm tra thêm trong service; không nên hiểu việc ẩn nút là lớp bảo vệ duy nhất.

### Các action

Trong [HandoverController](Controllers/HandoverController.cs):

| Action | Phương thức | Công dụng |
|---|---|---|
| `Index` | GET | Danh sách phiếu được phép xem. |
| `Details(id)` | GET | Chi tiết phiếu theo quyền. |
| `Create`, `Edit(id)` | GET | Mở form tạo hoặc sửa. |
| `Supplement(id)` | GET | Mở form lập biên bản bổ sung từ phiếu đã nghiệm thu. |
| `Save` | POST | Lưu phiếu mới hoặc sửa phiếu. |
| `Transition` | POST | Thực hiện `Submit`, `Accept`, `Reject`. |
| `Check` | POST | Cập nhật checklist. |
| `LinkDocument`, `LinkInspection` | POST | Liên kết tài liệu hoặc nghiệm thu. |
| `Template`, `PublishTemplate` | GET, POST | Mở và phát hành checklist chuẩn. |

Các POST trên sử dụng `ValidateAntiForgeryToken`. Thành công/thất bại của các thao tác chi tiết được đưa qua `TempData` rồi chuyển về trang chi tiết.

Các view tương ứng là [danh sách](Views/Handover/Index.cshtml), [chi tiết](Views/Handover/Details.cshtml), [form lập/sửa](Views/Handover/Form.cshtml) và [phát hành mẫu](Views/Handover/Template.cshtml).

### Điều hướng, lọc và phân trang

- **Phiếu bàn giao** và **Báo cáo bàn giao** là các **liên kết đến hai controller**, không phải hai Bootstrap tab cùng một trang. Vai trò khách hàng thuần không thấy tab báo cáo trực tiếp. Xem [NavigationViewModel](ViewModels/NavigationViewModel.cs).
- Danh sách lọc theo `projectId`, `handoverType`, `handoverStatus` và `keyword`; dữ liệu trước tiên được giới hạn theo quyền xem từng phiếu. Đổi dropdown không tự gửi form; nút **Tìm kiếm** gửi GET. Danh sách sắp xếp ngày bàn giao và ID giảm dần.
- Phân trang dùng [PagedTableViewModel](ViewModels/PagedTableViewModel.cs): **20 dòng/trang**, tìm kiếm không phân biệt hoa thường trên các trường được khai báo. Query được giữ khi chuyển trang.
- Nút **Chi tiết** truyền `returnUrl`; [nút Quay lại](Views/Shared/_DetailsBackButton.cshtml) chỉ chấp nhận URL nội bộ thuộc danh sách cho phép.
- Khi chuyển trực tiếp giữa hai liên kết Phiếu/Báo cáo, mã tạo URL đích mới; **không có cơ chế chung tự giữ bộ lọc của tab trước bằng hash**.
- Trang hoàn thành có ba bộ tìm kiếm/phân trang độc lập cho chi phí, bàn giao, công việc; hash như `#completion-handovers` giúp quay về đúng khu vực.

## 2. Luồng nghiệp vụ

### 2.1. Lập, sửa và lập bổ sung

Hai loại được định nghĩa tại [HandoverType](Models/Task12Models.cs):

- `InternalHandover`: bàn giao nội bộ.
- `ClientHandover`: bàn giao khách hàng.

Luồng tạo/sửa trong [SaveAsync](Services/ProjectHandoverService.cs):

1. Người dùng phải có quyền tạo loại phiếu và dự án còn **được phép ghi**.
2. Phiếu cần dự án, tiêu đề, tên bên nhận, ngày và **1–200 dòng phạm vi**. Mỗi dòng cần mô tả; số lượng nếu nhập phải không âm, tối đa hai chữ số thập phân. Không được lặp cùng công việc.
3. WBS/công việc phải thuộc dự án và nằm trong cây phạm vi đã chọn. Không chọn WBS nghĩa là phạm vi toàn dự án.
4. Người nhận trong hệ thống có thể chưa chọn khi lưu nháp; nếu đã chọn thì tài khoản phải hoạt động, đúng vai trò và phạm vi. Người nhận khách hàng còn phải khớp tổ chức khách hàng và là thành viên dự án đang hoạt động.
5. Phiếu mới phải có **mẫu checklist đã phát hành** cho đúng dự án và loại bàn giao. Hệ thống lấy phiên bản mới nhất, sinh checklist từ JSON mẫu và tạo mã `BG-{ProjectId}-{guid}`.
6. Ngày nhập được hiểu theo UTC+07 và chuyển sang UTC. Trạng thái sau lưu là `Draft`.

Dữ liệu chính gồm dự án, loại, WBS, tiêu đề, ghi chú, ngày, người bàn giao, người/tên bên nhận, mẫu checklist và các dòng phạm vi. Các trường cụ thể nằm tại [ProjectHandover](Models/ProjectHandover.cs) và [HandoverFormViewModel](ViewModels/Task12ViewModels.cs).

**Sửa:** chỉ phiếu `Draft` hoặc `Rejected`; phải đúng quyền, cùng dự án và `RowVersion`. Không được đổi loại hoặc nguồn phiếu bổ sung. Khi lưu sửa, phiếu trở lại `Draft` và checklist được đặt lại `Pending`.

**Bổ sung:** phiếu gốc phải `Accepted`, không phải chính một phiếu bổ sung; bản mới cùng dự án, loại, phạm vi và bắt buộc có lý do. Phiếu đã nghiệm thu không bị ghi đè.

### 2.2. Trạng thái phiếu

```text
Tạo mới ──> Draft ──Submit──> Submitted ──Accept──> Accepted
                 ↑                  │
                 └── Sửa ── Rejected <──Reject──┘

Accepted ──> tạo phiếu bổ sung mới ở Draft
Legacy (Status = null) ──> chỉ đọc
```

Theo [TransitionAsync](Services/ProjectHandoverService.cs):

- **Submit:** chỉ từ `Draft`, bởi người có quyền sửa/tạo loại phiếu; phải có người nhận đang hoạt động và còn đúng quyền/phạm vi. Lưu `SubmittedAt`.
- **Reject:** chỉ từ `Submitted`, người tiếp nhận phải độc lập với người lập; bắt buộc có lý do. Lưu `Rejected` và `RejectionReason`.
- **Accept:** cùng yêu cầu về người tiếp nhận, sau đó chạy toàn bộ kiểm tra của `HandoverGate`. Thành công lưu `Accepted`, `IsConfirmed = true`, `ConfirmedAt`, `AcceptedById` và ảnh chụp vai trò/tổ chức người nhận.
- **Admin** phải nhập lý do ngoại lệ cho các thao tác thay đổi phiếu qua `MutableError`.

**Điểm cần phân biệt:** `Submit` không chạy toàn bộ cổng kiểm tra chất lượng/checklist. Các điều kiện đó được kiểm tra khi **Accept**.

### 2.3. Checklist chuẩn và kiểm tra

[DefaultChecklist](Services/ProjectHandoverService.cs) tạo:

- Cả hai loại: hoàn tất phạm vi; hoàn tất chất lượng/nghiệm thu; biên bản bàn giao.
- Khách hàng thêm: bản vẽ hoàn công, hướng dẫn vận hành/bảo trì, biên bản nghiệm thu.

[PublishTemplate](Controllers/HandoverController.cs) nhận dự án, loại và lý do. Giao diện hiện tại **không cho người dùng sửa danh sách mục**: controller thay `Items` bằng `DefaultChecklist`. Service kiểm tra mẫu, giới hạn và lưu phiên bản tăng dần theo dự án/loại.

Khi kiểm tra, [CheckAsync](Services/ProjectHandoverService.cs) nhận ID mục, kết quả và minh chứng:

- `Pending`: chưa kiểm tra.
- `Passed`: đạt.
- `NotApplicable`: không áp dụng.
- Với `Passed` hoặc `NotApplicable`, cần ghi minh chứng/lý do.
- Quyền kiểm tra phụ thuộc miền `General`, `Site`, `Technical`, `Materials`.
- Mỗi thay đổi yêu cầu `RowVersion` hợp lệ; Admin cần thêm lý do ngoại lệ.

Khi **Accept**, checklist phải có ít nhất một mục; các mục bắt buộc không được `Pending` và phải có minh chứng/lý do. Mục bắt buộc `Passed` có vai trò tài liệu yêu cầu thì phải có liên kết tài liệu `Approved` tương ứng.

### 2.4. Liên kết hồ sơ và nghiệm thu

**Hồ sơ:** [LinkDocumentAsync](Services/ProjectHandoverService.cs) nhận ID phiên bản và vai trò tài liệu. Phiếu phải còn sửa đổi được; người thao tác phải có quyền đính kèm. Phiên bản phải `Approved`, cùng dự án, người thao tác được xem và chưa liên kết trùng cùng vai trò. Lưu người liên kết và thời điểm.

**Nghiệm thu:** [LinkInspectionAsync](Services/ProjectHandoverService.cs) nhận ID nghiệm thu. Bản ghi phải cùng dự án, người thao tác được xem, có kết quả `Passed`, đã có `AcceptedAt`, thuộc công việc trong phạm vi và chưa liên kết trùng.

**Lưu ý:** khi Accept, `HandoverGate` kiểm tra nghiệm thu mới nhất và tài liệu nghiệm thu của từng công việc cần kiểm tra. Mã kiểm tra đó **không yêu cầu bản nghiệm thu mới nhất phải có trong bảng liên kết phiếu**; đây là hai kiểm tra khác nhau.

### 2.5. Điều kiện Accept

[HandoverGate.ValidateAsync](Services/HandoverGate.cs) kiểm tra:

1. Không trùng phạm vi với phiếu cùng loại đã `Accepted`, trừ quan hệ bổ sung hợp lệ.
2. Mọi công việc trong phạm vi là `Completed` hoặc `Cancelled`.
3. Không còn sự cố chưa xử lý xong, RFI chưa đóng, kiểm tra `Pending` hoặc punch list chưa `Verified` trong phạm vi áp dụng.
4. Các tài liệu đã liên kết vẫn `Approved`, cùng dự án và **người đang tiếp nhận** có quyền xem.
5. Nếu phạm vi không có công việc hoàn thành, cần tài liệu `ScopeCancellationMinute` đã duyệt.
6. Checklist bắt buộc hợp lệ; đủ tài liệu theo vai trò của các mục bắt buộc đạt.
7. Công việc yêu cầu kiểm tra phải có nghiệm thu **mới nhất** `Passed`, đã được nghiệm thu chính thức và có phiên bản biên bản còn được phép xem.

### 2.6. Báo cáo bàn giao

[Báo cáo](Views/HandoverReport/Index.cshtml) chọn **một dự án** và khoảng ngày. Lần mở đầu chưa chọn dự án: mặc định ngày đầu tháng đến ngày hiện tại, chưa sinh báo cáo.

[HandoverReportService](Services/HandoverReportService.cs):

- Lấy phiếu theo ngày bàn giao trong kỳ, tăng dần theo ngày/ID.
- Phiếu mới dùng biên UTC tương ứng UTC+07; phiếu legacy được so sánh theo ngày lưu cũ.
- Chỉ trả phiếu và nội dung người dùng được phép xem.
- Hiển thị số hồ sơ, phạm vi, checklist và tài liệu được phép xem; trạng thái là **trạng thái lúc truy xuất**, không tái dựng trạng thái cuối kỳ.
- Từ khóa/phân trang chỉ thu hẹp phần hiển thị. Xuất XLSX/PDF lấy báo cáo theo dự án/kỳ, **không theo từ khóa hay trang đang xem**.
- Giới hạn xuất: XLSX 50.000 dòng, PDF 5.000 dòng và tối đa 20 MiB; XLSX kiểm tra độ chính xác số.

### 2.7. Hoàn thành và lưu trữ dự án

Nút **Hoàn thành và lưu trữ dự án** mở `GET Completion/Index`; nút **Lưu trữ dự án** trên một dòng gửi `POST Completion/Archive` với:

- `id = h.ProjectId`: ID dự án lấy từ phiếu ở dòng đó.
- `reason`: lý do; Admin bắt buộc nhập.

Xem [Completion/Index](Views/Completion/Index.cshtml) và [Archive](Controllers/CompletionController.cs).

Service kiểm tra lại trong [ArchiveProjectAsync](Services/CompletionService.cs):

1. Admin/Project Director/Project Manager có quyền ghi dự án; dự án chưa lưu trữ và chưa `Completed`/`Cancelled`.
2. Có **bàn giao khách hàng toàn dự án** (`ClientHandover`, `Accepted`, `WorkItemId == null`) hoặc một phiếu legacy đã xác nhận.
3. Không còn công việc ngoài `Completed`/`Cancelled`.
4. Không còn các vấn đề chất lượng đang mở theo `OpenQualityAsync`.

Khi thành công, trong cùng giao dịch:

- `Projects.IsArchived = true`.
- `Projects.Status = Completed`.
- `Projects.UpdatedAt = thời điểm UTC`.
- Thêm `Task12AuditLog` với `Action = ProjectArchived`, người thực hiện, tên chụp, lý do và thời điểm.

Không thấy thao tác này tự cập nhật hàng loạt các phiếu, tài liệu hay công việc liên quan. Việc khóa ghi ở nhiều phân hệ dựa vào [TaskAccess.IsWritable](Services/TaskAccess.cs) hoặc kiểm tra tương đương; không nên diễn giải thành khóa tuyệt đối mọi chức năng trong toàn hệ thống.

**Giới hạn giao diện hiện tại:** bảng chi phí, bàn giao và công việc mở tại trang hoàn thành lấy tối đa **100 bản ghi trước khi lọc/phân trang**. Việc kiểm tra điều kiện lưu trữ trong service vẫn truy vấn toàn dự án.

## 3. Cơ sở dữ liệu và lịch sử

Các bảng chính được cấu hình tại [Task12ModelConfiguration](Data/Task12ModelConfiguration.cs):

| Entity/bảng | Vai trò |
|---|---|
| `ProjectHandovers` | Phiếu chính; FK dự án, người lập/nhận, WBS, mẫu và phiếu gốc bổ sung. |
| `ChecklistTemplateVersions` | Mẫu theo dự án, loại và số phiên bản; định nghĩa JSON. |
| `HandoverItems` | Các dòng phạm vi, có thể tham chiếu WBS/công việc. |
| `HandoverChecklistItems` | Mục kiểm tra được sao chép vào phiếu, kết quả, minh chứng và người kiểm tra. |
| `HandoverDocumentLinks` | Liên kết phiếu với tài liệu và phiên bản. |
| `HandoverInspectionLinks` | Liên kết phiếu với `InspectionRequest`. |
| `HandoverHistories` | Lịch sử thao tác của phiếu. |
| `Task12AuditLogs` | Audit cấp dự án, bao gồm `ProjectArchived`. |

Có chỉ mục duy nhất cho mã phiếu trong dự án, phiên bản mẫu theo dự án/loại, liên kết tài liệu và liên kết nghiệm thu. Các FK TASK-12 cấu hình `Restrict`.

[Update](Services/ProjectHandoverService.cs) ghi lịch sử gồm thao tác, trạng thái trước/sau, người, tên chụp, lý do và thời gian. [DbContext](Data/ApplicationDbContext.cs) bảo vệ lịch sử, mẫu và liên kết theo hướng chỉ thêm; phiếu `Accepted`/legacy cùng phạm vi và checklist tương ứng không được sửa/xóa. `RowVersion` hỗ trợ phát hiện cập nhật đồng thời.

**Migration và seed:**

- [InitialSqlite](Migrations/20261111092125_InitialSqlite.cs) tạo bảng phiếu ban đầu.
- [Task12CostHandoverReporting](Migrations/20261128143329_Task12CostHandoverReporting.cs) bổ sung trạng thái, checklist và các bảng liên quan; [Task12AuditLog](Migrations/20261201055657_Task12AuditLog.cs) bổ sung audit.
- Phiếu cũ được giữ `Status = null`, không tự tạo lịch sử hay người nghiệm thu giả. Migration TASK-12 đang chờ cần cấu hình cho phép tại [DbInitializer](Data/DbInitializer.cs).
- [Task12SeedTool](tests/Task12SeedTool/Program.cs) là công cụ dữ liệu thử riêng; không đồng nghĩa dữ liệu đó đã tồn tại trong database đang dùng.

## 4. Phân quyền tám chức vụ

Bảng dưới đây giả định **mỗi tài khoản chỉ có một chức vụ**, còn hoạt động và thuộc phạm vi dự án. Ký hiệu: **✓** có quyền theo điều kiện; **—** không có; các ghi chú bên dưới vẫn bắt buộc.

| Chức vụ | Xem phiếu | Tạo/sửa, Submit | Accept/Reject | Checklist | Phát hành mẫu | Liên kết | Báo cáo | Hoàn thành/lưu trữ |
|---|---|---|---|---|---|---|---|---|
| Admin | ✓ | ✓ nội bộ/khách hàng | Nội bộ, độc lập | Mọi miền | ✓ | ✓ | ✓ | ✓ |
| Project Director | ✓ | ✓ nội bộ/khách hàng | Nội bộ, độc lập | Mọi miền | ✓ | ✓ | ✓ | ✓ |
| Project Manager | ✓ | ✓ nội bộ/khách hàng | Nội bộ, độc lập | Mọi miền | — | ✓ | ✓ | ✓ |
| Site Manager | ✓ | Nội bộ, phiếu mình lập | Nội bộ nếu được giao nhận | `Site`, `General` | — | Phiếu mình được sửa | ✓ | — |
| Supervising Engineer | ✓ | Nội bộ, phiếu mình lập | Nội bộ nếu được giao nhận | `Technical`, `General` | — | ✓ theo phạm vi | ✓ | — |
| Worker | Công việc được giao | — | — | — | — | — | ✓ hạn chế | — |
| Materials Staff | Phiếu có checklist `Materials` | — | — | `Materials` | — | — | ✓ hạn chế | — |
| Client Representative | Phiếu `ClientHandover` | — | Khách hàng nếu được giao nhận | — | — | — | — | — |

Chi tiết quan trọng:

- Với bàn giao nội bộ, Admin/Director/Manager có thể tiếp nhận độc lập; Site Manager/Supervising Engineer phải là người được chỉ định. Với bàn giao khách hàng, người thực hiện phải có vai trò khách hàng và chính là người nhận được chỉ định. Tất cả đều không được tự nghiệm thu phiếu mình lập. Xem [CanAccept](Services/Task12Access.cs).
- Admin cần lý do ngoại lệ khi thao tác ghi phiếu và lưu trữ. Phát hành mẫu yêu cầu lý do đối với mọi vai trò được phép.
- Worker chỉ thấy phần công việc/phạm vi được giao; Materials Staff chỉ thấy các mục checklist thuộc chuyên môn. Mẫu chuẩn được phát hành từ UI hiện không có mục `Materials`, nên quyền này chỉ phát huy khi dữ liệu/mẫu có mục miền đó.
- Tài khoản đa vai trò không thể suy ra bằng cách cộng đơn giản các ô: có vai trò khách hàng thì phạm vi dự án bị ràng buộc thêm bởi thành viên và tổ chức khách hàng. Báo cáo trực tiếp dùng quyền nội bộ của tài khoản đa vai trò sau khi đã xác định phạm vi. Xem [TaskAccess.LoadAsync](Services/TaskAccess.cs) và [HandoverReportService](Services/HandoverReportService.cs).

Các kiểm thử đối chiếu tiêu biểu: [quyền và giao diện bàn giao](tests/WbsUi.Tests/Task12HandoverUiTests.cs), [điều kiện lưu trữ](tests/ConstructionProjectManagement.Tests/Task12ArchiveTests.cs), [báo cáo và phạm vi](tests/ConstructionProjectManagement.Tests/Task12HandoverReportTests.cs) và [migration legacy](tests/ConstructionProjectManagement.Tests/Task12MigrationTests.cs).
