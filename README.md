# Construction Project Management System

Hệ thống quản lý dự án thi công xây dựng bằng ASP.NET Core MVC .NET 10, Entity Framework Core,
SQL Server và ASP.NET Core Identity.

## Trạng thái

Giai đoạn hiện tại: **Giai đoạn 2 — Tạo khung dự án và tài liệu thiết kế**.

Dự án mới được tạo độc lập tại `D:\MYPROJECT\ConstructionProjectManagement`. Phạm vi triển khai
chỉ gồm 12 nghiệp vụ và 6 quy trình được mô tả trong Rule.md.

## Chạy dự án

```powershell
dotnet restore
dotnet build
dotnet run
```

Mặc định sử dụng SQLite với connection string trong `appsettings.json`. Có thể thay đổi connection string theo
môi trường triển khai; không commit thông tin xác thực nhạy cảm.

Sidebar nhóm các chức năng liên quan; các nút đầu trang chuyển giữa các route hiện có theo quyền tài khoản.
Trong **Báo cáo**, chọn loại báo cáo rồi chọn **Hiện hành** hoặc **Đã chốt**. Liên kết quản trị tài khoản
nằm trên thanh đầu trang; quản lý phòng ban và hoàn thành/lưu trữ nằm trong các nhóm nghiệp vụ tương ứng.
Ở trang chất lượng, các tab chuyển từng bảng; truy cập route cũ không kèm tab vẫn hiển thị tất cả bảng được phép.

### Dữ liệu UI TASK-12

DB phát triển mặc định là `Data\Databases\ConstructionProjectManagement.db`. Chạy từ thư mục gốc bằng
`dotnet watch run --launch-profile http`; profile hiện tại dùng `http://localhost:5167`. Các test tự động
tiếp tục dùng DB cô lập, không trỏ đến DB phát triển. Các guard migration vẫn hoạt động nếu một DB khác
chưa được nâng cấp: chỉ bật cờ sau khi sao lưu và kiểm tra trên bản sao.

Các tài khoản mẫu dùng hậu tố `.task12@example.invalid`: `admin`, `pd`, `pm`, `cr`, `pdcr`, `sm`,
`smcr`, `se`, `ms`, `worker`, `unassigned`, `outside`. Dự án `T12-UI-ACTIVE` có các snapshot
tiến độ/chất lượng/nguồn lực/chi phí đã và chưa công bố; kỳ mẫu là 01–02/12/2026 (UTC+07).
Mỗi dự án trong 10 dự án mẫu có 12 công việc và dữ liệu liên kết từ hợp đồng đến bàn giao.
`outside` chỉ thuộc dự án `T12-UI-SCOPE`; `unassigned` có phạm vi dự án nhưng không được giao việc.
Nghiệm thu nhập bổ sung sau khi chốt dùng ngày yêu cầu thuộc kỳ mẫu để đối chiếu báo cáo live và snapshot.
Tài liệu và ảnh minh chứng liên quan phải được giữ trong `App_Data`.

Công cụ seed chỉ chạy từ thư mục gốc và kiểm tra migration, vai trò, mật khẩu tài khoản hiện có.
Chỉ tạo mới trên DB không có dự án; chạy lại trên bộ seed hoàn chỉnh chỉ kiểm tra, không ghi đè hay
công bố lại dữ liệu. Bộ seed chưa hoàn chỉnh hoặc thay đổi cấu trúc sẽ bị từ chối, không tự xóa dữ liệu.
Tham số `--initialize-empty-db` chỉ dùng cho DB chưa tồn tại: áp dụng migration trực tiếp và tạo role
trước khi seed. Không dùng tham số này để thay thế DB hiện có; luôn sao lưu và kiểm thử bản mới riêng trước.

```powershell
$env:TASK12_TEST_PASSWORD = Read-Host 'Mật khẩu tài khoản mẫu TASK-12'
dotnet run --project 'tests\Task12SeedTool\Task12SeedTool.csproj'
Remove-Item Env:\TASK12_TEST_PASSWORD
```

`tests\Task12Consolidation\merge.py` là công cụ hợp nhất chuyên biệt cho bản sao staging đã migrate,
không ghi trực tiếp DB chính; nó từ chối schema, lookup hoặc payload không khớp và kiểm tra FK/toàn vẹn
trong transaction. Không dùng nó thay cho sao lưu hoặc để hợp nhất DB bất kỳ.

### Migration TASK-06

