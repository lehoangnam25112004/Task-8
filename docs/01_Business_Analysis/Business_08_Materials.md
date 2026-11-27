# Nghiệp vụ 08 — Quản lý vật tư

## Nguồn chuẩn hiện hành

Triển khai theo ba đặc tả v1.0 và chín quyết định làm rõ được ghi tại
[README — TASK-08](../../README.md#task-08--quản-lý-vật-tư):

- [Nghiệp vụ](../../../c_t_nghi_p_v_task_08_qu_n_l_v_t_t.md).
- [Ma trận tám chức vụ](../../../ma_tr_n_ph_n_quy_n_v_s_d_ng_8_ch_c_v_task_08.md).
- [Kiến trúc và kiểm thử](../../../ki_n_tr_c_d_li_u_h_th_ng_v_k_ho_ch_ki_m_th_task_08.md).

## Mục tiêu

Quản lý danh mục vật tư, tồn kho và quy trình yêu cầu, duyệt, xuất vật tư theo dự án/công việc.

## Phạm vi triển khai

- Danh mục vật tư gồm mã, tên, đơn vị tính, tồn kho và trạng thái.
- Tạo phiếu yêu cầu gắn với dự án, tùy chọn công việc và nhiều dòng vật tư.
- Admin/Project Director có scope toàn hệ thống; Materials Staff có membership active và PM chính
  duyệt/từ chối theo phạm vi. Người lập không tự duyệt/từ chối, kể cả Admin/Project Director.
- Chỉ Admin/Project Director/Materials Staff được xuất trong scope; PM đơn vai trò không xuất.
- Chỉ phiếu đã duyệt mới được xuất.
- Khi xuất, hệ thống kiểm tra đủ tồn kho, trừ tồn kho và lưu giao dịch.

## Quy tắc dữ liệu

- Mã và tên chuẩn hóa là duy nhất. Tên so trùng Trim/Unicode FormC/UpperInvariant, không bỏ dấu.
- Tồn chung toàn hệ thống, không sửa qua cập nhật danh mục. Tồn đầu dương bắt buộc gắn dự án mở,
  ghi Receipt và audit trong transaction. Không thêm luồng nhập/điều chỉnh về sau trong đợt này.
- Phiếu phải liên kết với dự án đang hoạt động.
- Chỉ vật tư đang hoạt động được đưa vào phiếu.
- Không xuất vượt tồn kho; cập nhật tồn kho và giao dịch trong cùng transaction.
- Lưu người tạo, người duyệt và người thực hiện xuất.
- Mọi thao tác Service kiểm actor active và role Identity hiện hành; không tin role từ client/cookie cũ.
- Dự án Completed/Cancelled/lưu trữ chặn ghi, kể cả Admin. Công việc trên phiếu phải cùng dự án.
- Phiếu Pending chỉ người lập còn quyền/scope hoặc Admin/Project Director được sửa; không đổi ProjectId.
- Xuất ghi số lượng âm, tồn trước/sau, người nhận/ghi chú/chứng từ tùy chọn và audit; rollback toàn bộ
  khi thiếu tồn hoặc xung đột. Giao dịch legacy giữ nguyên dấu, tồn trước/sau chưa biết để null.

## Màn hình

- `/Materials`: danh mục, tồn kho chung và phiếu trong scope; Worker chỉ thấy danh mục cơ bản, không thấy tồn/phiếu.
- `/Materials/Create`: thêm vật tư.
- `/Materials/Edit/{id}`: cập nhật vật tư.
- `/Materials/CreateRequest`: tạo phiếu nhiều dòng.
- `/Materials/EditRequest/{id}`: sửa phiếu Pending đúng quyền, thêm/xóa dòng và lọc công việc theo dự án.
- `/Materials/Details/{id}`: chi tiết, duyệt/từ chối/xuất với nút đúng quyền/trạng thái.
- `/Materials/History`: giao dịch và audit đúng scope; SE/Worker/Client không được truy cập.

## An toàn và kiểm thử

Hiện dùng SQLite. Migration `Task08MaterialsCompletion` có guard `CPMS_ALLOW_TASK08_MIGRATION`;
không tự áp dụng lên DB chính. Chỉ thử nâng cấp trên SQLite độc lập và chỉ cho phép nâng cấp DB
thực sau backup, preflight, thử bản sao và phê duyệt; xem README.

Thông tin `AddMaterialsManagement`/SQL Server Express trong phiên bản cũ là lịch sử, không chứng minh
schema hoặc kết quả runtime hiện hành. Xem test TASK-08 trong các thư mục test Service/migration và UI;
không coi kế hoạch test hoặc báo cáo cũ là kết quả chạy mới.
