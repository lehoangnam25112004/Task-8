# 08 — Câu hỏi nghiệp vụ cần người dùng quyết định

**42 câu, đều chưa chốt.** Mỗi lựa chọn là gợi ý; ưu/nhược và khuyến nghị chỉ phục vụ thảo luận, không thay quyết định. Hiện trạng xem [audit](02_TASK10_CODEBASE_AUDIT.md), [quan hệ](04_TASK10_CROSS_MODULE_ANALYSIS.md), [quyền](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md). Quyền dự án, thiết bị và tài liệu hiện không đồng nhất; không tự lấy chính sách một module áp cho module khác.

## 1. Phạm vi và mục tiêu nhật ký

**Q01. Nhật ký phục vụ điều hành nội bộ hay là hồ sơ chính thức cần ký/xác nhận?** A. Nội bộ (nhanh/ít kiểm soát); B. Hồ sơ chính thức (truy vết tốt/nhiều bước); C. Phân loại cả hai (linh hoạt/phức tạp). Đề xuất B nếu cần làm căn cứ hồ sơ; xác nhận yêu cầu pháp lý và đối tượng dùng.

**Q02. Phạm vi giai đoạn đầu nên là gì?** A. Nội dung chung + hoạt động + minh chứng (gọn/chưa chi tiết nguồn lực); B. Thêm nhân lực, thiết bị, vật tư có cấu trúc (đủ hơn/phát triển lớn); C. Chỉ giữ form hiện tại (nhanh/khó tổng hợp). Đề xuất A và thứ tự bổ sung B theo nhu cầu.

## 2. Cấu trúc nhật ký

**Q03. Đơn vị ghi là gì, một nhật ký có nhiều hoạt động/đội/thiết bị/vật tư?** A. Project-ngày với nhiều dòng (tổng hợp/đồng thời phức tạp); B. Project-site-ca-ngày với nhiều dòng (chi tiết/cần site-ca); C. Một hoạt động một log (đơn giản/nhiều bản ghi). Đề xuất B nếu thực sự có nhiều site/ca, nếu không A.

**Q04. Số/mã nhật ký và quy tắc trùng ngày/ca?** A. ID hệ thống, cho nhiều log (linh hoạt/dễ trùng); B. Mã duy nhất và một log theo khóa thống nhất (rõ/cần xử lý dữ liệu cũ); C. Cho nhiều log kèm cảnh báo trùng (linh hoạt/không ngăn trùng). Đề xuất C trước khi chốt khóa theo Q03; trường hợp đồng thời phải xử lý ở DB.

**Q05. Sửa Project của nhật ký đã tạo và record cũ trùng ngày như thế nào?** A. Cho sửa (tiện/dễ sai liên kết); B. Cố định project, sửa qua hủy/đính chính có lý do (an toàn/cần thao tác); C. Chỉ sửa khi nháp chưa liên kết (dung hòa/cần workflow). Đề xuất C, không tự gộp hay xóa log cũ.

## 3. Thông tin công trường

**Q06. Mô hình công trường/vị trí?** A. Dùng `Project.Location` text (nhanh/không phân site); B. Danh mục site thuộc project và vị trí chi tiết text (lọc tốt/cần quản trị); C. Chỉ vị trí text trên activity (linh hoạt/không chuẩn hóa). Đề xuất B nếu dự án có nhiều site, ngược lại C.

**Q07. Ca làm việc và ca qua đêm gắn ngày nào?** A. Ngày bắt đầu (đơn giản/ca qua ngày dễ hiểu khác); B. Ngày kết thúc (thuận tổng kết/khác thực tế đầu ca); C. Lưu start/end và ngày nghiệp vụ được chọn (đủ kiểm soát/thêm validation). Đề xuất C, chốt múi giờ tại Q40.

## 4. Hoạt động thi công

**Q08. Có bắt buộc Task/WBS cùng dự án cho từng hoạt động?** A. Bắt buộc Task và suy WBS từ Task (nhất quán/chặn việc phát sinh); B. Task tùy chọn, bắt lý do khi không có (linh hoạt/giảm tính chuẩn); C. Text tự do (dễ nhập/không liên kết). Đề xuất B; xử lý Task đã đóng/archived cần quy định.

