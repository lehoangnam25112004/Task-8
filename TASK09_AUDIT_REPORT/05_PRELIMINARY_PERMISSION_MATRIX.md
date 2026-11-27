# TASK-09 — Ma trận phân quyền sơ bộ (hiện trạng)

> Bảng này ghi nhận authorization đang có trong source, không phải ma trận nghiệp vụ cuối cùng. Không tự suy rộng quyền TASK-05/07 sang TASK-09.

## Enforcement đã quan sát

[EquipmentController](../Controllers/EquipmentController.cs#L14) có một class-level `[Authorize(Roles = "Admin,Project Director,Site Manager")]`. Tất cả action trong controller chịu cùng gate. Không thấy authorization scope theo Project ở controller hoặc trong `EquipmentService`.

| Vai trò | Mở trang danh sách | Tạo/sửa | Bàn giao | Thu hồi | Chuyển bảo trì | Cơ sở |
|---|---:|---:|---:|---:|---:|---|
| Admin | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Class-level gate |
| Project Director | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Class-level gate |
| Site Manager | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Có theo controller | Class-level gate |
| Project Manager | Không được phép bởi gate này | Không | Không | Không | Không | Không có trong role string |
| Supervising Engineer | Không được phép bởi gate này | Không | Không | Không | Không | Không có trong role string |
| Worker | Không được phép bởi gate này | Không | Không | Không | Không | Không có trong role string |
| Materials Staff | Không được phép bởi gate này | Không | Không | Không | Không | Không có trong role string |
| Client Representative | Không được phép bởi gate này | Không | Không | Không | Không | Không có trong role string |

Tên role được đối chiếu với [RoleNames.cs](../Models/RoleNames.cs#L5), nơi định nghĩa tám role. Bảng mô tả enforcement của controller; không khẳng định role có/không có tài khoản phù hợp trong mọi môi trường.

## Điểm hở tầng service / scope

- `EquipmentService` nhận model và ID người giao/thu hồi nhưng không actor role, project scope hoặc authorization decision. Nếu service được gọi từ đường code khác, controller gate không bảo vệ service.
- `Index` trả toàn bộ Equipment và assignment đang mở.
- Form options nạp các Project chưa archive, Task chưa Cancelled, User active trên toàn hệ thống.
- Không có policy xem cơ bản cho Worker, cũng không có “read-only” cho nhóm vai trò khác; controller gate hiện chặn họ hoàn toàn.
- Anti-forgery token trên POST chống request giả mạo trình duyệt nhưng không thay thế role/scope/business authorization.

## Các phương án cần được chủ nghiệp vụ chốt

| Chủ đề | Phương án cần cân nhắc | Hệ quả cần hiểu rõ |
|---|---|---|
| Danh mục toàn cục hay theo dự án | (A) danh mục toàn cục, chỉ assignment scoped; (B) sở hữu theo Project | Ảnh hưởng khả năng tái sử dụng, quyền xem và chuyển giao tài sản |
| PM | (A) quản lý thiết bị trong Project phụ trách; (B) chỉ xem; (C) không có quyền | Cần định nghĩa PM chính, membership và cách tính role đa nhiệm |
| Site Manager / Supervising Engineer | (A) được tạo/ghi trong scope; (B) chỉ tạo yêu cầu; (C) xem hạn chế | Thay đổi luồng bàn giao và trách nhiệm kiểm kê |
| Worker / Materials Staff | (A) xem thông tin cơ bản theo Project; (B) chỉ xem assignment cá nhân; (C) không truy cập | Cần xác định dữ liệu nhạy cảm và UI read-only |
| Client Representative | (A) từ chối; (B) xem một số tài sản/project; (C) chỉ thấy thông tin được công bố | Cần đối chiếu tổ chức và membership hiện hành |
| Admin / Project Director | (A) toàn hệ thống; (B) scope khác nhau; (C) PD theo Project | Hiện controller cấp cùng quyền toàn cục cho hai nhóm |
| Role đa nhiệm | (A) hợp quyền; (B) quyền hẹp nhất; (C) rule chuyên biệt TASK-09 | Tránh suy diễn từ các module khác |

## Kết luận

Enforcement hiện tại là ba role cùng quyền trên toàn controller, không phải ma trận 8 role theo scope. Ma trận mục tiêu, quyền đọc, quyền ghi, phê duyệt và quy tắc role đa nhiệm vẫn chưa được chốt trong tài liệu TASK-09 hiện tìm thấy.
