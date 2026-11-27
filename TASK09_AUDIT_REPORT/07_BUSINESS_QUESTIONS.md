# TASK-09 — Câu hỏi nghiệp vụ cần chốt

Các câu hỏi sau để hoàn tất đặc tả TASK-09. Mỗi mục nêu phương án và đánh đổi; chưa có lựa chọn nào được mặc định là quyết định của người dùng.

## 1. Sở hữu và phạm vi danh mục

**Thiết bị là tài sản toàn hệ thống hay thuộc một Project/đơn vị cụ thể?**

- **A — Toàn hệ thống:** có thể giao luân phiên; cần role kiểm soát kho trung tâm và scope assignment.
- **B — Thuộc Project:** quyền và báo cáo rõ hơn; chuyển Project cần workflow.
- **C — Có cả hai loại:** linh hoạt hơn nhưng schema/quy tắc quyền phức tạp hơn.

## 2. Ma trận role 8 chức vụ

**Ai được xem toàn bộ danh mục, xem assignment cá nhân, tạo/sửa, giao, thu hồi, bảo trì, phê duyệt?**

Các role hiện có: Admin, Project Director, Project Manager, Site Manager, Supervising Engineer, Worker, Materials Staff, Client Representative. Controller hiện chỉ cho Admin, Project Director, Site Manager và áp dụng quyền toàn cục đồng nhất. Có cần Worker chỉ xem thiết bị được giao cho mình; Materials Staff xem tồn/điều phối; Client Representative bị từ chối tuyệt đối không?

## 3. Scope theo Project và role đa nhiệm

Project Manager được scope theo Project chính, membership active hay cả hai? Site Manager/Supervising Engineer có cần được phân công? Khi một account có nhiều role, quyền là hợp quyền hay áp dụng hạn chế nhất? Nếu có Client Representative đồng thời role khác, có điều kiện tổ chức/membership bắt buộc không?

## 4. Project đóng, archive, hủy

Có được tạo assignment mới cho Project Completed/Cancelled không? Có được return, xem hoặc sửa assignment cũ? Archive có nghĩa là chặn mọi thao tác hay chỉ ẩn mặc định? Hiện code chỉ chặn Project archive khi bàn giao; option list vẫn có thể chứa Project đóng chưa archive.

## 5. Đối tượng nhận và nghỉ việc

Người nhận phải là Identity user active, Employee active, thành viên Project, thành viên Team hay một tổ hợp? Khi Employee nghỉ việc:

- **A — Chỉ cảnh báo và chặn hoàn tất nghỉ việc** cho tới khi giao trả/chuyển thiết bị.
- **B — Cho nghỉ việc, tạo task/queue bàn giao bắt buộc**.
- **C — Chỉ cảnh báo, cho phép tiếp tục** (hành vi gần với hiện trạng).

Ai xác nhận thiết bị đã được chuyển cho người mới? Assignment lịch sử có giữ người nhận cũ hay cập nhật lại cùng dòng?

## 6. Quy trình giao và thu hồi

Có cần người giao và người nhận cùng xác nhận? Có cần Project Manager phê duyệt trước giao? Khi trả, cần ghi trạng thái vật lý, phụ kiện, ảnh, vị trí, giờ vận hành hoặc chữ ký? Có cho giao một thiết bị cho nhiều người/Project cùng lúc trong tình huống thiết bị dùng chung?

## 7. Bảo trì và trạng thái tài sản

`Maintenance` chỉ là cờ thủ công hay cần phiếu bảo trì, lịch định kỳ, thời gian downtime, đơn vị sửa, chi phí, kết quả nghiệm thu? Có cần trạng thái hỏng/mất/chờ kiểm định/thanh lý? Trả thiết bị đang hỏng có được tự chuyển Available hay cần chuyển Maintenance?

## 8. Task/WBS và nhật ký

Task Cancelled/Completed có thể nhận thiết bị không? Giao thiết bị cho WBS thay vì Task có cần không? `ConstructionLog.EquipmentUsed` có cần chuyển sang quan hệ Equipment chuẩn hay tiếp tục là nội dung ghi chép tự do? Có cần bắt buộc Task thuộc Project đang mở?

## 9. Hồ sơ và chi phí

Hồ sơ mua, bảo hành, kiểm định và biên bản bàn giao gắn với Equipment hay Assignment? Chi phí sửa chữa/thuê/mua có phải nối ProjectExpense/Contract hay chỉ lưu mô tả hiện tại?

## 10. Lịch sử, truy cập và lưu giữ

Có cần audit log cho mọi thay đổi danh mục/trạng thái? Bao lâu giữ hồ sơ sau thanh lý? Có cần xuất báo cáo theo Project, người nhận, thời gian sử dụng, tình trạng và chi phí? Dữ liệu nào Worker/Client không được xem?

## Đề nghị chốt theo thứ tự

Trước tiên chốt mục 1–5 (scope và quyền cùng nghiệp vụ bàn giao). Sau đó mới chốt workflow, thông tin cần lưu, audit và báo cáo. Không cần quyết định schema/migration trước khi các câu trả lời này thống nhất.
