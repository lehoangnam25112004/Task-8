# 01 — Kiểm kê tài liệu TASK-12

## Phạm vi và phương pháp

Khảo sát **read-only** repository `D:\Task 3\Task-2-main` và tài liệu tham chiếu trực tiếp trong `D:\Task 3`. Chỉ tạo 10 báo cáo trong thư mục này. Không mở bản ghi DB, chạy ứng dụng, migration, seed, build/test hoặc cài package.

Đã quét nội dung UTF-8 của **144 tài liệu đọc được**: 103 trong repository (83 Markdown, 18 Mermaid, 2 license TXT), 41 Markdown bên ngoài. Kiểm kê không chỉ dựa vào tên: tìm mã entity/service và nội dung cost/budget/handover/report, sau đó đọc sâu các nguồn nghiệp vụ, luồng thực thi và quan hệ liên quan. Quét nội dung không đồng nghĩa đọc thủ công từng dòng của mọi tài liệu.

Quy ước phân loại, áp dụng một lần cho mỗi file:

- **T** — trực tiếp: nội dung nhắc các mã `ProjectExpense(s)`, `ProjectHandover(s)`, `CompletionService`, `ICompletionService`, `CompletionController`, `DashboardService`, `DashboardController`, `DashboardViewModel`, `Business_12`, `TASK-12/TASK12/TASK_12`; bổ sung sơ đồ quy trình bàn giao theo nội dung.
- **G** — gián tiếp: tài liệu nền tảng, liên module, kiểm thử, kiến trúc hoặc báo cáo lịch sử còn lại.
- **K** — license thư viện, không phải quy định nghiệp vụ.

Kết quả: **31 T / 109 G / 4 K**. “Trực tiếp” có thể là tài liệu audit cũ dẫn code hiện hành, không có nghĩa là đặc tả TASK-12 đã được phê duyệt.

Mỗi liên kết dưới đây chỉ đúng file; tiêu đề/nội dung chính có thể đối chiếu từ dòng 1. Các kết luận quan trọng dùng bằng chứng dòng cụ thể ở mục sau và các báo cáo 02–09.

## Tài liệu nền tảng trong repository — 23 file

| Tài liệu | Nội dung chính | Mức |
|---|---|---|
| [AGENTS](../AGENTS.md) | Hướng dẫn phát triển; tham chiếu Rule bị thiếu, provider cũ | G |
| [Business 01](../docs/01_Business_Analysis/Business_01_Accounts_and_Authorization.md) | Identity và phân quyền | G |
| [Business 02](../docs/01_Business_Analysis/Business_02_Project_Management.md) | Dự án, ngân sách, thành viên | G |
| [Business 03](../docs/01_Business_Analysis/Business_03_Contracts_and_Documents.md) | Hợp đồng và tài liệu | G |
| [Business 04](../docs/01_Business_Analysis/Business_04_Phases_and_WBS.md) | Giai đoạn và WBS | G |
| [Business 05](../docs/01_Business_Analysis/Business_05_Task_Management.md) | Công việc | G |
| [Business 06](../docs/01_Business_Analysis/Business_06_Schedule_and_Progress.md) | Kế hoạch và tiến độ | G |
| [Business 07](../docs/01_Business_Analysis/Business_07_Human_Resources_and_Teams.md) | Nhân sự, đội thi công | G |
| [Business 08](../docs/01_Business_Analysis/Business_08_Materials.md) | Vật tư và kho | G |
| [Business 09](../docs/01_Business_Analysis/Business_09_Equipment.md) | Thiết bị | G |
| [Business 10](../docs/01_Business_Analysis/Business_10_Construction_Logs.md) | Nhật ký thi công | G |
| [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md) | Quality, RFI, kiểm tra | G |
| [Business 12](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md) | Chi phí, hoàn thành, bàn giao, tổng hợp đơn giản | T |
| [Code Structure](../docs/02_System_Design/Code_Structure.md) | Phân lớp mã nguồn | G |
| [System Architecture](../docs/02_System_Design/System_Architecture.md) | Kiến trúc chung | G |
| [System Design](../docs/02_System_Design/System_Design.md) | Presentation/business/data/security | G |
| [Data Dictionary](../docs/03_Database/Data_Dictionary.md) | Từ điển rút gọn, không đủ schema hiện hành | T |
| [Database Design](../docs/03_Database/Database_Design.md) | Thiết kế provider cũ và nhóm bảng | G |
| [Bug Report](../docs/04_Testing/Bug_Report.md) | Ghi nhận lỗi lịch sử | G |
| [Test Cases](../docs/04_Testing/Test_Cases.md) | Ca kiểm thử ban đầu | G |
| [Test Plan](../docs/04_Testing/Test_Plan.md) | Kế hoạch kiểm thử | G |
| [Implementation Progress](../docs/05_Project_Management/Implementation_Progress.md) | Tiến độ và snapshot triển khai ban đầu | G |
| [Initial Project Plan](../docs/05_Project_Management/Initial_Project_Plan.md) | Kế hoạch các nghiệp vụ | G |