Ứng dụng không khởi động nếu migration `AddTask06TrackingExtensions` còn chờ và chưa bật
`CPMS_ALLOW_TASK06_MIGRATION=true`. Trước khi bật, xác nhận connection string, sao lưu database và kiểm tra trên
bản sao: ngày kết thúc kế hoạch không trước ngày bắt đầu, phần trăm trong khoảng 0–100, không có phụ thuộc
tự tham chiếu hoặc trùng cặp. Migration tạo lại một số bảng SQLite và sẽ thất bại nếu dữ liệu vi phạm ràng buộc;
không tự sửa dữ liệu cũ. Sau khi xác minh và được phép triển khai, đặt biến môi trường cho lần khởi động cần
migrate. Không bật biến này cho database chính khi chạy kiểm thử.

### Database giả lập TASK-06

Công cụ `tests\Task06FakeData` chỉ tạo database **mới**, có tên
`ConstructionProjectManagement.Task06FakeTest.db`; nó từ chối ghi đè database hoặc bản sao đã tồn tại.
Công cụ kiểm tra database rỗng, tạo và kiểm tra bản sao `.before-migration.bak`, sau đó mới áp dụng
migration với cờ cho phép. Không dùng công cụ này với database chính.

Tạo một bộ mới trong thư mục chưa sử dụng:

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$fakeDb = 'D:\Task 3\task06-demo-moi\ConstructionProjectManagement.Task06FakeTest.db'
$env:TASK06_FAKE_PASSWORD = 'Demo06Test!' # chỉ dành cho tài khoản giả lập
$env:CPMS_ALLOW_TASK06_MIGRATION = 'true'
$env:CPMS_ALLOW_TASK07_MIGRATION = 'true' # chỉ database giả lập mới, đã sao lưu ở công cụ
$env:CPMS_ALLOW_TASK08_MIGRATION = 'true' # chỉ database giả lập mới, đã sao lưu ở công cụ
$env:CPMS_ALLOW_TASK09_MIGRATION = 'true' # chỉ database giả lập mới, đã sao lưu ở công cụ
try {
    dotnet run --project 'tests\Task06FakeData\Task06FakeData.csproj' -- $fakeDb
    if ($LASTEXITCODE -ne 0) { throw 'Không tạo được database giả lập.' }
}
finally {
    Remove-Item Env:\CPMS_ALLOW_TASK06_MIGRATION, Env:\CPMS_ALLOW_TASK07_MIGRATION, Env:\CPMS_ALLOW_TASK08_MIGRATION, Env:\CPMS_ALLOW_TASK09_MIGRATION, Env:\TASK06_FAKE_PASSWORD -ErrorAction SilentlyContinue
}
```

Sau khi tạo thành công, khởi chạy ứng dụng trỏ tới chính file giả lập. Không bật migration trong lệnh này:

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$env:ConnectionStrings__DefaultConnection = 'Data Source=D:\Task 3\task06-demo-moi\ConstructionProjectManagement.Task06FakeTest.db;Pooling=False'
$env:CPMS_ALLOW_TASK06_MIGRATION = 'false'
$env:CPMS_ALLOW_TASK07_MIGRATION = 'false'
$env:CPMS_ALLOW_TASK08_MIGRATION = 'false'
$env:CPMS_ALLOW_TASK09_MIGRATION = 'false'
$env:CPMS_SEED_SAMPLE_DATA = 'false'
$env:CPMS_SEED_TASK02_TEST_DATA = 'false'
$env:CPMS_REMOVE_TASK02_TEST_DATA = 'false'
$env:CPMS_SEED_TASK03_TEST_DATA = 'false'
Remove-Item Env:\CPMS_ADMIN_EMAIL, Env:\CPMS_ADMIN_PASSWORD -ErrorAction SilentlyContinue
dotnet run --project 'ConstructionProjectManagement.csproj' --no-launch-profile --urls 'http://127.0.0.1:51867'
```

Truy cập `http://127.0.0.1:51867/Progress`. Công cụ in danh sách tài khoản; mật khẩu là
giá trị `TASK06_FAKE_PASSWORD` đã đặt lúc tạo. Sau khi dừng ứng dụng, xóa biến
`ConnectionStrings__DefaultConnection` khỏi phiên PowerShell trước khi chạy ứng dụng ở môi trường khác.

### TASK-09 — Quản lý thiết bị

