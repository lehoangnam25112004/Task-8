# TASK-10 — Danh mục tài liệu khảo sát

## Phương pháp và giới hạn

- Phạm vi gốc: `D:\Task 3\Task-2-main`. Quét **nội dung** 79 tài liệu: 61 `.md`, 18 `.mmd`; không phát hiện `.txt`, `.pdf`, `.doc`, `.docx`, `.xls`, `.xlsx`, `.csv` trong phạm vi quét. Đọc sâu chọn lọc các bằng chứng được trích dẫn; quét từ khóa không đồng nghĩa đã thẩm định đầy đủ từng câu trong 79 tài liệu.
- Loại trừ `.git`, `bin`, `obj`, `backups`, `App_Data`, `node_modules`, `TestResults`, `wwwroot/lib` và thư mục báo cáo mới. Đây là giới hạn phạm vi, không khẳng định các thư mục đó không chứa tài liệu. Không đọc dữ liệu nghiệp vụ.
- Bộ từ khóa Anh/Việt gồm Incident, RFI, inspection, acceptance, tai nạn, không phù hợp, khắc phục, bàn giao, blocker và các biến thể liên quan. **52 tài liệu khớp**. Phân loại có thể lặp lại theo từ khóa: trực tiếp nếu chứa `incident|rfi|inspection|acceptance|sự cố|nghiệm thu|yêu cầu làm rõ`, còn lại là gián tiếp. Phân loại này đo sự nhắc đến, không phải kết luận rằng toàn bộ tài liệu là đặc tả TASK-10. Một từ như “inspection” của thiết bị có thể là dương tính giả; tài liệu không khớp vẫn có thể chứa thông tin liên quan bằng từ khác.
- Ngoài repo có 32 Markdown tại `D:\Task 3` đã quét nội dung, 28 có từ khóa; không tính vào 79. Đặc biệt, bộ 5 tài liệu TASK-09 do người dùng cung cấp nằm ngoài repo. Các đặc tả TASK-03..08 ngoài repo là tham khảo tích hợp, không mặc định là quyết định TASK-10.
- `Migrations.SqlServer` và các báo cáo cũ có thể phản ánh hệ thống/môi trường lịch sử; không đồng nhất chúng với SQLite hiện tại. Việc khẳng định một quy tắc TASK-10 mới cần xác nhận người dùng.

## Tài liệu nhắc trực tiếp — 38 file

| Nhóm và đường dẫn | Nội dung, giá trị đối chiếu |
|---|---|
| [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md) | Tạo Incident/RFI, inspection công việc, Failed cần khắc phục; Passed → Completed, Failed → NeedsRework. Đây là mô tả hiện có, không phải bộ đặc tả TASK-10 hoàn chỉnh. |
| [Business 05](../docs/01_Business_Analysis/Business_05_Task_Management.md), [Business 06](../docs/01_Business_Analysis/Business_06_Schedule_and_Progress.md) | Bất biến hoàn thành task cần nghiệm thu, lịch sử tiến độ; bảo toàn khi thay đổi. |
| [Business 02](../docs/01_Business_Analysis/Business_02_Project_Management.md), [TASK02 gap](../TASK_02_DATABASE_GAP_ANALYSIS.md), [TASK02 deep audit](../TASK_02_DEEP_AUDIT.md), [TASK02 phase 1](../TASK_02_PHASE_1_REPORT.md), [TASK02 test report](../TASK02_Independent_TestReport.md) | Project, membership, quản lý/lưu trữ và ràng buộc tích hợp; các báo cáo là bằng chứng lịch sử. |
| [TASK03 dependency audit](../TASK03_CODEBASE_DEPENDENCY_AUDIT.md), [TASK03 business](../docs/TASK03_Business_Description.md) | Hợp đồng/tài liệu và khả năng tham chiếu tài liệu kỹ thuật. |
| [TASK04 WBS audit](../docs/TASK04/TASK04_WBS_CODEBASE_AUDIT_REPORT.md), [TASK05 đạt/chưa đạt](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md), [TASK05 source audit](../docs/TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md), [TASK06 audit](../docs/TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md) | WBS, task, lifecycle, tiến độ/inspection và các điểm cần bảo toàn. |
| [TASK07 audit](../docs/TASK07/TASK07_CURRENT_STATE_AUDIT.md), [TASK08 audit](../docs/TASK-08/TASK08_DOCUMENTATION_AND_CODE_AUDIT.md) | Nhân sự, phạm vi dự án và vật tư; không suy ra quyền TASK-10 từ các module này. |
| [TASK09 liên kết](../TASK09_AUDIT_REPORT/03_CROSS_MODULE_INTEGRATION.md), [TASK09 câu hỏi](../TASK09_AUDIT_REPORT/07_BUSINESS_QUESTIONS.md), [TASK09 kiểm thử](../TASK09_AUDIT_REPORT/08_EVIDENCE_AND_TEST_COVERAGE.md) | Liên kết thiết bị/nhật ký và các câu hỏi; kết luận audit hoặc kết quả test lịch sử cần được đối chiếu code hiện tại. |
| [System Design](../docs/02_System_Design/System_Design.md), [Data Dictionary](../docs/03_Database/Data_Dictionary.md), [Project Structure](../PROJECT_STRUCTURE.md), [README](../README.md), [Function Inventory](../TASK_FUNCTION_INVENTORY.md) | Kiến trúc, từ điển và chỉ mục chức năng; có thể không đồng bộ code. |
| [Test Cases](../docs/04_Testing/Test_Cases.md), [Test Plan](../docs/04_Testing/Test_Plan.md), [Integration Test Matrix](../docs/07_Testing/Integration_Test_Matrix.md) | Kiểm thử dự kiến/đã báo cáo; không là kết quả chạy mới trong audit này. |
| [Implementation Progress](../docs/05_Project_Management/Implementation_Progress.md), [Initial Plan](../docs/05_Project_Management/Initial_Project_Plan.md) | Bối cảnh và tiến độ lịch sử. |
| [ERD](../docs/06_Diagrams/04_Database_ERD.mmd), [Use Cases](../docs/06_Diagrams/05_Use_Case_Diagram.mmd), [Class Diagram](../docs/06_Diagrams/06_Class_Diagram.mmd), [Task Execution](../docs/06_Diagrams/08_Process_02_Task_Execution.mmd), [Progress Tracking](../docs/06_Diagrams/10_Process_04_Progress_Tracking.mmd), [Inspection](../docs/06_Diagrams/11_Process_05_Inspection_Acceptance.mmd), [Handover](../docs/06_Diagrams/12_Process_06_Project_Handover.mmd), [Inspection Sequence](../docs/06_Diagrams/17_Sequence_Inspection.mmd), [Diagram README](../docs/06_Diagrams/README_Diagrams.md) | Sơ đồ quan hệ, luồng và danh mục; là mô hình tham khảo, không chứng minh trạng thái DB hay test hiện tại. |

