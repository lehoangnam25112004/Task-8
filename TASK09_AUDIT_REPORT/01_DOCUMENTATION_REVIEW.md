# TASK-09 — Rà soát tài liệu

## Mục đích và giới hạn

Đây là kiểm kê tài liệu phục vụ audit hiện trạng TASK-09 — Quản lý thiết bị thi công. Nội dung được đối chiếu với source code và schema SQLite hiện tại; tài liệu mô tả yêu cầu không được coi là bằng chứng rằng yêu cầu đã triển khai.

## Tài liệu liên quan đã nhận diện

### Trực tiếp

| Tài liệu | Vai trò trong audit |
|---|---|
| [Business_09_Equipment.md](../docs/01_Business_Analysis/Business_09_Equipment.md) | Định nghĩa phạm vi danh mục, tình trạng, bàn giao, thu hồi và quy tắc dữ liệu. Tài liệu mô tả `/Equipment`, `/Equipment/Create`, `/Equipment/Edit/{id}`, `/Equipment/Assign`; phần kiểm thử ghi migration SQL Server Express. |
| [TASK08_DOCUMENTATION_AND_CODE_AUDIT.md](../docs/TASK-08/TASK08_DOCUMENTATION_AND_CODE_AUDIT.md) | Bối cảnh vai trò, scope dự án và ranh giới giữa vật tư tiêu hao với thiết bị. |
| [TASK07_CURRENT_STATE_AUDIT.md](../docs/TASK07/TASK07_CURRENT_STATE_AUDIT.md) | Bằng chứng về cảnh báo bàn giao khi nhân viên nghỉ việc và khoảng trống xử lý thiết bị đang giao. |
| [TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md) | Ma trận vai trò/scope và các quyết định TASK-05 cần tránh suy rộng sang thiết bị. |
| [TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md](../docs/TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md) | Sơ đồ quan hệ giữa Task, Project và `EquipmentAssignment`; các câu hỏi scope còn tồn tại ở tầng liên quan. |

### Gián tiếp

- [Business_02_Project_Management.md](../docs/01_Business_Analysis/Business_02_Project_Management.md): vòng đời và phạm vi dự án.
- [Business_07_Human_Resources_and_Teams.md](../docs/01_Business_Analysis/Business_07_Human_Resources_and_Teams.md): nhân viên/đội và bàn giao khi nghỉ việc.
- [Business_08_Materials.md](../docs/01_Business_Analysis/Business_08_Materials.md): phân biệt vật tư với tài sản thiết bị.
- [Business_10_Construction_Logs.md](../docs/01_Business_Analysis/Business_10_Construction_Logs.md): nhật ký thi công có trường thiết bị dạng văn bản.
- [Data_Dictionary.md](../docs/03_Database/Data_Dictionary.md), [Database_Design.md](../docs/03_Database/Database_Design.md): đối chiếu cấu trúc dữ liệu và quan hệ.

## Kết quả kiểm kê

Trong lần quét workspace, loại trừ `.git`, `bin`, `obj`, `node_modules`, `.vs`, đếm được **487 file**: 54 Markdown, 2 TXT, 5 PDF, 1 DOCX, 1 XLSX, cùng các file mã nguồn/tài nguyên khác. Tìm kiếm từ khóa thiết bị trên mã nguồn và sơ đồ trả về **54 ứng viên**: 42 `.cs`, 8 `.cshtml`, 4 `.mmd`. Đây là số ứng viên theo từ khóa, không đồng nghĩa mọi file đều là tài liệu TASK-09 trực tiếp.

Nội dung Markdown/TXT được rà tìm; nội dung PDF/Office chưa trích xuất được bằng công cụ hiện có nên được đánh dấu **chưa xác minh nội dung**, không suy diễn từ tên file.

## Điểm cần lưu ý khi đọc đặc tả

`Business_09_Equipment.md` mô tả các quy tắc cốt lõi: mã thiết bị duy nhất; chỉ thiết bị hoạt động và sẵn sàng mới được giao; người nhận phải là Identity user đang hoạt động; không chuyển thiết bị đang sử dụng sang trạng thái khác trước khi thu hồi; giữ lịch sử bàn giao sau thu hồi. Source hiện tại có các quy tắc này ở mức một phần; chi tiết đối chiếu nằm trong [02_CODE_AND_DATA_MODEL.md](./02_CODE_AND_DATA_MODEL.md) và [06_RISKS_AND_GAPS.md](./06_RISKS_AND_GAPS.md).

Tài liệu nghiệp vụ ghi migration `AddEquipmentManagement` áp dụng trên SQL Server Express. DB chính được kiểm tra trong audit là SQLite; schema SQLite có bảng thiết bị từ migration `InitialSqlite`. Hai bằng chứng không được đánh đồng.

## Kết luận

Đã xác định được nguồn nghiệp vụ chính và các tài liệu tích hợp liên quan. Chưa xác nhận được nội dung tài liệu PDF/Office; ma trận quyền TASK-09 cuối cùng cũng chưa được tài liệu hiện có chốt đầy đủ.
