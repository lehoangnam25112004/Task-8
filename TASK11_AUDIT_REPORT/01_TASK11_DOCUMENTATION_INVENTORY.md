# 01 — Danh mục tài liệu TASK-11

Ngày khảo sát: 28/11/2026. Repository: `D:\Task 3\Task-2-main`.
Phạm vi: chỉ đọc hiện trạng; chỉ tạo mười báo cáo trong thư mục này.

## 1. Phương pháp và số lượng

- Duyệt toàn bộ tệp, kể cả tệp chưa được Git theo dõi; loại `.git`, `bin`, `obj`, `node_modules`, `.vs` và thư mục kết quả test.
- **81 tệp tài liệu trong repository:** 72 Markdown, 2 TXT, 5 PDF, 1 DOCX, 1 XLSX. Bốn tệp giấy phép thư viện được kiểm tra nhưng không phải đặc tả nghiệp vụ.
- Đọc/quét nội dung đầy đủ 74 tệp văn bản; kiểm tra nội dung/cấu trúc 5 fixture PDF/Office. **Hai PDF thật chưa trích xuất được nội dung: UNKNOWN**, không được tính là đã đọc hiểu toàn văn.
- Quét nội dung **18 sơ đồ Mermaid** riêng; không gộp vào 81 tệp trên. 45 tệp văn bản/sơ đồ có từ khóa liên quan; đọc sâu các đoạn liên quan và đối chiếu code.
- Quét thêm **37 Markdown ở thư mục cha** làm nguồn bổ sung cho TASK-03..10; không tính vào số tài liệu repository.
- Không có `.doc`, `.xls`, `.csv` trong tập tệp đã duyệt.
- Tìm cả tiếng Anh/Việt, bao gồm Incident, RFI, inspection, acceptance, sự cố, nghiệm thu, NCR, CAPA, punch list, hold/witness point. Không dùng tên tệp thay cho nội dung.

“Quét nội dung” không đồng nghĩa mọi tài liệu đều có liên quan hay mọi chức năng đã được kiểm thử. Kết quả lịch sử không phải kết quả chạy mới.

## 2. Nguồn trực tiếp và quyết định đã được ghi nhận