## Sơ đồ và kiểm thử tích hợp — 20 file

| Tài liệu | Nội dung chính | Mức |
|---|---|---|
| [01 File Structure](../docs/06_Diagrams/01_Project_File_Structure.mmd) | Cấu trúc file | G |
| [02 Architecture](../docs/06_Diagrams/02_System_Architecture.mmd) | Kiến trúc tổng thể | G |
| [03 Dependencies](../docs/06_Diagrams/03_Code_Dependencies.mmd) | Controller/service/DbContext | T |
| [04 ERD](../docs/06_Diagrams/04_Database_ERD.mmd) | Quan hệ dữ liệu; cần đối chiếu model mới | G |
| [05 Use Case](../docs/06_Diagrams/05_Use_Case_Diagram.mmd) | Nhóm chức năng người dùng | G |
| [06 Class](../docs/06_Diagrams/06_Class_Diagram.mmd) | Lớp và dịch vụ | T |
| [07 Planning](../docs/06_Diagrams/07_Process_01_Project_Planning.mmd) | Lập dự án | G |
| [08 Task Execution](../docs/06_Diagrams/08_Process_02_Task_Execution.mmd) | Thực hiện công việc | G |
| [09 Material](../docs/06_Diagrams/09_Process_03_Material_Management.mmd) | Nghiệp vụ kho | G |
| [10 Progress](../docs/06_Diagrams/10_Process_04_Progress_Tracking.mmd) | Theo dõi tiến độ | G |
| [11 Inspection](../docs/06_Diagrams/11_Process_05_Inspection_Acceptance.mmd) | Kiểm tra/khắc phục | G |
| [12 Handover](../docs/06_Diagrams/12_Process_06_Project_Handover.mmd) | WBS, inspection, punch, hồ sơ và hai bên | T |
| [13 Create Project](../docs/06_Diagrams/13_Sequence_Create_Project.mmd) | Sequence tạo dự án | G |
| [14 Assignment](../docs/06_Diagrams/14_Sequence_Task_Assignment.mmd) | Sequence phân công | G |
| [15 Material Issue](../docs/06_Diagrams/15_Sequence_Material_Issue.mmd) | Sequence xuất kho | G |
| [16 Progress Update](../docs/06_Diagrams/16_Sequence_Progress_Update.mmd) | Sequence cập nhật tiến độ | G |
| [17 Inspection](../docs/06_Diagrams/17_Sequence_Inspection.mmd) | Sequence nghiệm thu | G |
| [18 Handover](../docs/06_Diagrams/18_Sequence_Handover.mmd) | Sequence bàn giao đơn giản | T |
| [Diagram Index](../docs/06_Diagrams/README_Diagrams.md) | Danh mục sơ đồ | G |
| [Integration Matrix](../docs/07_Testing/Integration_Test_Matrix.md) | Route smoke ban đầu, không chứng minh UI nghiệp vụ hiện tại | G |

## Báo cáo và tài liệu triển khai trong repository — 32 file

