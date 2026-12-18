# Nghiệp vụ 12 — Chi phí, hoàn thành, bàn giao và báo cáo

## Mục tiêu

Theo dõi chi phí, kiểm soát điều kiện hoàn thành, lập hồ sơ bàn giao và cung cấp báo cáo tổng hợp.

## Phạm vi triển khai

- Ghi nhận khoản chi theo dự án, loại chi phí, mô tả, số tiền và ngày.
- Tổng hợp chi phí đã ghi nhận trên màn hình quản lý.
- Kiểm tra công việc còn mở trước khi bàn giao.
- Lập hồ sơ bàn giao, ghi người bàn giao và người tiếp nhận.
- Xác nhận bàn giao.
- Chỉ lưu trữ dự án khi đã bàn giao xác nhận và không còn công việc mở.
- Hiển thị báo cáo chi phí, công việc còn mở và trạng thái bàn giao.

## Quy tắc dữ liệu

- Chi phí chỉ gắn với dự án đang hoạt động.
- Không lập bàn giao khi dự án còn công việc chưa hoàn thành.
- Không lưu trữ dự án nếu chưa có hồ sơ bàn giao xác nhận.
- Lưu trữ sử dụng `IsArchived`, không xóa cứng dự án.

## Màn hình

- `/Cost`: nút **Lập chi phí** nằm cạnh tiêu đề theo quyền; cột **Thao tác**
  mở chi tiết và giữ địa chỉ tìm kiếm, phân trang. Danh sách `/Budget` và
  `/CostSnapshot` cũng có cột thao tác riêng.
  Mã chi phí mới dùng `CP-` và ID; mã GUID cũ được hiển thị dưới dạng
  `CP-CU-` và ID nhưng vẫn lưu, tìm kiếm được mã gốc. Form hủy về trang trước
  khi được chuyển từ danh sách hoặc chi tiết. Chi tiết có các thao tác theo quyền,
  yêu cầu xác nhận trước khi xóa và giữ bộ lọc lịch sử sau thao tác.
  Nội dung được chia thành tab Chi tiết & Xử lý và Lịch sử; lịch sử cho phép lọc
  theo thao tác và tìm kiếm khi bấm Tìm kiếm, giữ tab và bộ lọc khi phân trang.
  Danh sách chi phí lọc theo dự án, trạng thái và danh mục; danh sách dự toán
  lọc theo dự án và trạng thái. Chi tiết dự toán có các tab thông tin, phân bổ
  WBS và lịch sử kiểm toán của phiên bản; lịch sử chỉ bao gồm sự kiện đã ghi nhận.
- `/CostReport`: mặc định liệt kê các dự án trong phạm vi được phép cùng số tổng hợp
  theo kỳ từ đầu tháng đến ngày hiện tại; lọc dự án, kỳ và tìm theo tên/mã
  cùng lúc khi bấm Tìm kiếm, hoặc xóa các điều kiện bằng Xóa lọc.
  Danh sách chỉ hiển thị ghi nhận, xác nhận trong kỳ và dự toán; lũy kế,
  chênh lệch và tỷ lệ nằm trong chi tiết.
  Nút Chi tiết mở báo cáo của từng dự án; tab tổng hợp cùng bốn tab danh mục, WBS, bảo trì và
  chi tiết có tìm kiếm/phân trang độc lập. Bộ lọc chỉ thay đổi bảng đang xem,
  không thay đổi số tổng hợp hoặc nội dung XLSX/PDF bảo trì. Dự án và kỳ được
  chọn ở danh sách; trang chi tiết hiển thị kỳ báo cáo mà không lặp lại biểu mẫu
  tham số. Nút xuất bảo trì nằm cạnh tiêu đề bảng. Chuyển chế độ
  Hiện hành / Đã chốt bằng thanh tab theo quyền. Khi chuyển sang
  báo cáo đã chốt, dự án và kỳ hiện hành được giữ lại cho biểu mẫu chốt.
