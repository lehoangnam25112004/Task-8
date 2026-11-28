# 06 — Quyền 8 chức vụ: hiện tại và câu hỏi

## Quyền trong code hiện tại

[ConstructionLogsController](../Controllers/ConstructionLogsController.cs) dòng 14 cho 5 role sau vào `Index/Create/Edit`; không có attribute riêng khác cho từng action. POST có antiforgery, service [ConstructionLogService](../Services/ConstructionLogService.cs) không kiểm role/membership log ở mỗi lần lưu. [EquipmentActorContext](../Services/EquipmentActorContext.cs) nạp trạng thái tài khoản/role DB khi Index và khi cần thiết bị; Create/Edit GET cũng gọi LoadProjectsAsync. Kết quả không chứng minh tất cả đường POST kiểm actor active: khi không có FK thiết bị mới/cũ, SaveAsync không tải actor đó. Controller vẫn dựa claim role, và không thấy bộ lọc scope project nhật ký.

| Role đơn | Xem/tạo/sửa qua controller | Submit/review/confirm/approve/reject/revision/lock/export | Phạm vi hiện tại |
|---|---|---|---|
| Admin | Có | Không có action | Không lọc scope log; thiết bị global trừ trường hợp đa vai trò Client. |
| Project Director | Có | Không có action | Không lọc scope log; thiết bị global trừ Client. |
| Project Manager | Có | Không có action | Không lọc scope log; thiết bị theo project actor. |
| Site Manager | Có | Không có action | Không lọc scope log; thiết bị theo project actor. |
| Supervising Engineer | Có | Không có action | Không lọc scope log; thiết bị theo project actor. |
| Worker | Không | Không có action | Link menu chung vẫn hiển thị. |
| Materials Staff | Không | Không có action | Như trên. |
| Client Representative | Không | Không có action | Như trên. |

Với tài khoản **đa vai trò**, `[Authorize(Roles=...)]` cho phép nếu có ít nhất một trong năm role; Client Representative kèm role khác không bị attribute này loại trừ. Với thiết bị, `EquipmentActorContext` ưu tiên giới hạn theo Client nếu actor có role Client, membership active và tổ chức khớp tên khách hàng. Điều đó **không** lọc chính nhật ký. Không gán quy tắc TASK09 cho TASK10 khi chưa chốt.

`Index` lấy tối đa 100 log toàn query hoặc projectId do client chọn; `Edit GET` lấy theo ID, `LoadProjectsAsync` liệt kê mọi project chưa archive; `SaveAsync` cho sửa text ngay cả ca thiết bị ngoài scope nếu giữ nguyên link. Xem [test thiết bị](../tests/ConstructionProjectManagement.Tests/Task09EquipmentTests.cs) dòng 316–341. Cần xác minh quyền bằng test HTTP cô lập, không khai thác DB thật.

## Đề xuất chưa quyết định

| Role | Trách nhiệm có thể thảo luận, không phải cấp quyền |
|---|---|
| Admin | Quản trị kỹ thuật hay can thiệp nghiệp vụ/cứu hộ có ghi audit? |
| PD | Xem đa dự án, có duyệt cuối hay chỉ giám sát? |
| PM | Phạm vi membership/PM chính, quyền kiểm tra/phê duyệt? |
| SM | Lập và gửi nhật ký, cập nhật thực tế tại hiện trường? |
| SE | Ghi/kiểm phần chuyên môn, xác nhận hay phê duyệt? |
| Worker | Chỉ cung cấp thông tin hay tạo/sửa phần công việc được giao? |
| MS | Xem hoặc cập nhật phần vật tư mà không lộ tồn và không xuất kho? |
| CR | Chỉ xem, xác nhận hay duyệt, điều kiện tổ chức/membership và nhật ký đã gửi? |

Chưa định nghĩa site scope độc lập trong log, cũng chưa ràng buộc Task assignments. Cần ma trận từng thao tác View/Create/Edit/Submit/Review/Confirm/Approve/Reject/Revision/Lock/Export cho 8 role, cá nhân/đa role, trạng thái và scope; xem [Q30–Q32](08_TASK10_BUSINESS_QUESTIONS.md). `TaskAccess` và `MaterialAccess` là tham khảo có ràng buộc khác nhau, không phải mặc định cho log.
