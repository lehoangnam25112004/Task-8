# Báo cáo nghiệp vụ Nhật ký thi công

Báo cáo mô tả chức năng và quyền đang được triển khai trong hệ thống tại thời điểm rà soát mã nguồn. Tên vai trò tiếng Anh trong ngoặc là khóa vai trò thực tế của hệ thống.

## 1. Mục đích và phạm vi

Nhật ký thi công ghi nhận diễn biến hiện trường theo dự án, ngày, ca và khu vực: công việc, nhân lực, thiết bị, vật tư, ảnh và tài liệu minh chứng. Hồ sơ được lập, kiểm tra, xác nhận và khóa theo quy trình; các thao tác được ghi vào lịch sử kiểm toán.

Đây là thông tin ghi nhận cho nhật ký, **không phải toàn bộ dữ liệu tự động đồng bộ từ các nghiệp vụ khác**. Người lập hoặc người được phép sửa phải chọn dữ liệu liên quan và nhập các thông tin thực tế như khối lượng, số người, giờ sử dụng hoặc ghi chú.

## 2. Chức năng chính

### 2.1. Danh sách và tra cứu

- Xem danh sách nhật ký trong phạm vi được phép; tạo nhật ký hoặc sửa khi có quyền.
- Tìm theo mã nhật ký, khu vực, nội dung công việc, tên hoặc email người lập; lọc theo dự án, khoảng ngày, trạng thái và ca làm việc.
- Danh sách phân trang, mặc định 20 hồ sơ một trang.
- Chi tiết có tìm kiếm và phân trang riêng cho các bảng công việc, nhân lực, thiết bị và vật tư. Khi in, các dòng được in đầy đủ, không chỉ trang đang xem.

### 2.2. Tạo và cập nhật nhật ký

- Chọn dự án, ngày thi công, ca ngày/ca đêm/tăng ca; ghi khu vực, thời tiết, tóm tắt công việc và vướng mắc.
- Hồ sơ mới được lưu ở trạng thái **Nháp**. Người có quyền chỉ sửa được hồ sơ **Nháp** hoặc **Cần chỉnh sửa** thuộc dự án còn cho phép cập nhật.
- Không lập nhật ký cho ngày tương lai theo giờ Việt Nam. Nếu lập muộn quá 24 giờ tính từ cuối ngày thi công, phải nhập lý do lập muộn.
- Nếu đã có nhật ký cùng dự án, ngày, khu vực và ca, hệ thống vẫn lưu nhưng cảnh báo để người dùng kiểm tra trùng lặp.
- Hệ thống kiểm tra phiên bản khi cập nhật để phát hiện trường hợp người khác đã sửa trước.

### 2.3. Nguồn dữ liệu trong chi tiết

| Phần | Dữ liệu liên quan và dữ liệu ghi nhận |
|---|---|
| Công việc thi công | Có thể chọn công việc hoặc hạng mục WBS thuộc dự án; người dùng ghi nội dung, vị trí, thời gian, khối lượng, đơn vị, trạng thái và ghi chú thực tế. |
| Nhân lực & tổ đội | Có thể chọn tổ đội hoặc nhân sự hợp lệ của dự án; người dùng ghi chức danh, số có mặt, vắng và ghi chú. |
| Thiết bị thi công | Chọn thiết bị từng được bàn giao cho dự án; người dùng ghi giờ hoạt động, giờ dừng, tình trạng và lý do dừng. |
| Vật tư | Chọn vật tư liên quan dữ liệu giao dịch của dự án hoặc ghi thông tin theo form; nhập số lượng, đơn vị, loại sử dụng và ghi chú. Đây chỉ là ghi nhận trong nhật ký, **không tự thay đổi tồn kho**. |
| Ảnh & tài liệu minh chứng | Người dùng tải tệp trực tiếp hoặc chủ động liên kết tài liệu hiện hành của cùng dự án mà mình được phép truy cập; không tự lấy toàn bộ tài liệu dự án. |
| Lịch sử kiểm toán | Hiển thị các thao tác, thời gian, người thực hiện, lý do và dữ liệu đối chiếu được hệ thống lưu lại. |

Các tham chiếu công việc, WBS, tổ đội, nhân sự, thiết bị và vật tư được kiểm tra theo quy tắc dự án. Hệ thống cũng kiểm tra dữ liệu như số lượng, thời gian và giờ hoạt động/dừng trước khi lưu.

### 2.4. Ảnh và tài liệu minh chứng

