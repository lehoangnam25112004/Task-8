# 05 — Phân tích nghiệp vụ và quy trình

Đây là khảo sát lựa chọn, **không** mặc định mọi nhóm phải được triển khai. Bằng chứng hiện trạng: [model](../Models/ConstructionLog.cs), [form](../Views/ConstructionLogs/_Form.cshtml), [service](../Services/ConstructionLogService.cs), [controller](../Controllers/ConstructionLogsController.cs).

| Nhóm | Hiện có | Khoảng trống/câu hỏi |
|---|---|---|
| A chung | Project, ngày, người lập, CreatedAt, Weather text | Không mã nghiệp vụ/ca/site/điều kiện/trạng thái. Có thể nhiều log/ngày; cần chốt định danh và trùng. |
| B hoạt động | Một đoạn WorkPerformed tự do | Không danh sách activity, Task/WBS/vị trí/giờ/khối lượng/kết quả có cấu trúc; ngày không chứng minh trạng thái Task. |
| C nhân lực | Workforce text | Không đếm được người, đội, vắng mặt/thiếu hụt hay theo việc; không coi đây là chấm công. |
| D thiết bị | EquipmentUsed text + 0/1 EquipmentId từng bàn giao project | Không nhiều thiết bị cấu trúc, giờ hoạt động/dừng/lý do, và không kiểm thời gian giao theo ngày. |
| E vật tư | MaterialsUsed text | Không lượng, đơn vị, nguồn giao dịch hay thiếu/chất lượng; không tự trừ kho. |
| F tiến độ | Mô tả việc và Issues | Không số kế hoạch/thực hiện, chênh lệch hay tự đồng bộ; TASK06 đã có tiến độ Task. |
| G sự cố/an toàn | Issues text | Chưa liên kết Incident/RFI hay trách nhiệm, không đồng nghĩa hệ thống quản lý tai nạn/an toàn đầy đủ. |
| H kiểm tra/nghiệm thu | Không trường structured | Inspection là quy trình riêng ([QualityService](../Services/QualityService.cs)); không suy diễn nhật ký là biên bản. |
| I minh chứng | Một file JPG/PNG ≤10 MB, lưu ngoài webroot | Chưa có danh sách, gallery, xem/tải lại trong controller/view log; chưa có metadata ngày chụp/người tải lên riêng. |
| J luồng xác nhận | Tạo và sửa trực tiếp | Không draft/submit/review/revision/confirm/approve/reject/lock hay audit sửa. Vai trò người lập, kiểm tra, duyệt chưa phân tách. |
| K tra cứu | Lọc project, 100 dòng đầu theo ngày giảm dần | Không thấy lọc theo ngày/site/người/trạng thái/task/đội, phân trang, export log hoặc dashboard log. |

## Luồng hiện tại

Role được controller chấp nhận → chọn một dự án chưa archive → nhập ngày/nội dung/ảnh tùy chọn → service kiểm project và liên kết thiết bị nếu có → lưu trực tiếp → Index. Khi sửa, có thể ghi đè nội dung và thay project; không có bước gửi/duyệt hay lịch sử sửa. Không có kiểm trùng ngày/ca, ngày quá khứ hay tương lai trong service. Các điều trên mô tả code, không phải quy tắc nên áp dụng.

## Luồng cần thảo luận

Có thể cân nhắc lập nháp → gửi → kiểm tra/đòi sửa → xác nhận hoặc phê duyệt → khóa; chỉ triển khai trạng thái cần thiết sau khi chốt [Q26–Q32](08_TASK10_BUSINESS_QUESTIONS.md). Xử lý sai sau phê duyệt có thể là phụ lục/phiên bản hoặc mở lại có lý do; không tự chọn. Lưu lịch sử đầy đủ, concurrency, dự án đóng, nhật ký trùng và bổ sung ngày cũ cần quyết định riêng.

Tình huống cần test sau khi chốt: hai ca cùng ngày; hai người tạo cùng lúc; nhật ký bổ sung; task không trong WBS; lượng vượt kế hoạch; tài nguyên ngoài danh mục/cùng project nhưng không giao đúng ngày; nhân sự nghỉ; thời tiết xấu, tai nạn và đình trệ; ảnh thiếu; sửa sau duyệt; hai người ghi đè; project đóng/lưu trữ. Không suy diễn hiện hệ thống xử lý các tình huống đó.