- `/CostSnapshot`: liệt kê dự án và từng bản chốt được phép xem, hoặc báo chưa có
  bản được phép xem; lọc kỳ theo khoảng giao nhau và không suy diễn số liệu bị ẩn.
  Bộ lọc danh sách chỉ áp dụng khi bấm Tìm kiếm; nút Chốt báo cáo kỳ mở hộp thoại
  chọn một hoặc nhiều dự án trong dropdown và chọn kỳ. Trang chi tiết nhóm tổng hợp
  và các bảng theo tab, lọc và tìm kiếm trên dữ liệu đã đóng băng, phân trang riêng
  cho từng dự án. Có thể xem trước và công bố bản tổng cho khách hàng.
  Bản công bố chỉ chứa chi phí `Confirmed` lũy kế đến hết kỳ, dự toán và chênh lệch;
  chi tiết, số ghi nhận chưa xác nhận, phân bổ nội bộ và bảo trì không được công bố.
  Trạng thái là trạng thái lúc chốt, không tái dựng trạng thái cuối kỳ. PD độc lập
  duyệt bản dự kiến; tài khoản có CR bị giới hạn scope khách hàng và không thấy
  chi tiết nội bộ. Khi mất scope hoặc quyền nguồn, toàn bộ bản chốt bị từ chối.
  XLSX/PDF giới hạn lần lượt 50.000/5.000 dòng dữ liệu và 20 MiB mỗi file.
- `/Completion`: tổng hợp chi phí, bàn giao và công việc mở.
- Điều hướng bàn giao gồm Phiếu bàn giao, Báo cáo bàn giao và Hoàn thành & Lưu trữ theo quyền hiện có. Trang hoàn thành mặc định mở tab Bàn giao; các tab con lưu lựa chọn qua hash URL. Chi phí chỉ hiển thị khi người dùng có quyền xem tiền.
- Các nút điều hướng cấp phân hệ theo cùng trạng thái chọn/không chọn như Sự cố, RFI & Nghiệm thu và không xuất hiện trong chi tiết phiếu. Sửa từ chi tiết mở biểu mẫu trong hộp thoại; hủy không rời trang hoặc thay đổi dữ liệu. Trở về từ chi tiết giữ bộ lọc và tab hoàn thành mà không tự focus vào bảng.
- Mã phiếu hiển thị thống nhất dạng `BG-` và ID tối thiểu sáu chữ số, kể cả phiếu cũ; mã lưu trong cơ sở dữ liệu không thay đổi, vẫn tìm được bằng mã gốc hoặc mã hiển thị. Hủy ở biểu mẫu chi tiết chỉ khôi phục nội dung chưa lưu của biểu mẫu đó; đóng hộp xác nhận xóa lý do chưa gửi.
- Nút Chốt hoàn thành & Lưu trữ mở hộp xác nhận theo dự án; Admin bắt buộc nhập lý do. Service tiếp tục kiểm tra điều kiện lưu trữ, sau đó thông báo mã, tên dự án và việc ghi nhật ký kiểm toán khi thành công.
- Danh sách bàn giao lọc theo dự án, loại và trạng thái; trang hoàn thành lọc dự án độc lập cho từng bảng. Báo cáo bàn giao mặc định liệt kê phiếu thuộc các dự án được phép xem trong tháng hiện tại (UTC+07), tự cập nhật theo dự án, kỳ và từ khóa, có trì hoãn khi nhập; vẫn có nút Tìm kiếm và Xóa lọc. Có thể chọn nhanh kỳ hoặc tự nhập ngày. Báo cáo hiển thị một bảng phân trang; xem checklist, hồ sơ và phạm vi tại trang chi tiết phiếu. Xuất XLSX/PDF yêu cầu chọn một dự án, theo kỳ, không theo từ khóa hay trang.
- Chi tiết bàn giao hiển thị tên và số phiên bản thực của hồ sơ đã được phép xem; thao tác liên kết vẫn nhận ID phiên bản và kiểm tra quyền như trước.
- Chi tiết phiếu bàn giao có năm tab Thông tin chung, Phạm vi, Checklist, Hồ sơ & Nghiệm thu, Lịch sử; mặc định mở Thông tin chung và hiển thị mã, tên dự án. Chuyển trạng thái qua hộp xác nhận có lý do; tab và đường quay lại được giữ sau thao tác. Các quyền kiểm tra checklist và liên kết vẫn do service quyết định, kể cả khi phiếu đang chờ nghiệm thu.
- Bốn tab bảng có bộ lọc và tìm kiếm độc lập tại trình duyệt, áp dụng khi bấm Tìm kiếm hoặc Enter. Danh sách hồ sơ chỉ bao gồm tài liệu đã được phép xem; bản ghi nghiệm thu liên kết chưa được cung cấp cho bảng này.
- `/Completion/CreateExpense`: ghi nhận chi phí.
- `/Completion/CreateHandover`: lập hồ sơ bàn giao.