- Tại form tạo/sửa, người được phép có thể tải trực tiếp **JPG, JPEG, PNG, WEBP hoặc PDF**; mỗi tệp lớn hơn 0 và tối đa **10 MB**, tối đa **20 tệp trong một lần**. Hệ thống kiểm tra chữ ký tệp, không chỉ phần mở rộng.
- Tệp tải trực tiếp được lưu riêng ngoài webroot. Người dùng cũng có thể chọn liên kết tài liệu dự án hiện hành từ module Tài liệu, không liên kết tài liệu thuộc dự án khác hoặc đã lưu trữ.
- Ở trang chi tiết, ảnh có thể xem trước; tệp có liên kết xem và **Tải xuống**. Việc xem/tải phải qua quyền xem nhật ký; tài liệu liên kết còn phải qua quyền tài liệu. Với công nhân không có vai trò Admin và đại diện khách hàng, tài liệu liên kết phải được phê duyệt theo quy tắc hệ thống.
- Khi sửa, có thể gỡ liên kết minh chứng nếu được phép; tệp gốc được giữ lại và việc gỡ được ghi vào lịch sử.
- Thông báo **“Chưa có tệp minh chứng”** nghĩa là không có minh chứng hiển thị cho người dùng hiện tại; tài liệu liên kết không đủ quyền truy cập có thể bị ẩn.

### 2.5. In / Xuất PDF

Nút **In / Xuất PDF** sử dụng chức năng in của trình duyệt; người dùng chọn máy in hoặc lưu PDF từ hộp thoại in. Quyền hiển thị nút phụ thuộc vai trò và trạng thái như bảng dưới.

## 3. Quy trình trạng thái

1. **Nháp** hoặc **Cần chỉnh sửa** → **Chờ kiểm tra**: người có quyền gửi kiểm tra.
2. **Chờ kiểm tra** → **Cần chỉnh sửa**: người có quyền yêu cầu chỉnh sửa và phải nhập lý do.
3. **Chờ kiểm tra** → **Đã xác nhận**: người có quyền xác nhận hiện trường; người lập không được tự xác nhận.
4. **Đã xác nhận** → **Đã khóa**: người có quyền phê duyệt và khóa; người lập không được tự phê duyệt.
5. **Đã khóa** → **Cần chỉnh sửa**: người có quyền mở lại và phải nhập lý do.

Không có thao tác sửa trực tiếp đối với hồ sơ **Chờ kiểm tra**, **Đã xác nhận** hoặc **Đã khóa**. Theo quy trình hiện tại, nút yêu cầu chỉnh sửa chỉ áp dụng khi **Chờ kiểm tra**; nút mở lại chỉ áp dụng khi **Đã khóa**. Vì vậy hồ sơ **Đã xác nhận** không có nút sửa hoặc mở lại trực tiếp trong quy trình hiện tại.

## 4. Phạm vi và quyền theo tám chức vụ

Các cột dưới đây mô tả người dùng có **một vai trò** tương ứng, tài khoản đang hoạt động và đã thỏa điều kiện phạm vi dự án. Quyền ghi và chuyển trạng thái còn phụ thuộc trạng thái hồ sơ, trạng thái dự án và điều kiện người lập tại mục 3.

| Chức vụ | Phạm vi xem | Tạo / sửa | Gửi và kiểm tra | Phê duyệt, mở lại | In / Xuất PDF |
|---|---|---|---|---|---|
| Quản trị viên (`Admin`) | Tất cả dự án. | Không tạo hoặc sửa chỉ với vai trò này. | Không gửi, yêu cầu chỉnh sửa hay xác nhận chỉ với vai trò này. | Mở lại hồ sơ đã khóa; không phê duyệt và khóa chỉ với vai trò này. | Có. |
| Giám đốc dự án (`Project Director`) | Tất cả dự án. | Không tạo hoặc sửa chỉ với vai trò này. | Yêu cầu chỉnh sửa hoặc xác nhận hồ sơ đang chờ kiểm tra; không gửi. | Phê duyệt và khóa hồ sơ đã xác nhận; mở lại hồ sơ đã khóa. | Có. |
| Quản lý dự án (`Project Manager`) | Dự án có tư cách thành viên đang hoạt động. | Tạo và sửa hồ sơ được phép trong dự án. | Gửi kiểm tra, yêu cầu chỉnh sửa hoặc xác nhận. | Phê duyệt và khóa; mở lại. | Có. |
| Chỉ huy / quản lý công trường (`Site Manager`) | Dự án có tư cách thành viên đang hoạt động. | Tạo và sửa hồ sơ được phép trong dự án. | Gửi kiểm tra; không có quyền yêu cầu chỉnh sửa hoặc xác nhận chỉ với vai trò này. | Không. | Có. |
| Kỹ sư giám sát (`Supervising Engineer`) | Dự án có tư cách thành viên đang hoạt động. | Tạo và sửa hồ sơ được phép trong dự án. | Gửi kiểm tra, yêu cầu chỉnh sửa hoặc xác nhận. | Không. | Có. |
| Công nhân (`Worker`) | Dự án có tư cách thành viên đang hoạt động; chỉ nhật ký do mình lập hoặc có liên hệ qua nhân sự/tổ đội của mình. | Được tạo; chỉ sửa nhật ký **do mình lập** và còn đủ điều kiện sửa. Khi sửa, phạm vi nội dung bị giới hạn. | Không. | Không. | Không. |
| Nhân viên vật tư (`Materials Staff`) | Dự án có tư cách thành viên đang hoạt động. | Không tạo; được sửa phần vật tư của nhật ký đủ điều kiện, không sửa các phần và minh chứng khác chỉ với vai trò này. | Không. | Không. | Không. |
| Đại diện khách hàng (`Client Representative`) | Dự án có thành viên đang hoạt động **và** tổ chức người dùng khớp khách hàng của dự án; chỉ thấy nhật ký Chờ kiểm tra, Đã xác nhận hoặc Đã khóa. | Không. | Được yêu cầu chỉnh sửa nhật ký Chờ kiểm tra; không xác nhận hiện trường. | Không. | Chỉ khi nhật ký Đã khóa. |