Trang `/Equipment` hỗ trợ danh mục, bàn giao, thu hồi, bảo trì và lịch sử theo vai trò và phạm vi dự án.
Tab **Nhóm thiết bị** hiển thị danh mục nhóm và số lượng theo phạm vi hiện hành; thiết bị chưa có nhóm
được hiển thị riêng. Admin, Project Director và Materials Staff có thể tạo, sửa và bật/tắt nhóm.
Tên được chuẩn hóa và kiểm tra trùng; đổi tên cập nhật thiết bị liên quan và ghi lịch sử thay đổi.
Form thêm/sửa cho chọn nhóm đang hoạt động và giữ nhóm cũ khi chỉnh sửa.
Migration `EquipmentCategoryCatalog` tạo bảng danh mục, nạp nhóm chuẩn và nhóm cũ mà không sửa dữ liệu
thiết bị; cần sao lưu và kiểm thử trên bản sao trước khi nâng cấp database đang sử dụng.
Trong tab **Thiết bị**, tìm kiếm kết hợp lọc tình trạng và nhóm (kể cả chưa phân nhóm) áp dụng khi bấm
Tìm kiếm, giữ phạm vi dữ liệu được phép xem. Bộ lọc nhóm cũng áp dụng cho danh sách thiết bị đang sử dụng;
liên kết từ trang Nhóm thiết bị tiếp tục dùng cùng bộ lọc đó.
Nhật ký thi công có thể liên kết thiết bị từng được bàn giao cho cùng dự án; cảnh báo nhân sự còn thiết bị
chưa thu hồi không tự động thay đổi phiếu bàn giao.

Khi migration `Task09EquipmentManagement` còn chờ, ứng dụng từ chối khởi động nếu chưa bật
`CPMS_ALLOW_TASK09_MIGRATION=true`. Trước khi cho phép migration, xác nhận connection string, sao lưu database
và kiểm thử trên bản sao. Mã thiết bị trùng sau chuẩn hóa trim/viết hoa làm migration dừng; cần xử lý
theo quyết định nghiệp vụ, không tự thay đổi dữ liệu cũ. Không bật cờ này trên DB chính khi kiểm thử.

#### Bản sao dữ liệu TASK-09 để kiểm thử UI

Công cụ `tests\Task09FakeData` dùng SQLite online backup để tạo **bản sao mới**, không ghi vào nguồn.
Nó kiểm tra schema/dữ liệu nền, áp dụng migration TASK-09 trên bản sao và tạo tài khoản, bàn giao, bảo trì,
nhật ký có tiền tố `TASK09`. Công cụ không ghi đè file đã tồn tại; nếu lỗi, không sử dụng bản sao chưa hoàn tất.
Mật khẩu tạm được truyền qua biến môi trường và không được lưu trong source.

```powershell
Set-Location 'D:\Task 3\Task-2-main'
$source = 'D:\Task 3\Task-2-main\Data\Databases\ConstructionProjectManagement.db'
$copy = 'D:\Task 3\task09-demo\ConstructionProjectManagement.Task09UI.db' # file chưa tồn tại
$env:CPMS_PREPARE_TASK09_UI = 'true'
$env:TASK09_FAKE_PASSWORD = Read-Host 'Nhập mật khẩu tạm cho tài khoản TASK09'
try {
    dotnet run --project 'tests\Task09FakeData\Task09FakeData.csproj' -- prepare $source $copy
    if ($LASTEXITCODE -ne 0) { throw 'Không tạo được bản sao TASK09.' }
    dotnet run --project 'tests\Task09FakeData\Task09FakeData.csproj' -- repeat $copy
    if ($LASTEXITCODE -ne 0) { throw 'Kiểm tra chạy lại TASK09 thất bại.' }
}
finally {
    Remove-Item Env:\CPMS_PREPARE_TASK09_UI, Env:\TASK09_FAKE_PASSWORD -ErrorAction SilentlyContinue
}
```

Tạo thư mục đích trước khi chạy. `repeat` chỉ đọc, kiểm tra marker và mật khẩu; không khôi phục hoặc
ghi đè dữ liệu sau khi người dùng thử UI. Chạy ứng dụng với
`ConnectionStrings__DefaultConnection = 'Data Source=<đường dẫn bản sao>;Pooling=False'`; đảm bảo các cờ
seed tự động khác đã tắt. Sau kiểm thử, dừng ứng dụng trước khi xóa đúng bản sao và các sidecar SQLite
của nó; không xóa DB nguồn.

### TASK-08 — Quản lý vật tư

Ba nguồn chuẩn v1.0, kết hợp các quyết định đã được người dùng chốt:

