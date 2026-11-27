# TASK-09 — Rủi ro và khoảng trống

Đánh giá ưu tiên theo ảnh hưởng nếu đưa hệ thống vào quy trình vận hành; đây là kết quả audit, không phải xác nhận đã xảy ra khai thác/sai lệch.

| Mức | Rủi ro / khoảng trống | Bằng chứng hiện trạng | Tác động có thể có |
|---|---|---|---|
| Cao | Quyền chỉ ở controller, không có scope service | Controller gate 3 role; service không nhận actor/project scope | Gọi service từ luồng khác có thể bỏ qua gate; user được vào có thể xem toàn bộ dữ liệu |
| Cao | Project đóng vẫn có thể nhận assignment mới | Service chỉ kiểm tra tồn tại và `!IsArchived`; option list cũng chỉ lọc archive | Giao thiết bị vào Project Completed/Cancelled chưa archive |
| Cao | Không kiểm tra Employee active hoặc Project membership | Chỉ xác minh Identity user active; model gắn user thay Employee | Hồ sơ nhân viên nghỉ có thể vẫn nhận hoặc giữ thiết bị |
| Cao | Tình trạng thiết bị và assignment có thể lệch khi ghi đồng thời | Không thấy concurrency token/transaction nghiệp vụ; kiểm tra status rồi SaveChanges | Hai yêu cầu đồng thời có thể cùng vượt qua Available check, tạo nhiều assignment mở |
| Trung bình | Dropdown Task và guard service không hoàn toàn khớp | UI loại Task Cancelled; service chỉ kiểm tra ProjectId | POST trực tiếp có thể gán Task Cancelled nếu cùng Project |
| Trung bình | Danh sách option rộng, Task không lọc theo Project đã chọn | `LoadOptionsAsync` nạp toàn bộ Project/Task/User đủ điều kiện chung | Trải nghiệm lỗi, dữ liệu ngoài scope lộ trong dropdown; service chỉ phát hiện sai Project khi submit |
| Trung bình | User inactive trong tương lai không làm assignment tự kết thúc | Assignment lịch sử giữ Identity user; chưa có quy trình thu hồi/chuyển người nhận | Thiết bị có thể còn gắn với hồ sơ nghỉ việc |
| Trung bình | Return luôn đặt Equipment thành Available | `ReturnAsync` không kiểm tra ghi chú/tình trạng hư hỏng hoặc phiếu bảo trì | Thiết bị hỏng có thể trở lại danh sách sẵn sàng |
| Trung bình | Không có audit event chung cho thay đổi danh mục/trạng thái | Assignment giữ người và thời gian; entity không có lịch sử thay đổi status | Khó biết ai đổi mã, category, active flag, status hoặc vì sao |
| Trung bình | Thiếu lịch sử sử dụng/nhật ký vận hành chuẩn | Nhật ký thi công dùng `EquipmentUsed` dạng text tự do | Không truy vấn tin cậy số giờ, lần sử dụng, chi phí hoặc Task liên quan |
| Thấp/Trung bình | Mô hình trạng thái tài sản còn ít | Chỉ Available/InUse/Maintenance | Không biểu diễn hỏng, mất, chờ kiểm tra, thanh lý, mượn tạm |
| Thấp/Trung bình | Chưa có liên kết hồ sơ/chi phí/bảo dưỡng | Không có DocumentId, ExpenseId hay Maintenance record | Bảo hành, chứng nhận và tổng chi phí khó kiểm soát |

## Bằng chứng dữ liệu

SQLite main DB được đọc immutable/read-only. Có 2 Equipment, cả hai Status=InUse và cả 2 assignment đang mở. Một assignment gắn Employee `T07-RETIRED` (`IsActive=0`) dù Identity user tương ứng vẫn active; đây là dấu hiệu cần quy trình đồng bộ trạng thái, không phải bằng chứng rằng mọi người nghỉ việc đều bị lỗi.

`integrity_check` trả `ok` và FK check không có vi phạm tại thời điểm đọc. Kiểm tra toàn vẹn cấu trúc không chứng minh tính đúng đắn nghiệp vụ hoặc quyền truy cập.

## Thứ tự xử lý đề xuất để thảo luận

1. Chốt quyền và project scope trước khi mở rộng UI.
2. Chốt trạng thái Project được giao/thu hồi và tiêu chí người nhận hợp lệ.
3. Chốt hành vi khi Employee nghỉ việc, Project đóng, hoặc thiết bị hỏng khi trả.
4. Sau đó mới quyết định concurrency guard, audit/history, tài liệu, bảo dưỡng và báo cáo.

Không thay đổi code/database trong đợt audit này.