**Lưu ý bổ sung:**

- Dự án đã lưu trữ, hoàn thành hoặc hủy không cho tạo, sửa hay chuyển trạng thái nhật ký; hồ sơ vẫn có thể được xem theo quyền.
- Người có vai trò công nhân đơn lẻ được ghi công việc, nhân lực thuộc tổ/nhân sự của mình và minh chứng trong phạm vi được phép; không được sửa phần thiết bị hoặc vật tư. Một số thông tin chung của nhật ký hiện có chỉ đọc đối với công nhân.
- Người dùng mang nhiều vai trò có thể có quyền kết hợp, nhưng nếu có vai trò **Client Representative**, hệ thống áp dụng phạm vi và hạn chế của đại diện khách hàng, kể cả khi có thêm vai trò khác. Các điều kiện cụ thể vẫn được kiểm tra tại từng thao tác.
- Quyền truy cập nhật ký và tài liệu liên quan được kiểm tra lại tại máy chủ; có nút trên giao diện không thay thế việc kiểm tra quyền.

## 5. Hướng dẫn sử dụng điển hình

1. Người được phép chọn **Nhật ký thi công → Tạo nhật ký**, chọn dự án và nhập ngày, ca, thời tiết, công việc thực tế.
2. Thêm các dòng công việc, nhân lực, thiết bị, vật tư theo dữ liệu thực tế; tải ảnh/PDF hoặc chọn tài liệu dự án nếu có minh chứng.
3. Lưu nháp, kiểm tra nội dung rồi người có quyền chọn **Gửi kiểm tra**.
4. Người kiểm tra yêu cầu chỉnh sửa nếu cần, hoặc người đủ quyền và không phải người lập xác nhận hiện trường.
5. Giám đốc hoặc quản lý dự án đủ điều kiện **Phê duyệt & khóa**. Nếu hồ sơ đã khóa cần sửa, người có quyền mở lại phải nhập lý do.
6. Người có quyền xem chi tiết, tải minh chứng và in/lưu PDF theo phạm vi và trạng thái nêu trên.

## 6. Nguồn đối chiếu

- [ConstructionLogAccessService.cs](Services/ConstructionLogAccessService.cs): phạm vi dự án và quyền theo vai trò.
- [ConstructionLogService.cs](Services/ConstructionLogService.cs): tra cứu, lưu nháp, kiểm tra dữ liệu, minh chứng và chuyển trạng thái.
- [ConstructionLogsController.cs](Controllers/ConstructionLogsController.cs): các màn hình, điều kiện nút và quyền in.
- [ConstructionLogDetails.cs](Models/ConstructionLogDetails.cs), [ConstructionLogViewModels.cs](ViewModels/ConstructionLogViewModels.cs): cấu trúc dữ liệu và trạng thái.
- [Index.cshtml](Views/ConstructionLogs/Index.cshtml), [Details.cshtml](Views/ConstructionLogs/Details.cshtml), [_Form.cshtml](Views/ConstructionLogs/_Form.cshtml): chức năng hiển thị và form.
- [Task10ConstructionLogTests.cs](tests/ConstructionProjectManagement.Tests/Task10ConstructionLogTests.cs), [Task10UiTests.cs](tests/WbsUi.Tests/Task10UiTests.cs): kiểm thử nghiệp vụ và giao diện liên quan.