| Tài liệu | Nội dung chính | Mức |
|---|---|---|
| [TASK06 Audit](../docs/TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md) | Tiến độ và liên kết Completion | T |
| [TASK08 Audit](../docs/TASK-08/TASK08_DOCUMENTATION_AND_CODE_AUDIT.md) | Kho, ranh giới chi phí | T |
| [TASK03 Contract UI](../docs/TASK03/TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md) | UI hợp đồng, 8 vai trò | G |
| [TASK03 Document Implementation](../docs/TASK03/TASK03_DOCUMENT_IMPLEMENTATION_REPORT.md) | Tài liệu, version, tải/xuất | G |
| [TASK03 Document UI](../docs/TASK03/TASK03_DOCUMENT_UI_TEST_REPORT.md) | UI tài liệu | G |
| [TASK03 Verification](../docs/TASK03/TASK03_TEST_AND_VERIFICATION_REPORT.md) | Kiểm chứng hợp đồng/tài liệu | G |
| [TASK03 Business](../docs/TASK03_Business_Description.md) | Hợp đồng và tài liệu | G |
| [TASK04 Audit](../docs/TASK04/TASK04_WBS_CODEBASE_AUDIT_REPORT.md) | WBS, phụ thuộc bàn giao | T |
| [TASK04 Data Guide](../docs/TASK04/TASK04_WBS_FAKE_DATA_GUIDE.md) | Hướng dẫn dữ liệu giả; không thực thi | G |
| [TASK04 Implementation](../docs/TASK04/TASK04_WBS_IMPLEMENTATION_REPORT.md) | WBS lifecycle | G |
| [TASK05 State](../docs/TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md) | Hiện trạng công việc/Completion | T |
| [TASK05 Discovery](../docs/TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md) | Khám phá source, liên module | T |
| [TASK07 Audit](../docs/TASK07/TASK07_CURRENT_STATE_AUDIT.md) | Nhân sự, scope, nguồn lực | T |
| [TASK11 Implementation](../docs/TASK11/TASK11_IMPLEMENTATION.md) | Kết quả mới hơn audit TASK11 cũ | T |
| [Project Structure](../PROJECT_STRUCTURE.md) | Inventory kiến trúc, model, service | T |
| [README](../README.md) | Hướng dẫn hiện hành, bảo vệ module/DB | G |
| [TASK02 Bugs](../TASK02_BugReport.md) | Bug report lịch sử | G |
| [TASK02 Cases](../TASK02_Independent_TestCases.md) | Test cases dự án | G |
| [TASK02 Test Report](../TASK02_Independent_TestReport.md) | Kết quả kiểm thử lịch sử | G |
| [TASK03 Dependencies](../TASK03_CODEBASE_DEPENDENCY_AUDIT.md) | Liên kết tài liệu, chi phí, bàn giao | T |
| [TASK02 Rules](../TASK_02_BUSINESS_RULES.md) | Thành viên, vai trò dự án, trạng thái | G |
| [TASK02 DB Gap](../TASK_02_DATABASE_GAP_ANALYSIS.md) | Schema và liên kết dự án | T |
| [TASK02 Deep Audit](../TASK_02_DEEP_AUDIT.md) | Quyền/scope dự án | G |
| [TASK02 Phase 1](../TASK_02_PHASE_1_REPORT.md) | Entity và DB | G |
| [TASK02 Phase 2](../TASK_02_PHASE_2_REPORT.md) | Service/controller | G |
| [TASK02 Test Data](../TASK_02_TEST_DATA_REPORT.md) | Báo cáo fixture; không đọc thông tin đăng nhập vào báo cáo | G |
| [Functions](../TASK_FUNCTION_INVENTORY.md) | FN-12-01..05 và dashboard; nhiều gap lịch sử đã thay đổi | T |
| [WBS UI README](../tests/WbsUi.Tests/README.md) | Cách tổ chức UI test | G |
| [Chart.js License](../wwwroot/lib/chartjs/LICENSE.md) | License thư viện | K |
| [jQuery License](../wwwroot/lib/jquery/LICENSE.txt) | License thư viện | K |
| [Validation License](../wwwroot/lib/jquery-validation/LICENSE.md) | License thư viện | K |
| [Unobtrusive License](../wwwroot/lib/jquery-validation-unobtrusive/LICENSE.txt) | License thư viện | K |

## Các bộ audit trước — 28 file

Nội dung là bằng chứng lịch sử và câu hỏi khi khảo sát, **không tự động là quyết định nghiệp vụ cuối cùng**. Nhất là các gap TASK-10/11 phải đối chiếu source và báo cáo triển khai mới.

