# TASK-10 — Câu hỏi nghiệp vụ cần người dùng quyết định

Các khuyến nghị dưới đây chỉ là phương án thảo luận, **chưa được người dùng chốt**, không cấp quyền hay thay đổi hệ thống. Bối cảnh hiện trạng xem [05](05_TASK10_BUSINESS_PROCESS_ANALYSIS.md), [06](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md), [07](07_TASK10_GAP_AND_RISK_ANALYSIS.md).

## A. Phạm vi Incident

**A1. Những sự kiện nào phải quản lý?** Hiện chỉ có một Incident chung.
- A: chỉ sự cố kỹ thuật/chất lượng; ưu ít trường, nhược bỏ sót an toàn/vật tư/thiết bị. B: bao gồm an toàn, tai nạn/near miss, chất lượng, kỹ thuật, tiến độ, vật tư, thiết bị; ưu cái nhìn thống nhất, nhược dữ liệu nhạy cảm/phân quyền phức tạp. C: chỉ liên kết hệ thống an toàn bên ngoài; ưu không trùng, nhược phụ thuộc tích hợp.
- Khuyến nghị B với phân loại và quyền dữ liệu nhạy cảm riêng; xác nhận hệ thống nguồn cho safety.

**A2. Thông tin sự kiện và liên quan?** Chọn bắt buộc/tùy chọn cho mã, thời gian xảy ra khác CreatedAt, địa điểm/site, người liên quan/nhân chứng, đội, ảnh, tác động và ai được xem. A: tối thiểu; ưu nhanh, nhược thiếu chứng cứ. B: bộ tối thiểu + trường theo loại; ưu cân bằng, nhược cần cấu hình. Khuyến nghị B.

## B. Phân loại và mức nghiêm trọng

**B1. Category, severity, priority và cảnh báo khẩn khác nhau thế nào?** `Priority` hiện có bốn giá trị, không có severity.
- A: dùng một mức chung; ưu đơn giản, nhược nhầm mức ảnh hưởng và độ gấp. B: category + severity + priority độc lập; ưu đánh giá rõ, nhược nhiều dữ liệu. Khuyến nghị B; người dùng cung cấp định nghĩa, ngưỡng, ai phân loại và kênh/người nhận cảnh báo Critical.

## C. Điều tra, xử lý và đóng Incident

**C1. Lifecycle, trách nhiệm và bằng chứng đóng?** Open hiện chưa có đường xử lý/đóng.
- A: Open → InProgress → Resolved → Closed; ưu tương thích enum, nhược ít chi tiết điều tra. B: thêm các bước điều tra, khắc phục và xác minh; ưu truy vết, nhược dài hơn. Khuyến nghị A kèm nhật ký điều tra/khắc phục/xác minh trước, thêm bước nếu cần.
- Cần chốt người điều tra, nguyên nhân gốc, xử lý tức thời, hành động phòng ngừa, deadline, người xử lý, việc xác minh độc lập, điều kiện đóng/mở lại, sự cố chưa xử lý có được đóng không, và xử lý người phụ trách nghỉ việc. Mỗi quyết định cần áp dụng theo mức nghiêm trọng nếu khác nhau.

**C2. Sự cố nghiêm trọng cảnh báo/leo thang ra sao?** A: hiển thị dashboard; ưu ít tích hợp, nhược dễ bỏ lỡ. B: cảnh báo trong ứng dụng và gửi email/đầu mối trực; ưu chủ động, nhược cần vận hành/đảm bảo gửi. Khuyến nghị B sau khi chốt ngưỡng, người nhận, SLA và quy trình thực tế; không coi phần mềm thay thế quy trình an toàn công trường.

## D. Phạm vi RFI

**D1. RFI bao gồm làm rõ thiết kế/bản vẽ/thông số và yêu cầu tài liệu hay chỉ kỹ thuật?** A: chỉ kỹ thuật; ưu rõ ranh giới, nhược cần phân luồng yêu cầu khác. B: một loại RFI nhiều category; ưu thống nhất, nhược trùng Document Request. Khuyến nghị A và liên kết tài liệu, contract change riêng.

**D2. Quy trình và tác động tiến độ?** A: Open → Answered → Closed; ưu tương thích, nhược thiếu trao đổi. B: có phân công, hỏi thêm, xác nhận, hủy; ưu đủ kiểm soát, nhược nhiều trạng thái. Khuyến nghị B theo số bước thực sự cần; chốt mã, deadline, overdue, tài liệu tham chiếu và liên kết Incident/NCR. RFI chặn task: A không tự chặn, B chỉ khi đánh dấu blocker và được người có quyền xác nhận; khuyến nghị B, không mặc định mọi RFI chặn.

## E. Người tạo, người nhận, phản hồi RFI