- [Nghiệp vụ](../c_t_nghi_p_v_task_08_qu_n_l_v_t_t.md).
- [Ma trận tám chức vụ](../ma_tr_n_ph_n_quy_n_v_s_d_ng_8_ch_c_v_task_08.md).
- [Kiến trúc dữ liệu và kiểm thử](../ki_n_tr_c_d_li_u_h_th_ng_v_k_ho_ch_ki_m_th_task_08.md).

Các quyết định làm rõ được chấp thuận ngày 25/11/2026:

1. Tồn kho chung toàn hệ thống. PM/Site Manager/Supervising Engineer có membership active hoặc PM chính
   (với role PM) được xem danh mục/tồn chung; phiếu/giao dịch/audit luôn lọc theo scope dự án.
   Worker có membership active chỉ nhận mã/tên/đơn vị/trạng thái, không nhận số tồn hoặc phiếu.
2. Materials Staff quản lý danh mục toàn cục, nhưng phiếu/duyệt/xuất chỉ trong dự án có membership active.
3. PM chỉ duyệt dự án mình là PM chính hiện hành; membership đơn thuần chỉ cho lập/xem.
4. Cấm người lập tự duyệt với mọi role, kể cả Admin/Project Director. Thao tác duyệt/từ chối dùng cùng
   chính sách người kiểm tra độc lập. Người duyệt được xuất nếu có role xuất; PM đơn vai trò không được xuất.
5. Tồn khởi tạo dương bắt buộc gắn dự án đang mở, đúng scope; ghi Receipt và audit cùng transaction.
   Nhập bổ sung/điều chỉnh sau đó phải qua giao dịch có lý do và đúng quyền, phạm vi dự án đang mở.
   Sửa danh mục không được ghi đè tồn, kể cả HTTP giả mạo.
6. Chỉ người lập còn quyền/scope hoặc Admin/Project Director sửa phiếu Pending; giữ nguyên ProjectId,
   cho sửa công việc/ghi chú/các dòng. Không thêm Draft/gửi lại/hủy. Không sửa phiếu đã xử lý.
   Nút Hủy trên biểu mẫu chỉ thoát mà không lưu, không hủy hoặc đổi trạng thái phiếu.
7. Người nhận, ghi chú bàn giao và tham chiếu chứng từ là văn bản tùy chọn; không tạo FK hoặc tự thay đổi
   Employee/Team/Document/Contract.
8. Supervising Engineer không xem giao dịch/audit.
9. Giao dịch legacy giữ nguyên số lượng/dấu; tồn trước/sau chưa biết để null và hiển thị rõ trên UI.
   Giao dịch mới bắt buộc có tồn trước/sau; Issue dùng số âm, Receipt tồn đầu dùng số dương.

Tên cột/thuộc tính cũ `MaterialCode`, `CurrentStock`, `QuantityRequested`, `QuantityIssued`, `Quantity`,
`RequestedById` được giữ để bảo toàn tích hợp; chúng tương ứng các khái niệm Code, QuantityOnHand,
RequestedQuantity, IssuedQuantity, QuantityDelta, CreatedByUserId trong đặc tả. Mã chuẩn hóa Trim/UpperInvariant;
tên so trùng Trim/Unicode FormC/UpperInvariant. Không bỏ dấu tiếng Việt hoặc tự gộp khoảng trắng bên trong tên.

`MaterialService` xác thực actor/role Identity và scope ở mọi thao tác; không tin role từ client.
Form tạo/sửa phiếu dùng nhiều dòng động, lọc công việc theo dự án. Chi tiết phiếu chứa nút xử lý đúng quyền.
Lịch sử giao dịch/audit được bảo vệ bất biến, không xóa cứng phiếu đã duyệt/xuất.
Các bảng danh mục, phiếu, giao dịch và kiểm toán có ô tìm kiếm độc lập trên dữ liệu đã được phép xem.
Nhật ký kiểm toán hiển thị tên người thực hiện khi có tài khoản, giữ mã thao tác gốc và tóm tắt thay đổi
bằng tiếng Việt. Có thể mở nội dung gốc trong hộp thoại, kể cả dữ liệu cũ không phải JSON; lịch sử gốc không bị sửa.
Xuất chỉ thực hiện khi Approved; kiểm lại dự án, tồn và concurrency, rollback toàn bộ nếu có lỗi.
Xuất không tự đổi tiến độ, nhân sự, membership, nhật ký hay chi phí của module khác.

#### Danh mục nhóm vật tư