| Tài liệu | Nội dung chính | Mức |
|---|---|---|
| [09/01](../TASK09_AUDIT_REPORT/01_DOCUMENTATION_REVIEW.md) | Tài liệu thiết bị | G |
| [09/02](../TASK09_AUDIT_REPORT/02_CODE_AND_DATA_MODEL.md) | Entity và code | G |
| [09/03](../TASK09_AUDIT_REPORT/03_CROSS_MODULE_INTEGRATION.md) | Thiết bị/chi phí/Completion | T |
| [09/04](../TASK09_AUDIT_REPORT/04_BUSINESS_PROCESS_REVIEW.md) | Quy trình thiết bị | G |
| [09/05](../TASK09_AUDIT_REPORT/05_PRELIMINARY_PERMISSION_MATRIX.md) | Quyền sơ bộ | G |
| [09/06](../TASK09_AUDIT_REPORT/06_RISKS_AND_GAPS.md) | Rủi ro thiết bị | G |
| [09/07](../TASK09_AUDIT_REPORT/07_BUSINESS_QUESTIONS.md) | Câu hỏi, có chi phí | T |
| [09/08](../TASK09_AUDIT_REPORT/08_EVIDENCE_AND_TEST_COVERAGE.md) | Bằng chứng/test | G |
| [09/09](../TASK09_AUDIT_REPORT/09_EXECUTIVE_SUMMARY.md) | Tổng kết | G |
| [10/01](../TASK10_DIARY_AUDIT_REPORT/01_TASK10_DOCUMENTATION_INVENTORY.md) | Inventory nhật ký | G |
| [10/02](../TASK10_DIARY_AUDIT_REPORT/02_TASK10_CODEBASE_AUDIT.md) | Source nhật ký | G |
| [10/03](../TASK10_DIARY_AUDIT_REPORT/03_TASK10_EXISTING_DATA_MODEL.md) | Schema nhật ký | G |
| [10/04](../TASK10_DIARY_AUDIT_REPORT/04_TASK10_CROSS_MODULE_ANALYSIS.md) | Diary và Completion | T |
| [10/05](../TASK10_DIARY_AUDIT_REPORT/05_TASK10_BUSINESS_PROCESS_ANALYSIS.md) | Quy trình nhật ký | G |
| [10/06](../TASK10_DIARY_AUDIT_REPORT/06_TASK10_ROLE_PERMISSION_PRELIMINARY.md) | Quyền nhật ký | G |
| [10/07](../TASK10_DIARY_AUDIT_REPORT/07_TASK10_GAP_AND_RISK_ANALYSIS.md) | Gap nhật ký | G |
| [10/08](../TASK10_DIARY_AUDIT_REPORT/08_TASK10_BUSINESS_QUESTIONS.md) | Câu hỏi nhật ký | G |
| [10/09](../TASK10_DIARY_AUDIT_REPORT/09_TASK10_AUDIT_SUMMARY.md) | Tổng kết nhật ký | G |
| [11/01](../TASK11_AUDIT_REPORT/01_TASK11_DOCUMENTATION_INVENTORY.md) | Inventory Quality | T |
| [11/02](../TASK11_AUDIT_REPORT/02_TASK11_CODEBASE_AUDIT.md) | Source Quality, Completion | T |
| [11/03](../TASK11_AUDIT_REPORT/03_TASK11_EXISTING_DATA_MODEL.md) | Schema Quality | G |
| [11/04](../TASK11_AUDIT_REPORT/04_TASK11_CROSS_MODULE_ANALYSIS.md) | Liên module/Completion | T |
| [11/05](../TASK11_AUDIT_REPORT/05_TASK11_INCIDENT_BUSINESS_ANALYSIS.md) | Incident và hoàn tất | T |
| [11/06](../TASK11_AUDIT_REPORT/06_TASK11_RFI_BUSINESS_ANALYSIS.md) | RFI và hoàn tất | T |
| [11/07](../TASK11_AUDIT_REPORT/07_TASK11_INSPECTION_ACCEPTANCE_ANALYSIS.md) | Inspection/Acceptance | G |
| [11/08](../TASK11_AUDIT_REPORT/08_TASK11_ROLE_PERMISSION_PRELIMINARY.md) | Quyền Quality sơ bộ | G |
| [11/09](../TASK11_AUDIT_REPORT/09_TASK11_GAP_AND_RISK_ANALYSIS.md) | Rủi ro, Completion | T |
| [11/10](../TASK11_AUDIT_REPORT/10_TASK11_BUSINESS_QUESTIONS.md) | Câu hỏi Quality | T |

## Tài liệu ngoài repository — 41 file

