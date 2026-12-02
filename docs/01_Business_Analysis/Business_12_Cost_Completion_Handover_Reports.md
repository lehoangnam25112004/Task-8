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

- `/CostSnapshot`: chốt báo cáo chi phí, xem trước và công bố bản tổng cho khách hàng.
  Bản công bố chỉ chứa chi phí `Confirmed` lũy kế đến hết kỳ, dự toán và chênh lệch;
  chi tiết, số ghi nhận chưa xác nhận, phân bổ nội bộ và bảo trì không được công bố.
  Trạng thái là trạng thái lúc chốt, không tái dựng trạng thái cuối kỳ. PD độc lập
  duyệt bản dự kiến; tài khoản có CR bị giới hạn scope khách hàng và không thấy
  chi tiết nội bộ. Khi mất scope hoặc quyền nguồn, toàn bộ bản chốt bị từ chối.
  XLSX/PDF giới hạn lần lượt 50.000/5.000 dòng dữ liệu và 20 MiB mỗi file.
- `/Completion`: tổng hợp chi phí, bàn giao và công việc mở.
- `/Completion/CreateExpense`: ghi nhận chi phí.
- `/Completion/CreateHandover`: lập hồ sơ bàn giao.

## Kiểm thử đã thực hiện

- Build thành công.
- Migration `AddCompletionAndReporting` đã tạo và áp dụng trên SQL Server Express.
- Kiểm tra điều kiện bàn giao/lưu trữ trong `CompletionService`.