Tab quản lý nhóm dùng bảng `MaterialCategories`; vật tư vẫn giữ tên nhóm dạng chuỗi để tương thích dữ liệu cũ.
Migration `MaterialCategoryCatalog` tạo tám nhóm chuẩn và nhập các tên nhóm đã có, không thay đổi nhóm trên vật tư.
Tên được trim, gộp khoảng trắng và so sánh không phân biệt hoa/thường. Form vật tư cho phép chọn nhóm hoạt động
trong dropdown hoặc nhập tên nhóm mới; nhập tên mới sẽ tạo
nhóm hoạt động; không thể gán mới nhóm đã ngừng hoạt động. Đổi tên cập nhật vật tư liên quan trong cùng giao dịch;
ngừng hoạt động không xóa hoặc gỡ nhóm khỏi vật tư hiện có. Thao tác nhóm được ghi kiểm toán.
Sao lưu, kiểm tra bản sao SQLite và quyền trước khi áp dụng migration; migration dừng nếu nhóm cũ quá dài.

#### An toàn migration TASK-08

`Task08MaterialsCompletion` là migration mới, không sửa migration TASK-01..07. Startup dừng khi migration
này còn pending mà chưa cho phép `CPMS_ALLOW_TASK08_MIGRATION=true`. Không bật cho DB chính khi kiểm thử.
Việc triển khai code không tự cấp phép nâng cấp DB chính; không chạy ứng dụng mặc định vào DB cũ chưa nâng cấp.

Trước nâng cấp thực tế: dừng ghi, xác nhận connection string, backup SQLite nhất quán có dữ liệu WAL,
kiểm tra integrity/FK và thử trên bản sao độc lập. Kiểm tra mã/tên vật tư sau chuẩn hóa bị trùng, dữ liệu rỗng/
quá dài, tồn âm/vượt decimal(18,3)/quá 3 số lẻ, dòng phiếu không hợp lệ, ghi chú >500 và công việc khác dự án. Migration dừng nếu vi phạm,
không tự gộp/xóa/cắt dữ liệu. Chỉ bật cờ sau phê duyệt và tắt lại sau nâng cấp.
So sánh lượng đã xuất với lượng yêu cầu dùng decimal chính xác, không ép sang SQLite REAL làm mất
chênh lệch 0.001 ở biên lớn của decimal(18,3), cả trong preflight lẫn ràng buộc dữ liệu.

Migration giữ ID/FK và lịch sử cũ; CreatedAt mới của vật tư legacy là mốc nâng cấp, không phải ngày tạo thật.
Không suy diễn tồn trước/sau hay tạo audit hồi tố. Không tự chuyển dấu Quantity của giao dịch cũ.
Rollback ưu tiên bản backup đã kiểm chứng: `Down` sẽ mất các trường/lịch sử mới, không phải cách phục hồi
bảo toàn dữ liệu. SQL migration dùng hàm chuẩn hóa được DbContext đăng ký; không chạy bằng SQLite CLI tùy tiện.

Kiểm thử dùng SQLite in-memory hoặc file mới có GUID, không dùng DB/backup hiện hữu. UI fixture chỉ khởi động
server sau khi migration xong trên DB riêng, tắt cờ TASK-08 ở tiến trình ứng dụng và dọn đúng tài nguyên mình tạo.

#### Seed TASK-08 liên kết DB hiện hành (chạy thủ công)

`tests\Task08FakeData` hỗ trợ `inspect|apply <absolute-db> <verified-backup-db> <new-report.json>`.
Không tự chạy seed lúc startup. Trước khi dùng: dừng ứng dụng ghi, tạo SQLite Backup API snapshot
đã kiểm chứng và sao chép đúng DB/WAL/SHM nếu có, rồi chạy thử `apply` trên bản sao độc lập.
`apply` yêu cầu `CPMS_SEED_TASK08_DATA=true`, mật khẩu tạm qua `TASK08_FAKE_PASSWORD`, và
`CPMS_ALLOW_TASK08_MIGRATION=true` nếu migration TASK-08 còn pending. Không bỏ guard TASK-06/07;
công cụ từ chối nếu còn migration khác pending. Chỉ đặt các biến cho tiến trình công cụ và xóa sau đó.