| Tài liệu | Nội dung chính | Mức |
|---|---|---|
| [WBS nghiệp vụ](../../01_c_t_nghi_p_v_c_u_tr_c_ph_n_chia_c_ng_vi_c_wbs_task_04.md) | Hạng mục và cây công việc | G |
| [Document nghiệp vụ A](../../01_c_t_nghi_p_v_qu_n_l_t_i_li_u_document_management_business_specification.md) | Hồ sơ và vòng đời | G |
| [Document nghiệp vụ B](../../01_doc_business_spec.md) | Đặc tả tài liệu phiên bản khác | G |
| [TASK10 nghiệp vụ](../../01_task10_business_specification_md.md) | Nhật ký và ranh giới module | G |
| [Document quyền A](../../02_doc_permission_matrix.md) | 8 vai trò | G |
| [Document quyền B](../../02_ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_document_permission_matrix.md) | Ma trận tài liệu | G |
| [TASK10 quyền](../../02_task10_8roles_permission_matrix_md.md) | Scope, multi-role, trạng thái | G |
| [WBS dữ liệu](../../02_thi_t_k_c_s_d_li_u_ki_n_tr_c_wbs_task_04.md) | WBS schema | G |
| [Document schema A](../../03_doc_database_and_architecture.md) | Version, FK, storage | G |
| [WBS quyền](../../03_ma_tr_n_ph_n_quy_n_s_d_ng_wbs_theo_8_ch_c_v_task_04.md) | 8 vai trò WBS | G |
| [TASK10 schema](../../03_task10_data_model_and_schema_md.md) | Chi tiết nhật ký | G |
| [Document schema B](../../03_thi_t_k_c_s_d_li_u_ki_n_tr_c_qu_n_l_t_i_li_u_document_database_architecture_specification.md) | Kiến trúc tài liệu | G |
| [Document execution](../../04_copilot_execution_prompt.md) | Chỉ thị triển khai lịch sử | G |
| [TASK10 UI](../../04_task10_system_architecture_and_ui_md.md) | UI, file, concurrency | G |
| [Contract nghiệp vụ](../../05_contract_business_spec.md) | Giá trị hợp đồng, phụ lục | G |
| [TASK10 tests](../../05_task10_test_plan_and_cases_md.md) | Kịch bản nhật ký | G |
| [Contract quyền](../../06_contract_permission_matrix.md) | Quyền hợp đồng | G |
| [Contract schema](../../07_contract_database_and_architecture.md) | ContractProject, history | G |
| [TASK06 UI/tests](../../c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md) | Tiến độ, báo cáo | G |
| [TASK07 nghiệp vụ](../../c_t_nghi_p_v_li_n_k_t_h_th_ng_task_07.md) | Nhân sự, đội, liên module | G |
| [TASK08 nghiệp vụ](../../c_t_nghi_p_v_task_08_qu_n_l_v_t_t.md) | Kho và ranh giới Cost | T |
| [TASK06 schema](../../c_t_thi_t_k_d_li_u_c_s_d_li_u_task_06.md) | Progress history | G |
| [TASK08 schema/tests](../../ki_n_tr_c_d_li_u_h_th_ng_v_k_ho_ch_ki_m_th_task_08.md) | Stock/transactions | G |
| [TASK07 schema/tests](../../ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md) | Nhân sự và fixture | G |
| [TASK05 quyền](../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md) | Công việc | G |
| [TASK07 quyền](../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_07.md) | Nhân sự, đội | G |
| [TASK06 quyền](../../ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md) | Tracking | G |
| [Document quyền C](../../ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_8_ch_c_v.md) | Ma trận tài liệu khác | G |
| [TASK08 quyền](../../ma_tr_n_ph_n_quy_n_v_s_d_ng_8_ch_c_v_task_08.md) | Nhập/xuất kho và scope | G |
| [TASK06 workflow](../../t_i_li_u_c_t_nghi_p_v_lu_ng_x_l_task_06.md) | Task lifecycle và Completion | T |
| [TASK05 tích hợp](../../t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md) | Task/Inspection/Completion | T |
| [TASK05 nghiệp vụ](../../t_i_li_u_nghi_p_v_task_05_qu_n_l_c_ng_vi_c.md) | Công việc | G |
| [TASK09 triển khai](../../task_09_k_ho_ch_tri_n_khai_ki_m_th_cho_copilot.md) | Test và migration an toàn | G |
| [TASK09 kiến trúc](../../task_09_ki_n_tr_c_h_th_ng_lu_ng_x_l.md) | Thiết bị và các luồng | G |
| [TASK09 quyền](../../task_09_ma_tr_n_quy_n_8_ch_c_v.md) | Scope thiết bị | G |
| [TASK09 nghiệp vụ](../../task_09_t_ng_quan_nghi_p_v.md) | Bàn giao/bảo trì thiết bị | G |
| [TASK09 schema](../../task_09_thi_t_k_d_li_u.md) | Equipment và maintenance cost | G |
| [TASK11 quyền](../../task_11_8_role_permission_matrix.md) | Active, scope, multi-role, SoD | G |
| [TASK11 nghiệp vụ](../../task_11_business_specification.md) | Incident/RFI/Inspection/Acceptance | G |
| [TASK11 tích hợp](../../task_11_cross_module_integration_notes.md) | Ranh giới module, giữ archive guard | T |
| [TASK11 schema](../../task_11_data_model_schema.md) | Quality additive | G |