| Tài liệu / bằng chứng | Nội dung và mức liên quan | Kết luận |
|---|---|---|
| [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md#L9), dòng 9–24 | Trực tiếp: sự cố, RFI, nghiệm thu Task; Passed → Completed, Failed → NeedsRework | Đặc tả nền tảng ngắn; chưa quy định điều tra, NCR, checklist, phê duyệt nhiều cấp |
| [TASK_FUNCTION_INVENTORY](../TASK_FUNCTION_INVENTORY.md#L170), dòng 170–179, 211–221 | Trực tiếp: sáu function Quality, thiếu đóng Incident/RFI | Hai khoảng trống đóng hồ sơ vẫn đúng theo code hiện tại; nhiều gap khác trong báo cáo đã lỗi thời |
| [Báo cáo TASK-05](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md#L53), dòng 53–75 | Trực tiếp/liên module: quyết định phạm vi, hợp quyền CR đa-role, latest inspection, xử lý Pending cũ | Phần “Cập nhật Đợt 1” khớp code; các phần khảo sát cũ phía dưới không phản ánh đầy đủ hiện trạng |
| [Business 05](../docs/01_Business_Analysis/Business_05_Task_Management.md#L16), dòng 16–18 | Task cần nghiệm thu không được Completed khi chưa Passed | Không thiết kế TASK-11 bỏ qua chốt này |
| [Business 06](../docs/01_Business_Analysis/Business_06_Schedule_and_Progress.md#L10), dòng 10–16 | Lịch sử trạng thái/%, nguyên nhân chậm | Nghiệm thu phải tích hợp TaskLifecycle thay vì ghi Task tùy ý |
| [Process 05](../docs/06_Diagrams/11_Process_05_Inspection_Acceptance.mmd#L1) | Trực tiếp: kiểm tra → đạt hoặc khắc phục/kiểm tra lại | Khái niệm tái kiểm tra có trong sơ đồ; chưa có entity PunchList/round riêng |
| [Sequence Inspection](../docs/06_Diagrams/17_Sequence_Inspection.mmd#L1) | Trực tiếp: QualityService ghi yêu cầu/kết quả/lịch sử | Không mô tả phê duyệt câu trả lời RFI hay nghiệm thu chính thức nhiều bên |
| [Data Dictionary](../docs/03_Database/Data_Dictionary.md#L11), dòng 11 | Bốn bảng Quality | Đã xác minh có trên SQLite; không chỉ suy từ tài liệu |
| [Integration Matrix](../docs/07_Testing/Integration_Test_Matrix.md#L14), dòng 14–16 | Tiến độ → Quality → bàn giao/archive | READY_FOR_USER_TEST và smoke 302 không chứng minh toàn bộ workflow |
| [Implementation Progress](../docs/05_Project_Management/Implementation_Progress.md#L16), dòng 16–27 | TASK-11 DONE/partial test, chờ xác nhận | Không được hiểu CODE_COMPLETE là đủ phạm vi mở rộng trong yêu cầu audit |
| [Test Cases](../docs/04_Testing/Test_Cases.md#L7), dòng 7–10 | TC-03/04: Completed và khắc phục bắt buộc | Chỉ là danh sách ca, không phải lần chạy test này |
| [AGENTS](../AGENTS.md#L3), dòng 3–10 | Giới hạn 12 nghiệp vụ, dẫn Rule.md, kiến trúc SQL Server | Rule được dẫn tại `D:\Task 3\BuildManagerMVC\Rule.md` không tồn tại trong môi trường khảo sát; nguồn quy tắc đầy đủ UNKNOWN |

## 3. Danh mục đầy đủ 74 tệp văn bản

Đường dẫn trong bảng là tương đối từ thư mục báo cáo; resolve với repository ở đầu báo cáo cho đường dẫn tuyệt đối. “Gián tiếp” gồm nền tảng, phụ thuộc và báo cáo lịch sử, không có nghĩa đã chốt yêu cầu TASK-11.

| Tệp | Nội dung chính / mức liên quan |
|---|---|
| [AGENTS.md](../AGENTS.md) | Quy ước và giới hạn kiến trúc; gián tiếp |
| [PROJECT_STRUCTURE.md](../PROJECT_STRUCTURE.md) | Cấu trúc hệ thống, Quality và entity; trực tiếp/gián tiếp |
| [README.md](../README.md) | Vận hành và các module hiện hành; gián tiếp |
| [TASK02_BugReport.md](../TASK02_BugReport.md) | Lỗi dự án lịch sử; gián tiếp |
| [TASK02_Independent_TestCases.md](../TASK02_Independent_TestCases.md) | Ca kiểm thử scope dự án; gián tiếp |
| [TASK02_Independent_TestReport.md](../TASK02_Independent_TestReport.md) | Kết quả lịch sử, không test mới; gián tiếp |
| [TASK03_CODEBASE_DEPENDENCY_AUDIT.md](../TASK03_CODEBASE_DEPENDENCY_AUDIT.md) | Phụ thuộc hợp đồng/tài liệu và Quality; gián tiếp |
| [TASK_02_BUSINESS_RULES.md](../TASK_02_BUSINESS_RULES.md) | Quy tắc dự án/thành viên; gián tiếp |
| [TASK_02_DATABASE_GAP_ANALYSIS.md](../TASK_02_DATABASE_GAP_ANALYSIS.md) | Khoảng trống schema Project; gián tiếp |
| [TASK_02_DEEP_AUDIT.md](../TASK_02_DEEP_AUDIT.md) | Khảo sát scope và chức vụ dự án; gián tiếp |
| [TASK_02_PHASE_1_REPORT.md](../TASK_02_PHASE_1_REPORT.md) | Triển khai Project giai đoạn 1; gián tiếp |
| [TASK_02_PHASE_2_REPORT.md](../TASK_02_PHASE_2_REPORT.md) | Triển khai Project giai đoạn 2; gián tiếp |
| [TASK_02_TEST_DATA_REPORT.md](../TASK_02_TEST_DATA_REPORT.md) | Mô tả dữ liệu test Project; gián tiếp; không đưa tài khoản vào báo cáo này |
| [TASK_FUNCTION_INVENTORY.md](../TASK_FUNCTION_INVENTORY.md) | Sáu function Quality và gap đóng hồ sơ; trực tiếp |
| [TASK03_Business_Description.md](../docs/TASK03_Business_Description.md) | Hợp đồng và tài liệu; gián tiếp |
| [Business_01_Accounts_and_Authorization.md](../docs/01_Business_Analysis/Business_01_Accounts_and_Authorization.md) | Identity, active và tám role; gián tiếp |
| [Business_02_Project_Management.md](../docs/01_Business_Analysis/Business_02_Project_Management.md) | Project/member và trạng thái; gián tiếp |
| [Business_03_Contracts_and_Documents.md](../docs/01_Business_Analysis/Business_03_Contracts_and_Documents.md) | Kho tài liệu; gián tiếp, nội dung cũ |
| [Business_04_Phases_and_WBS.md](../docs/01_Business_Analysis/Business_04_Phases_and_WBS.md) | WBS/hạng mục; gián tiếp |
| [Business_05_Task_Management.md](../docs/01_Business_Analysis/Business_05_Task_Management.md) | Task và RequiresInspection; trực tiếp/liên module |
| [Business_06_Schedule_and_Progress.md](../docs/01_Business_Analysis/Business_06_Schedule_and_Progress.md) | Tiến độ và nghiệm thu; trực tiếp/liên module |
| [Business_07_Human_Resources_and_Teams.md](../docs/01_Business_Analysis/Business_07_Human_Resources_and_Teams.md) | Employee/team; gián tiếp |
| [Business_08_Materials.md](../docs/01_Business_Analysis/Business_08_Materials.md) | Tồn/giao dịch/scope hiện hành; gián tiếp |
| [Business_09_Equipment.md](../docs/01_Business_Analysis/Business_09_Equipment.md) | Thiết bị; gián tiếp, chưa cập nhật đủ TASK-09 mới |
| [Business_10_Construction_Logs.md](../docs/01_Business_Analysis/Business_10_Construction_Logs.md) | Nhật ký cũ; gián tiếp, chưa cập nhật workflow mới |
| [Business_11_Quality_Rfi_Inspection.md](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md) | Nguồn nghiệp vụ trực tiếp |
| [Business_12_Cost_Completion_Handover_Reports.md](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md) | Bàn giao/archive; gián tiếp |
| [Code_Structure.md](../docs/02_System_Design/Code_Structure.md) | Service layer; gián tiếp |
| [System_Architecture.md](../docs/02_System_Design/System_Architecture.md) | Kiến trúc chung; gián tiếp, SQL Server lịch sử |
| [System_Design.md](../docs/02_System_Design/System_Design.md) | Storage/scope; gián tiếp |
| [Database_Design.md](../docs/03_Database/Database_Design.md) | Nhóm bảng và ERD; gián tiếp, provider lịch sử |
| [Data_Dictionary.md](../docs/03_Database/Data_Dictionary.md) | Bốn bảng Quality; trực tiếp |
| [Bug_Report.md](../docs/04_Testing/Bug_Report.md) | Cảnh báo lịch sử; không kiểm chứng TASK-11 |
| [Test_Cases.md](../docs/04_Testing/Test_Cases.md) | Ràng buộc nghiệm thu; trực tiếp |
| [Test_Plan.md](../docs/04_Testing/Test_Plan.md) | Kế hoạch kiểm thử chung; gián tiếp |
| [Implementation_Progress.md](../docs/05_Project_Management/Implementation_Progress.md) | Trạng thái triển khai lịch sử; trực tiếp/gián tiếp |
| [Initial_Project_Plan.md](../docs/05_Project_Management/Initial_Project_Plan.md) | Kế hoạch hệ thống; gián tiếp |
| [README_Diagrams.md](../docs/06_Diagrams/README_Diagrams.md) | Chỉ mục sơ đồ; gián tiếp |
| [Integration_Test_Matrix.md](../docs/07_Testing/Integration_Test_Matrix.md) | Sáu quy trình, có Quality; trực tiếp |
| [TASK-06_COMPREHENSIVE_AUDIT.md](../docs/TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md) | Tiến độ, quyền, nghiệm thu; gián tiếp, khảo sát lịch sử |
| [TASK08_DOCUMENTATION_AND_CODE_AUDIT.md](../docs/TASK-08/TASK08_DOCUMENTATION_AND_CODE_AUDIT.md) | Vật tư và phụ thuộc; gián tiếp |
| [TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md](../docs/TASK03/TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md) | Quyền hợp đồng; gián tiếp |
| [TASK03_DOCUMENT_IMPLEMENTATION_REPORT.md](../docs/TASK03/TASK03_DOCUMENT_IMPLEMENTATION_REPORT.md) | Tài liệu/version/audit; gián tiếp |
| [TASK03_DOCUMENT_UI_TEST_REPORT.md](../docs/TASK03/TASK03_DOCUMENT_UI_TEST_REPORT.md) | UI tài liệu lịch sử; gián tiếp |
| [TASK03_TEST_AND_VERIFICATION_REPORT.md](../docs/TASK03/TASK03_TEST_AND_VERIFICATION_REPORT.md) | Kiểm chứng TASK-03; gián tiếp |
| [TASK04_WBS_CODEBASE_AUDIT_REPORT.md](../docs/TASK04/TASK04_WBS_CODEBASE_AUDIT_REPORT.md) | WBS và liên Task; gián tiếp |
| [TASK04_WBS_FAKE_DATA_GUIDE.md](../docs/TASK04/TASK04_WBS_FAKE_DATA_GUIDE.md) | Fixture WBS; gián tiếp |
| [TASK04_WBS_IMPLEMENTATION_REPORT.md](../docs/TASK04/TASK04_WBS_IMPLEMENTATION_REPORT.md) | Lifecycle WBS; gián tiếp |
| [TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md) | Quyết định cập nhật Quality; trực tiếp |
| [TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md](../docs/TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md) | Trace Quality/Task; trực tiếp, hiện trạng một số đoạn đã cũ |
| [TASK07_CURRENT_STATE_AUDIT.md](../docs/TASK07/TASK07_CURRENT_STATE_AUDIT.md) | HR và người xử lý Incident; gián tiếp |
| [01_DOCUMENTATION_REVIEW.md](../TASK09_AUDIT_REPORT/01_DOCUMENTATION_REVIEW.md) | Tài liệu thiết bị; gián tiếp |
| [02_CODE_AND_DATA_MODEL.md](../TASK09_AUDIT_REPORT/02_CODE_AND_DATA_MODEL.md) | Equipment/schema; gián tiếp |
| [03_CROSS_MODULE_INTEGRATION.md](../TASK09_AUDIT_REPORT/03_CROSS_MODULE_INTEGRATION.md) | Thiết bị và liên module; gián tiếp |
| [04_BUSINESS_PROCESS_REVIEW.md](../TASK09_AUDIT_REPORT/04_BUSINESS_PROCESS_REVIEW.md) | Bàn giao/bảo trì/kiểm định; gián tiếp |
| [05_PRELIMINARY_PERMISSION_MATRIX.md](../TASK09_AUDIT_REPORT/05_PRELIMINARY_PERMISSION_MATRIX.md) | Quyền thiết bị sơ bộ; gián tiếp |
| [06_RISKS_AND_GAPS.md](../TASK09_AUDIT_REPORT/06_RISKS_AND_GAPS.md) | Rủi ro thiết bị; gián tiếp |
| [07_BUSINESS_QUESTIONS.md](../TASK09_AUDIT_REPORT/07_BUSINESS_QUESTIONS.md) | Câu hỏi thiết bị; gián tiếp |
| [08_EVIDENCE_AND_TEST_COVERAGE.md](../TASK09_AUDIT_REPORT/08_EVIDENCE_AND_TEST_COVERAGE.md) | Test thiết bị; gián tiếp |
| [09_EXECUTIVE_SUMMARY.md](../TASK09_AUDIT_REPORT/09_EXECUTIVE_SUMMARY.md) | Tổng kết TASK-09; gián tiếp |
| [01_TASK10_DOCUMENTATION_INVENTORY.md](../TASK10_DIARY_AUDIT_REPORT/01_TASK10_DOCUMENTATION_INVENTORY.md) | Tài liệu diary; gián tiếp |
| [02_TASK10_CODEBASE_AUDIT.md](../TASK10_DIARY_AUDIT_REPORT/02_TASK10_CODEBASE_AUDIT.md) | Code diary trước mở rộng; gián tiếp |
| [03_TASK10_EXISTING_DATA_MODEL.md](../TASK10_DIARY_AUDIT_REPORT/03_TASK10_EXISTING_DATA_MODEL.md) | Issues text không phải Incident; gián tiếp |
| [04_TASK10_CROSS_MODULE_ANALYSIS.md](../TASK10_DIARY_AUDIT_REPORT/04_TASK10_CROSS_MODULE_ANALYSIS.md) | Ranh giới diary–Quality; gián tiếp |
| [05_TASK10_BUSINESS_PROCESS_ANALYSIS.md](../TASK10_DIARY_AUDIT_REPORT/05_TASK10_BUSINESS_PROCESS_ANALYSIS.md) | Nhật ký hiện trường; gián tiếp |
| [06_TASK10_ROLE_PERMISSION_PRELIMINARY.md](../TASK10_DIARY_AUDIT_REPORT/06_TASK10_ROLE_PERMISSION_PRELIMINARY.md) | Quyền diary trước triển khai; gián tiếp |
| [07_TASK10_GAP_AND_RISK_ANALYSIS.md](../TASK10_DIARY_AUDIT_REPORT/07_TASK10_GAP_AND_RISK_ANALYSIS.md) | Gap diary lịch sử; gián tiếp |
| [08_TASK10_BUSINESS_QUESTIONS.md](../TASK10_DIARY_AUDIT_REPORT/08_TASK10_BUSINESS_QUESTIONS.md) | Câu hỏi ranh giới nhật ký; gián tiếp |
| [09_TASK10_AUDIT_SUMMARY.md](../TASK10_DIARY_AUDIT_REPORT/09_TASK10_AUDIT_SUMMARY.md) | Tổng kết lịch sử; gián tiếp |
| [README.md của UI tests](../tests/WbsUi.Tests/README.md) | Cách chạy UI và cách ly DB; gián tiếp |
| [Chart.js LICENSE](../wwwroot/lib/chartjs/LICENSE.md) | Giấy phép; không phải nghiệp vụ |
| [jQuery LICENSE](../wwwroot/lib/jquery/LICENSE.txt) | Giấy phép; không phải nghiệp vụ |
| [jquery-validation LICENSE](../wwwroot/lib/jquery-validation/LICENSE.md) | Giấy phép; không phải nghiệp vụ |
| [unobtrusive LICENSE](../wwwroot/lib/jquery-validation-unobtrusive/LICENSE.txt) | Giấy phép; không phải nghiệp vụ |

## 4. Bảy tài liệu nhị phân: không suy diễn nội dung

| Tệp | Kiểm tra thực tế | Kết luận |
|---|---|---|
| [433837ccf15941fabed96150b0a51c72.pdf](../App_Data/Documents/2026/11/433837ccf15941fabed96150b0a51c72.pdf) | 346.441 byte; PDF 1.7, stream/font mapping | UNKNOWN nội dung; chưa chứng minh liên quan TASK-11 |
| [e1ba6d6c9da44b74893c96adfd510bfd.pdf](../App_Data/Documents/2026/11/e1ba6d6c9da44b74893c96adfd510bfd.pdf) | 310.988 byte; PDF 1.5, stream/font mapping | UNKNOWN nội dung; chưa chứng minh liên quan TASK-11 |
| [fake-invalid.pdf](../App_Data/Documents/fake-task03/fake-invalid.pdf) | 44 byte, văn bản đánh dấu fixture; không có PDF signature | Không phải tài liệu nghiệp vụ |
| [fake-oversized.pdf](../App_Data/Documents/fake-task03/fake-oversized.pdf) | 26.214.401 byte, dữ liệu zero, không có PDF signature | Fixture kích thước, không phải đặc tả |
| [fake-valid.pdf](../App_Data/Documents/fake-task03/fake-valid.pdf) | 27 byte, chỉ header/marker/EOF | Không có nội dung nghiệp vụ để phân tích |
| [fake-valid.docx](../App_Data/Documents/fake-task03/fake-valid.docx) | ZIP 163 byte; XML chỉ `[FAKE-TASK03]`, thiếu package Office đầy đủ | Fixture, không phải đặc tả |
| [fake-valid.xlsx](../App_Data/Documents/fake-task03/fake-valid.xlsx) | ZIP 159 byte; XML chỉ `[FAKE-TASK03]`, không có worksheet nghiệp vụ | Fixture, không phải đặc tả |

Đã thử đọc signature/stream PDF và tìm công cụ/thư viện PDF sẵn có: không có `pdftotext`, `mutool`, pypdf, PyPDF2, PyMuPDF, pdfminer, pdfplumber hoặc pypdfium2. Không cài package theo ràng buộc. Trích stream đơn giản không giải mã được chữ/font của hai PDF thật; cần người dùng cung cấp bản text hoặc cho phép một phương thức đọc PDF ở đợt sau.

## 5. Mười tám sơ đồ đã quét

| Tệp | Vai trò |
|---|---|
| [01_Project_File_Structure.mmd](../docs/06_Diagrams/01_Project_File_Structure.mmd) | Cấu trúc tệp hệ thống |
| [02_System_Architecture.mmd](../docs/06_Diagrams/02_System_Architecture.mmd) | Kiến trúc chung |
| [03_Code_Dependencies.mmd](../docs/06_Diagrams/03_Code_Dependencies.mmd) | Phụ thuộc các module |
| [04_Database_ERD.mmd](../docs/06_Diagrams/04_Database_ERD.mmd) | Bốn entity Quality và FK |
| [05_Use_Case_Diagram.mmd](../docs/06_Diagrams/05_Use_Case_Diagram.mmd) | Use case chung |
| [06_Class_Diagram.mmd](../docs/06_Diagrams/06_Class_Diagram.mmd) | Class chung/Quality |
| [07_Process_01_Project_Planning.mmd](../docs/06_Diagrams/07_Process_01_Project_Planning.mmd) | Lập kế hoạch Project |
| [08_Process_02_Task_Execution.mmd](../docs/06_Diagrams/08_Process_02_Task_Execution.mmd) | Task/thi công |
| [09_Process_03_Material_Management.mmd](../docs/06_Diagrams/09_Process_03_Material_Management.mmd) | Vật tư |
| [10_Process_04_Progress_Tracking.mmd](../docs/06_Diagrams/10_Process_04_Progress_Tracking.mmd) | Tiến độ/vướng mắc |
| [11_Process_05_Inspection_Acceptance.mmd](../docs/06_Diagrams/11_Process_05_Inspection_Acceptance.mmd) | Nghiệm thu và khắc phục |
| [12_Process_06_Project_Handover.mmd](../docs/06_Diagrams/12_Process_06_Project_Handover.mmd) | Bàn giao và đóng |
| [13_Sequence_Create_Project.mmd](../docs/06_Diagrams/13_Sequence_Create_Project.mmd) | Project |
| [14_Sequence_Task_Assignment.mmd](../docs/06_Diagrams/14_Sequence_Task_Assignment.mmd) | Assignment |
| [15_Sequence_Material_Issue.mmd](../docs/06_Diagrams/15_Sequence_Material_Issue.mmd) | Giao dịch kho |
| [16_Sequence_Progress_Update.mmd](../docs/06_Diagrams/16_Sequence_Progress_Update.mmd) | Update tiến độ |
| [17_Sequence_Inspection.mmd](../docs/06_Diagrams/17_Sequence_Inspection.mmd) | QualityService |
| [18_Sequence_Handover.mmd](../docs/06_Diagrams/18_Sequence_Handover.mmd) | Bàn giao |

## 6. Nguồn bổ sung ngoài repository

Đã quét 37 Markdown trực tiếp dưới `D:\Task 3`. Các nguồn ảnh hưởng quyết định TASK-11 được đọc/đối chiếu:

- [TASK-10 Business](../../01_task10_business_specification_md.md#L10), dòng 10–33: diary chỉ tường thuật, không tự tạo Incident/Inspection; giữ biên liên module.
- [TASK-10 Roles](../../02_task10_8roles_permission_matrix_md.md#L34), dòng 34–38: Admin không thay nội dung nghiệp vụ; CR thu hẹp quyền. **Chỉ áp dụng TASK-10, không tự áp sang Quality.**
- [TASK-10 Model](../../03_task10_data_model_and_schema_md.md), [UI](../../04_task10_system_architecture_and_ui_md.md), [Tests](../../05_task10_test_plan_and_cases_md.md): nguồn mới hơn báo cáo diary cũ.
- [TASK-05 Roles](../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md#L7), dòng 7–8: read-only và scope bản ghi gốc.
- [TASK-05 Business](../../t_i_li_u_nghi_p_v_task_05_qu_n_l_c_ng_vi_c.md), [Data/Architecture](../../t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md): Task và nghiệm thu liên thông.
- [TASK-06 Business](../../t_i_li_u_c_t_nghi_p_v_lu_ng_x_l_task_06.md#L58), dòng 58–90; [Data](../../c_t_thi_t_k_d_li_u_c_s_d_li_u_task_06.md), [Roles](../../ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md), [Architecture/Test](../../c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md): chốt PendingInspection/latest result/TaskLifecycle.
- [Contract Business](../../05_contract_business_spec.md#L16), dòng 16: không tạo lại quy trình nghiệm thu trong Contracts; biên bản là ProjectDocument.
- [Document Business](../../01_doc_business_spec.md#L36), dòng 36; [Document Roles](../../02_doc_permission_matrix.md#L38), dòng 38–53: category Acceptance và duyệt tài liệu không đồng nghĩa nghiệm thu công việc.
- [TASK-07 Architecture](../../ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md#L59), dòng 59: cảnh báo bàn giao người đang xử lý Incident.
- [TASK-09 Model](../../task_09_thi_t_k_d_li_u.md#L71), dòng 71: maintenance type Inspection là kiểm định thiết bị, không phải RFI thông tin.

Những file bổ sung còn lại thuộc WBS, Contract/Document, TASK-07/08/09; đã quét toàn văn để tìm quy tắc có thể trùng lặp. Không tìm thấy bộ đặc tả mở rộng TASK-11 riêng tương đương năm file TASK-10.

## 7. Phân biệt nghĩa RFI và độ tin cậy

Trong [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md#L9), [RfiRequest](../Models/RfiRequest.cs#L6) và [CreateRfi](../Views/Quality/CreateRfi.cshtml#L4), RFI là **Request for Information / yêu cầu làm rõ**, có Question/Response. Inspection dùng entity/route khác. Không có căn cứ xem RfiRequest là Request for Inspection.

Ưu tiên bằng chứng hiện trạng: source + SQLite → quyết định cập nhật đã ghi → tài liệu nghiệp vụ ngắn → báo cáo lịch sử. Đây là cách đối chiếu, không tự nâng một tài liệu mâu thuẫn thành ma trận cuối cùng. Các xung đột cần xác nhận được đưa vào [54 câu hỏi](10_TASK11_BUSINESS_QUESTIONS.md).
