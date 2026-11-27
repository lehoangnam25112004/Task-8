# TASK-09 — Rà soát quy trình nghiệp vụ

## 1. Quản lý danh mục

**Hiện trạng:** `SaveAsync` chuẩn hóa khoảng trắng đầu/cuối của mã, kiểm tra mã trùng và tạo/cập nhật thiết bị. Model gồm mã, tên, nhóm tự do, trạng thái, ghi chú, `IsActive`.

**Đối chiếu đặc tả:** mã duy nhất được hỗ trợ; chưa có nhóm danh mục chuẩn, serial/model, nhà cung cấp, ngày mua/nhận, vị trí, hồ sơ, trạng thái thanh lý/hỏng/mất hoặc nhật ký sửa chữa.

## 2. Bàn giao

**Hiện trạng:** form chọn thiết bị, Project, Task tùy chọn và Identity user nhận. Service chỉ cho thiết bị active + Available, user active, Project chưa archive; Task được chấp nhận nếu cùng Project. Khi lưu: thiết bị thành `InUse`, assignment mới giữ người giao và thời gian mặc định UTC.

**Giới hạn:** không kiểm tra membership, Project Completed/Cancelled, Employee active, Team membership, vai trò người thao tác, tồn tại assignment đang mở khác của cùng thiết bị bằng concurrency guard, hoặc xác nhận bàn giao hai phía. Ghi chú không thay thế biên bản có chữ ký/attachment.

## 3. Thu hồi

**Hiện trạng:** POST `Return` gọi service, ghi `ReturnedAt`/`ReturnedById`, đặt Equipment thành Available; dòng assignment vẫn được lưu. Giao diện danh sách chỉ hiện assignment chưa thu hồi.

**Giới hạn:** không thu hồi theo người/Project, không ghi tình trạng lúc trả, hư hỏng/phụ kiện/đồng hồ vận hành, vị trí, xác nhận người nhận, chi phí sửa chữa hay chứng từ. Không thấy audit log chuyên biệt ngoài các trường người-thời điểm trên assignment.

## 4. Bảo trì và vòng đời

**Hiện trạng:** enum có `Maintenance`; UI có thao tác chuyển sang bảo trì từ danh sách khi Equipment Available. Trạng thái InUse phải được thu hồi trước khi đổi.

**Giới hạn:** không có lệnh bảo trì, người phụ trách, thời hạn/lịch, nhà cung cấp, kết quả, chi phí, downtime hoặc trạng thái ngừng sử dụng/thanh lý. Form Edit dùng enum trạng thái, nhưng service-level API không có actor/scope.

## 5. Danh sách và tra cứu

`/Equipment` hiển thị toàn bộ danh mục và assignment mở, không có bộ lọc Project, tình trạng, người nhận, thời gian, tìm kiếm nâng cao, báo cáo sử dụng hoặc lịch sử assignment đã thu hồi. Controller cho cùng một gate role xem toàn bộ danh mục toàn hệ thống.

## 6. Tình huống nhân sự nghỉ việc

TASK-07 đếm assignment còn mở để cảnh báo bàn giao, nhưng không tự trả thiết bị hoặc yêu cầu chọn người nhận tiếp theo. DB snapshot có một user Identity active nhưng hồ sơ Employee đã nghỉ và assignment vẫn đang mở. Cần nghiệp vụ xác nhận liệu chỉ cảnh báo là đủ, hay cần chặn nghỉ việc cho tới khi bàn giao được xử lý.

## 7. Điều kiện dự án đóng

Danh sách Project loại `IsArchived`, nhưng không loại Project `Completed`/`Cancelled`; service cũng chỉ kiểm tra archive. Vì vậy dữ liệu hiện tại cho phép lựa chọn một số Project đóng chưa archive và không có guard nghiệp vụ độc lập để chặn giao mới vào Project đó.

## Quy trình hiện triển khai (tóm tắt)

```text
Tạo/sửa danh mục → chọn thiết bị Available + active
→ chọn Project chưa archive + User active + Task tùy chọn
→ service xác minh Task cùng Project → đổi Equipment thành InUse
→ tạo assignment → thu hồi → đánh dấu ReturnedAt/ReturnedBy
→ đổi Equipment thành Available
```

Không thấy quy trình phê duyệt, điều chuyển, kiểm kê, kiểm tra/hiệu chuẩn hoặc quản lý tài sản theo chủ sở hữu. Đây là mô tả hiện trạng, không phải quyết định rằng các chức năng đó bắt buộc phải được triển khai.
