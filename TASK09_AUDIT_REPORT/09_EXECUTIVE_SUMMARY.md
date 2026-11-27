# TASK-09 — Báo cáo tổng hợp audit

## Kết luận điều hành

TASK-09 hiện hỗ trợ danh mục thiết bị cơ bản và bàn giao/thu hồi theo Identity user, Project và Task tùy chọn. Mã thiết bị có unique index, thiết bị đang giao được chặn chuyển trạng thái trước khi thu hồi, và assignment được lưu lại sau khi trả.

Tuy vậy, hiện trạng chưa thể hiện mô hình quản lý tài sản và scope đầy đủ: controller cấp cùng quyền toàn cục cho Admin, Project Director, Site Manager; service không kiểm tra actor/scope; Employee/Team chưa là đối tượng nhận trực tiếp; Project Completed/Cancelled chưa bị chặn; nhật ký thi công chỉ lưu tên thiết bị dạng text; chưa có quy trình bảo trì/audit đầy đủ. Ma trận quyền TASK-09 và các quyết định nghiệp vụ còn mở cần được chốt trước khi đề xuất sửa code/schema.

## Ảnh chụp DB chính

Đọc DB SQLite bằng immutable/read-only, không ghi dữ liệu:

- 2 thiết bị, cả 2 đang InUse.
- 2 assignment, cả 2 chưa thu hồi, cùng Project `T05F26-A`, gắn Task #4 và #20.
- Một assignment đang gắn Employee `T07-RETIRED` đã nghỉ việc, trong khi Identity user liên kết vẫn active.
- `integrity_check=ok`, không có FK violation ở snapshot.
- Migration history kết thúc ở `20261125102506_Task08MaterialsCompletion`; thiết bị đã tồn tại từ `InitialSqlite`, không có migration TASK-09 riêng trong lịch sử hiện tại.

## Năm phát hiện quan trọng

1. **Quyền và scope:** class-level role gate chỉ gồm Admin, Project Director, Site Manager và không lọc dữ liệu theo Project.
2. **Project read-only:** service chỉ kiểm tra Project chưa archive; Completed/Cancelled chưa được kiểm tra.
3. **Nhân sự:** chỉ kiểm tra Identity user active, không kiểm tra Employee active/membership; TASK-07 có cảnh báo assignment mở nhưng không tự bàn giao thiết bị.
4. **Tính toàn vẹn vận hành:** không thấy concurrency guard/audit event chung; return luôn trả thiết bị về Available.
5. **Tích hợp:** Task kiểm tra cùng Project, nhưng nhật ký/chi phí/tài liệu/đội không có FK tới Equipment/Assignment.

## Các file báo cáo

1. [01_DOCUMENTATION_REVIEW.md](./01_DOCUMENTATION_REVIEW.md) — nguồn tài liệu và giới hạn rà soát.
2. [02_CODE_AND_DATA_MODEL.md](./02_CODE_AND_DATA_MODEL.md) — code, SQLite schema và snapshot dữ liệu.
3. [03_CROSS_MODULE_INTEGRATION.md](./03_CROSS_MODULE_INTEGRATION.md) — TASK-01..08 và các mô-đun liên quan.
4. [04_BUSINESS_PROCESS_REVIEW.md](./04_BUSINESS_PROCESS_REVIEW.md) — danh mục, giao/thu hồi, bảo trì, nhân sự nghỉ việc.
5. [05_PRELIMINARY_PERMISSION_MATRIX.md](./05_PRELIMINARY_PERMISSION_MATRIX.md) — enforcement hiện có và các lựa chọn cần chốt.
6. [06_RISKS_AND_GAPS.md](./06_RISKS_AND_GAPS.md) — mức độ rủi ro và đề nghị thứ tự xử lý.
7. [07_BUSINESS_QUESTIONS.md](./07_BUSINESS_QUESTIONS.md) — câu hỏi nghiệp vụ, phương án và trade-off.
8. [08_EVIDENCE_AND_TEST_COVERAGE.md](./08_EVIDENCE_AND_TEST_COVERAGE.md) — phương pháp, test source và điểm chưa kiểm thử.

## An toàn và giới hạn

Đợt này **chỉ đọc**: không sửa source, migration hoặc dữ liệu SQLite; không tạo seed hay migration; không chạy build/test. Tài liệu PDF/Office chưa được trích xuất. Kết quả mô tả code và DB tại thời điểm audit, không thay thế kiểm thử runtime hay quyết định phê duyệt nghiệp vụ.
