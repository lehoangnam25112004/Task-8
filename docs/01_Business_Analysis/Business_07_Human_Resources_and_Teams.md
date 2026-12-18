# Nghiệp vụ 07 — Nhân sự và đội thi công

## Mục tiêu

Quản lý hồ sơ nhân viên, phòng ban, đội thi công và thành viên của từng đội.

## Phạm vi

- Tạo và cập nhật mã nhân viên, chức danh, số điện thoại, ngày vào làm và trạng thái hoạt động.
- Gắn nhân viên với phòng ban.
- Tạo đội thi công và mô tả đội.
- Thêm nhân viên đang hoạt động vào đội; không tạo thành viên trùng.
- Admin và Project Director quản lý đội; Project Manager quản lý đội thuộc dự án mình phụ trách.

## Quy tắc dữ liệu

- Nhân viên phải liên kết với tài khoản Identity hợp lệ.
- Chỉ nhân viên và tài khoản đang hoạt động được thêm vào đội.
- Không xóa cứng hồ sơ nhân viên; sử dụng trạng thái `IsActive`.
- Mã nhân viên và tên phòng ban được quản lý duy nhất theo cấu hình dữ liệu.

## Màn hình và endpoint

- `/Employees`: danh sách và CRUD hồ sơ nhân viên.
- `/ProjectMembers`: thêm nhân sự đang hoạt động vào dự án.
- `/Teams`: bảng các dự án có đội được phép xem, kèm số đội hoạt động và số nhân viên đang tham gia duy nhất theo dự án. Đội không gắn dự án được gom riêng thành Đội cơ động. Lọc theo dự án, trạng thái đội hoặc từ khóa chỉ áp dụng khi bấm Tìm kiếm; số liệu trong hàng tính trên toàn bộ đội được phép xem của dự án.
- `/Teams/Details`: danh sách đội theo dự án hoặc Đội cơ động, tìm kiếm/phân trang riêng, mở từng đội để xem lịch sử và thêm/gỡ thành viên theo quyền. Khi quay lại giữ bộ lọc danh sách.
- Phạm vi đội hiển thị từ trường mô tả hiện có; chưa có liên kết WBS/công việc riêng cho đội, không thay đổi schema.

## Kiểm thử đã thực hiện

- Build dự án thành công.
- Migration `AddEmployeesAndTeams` đã tồn tại và database đã ở trạng thái up-to-date.
- `/Employees` và `/Teams` trả HTTP 302 khi chưa đăng nhập, đúng với `[Authorize]`.
