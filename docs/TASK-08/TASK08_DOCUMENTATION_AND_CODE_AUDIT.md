# BÁO CÁO RÀ SOÁT TASK-08 — QUẢN LÝ VẬT TƯ

- **Ngày tổng hợp:** 25/11/2026.
- **Nguồn:** Báo cáo khảo sát đã trình bày trong cuộc hội thoại.
- **Phạm vi khảo sát:** Workspace `D:\Task 3`, gồm mã nguồn, tài liệu, sơ đồ và tài liệu lịch sử có thể truy cập.
- **Tính chất:** Khảo sát chỉ đọc; không sửa mã nguồn/cấu hình, không chạy ứng dụng, build, test, migration hoặc seed; không mở kết nối hay truy vấn database.
- **Thay đổi khi tổng hợp:** Chỉ tạo file Markdown này theo yêu cầu người dùng. Không khảo sát lại toàn hệ thống; việc tạo báo cáo không bổ sung bằng chứng runtime.

**Kết luận chính:** Đã có đặc tả TASK-08 dạng rút gọn và mã triển khai luồng yêu cầu → duyệt → xuất vật tư. **Chưa có đặc tả đầy đủ cho quản lý nhập–xuất–tồn và ma trận phân quyền TASK-08.** Mã nguồn hiện tại cũng có những điểm chưa đáp ứng luồng UI được mô tả.

## Mục lục