Seed tạo tám tài khoản đơn vai trò `admin|director|manager|site|engineer|worker|materials|client.task08@example.invalid`,
tám Employee `TASK08-*`, bốn vật tư `TASK08-CEMENT/STEEL/SAND/INACTIVE` và các phiếu `[TASK08] ...`.
Không reset mật khẩu/quyền của tài khoản cũ hoặc tài khoản TASK08 đã thay đổi. Lần chạy lại cần đúng
mật khẩu hiện hữu; marker hoàn tất làm seed chỉ đọc, không khôi phục fixture đã bị người dùng thao tác trên UI.

Theo phương án A/A được chốt, PM mới làm PM chính của `TASK08-A`, `TASK08-COMPLETE`, `TASK08-CANCELLED`;
hai dự án sau được tạo mở, lập phiếu rồi mới đóng qua nghiệp vụ. PM mới có vai trò dự án Phó PM
tại `T05F26-A` để xem/lập nhưng không duyệt dự án cũ. Không đổi PM/membership/trạng thái của bản ghi cũ.
Site Manager/SE chỉ có vai trò điều hành tại `TASK08-A`; Materials Staff/Worker/Client có các membership
mới gắn Employee, JoinedAt/IsActive đúng vòng đời, không gán giả một trong bốn vai trò điều hành TASK-02.
Vật tư tồn đầu và phiếu Pending/Approved/Rejected/Issued đều đi qua MaterialService; không ghi đè tồn
hoặc bịa giao dịch. Phiếu `LINK-TASK07` tham chiếu công việc WBS có sẵn tại `T05F26-A` và văn bản bàn giao
đối chiếu đội/nhật ký TASK07; không sửa task, đội, nhật ký, chứng từ hay chi phí cũ.

Công cụ kiểm integrity/FK và so hash theo PK, **toàn bộ cột cũ của mọi bản ghi gốc**, trước/sau thao tác.
Các cột mới của migration không bị nhầm là thay đổi dữ liệu cũ; không bỏ qua EmployeeId hay password hash.
Báo cáo JSON không chứa mật khẩu. Không dùng `inspect` để thay thế preflight nghiệp vụ hoặc chạy thử bản sao.
Sau khi test UI làm thay đổi fixture, seed không tạo lại phiếu đã xử lý; muốn bộ dữ liệu khác cần tên/phiên bản mới
được phê duyệt thay vì xóa lịch sử. Rollback DB dùng snapshot trước triển khai, không chạy Down để giữ lịch sử mới.

### Ngày thực tế của công việc

Trang tạo và sửa công việc dùng chung bộ chọn ngày cho ngày bắt đầu/kết thúc thực tế.
Ngày được nhập sẽ được lưu; ngày kết thúc thực tế không được trước ngày bắt đầu thực tế.
Khi để trống, cơ chế tự xác định ngày theo vòng đời công việc vẫn được giữ nguyên.

### TASK-07 — Nhân sự, phòng ban và đội thi công

Nguồn đặc tả duy nhất, kết hợp các quyết định làm rõ đã được người dùng phê duyệt:

- [Nghiệp vụ và tích hợp](../c_t_nghi_p_v_li_n_k_t_h_th_ng_task_07.md).
- [Kiến trúc dữ liệu và kiểm thử](../ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md).
- [Ma trận 8 chức vụ](../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_07.md).

`DepartmentService`, `EmployeeService`, `TeamService` kiểm tra tài khoản đang hoạt động và role thực tế
trong Identity DB ở mọi phương thức công khai; Controller kiểm tra lại để chặn cookie cũ. Không nhận role
do bên gọi tự khai báo. Các tên role thực tế có khoảng trắng (`Project Director`, `Project Manager`, ...).

- Admin/Project Director quản trị HR và đội. Project Manager chỉ xem nhân viên active, không nhận
  SĐT/tài khoản/email kể cả cùng dự án; chỉ quản lý đội của dự án mình làm PM chính, xem nhưng không sửa đội cơ động.
- Site Manager/Supervising Engineer chỉ xem đội của dự án đang là thành viên active, không xem đội cơ động.
  Worker chỉ xem đội đang có tư cách thành viên active; Materials Staff/Client Representative không truy cập HR/đội.
- Không mở rộng endpoint/quyền `ProjectMembers` của TASK-02. Thêm người vào đội dự án đòi hỏi
  `ProjectMember` active sẵn; không tự tạo phân công dự án/vai trò. Dự án lưu trữ/Completed/Cancelled
  chặn mọi thao tác ghi đội trực tiếp, kể cả Admin; nghỉ việc vẫn tự đóng tư cách thành viên ở các dự án này.