**Q09. Hoạt động cần start/end, vị trí, kết quả và nhóm hoàn thành/đang làm/tạm dừng?** A. Tất cả bắt buộc (đầy đủ/nặng nhập); B. Chỉ việc, kết quả và thời gian tùy chọn theo loại (nhanh/có thiếu dữ liệu); C. Tường thuật text (dễ/khó thống kê). Đề xuất B; xác định trường bắt buộc khi gửi.

## 5. Khối lượng và tiến độ

**Q10. Khối lượng cần theo task/activity, đơn vị và kế hoạch như thế nào?** A. Không ghi số (nhẹ/không so sánh); B. Ghi lượng thực tế và đơn vị, kế hoạch lấy từ nguồn được chốt (có đối chiếu/cần master); C. Tự tạo kế hoạch trong nhật ký (độc lập/trùng module). Đề xuất B; code hiện tại không chứng minh đã có nguồn kế hoạch khối lượng.

**Q11. Vượt kế hoạch hoặc nhập sửa số lượng xử lý thế nào?** A. Chặn (an toàn/có thể không phản ánh thực tế); B. Cho phép kèm lý do/cảnh báo (phản ánh thực tế/cần kiểm tra); C. Cho tự do (nhanh/rủi ro). Đề xuất B và chốt ngưỡng, số thập phân, đơn vị.

**Q12. Nhật ký có được cập nhật %/trạng thái TASK06?** A. Chỉ tham chiếu/đối chiếu (tách trách nhiệm/cần cập nhật riêng); B. Người có quyền chủ động gửi lệnh riêng qua ProgressService (liên kết tốt/cần kiểm soát giao dịch); C. Tự cập nhật khi lưu log (tiện/dễ sai). Đề xuất A, không bỏ kiểm concurrency hay lifecycle TASK06.

## 6. Nhân lực

**Q13. Ghi lực lượng như thế nào?** A. Số tổng hợp theo đội/nhóm (nhanh/không chi tiết); B. Từng Employee và công việc (truy vết tốt/nhập nhiều); C. Kết hợp (đủ/phức tạp chống đếm trùng). Đề xuất A hoặc C theo nhu cầu; không suy hiện diện từ membership.

**Q14. Có ghi vắng mặt/thiếu người và xử lý người rời đội/nghỉ việc trong nhật ký lịch sử?** A. Chỉ ghi text (nhẹ/khó báo cáo); B. Lưu trạng thái, số lượng và snapshot theo ngày (truy vết/cần nguồn xác thực); C. Liên kết chấm công nếu có (nhất quán/phụ thuộc module chưa xác minh). Đề xuất B nếu cần báo cáo, không xây lại chấm công.

## 7. Thiết bị

**Q15. Một log ghi nhiều thiết bị và đối chiếu giao/trả theo thời gian nào?** A. Tiếp tục một FK/từng giao (tương thích/không đầy đủ); B. Nhiều dòng, yêu cầu assignment chồng khoảng ngày log (chính xác hơn/có ca legacy); C. Cho chọn thiết bị ngoài assignment kèm lý do (linh hoạt/cần kiểm soát). Đề xuất B với phương án C cho ngoại lệ được duyệt; không bỏ quyền TASK09.

**Q16. Cần lưu giờ chạy/dừng, tình trạng, nguyên nhân và tác động tiến độ?** A. Chỉ mô tả (nhanh/khó phân tích); B. Các trường tùy chọn theo thiết bị (báo cáo/kiểm dữ liệu); C. Bắt buộc đầy đủ (chuẩn/nặng hiện trường). Đề xuất B; không tự đổi trạng thái bảo trì hay tài sản.

## 8. Vật tư

**Q17. Ghi tiêu thụ/tiếp nhận/thiếu/không đạt theo dòng vật tư và đơn vị?** A. Text (dễ/không tổng hợp); B. Danh mục + loại + lượng tùy chọn (chuẩn hơn/cần kiểm quyền); C. Bắt buộc có giao dịch kho (đối chiếu/không bao phủ thực tế). Đề xuất B, phân biệt đã xuất với thực tế tiêu thụ.