## Tài liệu khớp từ khóa gián tiếp — 14 file

- [TASK02 business](../TASK_02_BUSINESS_RULES.md).
- TASK09 audit: [01](../TASK09_AUDIT_REPORT/01_DOCUMENTATION_REVIEW.md), [02](../TASK09_AUDIT_REPORT/02_CODE_AND_DATA_MODEL.md), [04](../TASK09_AUDIT_REPORT/04_BUSINESS_PROCESS_REVIEW.md), [05](../TASK09_AUDIT_REPORT/05_PRELIMINARY_PERMISSION_MATRIX.md), [09](../TASK09_AUDIT_REPORT/09_EXECUTIVE_SUMMARY.md): dữ liệu, lifecycle, scope và bàn giao thiết bị.
- [Business 09](../docs/01_Business_Analysis/Business_09_Equipment.md), [Business 12](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md), [Database Design](../docs/03_Database/Database_Design.md): thiết bị, hoàn thành/bàn giao, thiết kế DB.
- [Material Process](../docs/06_Diagrams/09_Process_03_Material_Management.mmd), [Material Sequence](../docs/06_Diagrams/15_Sequence_Material_Issue.mmd), [Handover Sequence](../docs/06_Diagrams/18_Sequence_Handover.mmd): luồng nguồn cho các liên kết tiềm năng.
- [TASK03 contract UI](../docs/TASK03/TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md), [TASK03 verification](../docs/TASK03/TASK03_TEST_AND_VERIFICATION_REPORT.md): kết quả kiểm thử lịch sử liên quan tài liệu/hợp đồng.

## Quyết định hiện có và điểm chưa đủ

- Mô tả [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md) và [TaskLifecycle](../Services/TaskLifecycle.cs#L68) thống nhất về nghiệm thu đạt trước khi hoàn thành task yêu cầu nghiệm thu. Code hiện hành có xử lý lịch sử/legacy cụ thể hơn; xem báo cáo 05.
- Chưa tìm được trong phạm vi quét một đặc tả TASK-10 chốt đầy đủ phân loại, quyền theo hành động, xác nhận độc lập, liên kết tài liệu, RFI/Incident lifecycle, nghiệm thu nhiều cấp. Những câu hỏi tại [08](08_TASK10_BUSINESS_QUESTIONS.md) là **đề xuất cần quyết định**, không phải quyền hoặc luật đã được phê duyệt.