## Kiểm thử đã thực hiện

- Build thành công.
- Migration `AddCompletionAndReporting` đã tạo và áp dụng trên SQL Server Express.
- Kiểm tra điều kiện bàn giao/lưu trữ trong `CompletionService`.

## Giao diện báo cáo tiến độ, chất lượng và nguồn lực

- Mỗi báo cáo hiện hành mặc định liệt kê dự án được phép xem trong kỳ từ đầu tháng đến ngày hiện tại (UTC+07), cùng số lượng lấy từ service báo cáo hiện có. Bộ lọc dự án, ngày và tìm mã/tên dự án ở hai dòng; lọc trên toàn bộ danh sách trước khi phân trang. Nút Chi tiết mở số liệu và các bảng tìm kiếm/phân trang riêng của dự án, giữ bộ lọc khi quay lại; URL báo cáo dự án cũ vẫn truy cập được.
- Danh sách báo cáo đã chốt lọc theo dự án, khoảng kỳ giao nhau và từ khóa trên toàn bộ các bản chốt người dùng được phép xem. Thao tác chốt nằm trong hộp thoại với dropdown chọn một hoặc nhiều dự án; quyền tạo, công bố và xuất không thay đổi.
- Mã dự án và số liệu trong bản chốt vẫn là dữ liệu đóng băng. Tên dự án hiển thị bổ sung là tên hiện tại, không ghi vào hoặc thay thế nội dung bản chốt.
- Bộ lọc và tìm kiếm tại danh sách và chi tiết chỉ áp dụng khi bấm Tìm kiếm hoặc gửi biểu mẫu. Hiện hành / Đã chốt là tab con, giữ dự án và khoảng ngày đã áp dụng khi chuyển chế độ. Khi cập nhật thất bại, giao diện thông báo lỗi và không cho thao tác trên kết quả cũ.
- Các tab chi tiết không kèm số đếm; màn hình chỉ giữ nhãn, dữ liệu và thông báo cần thiết. Những thao tác xuất hiện hành của nguồn lực được đặt cùng hàng với Quay lại.
- Nút chuyển loại báo cáo và phân trang dùng màu, trạng thái chọn và trạng thái không khả dụng theo cùng component Bootstrap của Sự cố, Bàn giao và Chi phí; giữ chỉ báo focus cho điều hướng bằng bàn phím.
- Chi tiết hiện hành chia các bảng thành tab con; mỗi tab có bộ lọc, tìm kiếm và phân trang riêng, giữ tab qua hash. Dự án và kỳ là phạm vi chung; Xóa lọc chỉ xóa điều kiện của tab hiện tại, giữ phạm vi, đường quay lại và điều kiện các tab khác. Nghiệm thu chất lượng hiển thị lịch sử được phép xem trong một bảng phân trang, kèm trạng thái mới nhất khi có quyền.
- Chi tiết bản chốt không hiện điều hướng cấp phân hệ; nội dung được chia theo nhóm và giữ tab qua URL. Thông tin chung hiển thị kỳ, người chốt, trạng thái công bố và thời điểm truy xuất của từng dự án; các bảng hiển thị mã dự án và tên đầy đủ qua tooltip. Mỗi tab dữ liệu có một bảng bao gồm các dự án trong bản chốt, lọc và phân trang độc lập trước khi hiển thị. Chất lượng và nguồn lực vẫn yêu cầu xem trước bản khách hàng trước khi công bố; bảng chỉ sử dụng nội dung của bản được phép xem. Quay lại sau khi xem trước hoặc công bố vẫn giữ bộ lọc và khôi phục vị trí cuộn danh sách trong cùng thẻ trình duyệt.