**Q18. Có yêu cầu liên kết phiếu/giao dịch kho khi khai vật tư?** A. Không (tách trách nhiệm/khó đối chiếu); B. Link tùy chọn, kiểm cùng project và quyền xem (truy vết/cần xử lý quyền khác); C. Tự tạo phiếu/trừ kho khi lưu log (dễ dùng/đụng bất biến TASK08). Đề xuất B, không chọn C nếu chưa có quy định riêng.

## 9. Thời tiết và điều kiện hiện trường

**Q19. Thời tiết, điều kiện và tác động thời gian cần cấu trúc ra sao?** A. Text như hiện tại (nhanh/khó lọc); B. Loại thời tiết + mô tả/tác động tùy chọn (thống kê được/cần danh mục); C. Tự lấy dịch vụ ngoài (tự động/phụ thuộc nguồn và quyền riêng tư). Đề xuất B; không suy thời tiết từ thời điểm lập.

## 10. Sự cố và an toàn

**Q20. Log mô tả sự cố, tai nạn, rủi ro an toàn và vướng mắc kỹ thuật như thế nào?** A. Text (nhanh/thiếu trách nhiệm); B. Link Incident/RFI tùy chọn + tóm tắt (không lặp/cần quyền liên module); C. Log tự thay thế Incident (đơn giản bề ngoài/trùng quy trình). Đề xuất B; incident chuyên biệt và bảo mật phải xác nhận.

**Q21. Có yêu cầu ghi trách nhiệm xử lý, biện pháp khắc phục, dừng việc và thời gian ảnh hưởng?** A. Không (gọn/thiếu theo dõi); B. Ghi tóm tắt, link hồ sơ chuyên biệt (đối chiếu/cần đồng bộ); C. Quản lý toàn bộ tại log (tập trung/trùng nhiệm vụ). Đề xuất B; dữ liệu sự cố nhạy cảm cần phạm vi riêng.

## 11. Kiểm tra và nghiệm thu

**Q22. Ghi nhận kiểm tra và nghiệm thu ra sao?** A. Chỉ tường thuật (nhanh/không chính thức); B. Liên kết Inspection/Document cùng project, hiển thị kết quả theo quyền (truy vết/cần ràng buộc); C. Duyệt log tự nghiệm thu Task (tiện/đụng lifecycle). Đề xuất B, xác nhận log không thay biên bản nghiệm thu.

## 12. Hình ảnh và tài liệu minh chứng

**Q23. Số lượng/loại minh chứng và metadata?** A. Giữ một JPG/PNG (tương thích/hạn chế); B. Nhiều ảnh và tài liệu, ngày chụp/mô tả/người tải (đủ/phải giới hạn); C. Thêm video (đầy đủ/nặng lưu trữ). Đề xuất B, chốt định dạng, kích thước, trường bắt buộc và video.

**Q24. Dùng tài liệu TASK03 hay lưu file riêng?** A. Tái sử dụng ProjectDocument/version (tránh trùng/cần thống nhất quyền); B. Lưu riêng (đơn giản tích hợp ban đầu/trùng lifecycle); C. Link document, hỗ trợ ảnh legacy (tương thích/cần xử lý quyền). Đề xuất C; chốt phân quyền xem/tải và phạm vi lưu trữ.

**Q25. Ảnh cũ/thay ảnh/xóa hoặc lưu trữ được xử lý thế nào?** A. Giữ nguyên, chỉ mở đọc (an toàn/hai cơ chế); B. Chuyển có kiểm chứng và rollback (thống nhất/cần backup); C. Xóa thay thế (gọn/mất chứng cứ). Đề xuất A trước, chỉ B sau phê duyệt; file mồ côi, thiếu file và checksum phải có kế hoạch.

## 13. Trạng thái và quy trình phê duyệt