1. [Tổng quan tài liệu](#phan-i)
2. [Danh mục tài liệu chi tiết](#phan-ii)
3. [Lịch sử và phiên bản](#phan-iii)
4. [Tổng hợp yêu cầu nghiệp vụ](#phan-iv)
5. [Quy tắc nghiệp vụ](#phan-v)
6. [Phân quyền tám chức vụ](#phan-vi)
7. [Mối liên hệ với các TASK khác](#phan-vii)
8. [Đối chiếu mã nguồn](#phan-viii)
9. [Các vấn đề và khoảng trống](#phan-ix)
10. [Đề xuất hoàn thiện](#phan-x)
11. [Kết luận](#phan-xi)

<a id="phan-i"></a>
## PHẦN I — TỔNG QUAN TÀI LIỆU

### 1. Số liệu khảo sát

| Hạng mục | Kết quả |
|---|---:|
| Tổng số file được kiểm kê trong workspace tại lần khảo sát ban đầu | **3.704** |
| Ứng viên tài liệu/sơ đồ của dự án, loại thư viện và đầu ra build | **100** |
| Văn bản/Markdown/Mermaid quét được nội dung | **93/93** |
| File DOCX/XLSX giả lập đọc được XML bên trong | **2** |
| PDF chưa đọc được toàn văn | **5**, gồm 2 PDF thực và 3 fixture giả lập |
| Báo cáo TRX bổ sung đã kiểm tra | **1** |
| File vận hành JSON/log/script/config được quét riêng | **98** |
| Tài liệu văn bản/sơ đồ xác nhận liên quan trực tiếp hoặc gián tiếp | **71** |

Với tài liệu dài, đã đọc các mục và đoạn liên quan; **không coi việc quét từ khóa là đã phân tích toàn văn mọi báo cáo lịch sử**.

Các số liệu trên phản ánh thời điểm khảo sát, trước khi tạo file báo cáo này.

### 2. Phân nhóm 71 tài liệu

| Nhóm | Nội dung | Số lượng |
|---|---|---:|
| A | Trực tiếp thuộc TASK-08 | **3** |
| B | Nghiệp vụ và tích hợp liên quan | **24** |
| C | Kiến trúc, dữ liệu, phân quyền nền tảng, kiểm thử | **24** |
| D | Tài liệu lịch sử/tham khảo | **17** |
| E | Các bản tài liệu có khác biệt cần xác định hiệu lực | **3** |
| **Tổng** | | **71** |

Hai PDF thực chưa xác định được nội dung **không được cộng vào 71 tài liệu đã xác nhận liên quan**.

### 3. Nguồn quan trọng nhất

1. [Business_08_Materials.md](../01_Business_Analysis/Business_08_Materials.md): Nghiệp vụ vật tư hiện có.
2. [09_Process_03_Material_Management.mmd](../06_Diagrams/09_Process_03_Material_Management.mmd): Quy trình yêu cầu/cấp phát.
3. [15_Sequence_Material_Issue.mmd](../06_Diagrams/15_Sequence_Material_Issue.mmd): Trình tự duyệt và xuất.
4. Đặc tả TASK-05: Quy tắc công việc trên phiếu phải thuộc cùng dự án.
5. ERD, cấu hình dữ liệu và các tài liệu kiểm thử tích hợp: Cấu trúc tồn kho, giao dịch và bằng chứng kiểm thử có giới hạn.

<a id="phan-ii"></a>
## PHẦN II — DANH MỤC TÀI LIỆU CHI TIẾT

### Quy ước đọc danh mục

- Các liên kết là đường dẫn tương đối tính từ file báo cáo này; tên liên kết là tên file.
- Định dạng thể hiện bằng phần mở rộng.
- Ngày dưới đây thuộc năm **2026**, lấy từ thời gian sửa file; **không mặc nhiên là ngày phê duyệt**.
- **A/B/C:** Mặc định chưa xác định phê duyệt riêng cho TASK-08; độ tin cậy **vừa** khi dùng làm yêu cầu TASK-08, do chưa tìm thấy quyết định chấp thuận tương ứng.
- **D:** Tài liệu cũ/lịch sử; độ tin cậy thấp nếu dùng để khẳng định hiện trạng toàn module, có giá trị truy vết khảo sát/kiểm thử đã ghi nhận.
- **E:** Chưa xác định bản có hiệu lực; độ tin cậy thấp để tự chọn làm chuẩn.
- Tài liệu được xác nhận cho TASK-02/04/07 **chỉ có hiệu lực trong phạm vi module tương ứng**, không tự cấp quyền cho TASK-08.
- Các quy ước về trạng thái/độ tin cậy áp dụng cho từng file trong nhóm, trừ ngoại lệ được ghi rõ.

### A — Tài liệu trực tiếp TASK-08: 3 file

| ID | File | Giá trị nghiệp vụ — mức liên quan | Ngày |
|---|---|---|---|
| A01 | [Business_08_Materials.md](../01_Business_Analysis/Business_08_Materials.md) | **Cao:** Danh mục, yêu cầu nhiều dòng, duyệt/từ chối, kiểm tồn, xuất và giao dịch | 15/11 |
| A02 | [09_Process_03_Material_Management.mmd](../06_Diagrams/09_Process_03_Material_Management.mmd) | **Cao:** Kiểm tồn, nhánh từ chối, duyệt/xuất | 15/11 |
| A03 | [15_Sequence_Material_Issue.mmd](../06_Diagrams/15_Sequence_Material_Issue.mmd) | **Cao:** Hai thao tác duyệt và xuất; kiểm tồn tại thời điểm xuất | 15/11 |

**Trạng thái:** Không tìm thấy phiên bản đánh số hoặc biên bản phê duyệt TASK-08 trong ba file này. Nội dung “đã kiểm thử” không thay thế bằng chứng nghiệm thu đầy đủ.

### B — Nghiệp vụ/tích hợp liên quan: 24 file

| ID | File | Nội dung liên quan — mức độ | Ngày |
|---|---|---|---|
| B01 | [Business_01_Accounts_and_Authorization.md](../01_Business_Analysis/Business_01_Accounts_and_Authorization.md) | **Vừa:** Identity, tám vai trò, tài khoản hoạt động | 15/11 |
| B02 | [Business_02_Project_Management.md](../01_Business_Analysis/Business_02_Project_Management.md) | **Cao:** Dự án và phạm vi thành viên | 15/11 |
| B03 | [Business_03_Contracts_and_Documents.md](../01_Business_Analysis/Business_03_Contracts_and_Documents.md) | **Vừa:** Hợp đồng, chứng từ và phạm vi hồ sơ | 15/11 |
| B04 | [Business_04_Phases_and_WBS.md](../01_Business_Analysis/Business_04_Phases_and_WBS.md) | **Vừa:** Ranh giới WBS và công việc | 15/11 |
| B05 | [Business_05_Task_Management.md](../01_Business_Analysis/Business_05_Task_Management.md) | **Vừa:** Công việc thuộc dự án, liên kết WBS | 15/11 |
| B06 | [Business_06_Schedule_and_Progress.md](../01_Business_Analysis/Business_06_Schedule_and_Progress.md) | **Vừa:** Tiến độ là nghiệp vụ riêng, không suy ra từ cấp vật tư | 15/11 |
| B07 | [Business_07_Human_Resources_and_Teams.md](../01_Business_Analysis/Business_07_Human_Resources_and_Teams.md) | **Vừa:** Nguồn nhân sự/đội; bản mô tả cũ | 15/11 |
| B08 | [Business_09_Equipment.md](../01_Business_Analysis/Business_09_Equipment.md) | **Vừa:** Phân biệt thiết bị bàn giao với vật tư tiêu hao | 15/11 |
| B09 | [Business_10_Construction_Logs.md](../01_Business_Analysis/Business_10_Construction_Logs.md) | **Cao:** Ghi vật tư sử dụng trong nhật ký | 15/11 |
| B10 | [Business_11_Quality_Rfi_Inspection.md](../01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md) | **Thấp:** Ranh giới kiểm tra/nghiệm thu; chưa quy định kiểm định lô vật tư | 15/11 |
| B11 | [Business_12_Cost_Completion_Handover_Reports.md](../01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md) | **Vừa:** Chi phí, đóng/bàn giao dự án | 15/11 |
| B12 | [TASK_02_BUSINESS_RULES.md](../../TASK_02_BUSINESS_RULES.md) | **Cao:** Thành viên, lịch sử, phân biệt nghỉ việc/khóa tài khoản | 15/11 |
| B13 | [01_c_t_nghi_p_v_c_u_tr_c_ph_n_chia_c_ng_vi_c_wbs_task_04.md](../../../01_c_t_nghi_p_v_c_u_tr_c_ph_n_chia_c_ng_vi_c_wbs_task_04.md) | **Vừa:** WBS làm khung liên kết downstream; bảo toàn lịch sử | 22/11 |
| B14 | [03_ma_tr_n_ph_n_quy_n_s_d_ng_wbs_theo_8_ch_c_v_task_04.md](../../../03_ma_tr_n_ph_n_quy_n_s_d_ng_wbs_theo_8_ch_c_v_task_04.md) | **Cao:** Materials Staff tra cứu WBS trong dự án; không đồng nghĩa quyền TASK-08 | 22/11 |
| B15 | [t_i_li_u_nghi_p_v_task_05_qu_n_l_c_ng_vi_c.md](../../../t_i_li_u_nghi_p_v_task_05_qu_n_l_c_ng_vi_c.md) | **Cao:** Phiếu vật tư có công việc phải cùng dự án | 23/11 |
| B16 | [ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md](../../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_05.md) | **Vừa:** Quyền đọc công việc và phạm vi dự án | 23/11 |
| B17 | [t_i_li_u_c_t_nghi_p_v_lu_ng_x_l_task_06.md](../../../t_i_li_u_c_t_nghi_p_v_lu_ng_x_l_task_06.md) | **Vừa:** Bảo toàn vòng đời, phụ thuộc, tiến độ công việc | 24/11 |
| B18 | [ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md](../../../ma_tr_n_ph_n_quy_n_8_ch_c_v_trong_task_06.md) | **Vừa:** Materials Staff xem/trao đổi tiến độ nhưng không cập nhật phần trăm | 24/11 |
| B19 | [c_t_nghi_p_v_li_n_k_t_h_th_ng_task_07.md](../../../c_t_nghi_p_v_li_n_k_t_h_th_ng_task_07.md) | **Vừa:** User/Employee tách biệt; nghỉ việc kết thúc membership, giữ lịch sử | 25/11 |
| B20 | [ma_tr_n_ph_n_quy_n_8_ch_c_v_task_07.md](../../../ma_tr_n_ph_n_quy_n_8_ch_c_v_task_07.md) | **Vừa:** Materials Staff không có quyền HR/Teams | 25/11 |
| B21 | [01_doc_business_spec.md](../../../01_doc_business_spec.md) | **Cao:** Danh mục hồ sơ Materials, duyệt tài liệu một cấp | 21/11 |
| B22 | [01_c_t_nghi_p_v_qu_n_l_t_i_li_u_document_management_business_specification.md](../../../01_c_t_nghi_p_v_qu_n_l_t_i_li_u_document_management_business_specification.md) | **Vừa:** Vòng đời, phiên bản và bảo toàn chứng từ | 21/11 |
| B23 | [05_contract_business_spec.md](../../../05_contract_business_spec.md) | **Cao:** Hợp đồng MaterialSupply và bên Supplier | 21/11 |
| B24 | [06_contract_permission_matrix.md](../../../06_contract_permission_matrix.md) | **Cao:** Materials Staff xem/kiểm tra hợp đồng cung cấp theo chuyên môn | 21/11 |

**Căn cứ trạng thái đặc biệt:** B12 tự ghi nhận 15 quyết định đã thống nhất; B19/B20 được [README](../../README.md) xác định là nguồn TASK-07 kèm các quyết định làm rõ. Đây **không phải phê duyệt nghiệp vụ vật tư mới**.

### C — Kiến trúc và kỹ thuật: 24 file

| ID | File | Nội dung liên quan — mức độ | Ngày |
|---|---|---|---|
| C01 | [AGENTS.md](../../AGENTS.md) | **Vừa:** Service Layer, không mở rộng ERP, bảo toàn dữ liệu | 15/11 |
| C02 | [README.md](../../README.md) | **Cao:** SQLite hiện hành, migration có bảo vệ, các quyết định tích hợp mới | 25/11 |
| C03 | [Code_Structure.md](../02_System_Design/Code_Structure.md) | **Vừa:** Trách nhiệm các tầng | 15/11 |
| C04 | [System_Architecture.md](../02_System_Design/System_Architecture.md) | **Vừa:** Kiến trúc nền; còn ghi SQL Server | 15/11 |
| C05 | [System_Design.md](../02_System_Design/System_Design.md) | **Vừa:** Phân quyền, scope và Service vật tư | 15/11 |
| C06 | [Data_Dictionary.md](../03_Database/Data_Dictionary.md) | **Cao:** Nhóm bảng vật tư; còn rút gọn | 15/11 |
| C07 | [Database_Design.md](../03_Database/Database_Design.md) | **Vừa:** Quan hệ/lịch sử; provider mô tả cũ | 15/11 |
| C08 | [Test_Cases.md](../04_Testing/Test_Cases.md) | **Cao:** Trùng mã, xuất vượt tồn | 15/11 |
| C09 | [Test_Plan.md](../04_Testing/Test_Plan.md) | **Vừa:** Kế hoạch kiểm thử Service/tích hợp | 15/11 |
| C10 | [Integration_Test_Matrix.md](../07_Testing/Integration_Test_Matrix.md) | **Cao:** BR10/BR11; tự nêu giới hạn smoke test | 15/11 |
| C11 | [README_Diagrams.md](../06_Diagrams/README_Diagrams.md) | **Vừa:** Danh mục, trạng thái sơ đồ dự kiến/thực tế | 15/11 |
| C12 | [02_System_Architecture.mmd](../06_Diagrams/02_System_Architecture.mmd) | **Vừa:** Luồng tầng, còn SQL Server | 15/11 |
| C13 | [03_Code_Dependencies.mmd](../06_Diagrams/03_Code_Dependencies.mmd) | **Cao:** Controller → Service vật tư → DbContext | 15/11 |
| C14 | [04_Database_ERD.mmd](../06_Diagrams/04_Database_ERD.mmd) | **Cao:** Bốn entity vật tư, Project/Task/User | 15/11 |
| C15 | [05_Use_Case_Diagram.mmd](../06_Diagrams/05_Use_Case_Diagram.mmd) | **Cao:** Materials Staff liên kết nghiệp vụ 08 | 15/11 |
| C16 | [06_Class_Diagram.mmd](../06_Diagrams/06_Class_Diagram.mmd) | **Vừa:** Vật tư, yêu cầu, quan hệ dự án | 15/11 |
| C17 | [03_doc_database_and_architecture.md](../../../03_doc_database_and_architecture.md) | **Vừa:** Danh mục tài liệu Materials và schema chứng từ | 21/11 |
| C18 | [03_thi_t_k_c_s_d_li_u_ki_n_tr_c_qu_n_l_t_i_li_u_document_database_architecture_specification.md](../../../03_thi_t_k_c_s_d_li_u_ki_n_tr_c_qu_n_l_t_i_li_u_document_database_architecture_specification.md) | **Vừa:** Kiến trúc, scope, audit của tài liệu | 21/11 |
| C19 | [07_contract_database_and_architecture.md](../../../07_contract_database_and_architecture.md) | **Cao:** Đối tác Supplier, hợp đồng nhiều dự án | 21/11 |
| C20 | [02_thi_t_k_c_s_d_li_u_ki_n_tr_c_wbs_task_04.md](../../../02_thi_t_k_c_s_d_li_u_ki_n_tr_c_wbs_task_04.md) | **Vừa:** FK WBS–Task và bảo toàn liên kết | 22/11 |
| C21 | [t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md](../../../t_i_li_u_d_li_u_ki_n_tr_c_h_th_ng_task_05.md) | **Cao:** Yêu cầu kiểm tra công việc/dự án tại Service vật tư | 23/11 |
| C22 | [c_t_thi_t_k_d_li_u_c_s_d_li_u_task_06.md](../../../c_t_thi_t_k_d_li_u_c_s_d_li_u_task_06.md) | **Vừa:** Schema công việc downstream cần giữ tương thích | 24/11 |
| C23 | [c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md](../../../c_t_ki_n_tr_c_h_th_ng_service_ui_v_k_ho_ch_test_task_06.md) | **Vừa:** Phân quyền, concurrency và kiểm thử hồi quy tiến độ | 24/11 |
| C24 | [ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md](../../../ki_n_tr_c_d_li_u_k_ho_ch_ki_m_th_task_07.md) | **Vừa:** Nhân sự/đội, scope và kiểm thử trên DB tạm | 25/11 |

### D — Lịch sử và tham khảo: 17 file

**Trạng thái chung:** Tài liệu cũ/lịch sử. Độ tin cậy thấp nếu dùng để khẳng định hiện trạng toàn module; có giá trị truy vết các lần khảo sát/kiểm thử đã ghi nhận.

| ID | File | Giá trị liên quan | Ngày |
|---|---|---|---|
| D01 | [Initial_Project_Plan.md](../05_Project_Management/Initial_Project_Plan.md) | Phạm vi 12 nghiệp vụ, không ERP; chờ xác nhận người dùng | 15/11 |
| D02 | [Implementation_Progress.md](../05_Project_Management/Implementation_Progress.md) | TASK-08 ghi code DONE nhưng tự kiểm thử PARTIAL, chờ user test | 15/11 |
| D03 | [PROJECT_STRUCTURE.md](../../PROJECT_STRUCTURE.md) | Sơ đồ thành phần, file và phụ thuộc vật tư | 15/11 |
| D04 | [TASK_FUNCTION_INVENTORY.md](../../TASK_FUNCTION_INVENTORY.md) | FN-08-01…07; cảnh báo query không scope | 15/11 |
| D05 | [TASK_02_DATABASE_GAP_ANALYSIS.md](../../TASK_02_DATABASE_GAP_ANALYSIS.md) | Giữ khóa dự án và ngữ nghĩa archive cho module downstream | 15/11 |
| D06 | [TASK03_CODEBASE_DEPENDENCY_AUDIT.md](../../TASK03_CODEBASE_DEPENDENCY_AUDIT.md) | Kiểm kê Service/Controller vật tư và role gate cũ | 21/11 |
| D07 | [TASK03_Business_Description.md](../TASK03_Business_Description.md) | Quyền Materials Staff trong hợp đồng/tài liệu tại thời điểm khảo sát | 15/11 |
| D08 | [TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md](../TASK03/TASK03_CONTRACT_UI_8ROLES_TEST_REPORT.md) | Materials Staff xem hợp đồng MaterialSupply; không phải test TASK-08 | 21/11 |
| D09 | [TASK03_DOCUMENT_UI_TEST_REPORT.md](../TASK03/TASK03_DOCUMENT_UI_TEST_REPORT.md) | Quyền đối với chứng từ vật tư; không phải duyệt yêu cầu kho | 21/11 |
| D10 | [TASK03_TEST_AND_VERIFICATION_REPORT.md](../TASK03/TASK03_TEST_AND_VERIFICATION_REPORT.md) | Nguồn fixture/tài khoản/dự án liên quan; mức liên quan thấp | 21/11 |
| D11 | [TASK04_WBS_CODEBASE_AUDIT_REPORT.md](../TASK04/TASK04_WBS_CODEBASE_AUDIT_REPORT.md) | Quan hệ Task–phiếu vật tư và phạm vi WBS cũ | 22/11 |
| D12 | [TASK04_WBS_FAKE_DATA_GUIDE.md](../TASK04/TASK04_WBS_FAKE_DATA_GUIDE.md) | Task “Theo dõi vật tư”, tài khoản Materials Staff; không phải quy tắc kho | 22/11 |
| D13 | [TASK04_WBS_IMPLEMENTATION_REPORT.md](../TASK04/TASK04_WBS_IMPLEMENTATION_REPORT.md) | Quyền WBS của Materials Staff và bảo toàn liên kết | 23/11 |
| D14 | [TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md](../TASK05/TASK05_SOURCE_CODE_DISCOVERY_AUDIT.md) | Phát hiện cũ về liên kết công việc chéo dự án | 23/11 |
| D15 | [TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md](../TASK05/TASK05_BAO_CAO_DAT_VA_CHUA_DAT.md) | Ghi nhận đã sửa và test công việc cùng dự án; giới hạn rõ phạm vi chứng minh | 23/11 |
| D16 | [TASK-06_COMPREHENSIVE_AUDIT.md](../TASK-06/TASK-06_COMPREHENSIVE_AUDIT.md) | Liên kết công việc tùy chọn; không thấy tự cập nhật tiến độ từ vật tư | 24/11 |
| D17 | [TASK07_CURRENT_STATE_AUDIT.md](../TASK07/TASK07_CURRENT_STATE_AUDIT.md) | Bối cảnh quyền HR/đội trước triển khai mới | 25/11 |

### E — Các bản cần xác định hiệu lực: 3 file

| ID | File | Điểm cần lưu ý | Ngày |
|---|---|---|---|
| E01 | [02_doc_permission_matrix.md](../../../02_doc_permission_matrix.md) | Admin không tác nghiệp tài liệu; Materials Staff không review/approve | 21/11 |
| E02 | [02_ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_document_permission_matrix.md](../../../02_ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_document_permission_matrix.md) | Có quyền tác nghiệp cho Admin và quyền kiểm tra chuyên môn rộng hơn | 21/11 |
| E03 | [ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_8_ch_c_v.md](../../../ma_tr_n_ph_n_quy_n_qu_n_l_t_i_li_u_8_ch_c_v.md) | Một số quyền ghi “theo cấu hình/theo quy trình”, chưa đủ quyết định chính xác | 21/11 |

**Không tự chọn bản mới hơn theo timestamp làm chuẩn.** Cả ba thuộc **tài liệu TASK-03**, không được dùng để suy ra quyền duyệt/xuất kho TASK-08.

### Tài liệu chưa đọc được hoặc không phải tài liệu nghiệp vụ

| File | Kết quả |
|---|---|
| [433837ccf15941fabed96150b0a51c72.pdf](../../App_Data/Documents/2026/11/433837ccf15941fabed96150b0a51c72.pdf) | PDF thực; chỉ kiểm tra được header/metadata. Chưa có bộ đọc PDF khả dụng để xác minh toàn văn |
| [e1ba6d6c9da44b74893c96adfd510bfd.pdf](../../App_Data/Documents/2026/11/e1ba6d6c9da44b74893c96adfd510bfd.pdf) | Tương tự; metadata có tiêu đề “BỘ GIÁO DỤC VÀ ĐÀO TẠO”, chưa đủ kết luận có/không liên quan vật tư |
| [fake-invalid.pdf](../../App_Data/Documents/fake-task03/fake-invalid.pdf) | Nội dung không phải PDF |
| [fake-oversized.pdf](../../App_Data/Documents/fake-task03/fake-oversized.pdf) | Fixture quá dung lượng, đầu file là byte zero, không có nội dung PDF đọc được |
| [fake-valid.pdf](../../App_Data/Documents/fake-task03/fake-valid.pdf) | Fixture chỉ có header/marker, không có nội dung trang nghiệp vụ |
| [fake-valid.docx](../../App_Data/Documents/fake-task03/fake-valid.docx) / [fake-valid.xlsx](../../App_Data/Documents/fake-task03/fake-valid.xlsx) | XML bên trong chỉ chứa marker `[FAKE-TASK03]`; không có yêu cầu nghiệp vụ |

Ngoài ra:

- `Rule.md` được nhiều nguồn viện dẫn nhưng **không có trong workspace hoặc danh sách file Git đã kiểm tra**. Đích liên kết tương đối từ [AGENTS.md](../../AGENTS.md) cũng không tồn tại.
- [wbs-ui.trx](../../tests/WbsUi.Tests/TestResults/wbs-ui.trx) là kết quả WBS cũ. Tên “Materials Staff” trong đó chỉ là một ca ma trận WBS, **không phải kiểm thử TASK-08**.
- Sáu JSON vận hành có dấu vết vật tư chỉ chứa số đếm/ID fixture; không tìm thấy quyết định nghiệp vụ mới.
- Giấy phép thư viện, cache trình duyệt, log cài SDK và đầu ra build không được coi là đặc tả dự án.

<a id="phan-iii"></a>
## PHẦN III — LỊCH SỬ VÀ PHIÊN BẢN

### 1. TASK-08 chưa có bộ phiên bản đặc tả hoàn chỉnh

Ba nguồn A01–A03 không ghi phiên bản/phê duyệt riêng. Lịch sử Git khả dụng cho ba file ghi nhận commit `3df94c6` ngày **21/11/2026**; không tìm thấy chuỗi phiên bản TASK-08 khác trong lịch sử đã kiểm tra.

### 2. Thay đổi và khác biệt có căn cứ

| Nội dung | Nguồn cũ | Bằng chứng hiện tại |
|---|---|---|
| Provider database | A01 và một số nguồn kiến trúc ghi SQL Server Express | [Program.cs](../../Program.cs) đăng ký SQLite; [project file](../../ConstructionProjectManagement.csproj) loại migration SQL Server khỏi biên dịch |
| Liên kết công việc/dự án | D14 từng ghi nhận thiếu kiểm tra | D15 ghi nhận đã sửa; [Service hiện tại](../../Services/MaterialService.cs) có kiểm tra |
| Mức hoàn thành | D02 ghi code DONE | Chính D02 vẫn ghi kiểm thử PARTIAL và chờ user test; không đủ để kết luận nghiệm thu |
| Quyền tài liệu vật tư | E01/E02/E03 có khác biệt | Chưa có căn cứ chọn một bản làm chuẩn cho mọi tình huống; càng không thể chuyển quyền sang kho |

### 3. Điểm cần chốt giữa hai sơ đồ TASK-08

- A02 đặt nhánh **không đủ tồn → từ chối** trước khi duyệt/xuất.
- A03 và mã nguồn kiểm tra đủ tồn tại bước **xuất**; bước duyệt hiện không kiểm tồn.

Đây là **khác biệt về mức mô tả/thời điểm kiểm tra**, cần chốt việc có được duyệt trước khi đủ tồn và có giữ chỗ tồn kho hay không. Chưa có căn cứ tự chọn phương án.

<a id="phan-iv"></a>
## PHẦN IV — TỔNG HỢP YÊU CẦU NGHIỆP VỤ

> Các nhóm mở rộng dưới đây là nội dung cần xác nhận, không mặc nhiên là chức năng đã được duyệt.

| Nhóm | Có căn cứ trong tài liệu | Còn thiếu/chưa quy định |
|---|---|---|
| Danh mục vật tư | Mã duy nhất, tên, đơn vị tính, tồn hiện tại, hoạt động/ngừng hoạt động — A01 | Nhóm/chủng loại, quy cách, đơn vị quy đổi, chuẩn hóa mã, thông số kỹ thuật |
| Quản lý kho | Có khái niệm tồn kho; C14 thể hiện tồn tại danh mục vật tư | Kho tổng/kho công trường, vị trí, người quản kho, tồn theo từng kho/dự án |
| Nhập vật tư | Chưa tìm thấy quy trình được đặc tả | Phiếu nhập, nguồn nhập, nhà cung cấp, đơn giá, xác nhận giao nhận |
| Xuất vật tư | Chỉ phiếu đã duyệt, đủ tồn; ghi giao dịch — A01/A03 | Người nhận, chứng từ xuất, xuất từng phần, hủy/đảo xuất, xử lý giao nhận |
| Yêu cầu/cấp phát | Gắn dự án, công việc tùy chọn, nhiều dòng; duyệt/từ chối — A01 | Ma trận người lập/người duyệt/người xuất; từ chối/gửi lại; thiếu hàng và giữ chỗ |
| Sử dụng vật tư | Nhật ký có ghi vật tư sử dụng — B09 | Tiêu hao định lượng, vật tư dư/hỏng, định mức, hao hụt và thu hồi |
| Điều chuyển/kiểm kê | **CHƯA CÓ QUY ĐỊNH** tìm thấy | Luồng điều chuyển, kiểm kê, chênh lệch, thẩm quyền điều chỉnh |
| Báo cáo | Xem tồn và phiếu gần đây; có chỉ số phiếu chờ trên Dashboard | Báo cáo nhập–xuất–tồn theo kỳ/kho/dự án, sử dụng, hao hụt, xuất báo cáo |

**Phê duyệt:** Chưa tìm thấy bằng chứng phê duyệt riêng cho các yêu cầu TASK-08 nêu trên. Các nội dung đã viết trong A01 được phân biệt với các mục định hướng chưa có quy định.

<a id="phan-v"></a>
## PHẦN V — QUY TẮC NGHIỆP VỤ TÌM THẤY

| Quy tắc/nội dung cần xác định | Kết quả có căn cứ |
|---|---|
| Mã vật tư duy nhất | **Có quy định:** A01 |
| Phiếu thuộc dự án đang hoạt động | **Có quy định:** A01; chưa có bảng ánh xạ trạng thái dự án cho TASK-08 |
| Công việc trên phiếu thuộc cùng dự án | **Có quy định:** B15/C21; mã hiện tại đã kiểm tra |
| Vật tư đang hoạt động khi thêm vào phiếu | **Có quy định:** A01 |
| Chỉ phiếu đã duyệt được xuất | **Có quy định:** A01/A03 |
| Không xuất vượt tồn | **Có quy định:** A01, C08, C10 |
| Trừ tồn và ghi giao dịch cùng transaction | **Có quy định:** A01 |
| Lưu người tạo, người duyệt, người xuất | **Có quy định:** A01; C10 yêu cầu người thực hiện/thời điểm giao dịch |
| Một vật tư dùng nhiều dự án | Thiết kế C14 và code **cho phép**; chưa thấy phát biểu nghiệp vụ/phê duyệt riêng |
| Tồn tập trung hay theo công trường | **CHƯA CÓ QUY ĐỊNH**; code hiện giữ một số tồn chung trên mỗi vật tư |
| Một dự án nhiều kho/kho phục vụ nhiều dự án | **CHƯA CÓ QUY ĐỊNH** |
| Ai tạo yêu cầu | **CHƯA CÓ MA TRẬN ĐẦY ĐỦ** |
| Ai duyệt | A01 nêu Materials Staff hoặc “người có quyền quản lý”; nhóm quản lý chưa được định nghĩa chi tiết |
| Ai xuất/ai nhận/ai xác nhận giao nhận | **CHƯA CÓ QUY ĐỊNH ĐẦY ĐỦ** |
| Cho phép tồn âm | Có cấm **xuất vượt tồn**; chưa có chính sách toàn cục cho mọi nghiệp vụ điều chỉnh/nhập/đảo |
| Lô, serial, hạn sử dụng | **CHƯA CÓ QUY ĐỊNH** |
| Vật tư hỏng/mất/dư/hao hụt | **CHƯA CÓ QUY ĐỊNH** |
| Hủy/điều chỉnh phiếu đã xác nhận | **CHƯA CÓ QUY ĐỊNH** |
| Xuất từng phần, giữ chỗ tồn | **CHƯA CÓ QUY ĐỊNH** |
| Tự duyệt, số cấp duyệt, hạn mức duyệt | **CHƯA CÓ QUY ĐỊNH TASK-08**; không kế thừa tự động từ hợp đồng/tài liệu |

<a id="phan-vi"></a>
## PHẦN VI — PHÂN QUYỀN TÁM CHỨC VỤ

### 1. Quyền thực tế tại Controller/endpoint

[MaterialsController](../../Controllers/MaterialsController.cs) áp dụng **một role gate chung** cho toàn bộ action.

Ký hiệu **Tất cả thao tác hiện có**: Xem danh sách, tạo/sửa danh mục, tạo yêu cầu, duyệt, từ chối, xuất.

| Chức vụ | Quyền được tài liệu TASK-08 quy định | Quyền thực tế tại Controller | Phạm vi dữ liệu thực tế |
|---|---|---|---|
| Admin | Chưa được định nghĩa chi tiết theo action | Tất cả thao tác hiện có | Danh mục toàn hệ thống; tối đa 100 phiếu gần nhất, không lọc dự án |
| Project Director | “Người có quyền quản lý” chưa được ánh xạ rõ | Như Admin | Như trên |
| Project Manager | Chưa có ma trận riêng | Như Admin | Không giới hạn theo dự án mình quản lý |
| Site Manager | Chưa có ma trận riêng | Như Admin | Không giới hạn theo membership |
| Supervising Engineer | Chưa có quyền TASK-08 được xác nhận | Bị role gate từ chối | Không vào được endpoint module |
| Worker | Chưa có quyền TASK-08 được xác nhận | Bị role gate từ chối | Không vào được endpoint module |
| Materials Staff | Được nêu tại nghiệp vụ duyệt/từ chối và Use Case | Tất cả thao tác hiện có | Không lọc theo membership/dự án |
| Client Representative | Chưa có quyền TASK-08 được xác nhận | Bị role gate từ chối | Không vào được endpoint module |

Ma trận mô tả tài khoản đơn vai trò. Chưa có kết luận riêng về chính sách kết hợp nhiều vai trò của TASK-08.

### 2. Theo từng lớp

- **UI:** [Menu chung](../../Views/Shared/_Layout.cshtml) hiển thị liên kết vật tư không theo role. Khi đã vào [trang danh sách](../../Views/Materials/Index.cshtml), các nút chỉ phụ thuộc trạng thái phiếu, chưa tách quyền tạo/duyệt/xuất.
- **Controller:** Có role gate và Anti-forgery trên action ghi; chưa có kiểm tra quyền theo bản ghi/dự án.
- **Service:** [Interface](../../Services/Interfaces/IMaterialService.cs) và [implementation](../../Services/MaterialService.cs) chưa tự xác minh role, tài khoản hoạt động hoặc membership. ID người thao tác chủ yếu dùng để lưu dữ liệu.
- **Dropdown:** [Nạp lựa chọn](../../Controllers/MaterialsController.cs) lấy mọi dự án chưa archive và mọi công việc chưa hủy; chưa lọc theo người dùng hoặc dự án đang chọn.
- **Phạm vi công trường/kho:** Chưa có mô hình kho/công trường riêng để thực thi.
- **Truy cập ngoài phạm vi:** Query hiện không lọc scope là bằng chứng tĩnh. **Chưa thực hiện thử nghiệm HTTP truy cập chéo hoặc khẳng định mã phản hồi runtime 403/302.**

Tên role thực tế có khoảng trắng theo [RoleNames](../../Models/RoleNames.cs), không mặc nhiên dùng chuỗi tên viết liền trong các tài liệu cũ.

<a id="phan-vii"></a>
## PHẦN VII — MỐI LIÊN HỆ VỚI CÁC TASK KHÁC

| Module | Tích hợp có căn cứ | Ranh giới cần giữ |
|---|---|---|
| TASK-01 | Người tạo/duyệt/xuất tham chiếu Identity User | Quyền kho không suy ra chỉ từ tên chức vụ hoặc hồ sơ nhân viên |
| TASK-02 | Phiếu và giao dịch thuộc dự án | Cần chốt scope membership, quyền toàn hệ thống, dự án đóng/chỉ đọc |
| TASK-03 | Có hợp đồng cung cấp, đối tác Supplier, danh mục hồ sơ Materials | **Không đồng nghĩa đã có mua hàng/phiếu nhập.** Quyền duyệt tài liệu không phải quyền duyệt kho |
| TASK-04 | Có thể truy từ công việc về WBS | Chưa có liên kết vật tư–WBS trực tiếp; không tự thêm định mức theo WBS |
| TASK-05 | Công việc tùy chọn phải cùng dự án với phiếu | Giữ kiểm tra đã có và liên kết lịch sử |
| TASK-06 | Có thể tham chiếu công việc/trao đổi tiến độ cung ứng | Chưa có quy định hoặc code tự tăng tiến độ khi xuất vật tư |
| TASK-07 | User/Employee, đội và membership cung cấp bối cảnh nhân sự | Phiếu hiện chưa có người nhận/đội nhận. Nghỉ việc không tự đồng nghĩa khóa User |
| TASK-09 | Thiết bị có vòng đời bàn giao/thu hồi riêng | Không gộp thiết bị với vật tư tiêu hao |
| TASK-10 | [Nhật ký](../../Models/ConstructionLog.cs) có trường vật tư sử dụng dạng văn bản | [Lưu nhật ký](../../Services/ConstructionLogService.cs) không tạo giao dịch hay trừ tồn |
| TASK-12 | [Chi phí dự án](../../Models/ProjectExpense.cs) hiện ghi nhận riêng | Chưa có quy định tự tính giá trị xuất kho hoặc phiếu mở chặn bàn giao |
| Dashboard | [Đếm phiếu vật tư chờ theo scope dự án](../../Services/DashboardService.cs) | Không phải báo cáo nhập–xuất–tồn đầy đủ |

Nguồn Supplier thực tế nằm trong [ContractModels](../../Models/ContractModels.cs) và [Task03Enums](../../Models/Task03Enums.cs); chưa tìm thấy liên kết Supplier với nghiệp vụ nhập kho vật tư.

<a id="phan-viii"></a>
## PHẦN VIII — ĐỐI CHIẾU MÃ NGUỒN

**Các trạng thái dưới đây đánh giá bằng chứng tĩnh, không phải kết quả PASS kiểm thử mới.**

- **COMPLETE:** Có đủ cơ chế nguồn cho quy tắc hẹp đang được đánh giá; không đồng nghĩa module đã nghiệm thu.
- **PARTIAL:** Đã có một phần, còn thiếu cơ chế hoặc kiểm soát liên quan.
- **CONFLICT:** Có điểm không khớp giữa yêu cầu/luồng hoặc cách nối mã nguồn.
- **NOT IMPLEMENTED:** Chưa tìm thấy triển khai trong phạm vi khảo sát; không mặc nhiên là yêu cầu đã được duyệt.
- **NEEDS VERIFICATION:** Chưa có bằng chứng đủ để kết luận.

| Nhóm yêu cầu | Trạng thái | Bằng chứng và giới hạn |
|---|---|---|
| Danh mục mã/tên/đơn vị/tồn/trạng thái | **PARTIAL** | [Model](../../Models/Material.cs), [ViewModel](../../ViewModels/MaterialViewModels.cs), [Service](../../Services/MaterialService.cs) có luồng lưu; còn vấn đề validation và sửa tồn trực tiếp |
| Chống trùng mã chính xác | **COMPLETE** trong phạm vi quy tắc hiện viết | Service kiểm tra và [DbContext](../../Data/ApplicationDbContext.cs) có unique index; chưa quy định hoa/thường/Unicode |
| Tạo yêu cầu gắn công việc cùng dự án | **COMPLETE** về kiểm tra liên kết | [Service](../../Services/MaterialService.cs) có guard; [test hiện hữu](../../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs) có 4 nhánh |
| Tạo phiếu nhiều dòng qua UI | **CONFLICT / PARTIAL** | Backend hỗ trợ nhiều dòng; action mặc định tìm view không tồn tại; UI khởi tạo một dòng, chưa có thao tác thêm dòng |
| Duyệt/từ chối từ Pending | **PARTIAL** | Có kiểm trạng thái tại [Service](../../Services/MaterialService.cs); chưa có matrix/scope/kiểm tra dự án đầy đủ |
| Chỉ phiếu Approved được xuất | **COMPLETE** về guard trạng thái | [IssueRequestAsync](../../Services/MaterialService.cs) có kiểm tra |
| Kiểm tồn, trừ tồn và tạo giao dịch cùng transaction | **COMPLETE** về cấu trúc thao tác xuất | Transaction bao trùm đọc phiếu, kiểm tồn, ghi tồn/giao dịch và commit; chưa chứng minh toàn bộ kịch bản đồng thời bằng test |
| Toàn bộ vòng đời xuất/cấp phát | **PARTIAL** | Chưa có receiver, kiểm tra scope/dự án đóng đầy đủ, quy trình điều chỉnh |
| Lưu người tạo/duyệt/xuất và thời điểm | **COMPLETE** về trường và thao tác ghi | Có trong [phiếu](../../Models/MaterialRequest.cs) và [giao dịch](../../Models/MaterialTransaction.cs); xác thực actor ở Service còn thiếu |
| Nhập kho | **NOT IMPLEMENTED** | [Enum](../../Models/MaterialTransactionType.cs) có Receipt nhưng chưa tìm thấy đường xử lý Receipt |
| Kho/công trường, điều chuyển, kiểm kê, định mức, hao hụt | **NOT IMPLEMENTED** | Chưa tìm thấy entity/Service/endpoint/UI tương ứng; đồng thời chưa có yêu cầu được chốt |
| Báo cáo nhập–xuất–tồn và lịch sử giao dịch trên UI | **NOT IMPLEMENTED** | Hiện chỉ thấy tồn danh mục và phiếu gần đây |
| Phân quyền TASK-08 đủ ba lớp | **PARTIAL** | Role gate chung ở Controller; chưa có cơ chế quyền/scope tại Service |
| Schema/migration thực tế của DB đang chạy | **NEEDS VERIFICATION** | Đợt khảo sát không mở kết nối DB, không kiểm lịch sử migration thực tế |

### 1. Cấu trúc dữ liệu hiện có

Bốn entity lõi:

- [Material](../../Models/Material.cs).
- [MaterialRequest](../../Models/MaterialRequest.cs).
- [MaterialRequestItem](../../Models/MaterialRequestItem.cs).
- [MaterialTransaction](../../Models/MaterialTransaction.cs).

[Trạng thái phiếu](../../Models/MaterialRequestStatus.cs) hiện có đúng bốn giá trị: **Pending, Approved, Rejected, Issued**. Chưa có trạng thái xuất một phần, hủy hoặc hoàn trả.

Cấu hình nguồn có unique mã vật tư, unique vật tư trong một phiếu, precision số lượng và các FK. **Không nên hiểu cấu hình precision là SQLite tự cưỡng chế đầy đủ độ dài/độ chính xác như SQL Server.**

### 2. Migration

- [InitialSqlite](../../Migrations/20261111092125_InitialSqlite.cs) tạo bốn bảng vật tư.
- Không tìm thấy migration SQLite sau đó thay đổi trực tiếp bốn bảng này trong phần thao tác migration.
- [AddMaterialsManagement của SQL Server](../../Migrations.SqlServer/20261111083936_AddMaterialsManagement.cs) là lịch sử, không phải migration đang được compile cho SQLite.
- Không thực hiện migration hoặc kết luận trạng thái applied/pending của DB hiện tại.

### 3. Kiểm thử hiện có

Tìm thấy:

1. Một Theory với **4 trường hợp** kiểm tra công việc không chọn/cùng dự án/khác dự án/không tồn tại.
2. [Test migration TASK-06](../../tests/ConstructionProjectManagement.Tests/Task06MigrationTests.cs) kiểm tra bảo toàn liên kết công việc của phiếu vật tư.

**Chưa tìm thấy bộ test chuyên biệt cho duyệt/xuất kho, tồn không đủ, rollback nhiều dòng, ma trận tám vai trò hoặc xung đột sửa tồn. Không chạy lại test trong khảo sát này.**

<a id="phan-ix"></a>
## PHẦN IX — CÁC VẤN ĐỀ VÀ KHOẢNG TRỐNG

### 1. Critical

**Chưa có phát hiện đủ bằng chứng để xếp Critical.** Không nâng mức nghiêm trọng chỉ vì thiếu đặc tả hoặc chưa chạy runtime.

### 2. High

| Mã | Vấn đề | Dẫn chứng |
|---|---|---|
| H01 | **Tên view tạo yêu cầu không khớp action** | [Action](../../Controllers/MaterialsController.cs) dùng view mặc định của CreateRequest, nhưng [thư mục view](../../Views/Materials) chỉ có [Request.cshtml](../../Views/Materials/Request.cshtml), không có `CreateRequest.cshtml`; không tìm thấy cấu hình đổi vị trí tra cứu |
| H02 | **Phạm vi dự án chưa được thực thi trong module vật tư** | [Index](../../Controllers/MaterialsController.cs) và các thao tác Service không lọc membership/scope; năm role dùng chung quyền. Cần chốt ngoại lệ toàn hệ thống trước khi sửa |
| H03 | **Chưa kiểm soát đầy đủ dự án đóng/chỉ đọc** | [Tạo phiếu](../../Services/MaterialService.cs) chỉ kiểm chưa archive; duyệt/xuất không kiểm lại dự án. Trạng thái Completed/Cancelled chưa được chặn riêng |
| H04 | **Sửa danh mục có thể ghi đè tồn và không tạo giao dịch** | [Form](../../Views/Materials/_Form.cshtml) cho nhập tồn; [Service](../../Services/MaterialService.cs) gán trực tiếp giá trị gửi lên |
| H05 | **Yêu cầu nhiều dòng chưa được hoàn thiện ở UI** | [GET khởi tạo một dòng](../../Controllers/MaterialsController.cs); [view](../../Views/Materials/Request.cshtml) chỉ lặp số dòng có sẵn; chưa thấy cơ chế thêm/xóa dòng |

**Rủi ro cụ thể của H04:** Một form sửa mở khi tồn là 10; thao tác xuất khác giảm còn 5; form cũ lưu lại có thể đặt tồn về 10. Đây là rủi ro suy ra trực tiếp từ đường ghi hiện tại, **chưa chạy kịch bản runtime**.

Không kết luận thao tác xuất tự nó bị double-issue chỉ vì thiếu concurrency token: thao tác xuất hiện đã nằm trong transaction; cần kiểm thử đúng hành vi SQLite.

### 3. Medium

| Mã | Vấn đề/khoảng trống | Dẫn chứng |
|---|---|---|
| M01 | Chưa có đặc tả/matrix TASK-08 đủ để quyết định quyền theo action, tự duyệt, hạn mức, scope | A01 chỉ nêu Materials Staff hoặc người có quyền quản lý |
| M02 | Validation danh mục chưa đồng bộ với giới hạn entity; Service chưa chuyển lỗi unique cạnh tranh thành lỗi nghiệp vụ | [ViewModel](../../ViewModels/MaterialViewModels.cs) so với [Model](../../Models/Material.cs) và thao tác lưu |
| M03 | Thiếu lịch sử điều chỉnh tồn và UI tra cứu giao dịch; chưa rõ quy tắc bất biến lịch sử vật tư | Chỉ đường xuất tạo giao dịch; lưu danh mục không tạo audit/giao dịch |
| M04 | Thiếu kiểm thử nghiệp vụ kho và đồng thời | Các test tìm được mới chứng minh liên kết công việc/dự án và bảo toàn FK |
| M05 | Lỗi validation ở một số ô có thể không được hiển thị rõ | Các [form vật tư](../../Views/Materials) dùng summary ModelOnly, chưa có thông báo theo tất cả trường và chưa gắn validation scripts |

### 4. Low

- Tài liệu kiến trúc/provider và trạng thái triển khai có phần lỗi thời.
- Trạng thái phiếu ở [danh sách](../../Views/Materials/Index.cshtml) đang hiển thị tên enum thô.
- Menu hiển thị cho cả vai trò không vào được module.
- Nhiều nguồn viện dẫn `Rule.md` nhưng file chuẩn này chưa có trong phạm vi khảo sát.

<a id="phan-x"></a>
## PHẦN X — ĐỀ XUẤT HOÀN THIỆN

**Chỉ đề xuất, chưa thực hiện:**

1. **Chốt phạm vi TASK-08:** Chỉ danh mục/yêu cầu/xuất hiện tại, hay bổ sung nhập kho, nhiều kho, kiểm kê, điều chuyển; phân biệt với mua sắm và kế toán.
2. **Chốt ma trận tám vai trò theo action:** Xem danh mục, xem phiếu, lập, duyệt, từ chối, xuất, nhận, điều chỉnh và báo cáo; xác định scope từng vai trò.
3. **Chốt mô hình tồn:** Tập trung hay theo kho/dự án; tồn đầu kỳ, giữ chỗ, đơn vị và làm tròn; cấm âm áp dụng ở những nghiệp vụ nào.
4. **Chốt vòng đời phiếu:** Thiếu hàng, duyệt trước khi đủ tồn, xuất từng phần, từ chối/gửi lại, hủy/đảo/điều chỉnh sau xác nhận.
5. **Chốt tích hợp:** Người nhận là User/Employee/đội; chứng từ theo dự án hay theo phiếu; nhật ký sử dụng có tạo tiêu hao hay chỉ ghi chú; phiếu mở có ảnh hưởng bàn giao không.
6. **Xác định bộ tài liệu có hiệu lực:** Xử lý các bản phân quyền tài liệu khác nhau, bổ sung nguồn `Rule.md`, đọc toàn văn hai PDF chưa xác minh.
7. Sau khi nghiệp vụ được chấp thuận mới lập kế hoạch sửa kỹ thuật và test trên SQLite tạm: Ưu tiên H01–H05, giao dịch nhiều dòng, rollback, scope, dự án đóng, sửa tồn cũ và ma trận role.

Không tự đưa các nghiệp vụ chưa được chốt vào phạm vi triển khai.

<a id="phan-xi"></a>
## PHẦN XI — KẾT LUẬN

1. **Tài liệu hiện có:** Một mô tả nghiệp vụ TASK-08 rút gọn, hai sơ đồ trực tiếp và 68 tài liệu liên quan/lịch sử/kiến trúc.
2. **Đã có đặc tả đầy đủ chưa:** **Chưa.** Đặc biệt thiếu phân quyền chi tiết, mô hình kho, nhập kho, điều chỉnh và vòng đời ngoại lệ.
3. **Nghiệp vụ có căn cứ:** Mã duy nhất; phiếu gắn dự án; vật tư hoạt động; công việc cùng dự án; duyệt trước xuất; không xuất vượt tồn; transaction và lưu người thực hiện. **Chưa xác nhận được phê duyệt riêng cho TASK-08.**
4. **Nghiệp vụ chưa rõ:** Scope, người lập/duyệt/xuất/nhận, tự duyệt, tồn theo kho/dự án, giữ chỗ, xuất từng phần, nhập/hoàn/điều chỉnh và báo cáo.
5. **Nội dung khác biệt/mâu thuẫn:** Provider cũ/mới; thời điểm kiểm tồn giữa sơ đồ và code; các bản phân quyền tài liệu; mô tả hoàn thành so với bằng chứng hiện tại.
6. **Mã nguồn đã triển khai:** Khung danh mục, yêu cầu, duyệt/từ chối, xuất và giao dịch; nhưng **chưa thể đánh giá toàn luồng COMPLETE**, đặc biệt do view tạo phiếu, UI nhiều dòng, scope và đường sửa tồn.
7. **Đủ cơ sở xây dựng đặc tả hoàn chỉnh chưa:** **Đủ cơ sở lập dự thảo có truy vết và danh sách quyết định cần chốt; chưa đủ cơ sở coi toàn bộ nghiệp vụ mở rộng đã được duyệt để code/migrate.**

**Giới hạn còn lại:** Chưa đọc được toàn văn hai PDF thực, chưa có nguồn `Rule.md`, chưa xác minh runtime/DB. Vì vậy, báo cáo này **không tuyên bố đã đọc toàn bộ nội dung mọi tài liệu hoặc đã kiểm thử TASK-08 đạt**.

**Trạng thái thực hiện:** Khảo sát ban đầu không thay đổi hệ thống. Lần tổng hợp này chỉ tạo file báo cáo theo yêu cầu; không triển khai các đề xuất, không thay đổi database hoặc mã nguồn ứng dụng.
