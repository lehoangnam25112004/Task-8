# Nghiệp vụ 11 — Sự cố, RFI và nghiệm thu

## Mục tiêu

Theo dõi sự cố, yêu cầu làm rõ thông tin và nghiệm thu công việc trong dự án.

## Phạm vi triển khai

- Tạo sự cố gắn với dự án/công việc, mức độ ưu tiên và người xử lý.
- Tạo RFI, ghi nhận câu hỏi và phản hồi.
- Tạo yêu cầu nghiệm thu cho công việc có `RequiresInspection`.
- Ghi nhận kết quả đạt hoặc không đạt, nội dung và phương án khắc phục.
- Lưu lịch sử các lần kiểm tra.
- Công việc đạt nghiệm thu chuyển `Completed`; không đạt chuyển `NeedsRework`.

## Quy tắc dữ liệu

- Dự án phải đang hoạt động; công việc nếu có phải thuộc cùng dự án.
- Không tạo yêu cầu nghiệm thu cho công việc không yêu cầu nghiệm thu.
- Không hoàn thành trực tiếp công việc yêu cầu nghiệm thu; phải qua nghiệm thu đạt.
- Nghiệm thu không đạt bắt buộc thể hiện trạng thái khắc phục.

## Màn hình

- `/Quality`: danh sách sự cố, RFI và yêu cầu nghiệm thu.
  Dùng các nút **Sự cố**, **RFI**, **Nghiệm thu** để chuyển danh sách.
  Từ khóa và dự án được dùng chung; trạng thái và mức độ sự cố, trạng thái RFI,
  kết quả nghiệm thu được lọc riêng theo từng danh sách. Bộ lọc chỉ áp dụng khi bấm
  **Tìm kiếm**; **Xóa lọc** xóa từ khóa, dự án và bộ lọc của danh sách hiện tại.
  Nút **Chi tiết** mở hồ sơ; **Hủy** thoát biểu mẫu không lưu và trở về trang trước
  cùng trạng thái lọc khi mở biểu mẫu từ danh sách.
- Chi tiết hồ sơ có tab thông tin riêng, cùng các tab xử lý, lịch sử, tài liệu
  và đầu việc khắc phục (nếu có). Mỗi danh sách có tìm kiếm,
  lọc và phân trang riêng; bộ lọc chỉ áp dụng khi bấm **Tìm kiếm**. Tab và điều kiện
  lọc được giữ khi tải lại hoặc gửi thao tác trong hồ sơ; có thể chuyển tab bằng
  các phím mũi tên, Home và End. Thông tin hồ sơ hiển thị mỗi trường trên một dòng;
  phân trang tài liệu và đầu việc đặt sau biểu mẫu thêm tương ứng. Lịch sử RFI gồm hai
  tab con cho phiên bản phản hồi và lịch sử, mỗi tab có bộ lọc và phân trang riêng ở
  cuối tab; tab con được lưu bằng URL.
- `/Quality/CreateIncident`: tạo sự cố.
- `/Quality/CreateRfi`: tạo RFI.
- `/Quality/RespondRfi/{id}`: phản hồi RFI.
- `/Quality/CreateInspection`: tạo yêu cầu nghiệm thu.

## Kiểm thử đã thực hiện

- Build thành công.
- Migration `AddQualityAndInspection` đã tạo và áp dụng trên SQL Server Express.
- Quy tắc nghiệm thu và chuyển trạng thái công việc được kiểm tra trong `QualityService`.
