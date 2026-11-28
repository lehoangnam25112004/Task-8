# 08 — Trách nhiệm và quyền sơ bộ 8 chức vụ

## Tách hiện trạng và đề xuất

**Chưa có ma trận TASK-12 cuối cùng.** Mọi ma trận đề xuất dưới đây là **NEED BUSINESS CONFIRMATION**, không được dùng làm quyền đã triển khai hoặc tự chốt.

Hiện tại [CompletionController](../Controllers/CompletionController.cs), dòng 14 cho Admin/PD/PM vào các action; các vai trò khác bị role attribute chặn. Create expense/handover có cùng role coarse; Edit/Submit/Review/Receive/Approve/Reject/Export chưa có action riêng. Confirm và Archive thiếu actor/scope ở service.

[DashboardController](../Controllers/DashboardController.cs), dòng 9–28 dùng authenticated + active TaskAccess. Cost total hiển thị không có financial permission tại [DashboardView](../Views/Dashboard/Index.cshtml), dòng 47. Quyền vào Completion và quyền thấy cost trên Dashboard **không đồng nhất**.

[Documents export](../Controllers/DocumentsController.cs), dòng 483–486, 825–828 cho Admin/PD/PM/SM/SE và scope service; quyền đó không tự áp sang report chi phí/bàn giao.

## Scope hiện có có thể tái sử dụng

[TaskAccess](../Services/TaskAccess.cs), dòng 31–58:

- User active và role hợp lệ.
- Admin không CR: global.
- Các role không Admin: ProjectManagerId hoặc ProjectMember active.
- Có CR, kể cả Admin+CR: member active **và** OrganizationName khớp ClientName, không tự global.
- [IsWritable](../Services/TaskAccess.cs), dòng 103–105 khóa ghi Completed/Cancelled/archived.

PD không mặc định global theo quy tắc Quality hiện hành ở [TASK11 matrix](../../task_11_8_role_permission_matrix.md), dòng 5–12. Quyền công trường/task còn cần mapping/phân công rõ. Scope project không có nghĩa được xem mọi trường cost/internal Quality/document.

Multi-role: có thể hợp quyền chức năng **trong scope bị thu hẹp**, nhưng cost field, SoD và quyền nhận khách hàng phải quyết định riêng. Không áp chính sách CR chỉ đọc nhật ký thành luật mọi module.

## Quy ước ma trận đề xuất

**ĐX**: đề xuất có trong scope, chưa duyệt. **ĐK**: chỉ theo nhiệm vụ/loại/phân công/trạng thái, cần chốt. **—**: đề xuất không cấp mặc định. **NL**: ngoại lệ Admin có lý do/audit, không quyền sửa nghiệp vụ tự do.

Không dấu nào trong ba bảng sau khẳng định quyền hiện hành. Submit/Review/Confirm/Approve chỉ có ý nghĩa nếu workflow được chọn.

## Cost — sơ bộ

| Vai trò | View | Create | Edit | Submit | Review | Confirm | Export |
|---|---|---|---|---|---|---|---|
| Admin | NL | NL | NL | NL | NL | NL | NL |
| PD | ĐX | ĐK | ĐK | ĐK | ĐX | ĐX | ĐX |
| PM | ĐX | ĐX | ĐK | ĐX | ĐX | ĐK | ĐX |
| SM | ĐK | ĐK | ĐK | ĐK | ĐK | — | ĐK |
| SE | ĐK | ĐK | ĐK | ĐK | ĐK | — | ĐK |
| MS | ĐK vật tư | ĐK nguồn vật tư | ĐK bản nháp | ĐK | — | — | ĐK vật tư |
| Worker | — | — | — | — | — | — | — |
| CR | ĐK báo cáo công bố | — | — | — | — | — | ĐK công bố |

Gợi ý phân tách người ghi với người xác nhận; PM/PD không tự confirm bản mình tạo nếu chọn SoD. Worker/MS có thể xem quantity report được giao mà không xem giá trị tiền. CR có quyền xem cost chi tiết hay chỉ tổng công bố là quyết định riêng, không suy từ khách hàng.

## Handover — sơ bộ

| Vai trò | View | Create | Edit | Submit | Review | Receive | Confirm | Approve | Reject | Archive dự án |
|---|---|---|---|---|---|---|---|---|---|---|
| Admin | NL | NL | NL | NL | NL | — | NL | NL | NL | NL |
| PD | ĐX | ĐK | ĐK | ĐK | ĐX | ĐK nội bộ | ĐX | ĐX | ĐX | ĐX |
| PM | ĐX | ĐX | ĐK | ĐX | ĐX | ĐK nội bộ | ĐK | ĐK | ĐX | ĐK |
| SM | ĐX | ĐK | ĐK | ĐK | ĐK hiện trường | ĐK nội bộ | ĐK nội bộ | — | ĐK | — |
| SE | ĐX | ĐK | ĐK | ĐK | ĐK kỹ thuật | ĐK | ĐK kỹ thuật | — | ĐK | — |
| MS | ĐK vật tư | — | — | — | ĐK vật tư | ĐK qua TASK-08 | — | — | — | — |
| Worker | ĐK được giao | — | — | — | — | ĐK nội bộ | — | — | — | — |
| CR | ĐK khách hàng | — | — | — | ĐK hồ sơ | ĐK được phân công | ĐK phía khách hàng | ĐK nếu được chốt | ĐK phía khách hàng | — |

Bên nhận không được giả định từ tên text. Nhận thiết bị/vật tư phải giữ luồng TASK-09/08. Approval cuối khác xác nhận kỹ thuật/nhận khách hàng. Archive ở bảng là archive project, không “archive bản nháp hồ sơ”; luôn giữ guard.

## Reporting — sơ bộ

| Vai trò | View | Generate | Export | Filter | Review | Approve nếu có |
|---|---|---|---|---|---|---|
| Admin | NL | NL | NL | Trong scope | NL | NL |
| PD | ĐX quản lý | ĐX | ĐX | Trong scope | ĐX | ĐX |
| PM | ĐX dự án | ĐX | ĐX | Trong scope | ĐX | ĐK |
| SM | ĐK hiện trường | ĐK | ĐK | Trong scope | ĐK | — |
| SE | ĐK kỹ thuật/Quality | ĐK | ĐK | Trong scope | ĐK | — |
| MS | ĐK vật tư | ĐK vật tư | ĐK vật tư | Trong scope | — | — |
| Worker | ĐK task được giao | ĐK cá nhân nếu cần | — | Task được giao | — | — |
| CR | ĐK tập công bố | ĐK tập công bố | ĐK tập công bố | Project khách hàng | ĐK phía khách hàng | ĐK nếu được chốt |

Generate live không mặc định lưu snapshot/phát hành. Filter không mở rộng scope. Export phải cùng record/field policy với view và không lộ attachment/internal note/nhân sự/giá nhạy cảm.

## Câu hỏi phải chốt và kiểm chứng sau này

Nhóm 18 và 21 trong [10](10_TASK12_BUSINESS_QUESTIONS.md) chốt trách nhiệm, Admin ngoại lệ, multi-role, CR confirm, cost visibility và kiểm quyền URL/download. Nhóm 4/9 chốt SoD theo state.

Test tương lai phải có 8 role, inactive/membership revoked/role changed khi cookie cũ còn, project ngoài scope, Admin+CR organization mismatch, maker self-confirm, receiver chưa phân công, project closed, filter/export URL trực tiếp. Không chỉ kiểm nút ẩn; audit chưa chạy các ca này.