**Q26. Cần những trạng thái thực sự nào?** A. Lưu trực tiếp (nhanh/không duyệt); B. Draft → Submitted → Revision Required hoặc Confirmed → Locked (rõ/cần phân vai); C. Thêm Approved/Rejected/Archived và Under Review (chi tiết/phức tạp). Đề xuất B làm cơ sở, chỉ thêm C khi có người chịu trách nhiệm.

**Q27. Sau gửi có sửa trực tiếp, yêu cầu sửa và từ chối khác nhau thế nào?** A. Cho sửa (tiện/khó tin bản đang duyệt); B. Chỉ sửa sau yêu cầu revision, lưu version (truy vết/nhiều bước); C. Khóa vĩnh viễn, lập bản mới (an toàn/nặng). Đề xuất B; chốt ai trả về và ai gửi lại.

**Q28. Ai xác nhận thực tế và ai phê duyệt cuối; có cấm tự duyệt/ủy quyền?** A. Một người làm tất cả (nhanh/rủi ro); B. Người lập khác người xác nhận, duyệt nếu cần (kiểm soát/cần nhân sự); C. Hai bước độc lập bắt buộc (mạnh/chi phí). Đề xuất B; ủy quyền/vắng mặt phải được chốt.

**Q29. Bổ sung ngày cũ, gửi muộn, ngày tương lai và sửa sau duyệt?** A. Tự do (linh hoạt/rủi ro); B. Cho bổ sung và đính chính có lý do, thời điểm thực và audit, chặn ngày tương lai trừ ngoại lệ (truy vết/cần duyệt); C. Khóa hết (đơn giản/không phản ánh sửa sai). Đề xuất B; chốt thời hạn, phê duyệt ngoại lệ và số lần.

## 14. Ma trận phân quyền 8 chức vụ

**Q30. Với từng Admin/PD/PM/SM/SE/Worker/MS/CR, hãy chốt View/Create/Edit/Submit/Review/Confirm/Approve/Reject/Revision/Lock/Export theo state và phạm vi.** A. Mỗi role có trách nhiệm phân tách (kiểm soát/cần ma trận chi tiết); B. Năm role hiện có cùng quyền (dễ triển khai/rủi ro); C. Worker/MS chỉ nhập phần chuyên môn, CR chỉ xem hoặc xác nhận (phù hợp thực địa/cần scope field-level). Đề xuất A, dùng [bảng hiện trạng](06_TASK10_ROLE_PERMISSION_PRELIMINARY.md) làm điểm xuất phát; Admin can thiệp nghiệp vụ và quyền CR xác nhận phải quyết định riêng.

**Q31. Scope project/site/task cho từng role và trạng thái project?** A. Global cho Admin/PD, còn lại membership/PM chính (nhất quán một số module/cần xác định ngoại lệ); B. Tất cả theo membership (hạn chế lộ/cần gán đầy đủ); C. Role quản lý xem mọi dự án (tiện/rủi ro). Đề xuất A, chốt site/task và Completed/Cancelled/Archived: chỉ đọc, cho bổ sung có duyệt hay cấm hoàn toàn.

**Q32. Tài khoản đa vai trò có Client Representative hoặc role bị thu hồi?** A. Hợp quyền (tiện/dễ vượt quyền CR); B. Client hạn chế quyền và scope ngay cả đa role (an toàn/có thể giảm quyền nội bộ); C. Chặn kết hợp role (rõ/cần thay quản trị Identity). Đề xuất B để thảo luận, kiểm tra active/role DB ở mỗi thao tác; không tự quyết thay quy tắc TASK10.

## 15. Báo cáo và tra cứu

**Q33. Cần bộ lọc nào và phạm vi dữ liệu?** A. Project/ngày (nhẹ/chưa đủ); B. Thêm site, người lập, trạng thái, Task, đội và phân trang (đầy đủ/cần index); C. Dashboard lịch/biểu đồ (trực quan/tốn công). Đề xuất B, chốt C sau; chỉ hiển thị dữ liệu đã được phép xem.