## Quy định đã có và xung đột phải giữ rõ

1. [Business 12](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md), dòng 9–22: chi phí theo dự án; không bàn giao khi còn task mở; archive cần bàn giao xác nhận; dùng archive mềm. Chưa quy định quy trình chi phí nhiều bước, checklist theo loại hay quyền bên nhận.
2. [TASK11 integration](../../task_11_cross_module_integration_notes.md), dòng 4–16: giữ scope/active, `RequiresInspection/latest/TaskLifecycle`, tài liệu version, kho/thiết bị độc lập và **giữ nguyên archive guard**. Không lấy phê duyệt tài liệu hoặc xác nhận nhật ký thay Acceptance.
3. [TASK11 matrix](../../task_11_8_role_permission_matrix.md), dòng 5–12: PD không tự động global; CR đa vai trò thu hẹp scope nhưng hợp quyền Quality. Không áp máy móc chính sách chỉ đọc TASK-10 vào mọi module TASK-12.
4. [Process Handover](../docs/06_Diagrams/12_Process_06_Project_Handover.mmd), dòng 2–9 đề cập WBS/inspection/punch/hồ sơ/hai bên; [CompletionService](../Services/CompletionService.cs), dòng 33–50 mới chỉ kiểm task rồi đặt boolean. Đây là chênh lệch thiết kế/code, không phải căn cứ tự triển khai toàn bộ sơ đồ.
5. [System Design](../docs/02_System_Design/System_Design.md), dòng 6 và [Database Design](../docs/03_Database/Database_Design.md), dòng 3 còn SQL Server; [Program](../Program.cs), dòng 12–16 dùng SQLite. SQL Server migration được loại compile tại [csproj](../ConstructionProjectManagement.csproj), dòng 13.
6. [Function Inventory](../TASK_FUNCTION_INVENTORY.md), dòng 185–231 còn gap “không đóng Incident/RFI”; source TASK-11 hiện có các luồng này. Không dùng gap cũ làm kết luận hiện tại.
7. [Implementation Progress](../docs/05_Project_Management/Implementation_Progress.md), dòng 16–36 và [Integration Matrix](../docs/07_Testing/Integration_Test_Matrix.md), dòng 1–52 là snapshot/smoke lịch sử; nhãn DONE hoặc redirect đăng nhập không chứng minh các quyền/luồng TASK-12.
8. [AGENTS](../AGENTS.md), dòng 3–23 dẫn `../BuildManagerMVC/Rule.md`; đích không tồn tại trong môi trường khảo sát. **UNKNOWN** nội dung Rule, không suy diễn.

## Giới hạn

- 7 tệp upload trong vùng `App_Data/Documents`: 5 PDF, 1 DOCX, 1 XLSX; chỉ kiểm kê loại/path khu vực, không mở nội dung kinh doanh. Không thấy DOC/XLS/CSV trong inventory tài liệu dự án đã quét.
- Không đọc dữ liệu thực tế, danh tính/tài khoản/mật khẩu hoặc tình trạng migration của DB triển khai. Schema DB đang chạy và chất lượng dữ liệu thực: **UNKNOWN**, phân tích schema chỉ căn cứ code/migration.
- Không thay đổi tài liệu cũ để “đồng bộ” kết quả audit. Các quyết định TASK-12 mới vẫn **NEED BUSINESS CONFIRMATION**.