**E1. Ai được tạo, nhận, chuyển tiếp, trả lời và xác nhận?** A: bất kỳ Quality manager trong scope như hiện tại; ưu nhanh, nhược không rõ trách nhiệm. B: chỉ người được phân công/nhóm được giao trả lời, người yêu cầu hoặc người độc lập xác nhận; ưu rõ trách nhiệm, nhược cần quy trình thay thế. Khuyến nghị B với cơ chế ủy quyền và xử lý người nghỉ việc.

**E2. Phản hồi nhiều vòng và tự xác nhận?** A: sửa đè như hiện tại; ưu đơn giản, nhược mất lịch sử. B: append-only nhiều vòng, phân biệt tác giả và người xác nhận; ưu truy vết, nhược tăng dữ liệu. Khuyến nghị B; chốt có cho người tạo tự trả lời/tự đóng, cho chỉnh sửa sau xác nhận, và phạm vi CR.

## F. Quy trình Inspection

**F1. Khi nào tạo/kiểm tra và có cần phân tách trách nhiệm?** Hiện inspection theo task RequiresInspection, request mới nhất tác động lifecycle.
- A: giữ tạo khi chuyển 100%; ưu tương thích TASK-06, nhược không hỗ trợ kiểm tra sớm. B: bổ sung inspection độc lập trước 100% nhưng chỉ acceptance được duyệt mới đổi lifecycle; ưu linh hoạt, nhược cần loại và quy tắc mới. Khuyến nghị B nếu thực tế cần kiểm tra giai đoạn, đồng thời giữ đường cũ.
- Chốt người yêu cầu, inspector, lịch hẹn, người chứng kiến, tiêu chí/checklist, evidence, xác minh độc lập, xử lý request cũ pending, concurrency và không thay đổi lịch sử legacy.

**F2. Requester có được tự inspect hoặc xác nhận?** A cho phép; ưu vận hành nhỏ gọn, nhược thiếu độc lập. B cấm theo từng loại/mức rủi ro, có quy trình thay thế; ưu kiểm soát, nhược cần đủ người. Khuyến nghị B cho nghiệm thu quan trọng; định nghĩa ngoại lệ và audit.

## G. Phạm vi nghiệm thu

**G1. Các cấp nghiệm thu cần quản lý?** A: chỉ task hiện có; ưu ít thay đổi, nhược không đại diện WBS/giai đoạn/dự án. B: task và WBS/giai đoạn/dự án; ưu bao phủ, nhược quan hệ/lifecycle phức tạp. C: thêm vật tư/thiết bị; ưu liên thông, nhược trùng quy trình TASK-08/09. Khuyến nghị B theo từng giai đoạn triển khai; C chỉ khi xác nhận quy trình và chủ dữ liệu.

**G2. Nghiệm thu nội bộ và khách hàng có mấy bước?** A: một kết quả chung như hiện tại; ưu nhanh, nhược không phân biệt xác nhận các bên. B: nội bộ rồi khách hàng khi áp dụng; ưu rõ trách nhiệm, nhược cần role/biên bản. Khuyến nghị B tùy loại công việc; chốt CR tham gia, biên bản, chữ ký và quan hệ handover/archive.

## H. Tiêu chí đạt/không đạt

**H1. Kết quả và điều kiện hoàn thành?** A: Pending/Passed/Failed; ưu tương thích, nhược không mô tả chấp nhận có điều kiện. B: bổ sung Accepted with Comments/Rejected/Reinspection; ưu thực tế, nhược cần định nghĩa chuyển trạng thái. Khuyến nghị B chỉ khi định nghĩa rõ tiêu chí bắt buộc, ai đánh giá, ghi chú/bằng chứng, và tác động Completed/NeedsRework.

**H2. Checklist và kiểm tra lại?** A: kết quả tổng + corrective text; ưu đơn giản, nhược không truy vết từng tiêu chí. B: checklist theo mẫu/phiên bản + kết quả từng mục và vòng kiểm tra; ưu kiểm chứng, nhược quản trị mẫu. Khuyến nghị B cho hạng mục cần kiểm soát; xác định có bắt buộc tất cả mục đạt và ảnh hưởng điều kiện quá hạn/dependency.

## I. Punch List và xử lý lỗi

**I1. Tồn tại, khắc phục và đóng?** A: corrective text hiện có; ưu ít thay đổi, nhược không phân công/theo dõi hạn. B: punch item gắn inspection và tùy chọn task khắc phục; ưu trách nhiệm/lịch sử, nhược thêm workflow. Khuyến nghị B; chốt ai tạo, người xử lý, deadline, chứng cứ, xác minh, kiểm tra lại và có được đóng khi còn item mở.