- Đội mới chưa có đội trưởng; thêm thành viên rồi mới chọn đội trưởng có nhân viên/tài khoản active.
  Rời rồi gia nhập lại tạo giai đoạn mới. Ngừng hoạt động đội đóng các thành viên, bỏ đội trưởng;
  kích hoạt lại đội/nhân viên không tự khôi phục phân công cũ.
- Ngừng phòng ban không làm nhân viên nghỉ việc; hồ sơ hiện hữu được giữ phòng ban inactive,
  nhưng không được gán mới/chuyển sang phòng ban inactive.
- Nghỉ việc dùng ảnh chụp DB không tracking, đóng phân công dự án/PM và đội trong transaction,
  giữ nguyên TaskAssignment, thiết bị, sự cố, nhật ký; không tự khóa Identity User.
  `HrAuditLogs` lưu thay đổi cũ/mới, người thực hiện và tổng số phân công đã đóng; không đổi `TaskAuditLogs`.

#### An toàn migration TASK-07

Migration mới `20261125074638_Task07HrAndTeamsCompletion` không sửa migration lịch sử.
Khi còn pending, startup dừng nếu chưa cho phép `CPMS_ALLOW_TASK07_MIGRATION=true`; nếu TASK-06
cũng pending thì vẫn phải đáp ứng điều kiện TASK-06 trước. Mặc định không bật các cờ này.

Trước triển khai: dừng ghi ứng dụng, xác nhận đúng connection string, tạo bản sao lưu SQLite nhất quán
(bao gồm dữ liệu đang trong WAL), kiểm tra integrity/FK và thử nâng cấp trên **bản sao độc lập**.
Kiểm tra trùng tên phòng ban/đội cơ động theo Trim + Unicode FormC + ToUpperInvariant,
trùng EmployeeCode sau chuẩn hóa; migration sẽ dừng nguyên transaction nếu trùng, không tự gộp/xóa.
Đồng thời kiểm tra độ dài mã NV 50, chức danh 100, điện thoại 20, tên phòng ban/đội 100,
mô tả 500 và dữ liệu liên kết trước khi phê duyệt; không tự cắt dữ liệu cũ.

Migration giữ nguyên ID/liên kết cũ, seed sáu phòng ban chỉ khi bảng trống.
Ngày `CreatedAt`/`JoinedAt` cũ được gán mốc UTC khi nâng cấp, **không phải ngày lịch sử thật**;
thành viên có nhân viên đã nghỉ được đóng tại cùng mốc đó. Không sửa phân công TASK-02..06 trong migration.
Tên chuẩn hóa có unique index, gồm index riêng cho đội cơ động (`ProjectId IS NULL`);
membership chỉ unique khi active và có check constraint vòng đời.

Chỉ sau backup, kiểm thử bản sao và phê duyệt mới bật cờ TASK-07 cho lần khởi động được kiểm soát,
rồi tắt lại. Không bật cho DB chính khi kiểm thử. Rollback ưu tiên khôi phục bản backup đã kiểm chứng:
`Down` xóa trường/lịch sử HR mới và có thể thất bại khi một người có nhiều giai đoạn trong cùng đội,
do index unique cũ không chấp nhận; không coi rollback migration là phương án bảo toàn dữ liệu.

`ApplicationDbContextFactory` của EF tooling chỉ dùng SQLite in-memory để sinh/kiểm tra mô hình mà không
khởi động ứng dụng hay mở DB chính. Không dùng `dotnet ef database update` mặc định để nâng cấp file DB:
context design-time mặc định không lưu dữ liệu. Luồng áp dụng được kiểm soát là startup với connection
string đã xác nhận và các cờ cho phép ở trên. SQL chuẩn hóa dùng các hàm SQLite được DbContext đăng ký;
không chạy SQL migration trực tiếp bằng SQLite CLI thiếu các hàm này.

#### Kiểm thử

```powershell
dotnet build --no-restore
dotnet test 'tests\ConstructionProjectManagement.Tests\ConstructionProjectManagement.Tests.csproj' --no-restore
dotnet test 'tests\WbsUi.Tests\WbsUi.Tests.csproj' --no-restore
```

Test Service/migration dùng SQLite in-memory; kiểm thử tranh chấp dùng file tạm riêng, tự xóa.
UI dùng Edge/Playwright với file SQLite tạm và connection string riêng, tự dừng server và dọn DB/WAL/SHM
do fixture tạo. Không sử dụng DB chính hoặc xóa file SQLite không thuộc fixture.
Các warning NU1902/NU1903 và CS0618 có sẵn ngoài TASK-07 được giữ nguyên, không đổi package/Contract.

