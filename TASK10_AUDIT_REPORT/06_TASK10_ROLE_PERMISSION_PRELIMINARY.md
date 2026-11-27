# TASK-10 — Ma trận quyền sơ bộ

**Đây là mô tả code Quality hiện tại, không phải ma trận nghiệp vụ TASK-10 được phê duyệt.** Một dấu ✓ cho ghi chỉ áp dụng project trong scope và writable. `TaskAccess` lấy danh sách project theo admin, PM chính hoặc membership active; user có Client Representative bị lọc thêm membership active và tổ chức khớp tên client, kể cả đa vai trò ([TaskAccess](../Services/TaskAccess.cs#L28)).

| Chức vụ đơn | Xem Inspection | Xem Incident/RFI | Tạo Incident/RFI/Inspection | Phản hồi RFI / ghi kết quả | Scope hiện tại |
|---|---:|---:|---:|---:|---|
| Admin | ✓ | ✓ | ✓ | ✓ | Mọi project; ghi chỉ khi writable. Đây là quyền code, **không mặc định quyền phê duyệt nghiệp vụ cuối**. |
| Project Director | ✓ | ✓ | ✓ | ✓ | PM chính hoặc member active; không mặc định toàn cục trong TaskAccess. |
| Project Manager | ✓ | ✓ | ✓ | ✓ | PM chính hoặc member active. |
| Site Manager | ✓ | ✓ | ✓ | ✓ | PM chính hoặc member active; chưa thấy site scope riêng. |
| Supervising Engineer | ✓ | ✓ | ✓ | ✓ | PM chính hoặc member active; không yêu cầu là người được giao task trong Quality. |
| Worker | — | — | — | — | Không có `CanViewQuality` khi chỉ có Worker. Quyền xem tracking task ở module khác không suy ra quyền Quality. |
| Materials Staff | — | — | — | — | Không có `CanViewQuality` khi chỉ có Materials Staff. |
| Client Representative | ✓ | — | — | — | Membership active và OrganizationName khớp ClientName, không phân biệt hoa thường sau trim. |

Nguồn: [TaskAccess](../Services/TaskAccess.cs#L10), [QualityController](../Controllers/QualityController.cs#L23), [Index](../Views/Quality/Index.cshtml). Project Completed/Cancelled/archived vẫn có thể nằm trong scope xem, nhưng `WritableProjectIds` loại chúng; truy cập của user không hoạt động bị từ chối.

## Phân biệt hành động

| Hành động | Điều đã có / chưa có |
|---|---|
| View, Create | Như ma trận; list giới hạn 100. Incident/RFI chỉ `CanManageQuality`; client đơn vai trò chỉ inspection. |
| Respond | Nhóm quản lý ghi được RFI chưa Closed; chưa kiểm tra recipient, không phân biệt người tạo và người trả lời. |
| Inspect | Cùng nhóm quản lý ghi kết quả Pending, chưa kiểm tra người yêu cầu khác người kiểm tra. |
| Edit, Submit, Assign, Review, Verify, Approve, Confirm, Close, Reopen | Chưa thấy luồng Quality độc lập cho các hành động này trong [IQualityService](../Services/Interfaces/IQualityService.cs#L6). Trường `AssignedToId` được đặt lúc tạo Incident, không chứng minh luồng phân công lại/điều tra. Task có reopen riêng, không suy ra quyền reopen hồ sơ Quality. |
| Report | Dashboard có số PendingInspection theo project scope; không thấy báo cáo Incident/RFI/Inspection riêng trong Quality. |

## Đa vai trò và quyền theo đối tượng

- Code dùng hợp quyền `Any`: user có Client Representative **và** một role quản lý vẫn có `CanManageQuality`; nhưng tập project vẫn bị thu hẹp theo client ([TaskAccess](../Services/TaskAccess.cs#L25)). Nếu project writable, user đa vai trò có thể ghi trong scope đó. Đây là hiện trạng; không lấy quy tắc đa vai trò của TASK-09 áp đặt sang Quality.
- Quyền ở đây là role + project, không xác định riêng người tạo, báo cáo, xử lý, điều tra, kiểm tra, phản hồi, xác nhận, phê duyệt cuối. Chưa có entity Site/assignment scope tương ứng trong Quality được khảo sát.
- Cần quyết định mỗi hành động và mỗi loại dữ liệu cho đủ tám role, site/project/object scope, phân tách trách nhiệm, CR tham gia nghiệm thu, tài khoản đa role và dự án chỉ đọc. Xem [08.L](08_TASK10_BUSINESS_QUESTIONS.md); không tự cấp quyền mới.