**I2. Nguồn việc khắc phục?** A: punch item độc lập; ưu gọn, nhược có hai danh sách việc. B: liên kết Task hiện có khi cần, không tự tạo; ưu tránh task thừa, nhược cần đối chiếu. C: tự tạo Task bắt buộc; ưu điều phối, nhược ảnh hưởng WBS/progress. Khuyến nghị B và giữ Task là nguồn trạng thái công việc.

## J. Liên kết TASK-02 đến TASK-09

**J1. Project/site và scope?** A: một project với Location text; ưu tương thích, nhược không phân quyền nhiều site. B: tạo Site và scope riêng; ưu quản lý nhiều công trường, nhược migration/phân quyền. Khuyến nghị A nếu mỗi project chỉ cần một địa điểm, B nếu có yêu cầu site thực tế. Chốt PM/PD chịu trách nhiệm, membership kết thúc, dự án đóng/archived và xử lý hồ sơ tồn đọng.

**J2. Tài liệu, công việc, nhật ký?** A: chỉ lưu text/URL; ưu nhanh, nhược khó kiểm soát phiên bản/quyền. B: liên kết ProjectDocument/DocumentVersion và tùy chọn Task/WBS/ConstructionLog; ưu tái sử dụng và truy vết, nhược phải kiểm tra cả hai scope. Khuyến nghị B; chốt phiên bản cố định hay mới nhất, quyền download, bảo mật và tác động blocker.

**J3. HR, vật tư và thiết bị?** A: chỉ tham chiếu, không tự đổi trạng thái/tồn; ưu không phá TASK-07..09, nhược cần thao tác riêng. B: tự động tạo/giao dịch/đổi trạng thái theo kết quả; ưu đồng bộ, nhược coupling và nguy cơ phá invariant. Khuyến nghị A trước; chốt người/đội/nhân chứng, vật tư đầu vào, thiết bị hỏng, bảo trì/inspection thiết bị và khi nào phải ngăn sử dụng.

## K. Data model và trạng thái

**K1. Mô hình dữ liệu và hồ sơ cũ?** A: mở rộng 4 entity hiện có; ưu tương thích, nhược khó biểu diễn vòng trao đổi/checklist. B: giữ entity gốc, thêm lịch sử/quan hệ riêng khi cần; ưu tương thích và truy vết, nhược migration phức tạp. Khuyến nghị B, chốt mã duy nhất theo project hay toàn hệ thống, ID, FK, enum, attachment, độ dài, validation, index và migration/legacy.

**K2. Audit, đồng thời và xóa?** A: cập nhật tại chỗ, xóa cứng; ưu đơn giản, nhược mất dấu. B: optimistic concurrency, audit append-only, không xóa cứng hồ sơ phát sinh, sửa bằng phiên bản/luồng điều chỉnh; ưu toàn vẹn, nhược tốn lưu trữ. Khuyến nghị B; chốt retention, quyền xem audit, transaction, xử lý sau duyệt và quy tắc reopen.

## L. Ma trận phân quyền tám chức vụ

**L1. Người dùng hãy xác nhận ma trận hành động cho từng role Admin, PD, PM, SM, SE, Worker, MS, CR:** view/create/edit/submit/assign/review/respond/inspect/verify/approve/confirm/close/reopen/report cho **từng** Incident, RFI, inspection và acceptance. A: giữ nhóm quản lý hiện tại; ưu tương thích, nhược quyền quá rộng theo trách nhiệm. B: phân quyền theo hành động và trách nhiệm/project; ưu tối thiểu quyền, nhược cấu hình phức tạp. Khuyến nghị B, không mặc định Admin là người phê duyệt cuối.

**L2. Quy tắc scope và đa vai trò?** A: hợp quyền trong project scope client như code hiện tại; ưu tương thích, nhược tài khoản có CR vẫn có thể ghi. B: CR luôn chỉ đọc; ưu bảo vệ phía khách hàng, nhược hạn chế tài khoản kiêm nhiệm. C: tách phiên/ngữ cảnh vai trò được chọn; ưu minh bạch, nhược UX phức tạp. Khuyến nghị B nếu cần phân tách khách hàng/nội bộ, nhưng cần người dùng chốt và đánh giá hồi quy TASK-05/06. Chốt scope project/site/task/assigned recipient, vai trò inactive, dự án chỉ đọc và tránh tự duyệt.

## M. Báo cáo và Dashboard

**M1. Chỉ số, tìm kiếm và cảnh báo?** A: thống kê PendingInspection hiện có; ưu ít thay đổi, nhược thiếu Incident/RFI/SLA. B: danh sách có lọc project/site/status/severity/assignee/deadline, dashboard và cảnh báo quá hạn/khẩn; ưu vận hành, nhược cần kiểm soát scope và chất lượng dữ liệu. Khuyến nghị B theo quyền từng role; chốt số liệu, drill-down, phân trang, export, lịch sử và retention.