**Q34. Có xuất PDF/Excel/in, bằng chứng và chữ ký điện tử?** A. Không xuất (nhẹ/khó bàn giao); B. PDF/Excel theo filter và quyền (tiện/cần kiểm soát dữ liệu); C. Hồ sơ có chữ ký/xác thực (đủ quy trình/cần yêu cầu pháp lý). Đề xuất B nếu có nhu cầu, C phải chốt quy cách và pháp lý.

## 16. Liên kết các TASK khác

**Q35. Liên kết Task/WBS/Incident/Inspection có chỉ tham chiếu hay thay đổi đối tượng nguồn?** A. Chỉ tham chiếu (không xung đột/cập nhật tách); B. Nút thao tác chuyên biệt có quyền riêng (thuận tiện/cần concurrency); C. Tự động cập nhật khi lưu (nhanh/nguy cơ thay trạng thái). Đề xuất A; dùng service nguồn khi cần B.

**Q36. Đối tượng tham chiếu bị archive, ngừng hoạt động, đổi tên hoặc chuyển dự án thì hiển thị lịch sử thế nào?** A. Chỉ tên hiện hành (đơn giản/lịch sử thay đổi); B. Giữ FK + snapshot đã xác nhận (truy vết/cần đồng bộ); C. Xóa link (gọn/mất bằng chứng). Đề xuất B, không hồi tố hay xóa dữ liệu cũ.

**Q37. Có cần cảnh báo khi nhân sự hết membership/nghỉ việc, thiết bị chưa thu hồi hoặc project đóng?** A. Chỉ cảnh báo thông tin (ít can thiệp/cần người xử lý); B. Chặn theo từng thao tác (an toàn/có thể cản bổ sung); C. Tự thu hồi/đổi trạng thái (tự động/vi phạm ranh giới). Đề xuất A, chặn khi rule cụ thể được duyệt; không tự đổi TASK02/07/09.

## 17. Quy tắc dữ liệu và lưu trữ

**Q38. Trường tối thiểu và validation khi lưu nháp so với khi gửi?** A. Cùng bộ trường bắt buộc (đơn giản/khó lưu dở); B. Nháp tối thiểu, gửi kiểm theo loại công việc (dễ dùng/phức tạp); C. Không bắt buộc (nhanh/thiếu chứng cứ). Đề xuất B, liệt kê rõ ngày, thời tiết, hoạt động và minh chứng bắt buộc.

**Q39. Xử lý hai người sửa cùng lúc?** A. Ghi đè (đơn giản/mất dữ liệu); B. Optimistic concurrency + báo xung đột (an toàn/cần tải lại); C. Lock có hạn (giảm xung đột/cần xử lý hết hạn). Đề xuất B; có thể bổ sung C nếu cần cộng tác.

**Q40. Múi giờ, thời điểm log/người lập và hiển thị?** A. Chỉ ngày địa phương (đơn giản/không rõ ca qua ngày); B. Ngày nghiệp vụ địa phương + timestamp UTC + timezone công trường (rõ/cần nhất quán); C. Toàn UTC (dễ lưu/có thể lệch ngày). Đề xuất B; xác nhận múi giờ và quy tắc DST nếu có.

**Q41. Audit, lưu giữ, dữ liệu nhạy cảm và xóa/lưu trữ?** A. Lịch sử đầy đủ bất biến, giới hạn quyền và retention được phê duyệt (truy vết/tốn lưu trữ); B. Chỉ trạng thái cuối (nhẹ/mất truy vết); C. Xóa cứng theo yêu cầu (gọn/rủi ro pháp lý). Đề xuất A; chốt phạm vi before/after, retention, quyền truy cập và lý do khôi phục.

**Q42. Nâng cấp và bảo toàn legacy?** A. Giữ toàn bộ record/text/ảnh, mở rộng nullable và không tự suy diễn trạng thái (an toàn/cần song song); B. Chuyển dữ liệu cũ thành dòng cấu trúc tự động (nhanh/có thể sai); C. Xóa dữ liệu cũ (mất lịch sử). Đề xuất A; yêu cầu backup, preflight, thử DB độc lập, kiểm FK/khả năng rollback và phê duyệt trước migration.