#### Seed TASK-07 liên kết DB hiện hành (chạy thủ công, không tự chạy lúc startup)

`tests\Task07FakeData` có ba lệnh: `backup`, `inspect`, `seed`; luôn yêu cầu đường dẫn tuyệt đối.
`backup` dùng SQLite Backup API trên connection chỉ đọc, kiểm tra integrity và từ chối ghi đè.
`inspect` chỉ đọc và tạo JSON chứa cấu trúc, xung đột chuẩn hóa, tài khoản (không có hash mật khẩu),
dự án và task. Nếu cần bản sao thô DB/WAL/SHM, dừng mọi ứng dụng ghi trước khi sao chép các file
đúng database đang dùng; không trộn WAL/SHM của thời điểm hoặc database khác.
`-shm` là chỉ mục dùng chung có thể được SQLite cập nhật khi đọc. Bản phục hồi chuẩn là snapshot
Backup API đã kiểm chứng; không ghép các sidecar thô vào file snapshot này.

Seed kiểm tra schema đã cập nhật và các đầu mối bắt buộc trước khi tạo dữ liệu. Công cụ không tự
migrate, đổi mật khẩu tài khoản có sẵn, bổ nhiệm lại PM hoặc sửa tiến độ/phân công task cũ.
Bộ mẫu dùng `T05F26-A` và `FAKE-TASK03-P01`, tài khoản fake TASK-03/TASK-05, mã nhân viên `T07-*`
và tên bản ghi `[TASK07] ...`. Chỉ bổ sung `EmployeeId` đúng `UserId` cho membership cũ;
giữ nguyên trạng thái và lịch sử vai trò của các membership này.

Hai dự án `TASK07-COMPLETE`/`TASK07-CANCELLED` được tạo mở, có đội, rồi đóng qua ProjectService.
Không chèn đội trái phép vào dự án cũ đã đóng. Task bàn giao mới được PM tạo ở trạng thái Assigned,
gắn WBS hợp lệ, sau đó cập nhật 10% qua ProgressService; không dùng Admin để vượt quyền gắn WBS.
Nhân viên nghỉ việc được xử lý qua EmployeeService, giữ task/thiết bị mới và lịch sử để kiểm tra bàn giao.
Hai tài khoản ngoại lệ `retired.task07@example.invalid`/`locked.task07@example.invalid` không có mật khẩu:
chỉ là dữ liệu mẫu HR, không dùng đăng nhập; tài khoản thứ hai bị khóa độc lập sau khi tạo hồ sơ.

Ví dụ sau khi đã sao lưu và kiểm tra đầu mối, thay đường dẫn backup/kết quả cho đúng lần chạy:

```powershell
$db = 'D:\Task 3\Task-2-main\Data\Databases\ConstructionProjectManagement.db'
$env:TASK07_BACKUP_PATH = 'D:\Task 3\backups\<ban-backup-da-kiem-tra>.db'
$env:CPMS_SEED_TASK07_DATA = 'true'
try {
    dotnet run --project 'tests\Task07FakeData\Task07FakeData.csproj' -- seed $db 'D:\Task 3\backups\<ket-qua-moi>.json'
    if ($LASTEXITCODE -ne 0) { throw 'Seed thất bại; dừng và kiểm tra, không chạy ứng dụng để ghi thêm.' }
}
finally {
    Remove-Item Env:\TASK07_BACKUP_PATH, Env:\CPMS_SEED_TASK07_DATA -ErrorAction SilentlyContinue
}
```

Trước/sau seed, CLI so sánh fingerprint từng bản ghi gốc với backup và kiểm tra integrity/FK;
chỉ bỏ qua cột `ProjectMembers.EmployeeId` đã được phê duyệt bổ sung. Dấu hoàn tất nằm trong
audit bất biến của phòng ban mẫu. Chạy lại chỉ đọc/báo cáo, không nhân bản và không đặt lại các thay đổi UI.
Nếu seed bị gián đoạn trước dấu hoàn tất, kiểm tra lỗi/dữ liệu và backup trước khi cho chạy lại;
các bước Service đã commit không tự rollback toàn bộ phiên seed.

## Tài liệu

- [Kế hoạch dự án ban đầu](docs/05_Project_Management/Initial_Project_Plan.md)
- [Tài liệu sơ đồ](docs/06_Diagrams/README_Diagrams.md)
- [Rule.md](../BuildManagerMVC/Rule.md)
