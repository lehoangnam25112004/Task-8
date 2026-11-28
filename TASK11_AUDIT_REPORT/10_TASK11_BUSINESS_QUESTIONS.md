# 10 — 54 câu hỏi nghiệp vụ cần người dùng quyết định

Đây là danh sách **chưa được trả lời/chốt**. Mỗi câu có bối cảnh, lựa chọn/ưu nhược điểm và khuyến nghị để thảo luận; khuyến nghị không phải quyết định tự triển khai.

Nguồn nền: [Business 11](../docs/01_Business_Analysis/Business_11_Quality_Rfi_Inspection.md), [QualityService](../Services/QualityService.cs), [TaskAccess](../Services/TaskAccess.cs), [mô hình hiện có](03_TASK11_EXISTING_DATA_MODEL.md), [rủi ro](09_TASK11_GAP_AND_RISK_ANALYSIS.md). Các câu hỏi được chia 18 nhóm, mỗi nhóm ba câu, không đưa thông tin tài khoản vào báo cáo.

## 1. Phạm vi tổng thể TASK-11

### Q01 — Phạm vi đợt triển khai đầu tiên gồm mức nào?
Hiện chỉ có tạo Incident/RFI và nghiệm thu Task. **A:** hoàn thiện lifecycle tối thiểu của ba nhóm (ít thay đổi, chưa đủ QA/QC chuyên sâu). **B:** thêm checklist/punch và version hồ sơ (đủ quản lý chất lượng hơn, tăng schema/test). **C:** thêm NCR/CAPA/ITP đầy đủ (rộng, cần nhiều quyết định). **Khuyến nghị:** A kèm các phần B được xác nhận, không tự đưa toàn bộ C vào scope.

### Q02 — Tên viết tắt RFI cần chuẩn hóa thế nào?
Code RfiRequest là Request for Information; inspection có entity riêng. **A:** giữ RFI cho thông tin và dùng “Yêu cầu kiểm tra” cho inspection (rõ, không đổi route). **B:** dùng thêm IR/Inspection Request (rõ thuật ngữ, cần nhãn/tài liệu mới). **C:** cùng gọi RFI cho cả hai (quen một số công trường nhưng dễ nhầm hồ sơ). **Khuyến nghị:** A hoặc B; xác nhận thuật ngữ công trường trước.

### Q03 — Nguồn đặc tả/thẩm quyền nào được ưu tiên khi tài liệu mâu thuẫn?
Rule.md được dẫn không có; hai PDF chưa đọc được; tài liệu cũ ghi SQL Server. **A:** cung cấp Rule và nội dung PDF rồi chốt baseline TASK-11 (đủ căn cứ, cần bổ sung tài liệu). **B:** chốt từ code + quyết định mới bằng văn bản (nhanh, phải xác nhận phần thay thế). **C:** coi mọi tài liệu cũ cùng chuẩn (dễ xung đột). **Khuyến nghị:** A; nếu dùng B phải ghi rõ thay thế/hạn chế.

## 2. Quản lý sự cố

### Q04 — “Công trường/vị trí” cần text hay master Site?
[Incident](../Models/Incident.cs#L6) chưa có vị trí; Project.Location và diary SiteArea là text. **A:** SiteArea/Location text trong Project (additive, khó chuẩn hóa thống kê). **B:** danh mục khu vực trong Project (ổn định, thêm quản trị). **C:** Site entity độc lập/nhiều dự án (linh hoạt, scope phức tạp). **Khuyến nghị:** A hoặc B nếu chưa có yêu cầu nhiều site độc lập.

### Q05 — Ai được ghi nhận sự cố và phải lưu những mốc thời gian nào?
Hiện năm Quality role tạo được; CreatedAt không phải lúc xảy ra. **A:** giữ năm role và một mốc (ít thay đổi, bỏ sót báo cáo hiện trường). **B:** Worker/MS tạo báo cáo trong scope, lưu OccurredAt/ReportedAt riêng (sát công trường, cần kiểm soát phát hành). **C:** cho CR tạo cùng hồ sơ nhà thầu (thuận trao đổi, cần rõ ownership). **Khuyến nghị:** B, quyền CR quyết định riêng ở Q44.

### Q06 — Xử lý nhiều người báo cùng sự cố thế nào?
Chưa có mã/reference chống nhân đôi. **A:** giữ nhiều hồ sơ và link related (không mất nguồn, thống kê cần phân biệt). **B:** một hồ sơ chính với các report/reference hợp nhất có audit (ít trùng, cần authority merge). **C:** tự gộp theo title/thời gian (nhanh nhưng sai dễ). **Khuyến nghị:** B do người có quyền xác nhận, không tự gộp C.

## 3. Phân loại và mức độ sự cố

### Q07 — Những loại sự cố nào thuộc TASK-11?
Business 11 chưa chốt an toàn/kỹ thuật/chất lượng/thiết bị/vật tư/tiến độ/môi trường/near miss. **A:** chỉ kỹ thuật/chất lượng (gọn, hạn chế phạm vi). **B:** các loại hiện trường nhưng xử lý chuyên sâu ở module/chuyên môn tương ứng (bao quát, cần routing). **C:** quản lý toàn bộ tai nạn/pháp lý/CAPA (phức tạp). **Khuyến nghị:** B với danh mục loại được duyệt và giới hạn thông tin nhạy cảm.

### Q08 — Severity có tách Priority không?
Hiện IncidentPriority có Low/Medium/High/Critical. **A:** dùng một field (đơn giản, lẫn hậu quả với độ gấp). **B:** severity mô tả mức hậu quả, priority mô tả thứ tự xử lý (rõ, thêm validation). **C:** tính tự động cả hai theo công thức chưa có (khó minh bạch). **Khuyến nghị:** B với tiêu chí phân loại được người dùng cung cấp.

### Q09 — Sự cố nghiêm trọng cần cảnh báo hay tự dừng công việc?
Chưa có hard gate Incident trong TaskLifecycle. **A:** cảnh báo, người có quyền quyết định blocker (non-breaking, phụ thuộc phản ứng). **B:** hard gate cho nhóm severity/loại cụ thể (mạnh, cần tiêu chí và release authority). **C:** mọi Incident mở đều chặn (đơn giản nhưng dễ đình trệ). **Khuyến nghị:** A; chỉ B sau khi chốt rõ phạm vi, không tự tác động thiết bị/kho.

## 4. Điều tra và xử lý sự cố

### Q10 — Một sự cố có một owner hay nhiều action/đội xử lý?
AssignedToId hiện nullable và chưa check eligibility server. **A:** một owner bắt buộc sau triage (gọn, ít phân rã). **B:** một accountable owner và nhiều action có user/team/hạn (rõ trách nhiệm, thêm tracking). **C:** nhiều owner ngang nhau (linh hoạt nhưng khó accountability). **Khuyến nghị:** B nếu cần xử lý nhiều lỗi; tối thiểu A, có luồng bàn giao khi nghỉ việc.

### Q11 — Root cause/investigation bắt buộc ở những trường hợp nào?
Hiện không có investigation. **A:** luôn bắt buộc (chuẩn hóa, nặng cho vấn đề nhỏ). **B:** theo category/severity/recurrence (phù hợp, cần rule). **C:** hoàn toàn tùy chọn (nhẹ nhưng thiếu căn cứ đóng sự cố lớn). **Khuyến nghị:** B; chỉ thu thập dữ liệu cần thiết, không mở rộng hồ sơ nhạy cảm ngoài scope.

### Q12 — Ai xác minh giải quyết và khi nào được Closed?
Completion hiện chấp nhận Resolved hoặc Closed. **A:** người xử lý tự Resolved/Closed (nhanh, thiếu kiểm tra độc lập). **B:** owner báo Resolved, verifier xác nhận Closed với minh chứng (rõ, thêm bước). **C:** giữ Resolved đủ cho archive nhưng Closed là quản trị sau (tương thích, cần giải thích). **Khuyến nghị:** B, đồng thời chốt có giữ điều kiện archive hiện hành C hay thay đổi có phê duyệt.

## 5. NCR và Corrective Action

### Q13 — NCR có tách khỏi Incident không?
Không có NCR entity. **A:** một subtype Incident có requirement violated (ít schema, dễ gộp nghĩa). **B:** NCR riêng, có thể link Incident/Inspection (đúng phân biệt, thêm workflow). **C:** mọi Incident trở thành NCR (đơn giản nhưng sai với near miss/vướng mắc). **Khuyến nghị:** B nếu NCR nằm trong scope; nếu chưa cần, chưa triển khai NCR.

### Q14 — Corrective Action chỉ là ghi chú hay hồ sơ có theo dõi?
Inspection hiện có CorrectiveAction text. **A:** giữ text (nhẹ, không quản lý trách nhiệm/hạn). **B:** nhiều action có owner/due/evidence/verification (theo dõi được, tăng UI/test). **C:** tự tạo Task cho mọi action (tận dụng Work, có thể làm sai tiến độ). **Khuyến nghị:** B khi cần tracking, liên kết Task tùy chọn thay vì tự tạo C.

### Q15 — Preventive Action/CAPA cần tới mức nào?
Chưa có CAPA. **A:** ngoài scope, chỉ corrective (gọn). **B:** thêm preventive action cho sự cố tái diễn/nghiêm trọng (đủ cải tiến, cần effectiveness review). **C:** CAPA chuẩn toàn doanh nghiệp (rộng hơn dự án). **Khuyến nghị:** A hoặc B theo Q01; không coi Closed Incident tự chứng minh hiệu quả phòng ngừa.

## 6. Quản lý RFI

### Q16 — Câu hỏi/phản hồi phát hành được sửa thế nào?
[RespondRfi](../Services/QualityService.cs#L47) hiện overwrite Response. **A:** cho overwrite có history before/after (gọn, cần audit). **B:** response revision bất biến sau phát hành, sửa bằng bản mới (truy vết tốt, thêm entity/UI). **C:** không sửa cả khi nhầm (đơn giản, khó vận hành). **Khuyến nghị:** B; question phát hành cũng cần revision hoặc correction có lý do.

### Q17 — Một RFI liên quan một hay nhiều Task/Incident/WBS?
Hiện chỉ một TaskId nullable. **A:** giữ một Task và reference text (ít thay đổi, khó truy vấn). **B:** nhiều Task link, optional nguồn Incident/WBS (đúng ảnh hưởng, phải check same-project). **C:** liên kết xuyên project (rộng, scope phức tạp). **Khuyến nghị:** B cùng Project; chỉ C khi có nghiệp vụ dự án liên kết rõ.

### Q18 — Điều kiện Answered → Closed và hủy RFI là gì?
Archive cần Closed nhưng không có action đóng. **A:** trả lời tự Closed (nhanh, không biết câu trả lời đủ chưa). **B:** người gửi/điều phối xác nhận đủ rồi Closed; clarification và cancellation có reason (rõ, thêm bước). **C:** PM đóng mọi trường hợp (dễ quản lý, có thể không đủ chuyên môn). **Khuyến nghị:** B với authority được duyệt; hủy không xóa dữ liệu.

## 7. Người gửi và người phản hồi RFI

### Q19 — Worker/MS có được tạo và Submit RFI trực tiếp không?
Hiện không vào Quality. **A:** chỉ SM/SE/PM gửi (kiểm soát, có bước trung gian). **B:** Worker/MS tạo nháp, SM/SE phát hành (thu thập thuận, thêm ownership). **C:** mọi member gửi (nhanh, nhiều câu hỏi không chuẩn). **Khuyến nghị:** B nếu cần báo cáo hiện trường; giữ scope/role hiện có ngoài TASK-11.

### Q20 — Ai được giao trả lời khi tư vấn/thiết kế không có role riêng?
Không được thêm role thứ chín; hiện mọi quality writer trả lời được. **A:** SE/CR có assignment chuyên môn (trong tám role, cần xác nhận vai trò đúng). **B:** lưu phản hồi ngoài hệ thống do người nội bộ chịu trách nhiệm nhập kèm tài liệu (không account mới, cần provenance). **C:** mọi PM/SM tự trả lời (đơn giản nhưng thiếu authority). **Khuyến nghị:** A hoặc B theo thực tế hợp đồng, không tự tạo role Consultant.

### Q21 — Phản hồi RFI có cần review/approve trước phát hành?
Chưa có reviewer. **A:** responder phát hành trực tiếp (nhanh, ít kiểm soát). **B:** review bởi SE và approve PM/CR theo loại ảnh hưởng (kiểm soát tốt, thêm bước). **C:** luôn hai cấp (đồng nhất, có thể chậm việc nhỏ). **Khuyến nghị:** B, tách authority trả lời kỹ thuật với thay đổi thiết kế/chi phí.

## 8. Thời hạn và quá hạn RFI

### Q22 — SLA tính từ Submit hay Assign, theo giờ/ngày nào?
Chưa DueAt/SubmittedAt. **A:** giờ liên tục từ Submit, timezone UTC+07 (dễ đo, gồm cuối tuần). **B:** ngày làm việc từ Assign (sát tổ chức, cần calendar). **C:** deadline thủ công mỗi hồ sơ (linh hoạt, khó chuẩn hóa). **Khuyến nghị:** A hoặc C ở phase đầu; B cần lịch làm việc được cung cấp.

### Q23 — Clarification/gia hạn có reset deadline không?
Response cuối hiện không giữ revision. **A:** giữ deadline gốc (minh bạch, có thể quá hạn hợp lý). **B:** deadline mới được duyệt có reason, giữ baseline (linh hoạt/truy vết, thêm audit). **C:** reset tự động mỗi lần trả lời (dễ dùng, che aging). **Khuyến nghị:** B; báo cáo vẫn thể hiện hạn gốc và tổng elapsed.

### Q24 — Nhắc hạn và escalation ở mức nào?
Chưa notification infrastructure cho RFI. **A:** badge/dashboard overdue (không tích hợp, cần người theo dõi). **B:** thông báo nội bộ (thuận, thêm hạ tầng). **C:** email/SMS bên ngoài (chủ động, cần vận hành/phê duyệt). **Khuyến nghị:** A trước; B/C chỉ nếu yêu cầu cụ thể, không tự thêm tích hợp.

## 9. Quản lý yêu cầu kiểm tra

### Q25 — Chọn Task là đủ hay cần kiểm độ sẵn sàng/hồ sơ?
Hiện RequiresInspection và TaskLifecycle là chốt. **A:** giữ điều kiện hiện tại (tương thích, không QA readiness). **B:** thêm location/scope/standard/evidence/readiness checklist trước Submit (đủ hồ sơ, thêm validation). **C:** luôn 100% trước tạo request (xung đột luồng hiện tại). **Khuyến nghị:** B nếu scope cho phép; giữ submit request và PendingInspection/100 atomic, không dùng C.

### Q26 — Có cần lịch kiểm tra và xác nhận người tham gia không?
Chỉ RequestedAt/InspectedAt. **A:** không scheduling, chỉ ghi nhận (gọn). **B:** proposed/confirmed time và assigned inspector/witness (sát công trường, thêm xung đột lịch). **C:** calendar/resource planner đầy đủ (quá rộng). **Khuyến nghị:** B tối thiểu; không phát triển planner C mặc định.

### Q27 — Mỗi lần kiểm tra là request mới hay round trong một hồ sơ?
Hiện một Task nhiều InspectionRequest, latest theo RequestedAt/Id. **A:** giữ request mới mỗi lần (tương thích, cần link lần trước). **B:** request có nhiều round (hồ sơ gọn, phải thiết kế lại latest semantics). **C:** ghi đè Result cùng request (mất history). **Khuyến nghị:** A có optional parent reference; B chỉ sau chốt tương thích legacy/latest.

## 10. Quy trình kiểm tra chất lượng

### Q28 — Checklist/ITP dùng template hay nhập từng hồ sơ?
Chưa checklist entity. **A:** nhập tiêu chí tự do (nhanh, không đồng nhất). **B:** template có revision và snapshot khi Submit (truy vết tốt, thêm quản trị). **C:** chỉ link PDF checklist (reuse Documents, khó thống kê tiêu chí). **Khuyến nghị:** B nếu cần kết quả từng item, C cho phase tối thiểu.

### Q29 — Cần những loại kết quả và rule tổng hợp nào?
Hiện Passed/Failed; Pending là trạng thái chờ. **A:** giữ nhị phân và notes (non-breaking, ít phân loại). **B:** thêm Passed with Comments/Conditional/Reinspection với nghĩa và rule riêng (rõ, tác động Task). **C:** coi mọi giá trị “không Failed” là Passed (dễ nhưng không đúng). **Khuyến nghị:** A trước hoặc B có xác nhận; không C.

### Q30 — Ai inspect/verify và hold/witness point cần kiểm soát ra sao?
Hiện năm role đều RecordInspection, không stage. **A:** giữ cùng quyền (tương thích, ít phân trách nhiệm). **B:** assigned inspector, verifier độc lập và hold/witness theo tiêu chí (sát QA/QC, nhiều bước). **C:** mọi request phải đủ mọi bên (an toàn nhưng có thể đình trệ). **Khuyến nghị:** B theo loại công việc, không hard gate tất cả theo C.

## 11. Nghiệm thu

### Q31 — TASK-11 quản lý những cấp nghiệm thu nào?
Hiện chỉ Task. **A:** công việc xây dựng/Task (gọn). **B:** thêm WBS/giai đoạn/vật liệu/thiết bị cụ thể (bao quát, cần scope/aggregate). **C:** cả nghiệm thu hoàn thành/bàn giao dự án (trùng TASK-12). **Khuyến nghị:** A hoặc phần B được duyệt; phân định completion/handover ở TASK-12.

### Q32 — Khi nào Task được Completed: inspection Passed hay acceptance chính thức?
Hiện latest Passed lập tức Completed/100. **A:** giữ Passed là acceptance cuối (non-breaking, không tách cấp). **B:** inspect Passed rồi formal acceptance mới Completed (rõ, đổi hành vi TASK-05/06 cần phê duyệt). **C:** conditional acceptance cũng Completed (linh hoạt, cần rule lỗi tồn). **Khuyến nghị:** A cho tương thích, hoặc B bằng thay đổi được chốt và test hồi quy; không tự chọn.

### Q33 — Ai có thẩm quyền nghiệm thu và cần xác nhận/chữ ký gì?
Role phần mềm không tự chứng minh thẩm quyền hợp đồng. **A:** xác nhận nội bộ bằng user và upload biên bản ký ngoài (reuse Documents, chưa chữ ký số). **B:** nhiều người approve trong tám role (truy vết, cần mapping trách nhiệm). **C:** chữ ký số/tích hợp bên ngoài (rộng và chưa yêu cầu). **Khuyến nghị:** A/B; phải chốt SE/PM/CR theo loại hồ sơ, không tự triển khai C.

## 12. Punch List và khắc phục

### Q34 — Lỗi khắc phục giữ text hay item tracking?
CorrectiveAction hiện text. **A:** text đủ phase đầu (gọn, không owner/hạn từng lỗi). **B:** nhiều PunchListItem có location/owner/due/evidence (đầy đủ, thêm schema/UI). **C:** tự tạo Incident cho mỗi lỗi (trùng nghĩa). **Khuyến nghị:** B khi cần theo dõi độc lập, không C mặc định.

### Q35 — Ai xác minh đóng lỗi, còn lỗi nào chặn acceptance?
Chưa rule Punch List. **A:** mọi lỗi phải Closed (rõ, có thể quá chặt). **B:** phân blocking/non-blocking, verifier xác nhận; non-blocking có điều kiện/hạn (sát thực tế, cần authority). **C:** người sửa tự đóng (nhanh, thiếu kiểm chứng). **Khuyến nghị:** B với tiêu chí đã duyệt và separation ở Q45.

### Q36 — Minh chứng và tái kiểm tra lỗi lưu thế nào?
InspectionHistory chưa link punch/round. **A:** nhiều round/history gắn item, giữ mọi kết quả (truy vết, thêm tracking). **B:** một lần kiểm tra cuối + audit (nhẹ, khó diễn biến). **C:** ghi đè ảnh/kết quả (mất evidence). **Khuyến nghị:** A nếu B34 tracking được chọn; không tự Completed item theo Task %.

## 13. Hồ sơ và tài liệu minh chứng

### Q37 — Hồ sơ Quality tham chiếu phiên bản tài liệu nào?
[Documents](../Models/DocumentModels.cs#L5) đã versioned. **A:** current version động (dễ, hồ sơ phát hành có thể thay nghĩa). **B:** pin DocumentVersion lúc phát hành/acceptance (truy vết, cần UI xem phiên bản). **C:** sao chép file vào kho Quality (độc lập nhưng trùng lưu trữ). **Khuyến nghị:** B, quyền file vẫn kiểm riêng; không tạo lại DocumentManager.

### Q38 — Khi nào evidence bắt buộc và chấp nhận loại/kích thước nào?
Quality chưa upload; Documents helper hiện 25 MB, diary 10 MB ảnh. **A:** chỉ link ProjectDocument (reuse, có bước upload trước). **B:** ảnh trực tiếp + link tài liệu với policy riêng được duyệt (thuận hiện trường, thêm compensation). **C:** nhận mọi loại/tệp (rủi ro). **Khuyến nghị:** A hoặc B, chỉ bắt buộc theo loại/severity/action, không sao chép giới hạn module khác tùy ý.

### Q39 — Lưu giữ/ẩn/xóa hồ sơ và lịch sử theo chính sách nào?
InspectionHistory chưa append-only guard. **A:** soft archive, history/evidence phát hành bất biến (truy vết, tăng lưu trữ). **B:** retention theo thời gian với quy trình phê duyệt (quản lý được, cần policy). **C:** hard delete sau Closed (gọn, mất căn cứ). **Khuyến nghị:** A trước, B khi có policy; không C cho hồ sơ quan trọng.

## 14. Trạng thái và quy trình phê duyệt

### Q40 — Cần state machine đầy đủ hay tối thiểu cho mỗi nhóm?
Incident có 4 status, RFI 3, inspection có Result. **A:** giữ enum cũ, thêm action/history thiếu (non-breaking, ít phân stage). **B:** thêm status cần thiết, giữ mapping legacy và chuyển rõ (chi tiết, migration/UX). **C:** dùng một workflow chung cả ba (ít code, dễ sai nghiệp vụ). **Khuyến nghị:** A/B riêng từng nhóm; không C.

### Q41 — Được mở lại/sửa hồ sơ ở dự án Completed/Cancelled/Archived không?
TaskAccess chặn mọi ghi Quality hiện tại. **A:** tiếp tục chỉ đọc (an toàn/tương thích). **B:** quy trình ngoại lệ có reason/authority/audit, không tự mở Project (linh hoạt, cần guard). **C:** Admin sửa tự do (thuận nhưng mất kiểm soát). **Khuyến nghị:** A; B chỉ khi có yêu cầu cụ thể, không C.

### Q42 — Duy trì xử lý Pending legacy cũ thế nào?
Hiện Pending cũ ghi kết quả không đổi Task; latest correction có test. **A:** giữ nguyên với nhãn legacy/history (tương thích). **B:** chuyển thành hồ sơ correction riêng, bảo toàn old record (rõ, cần migration và quyết định). **C:** cấm hoặc tự xóa Pending cũ (phá dữ liệu/test). **Khuyến nghị:** A cho đợt này; không C.

## 15. Ma trận phân quyền tám chức vụ

### Q43 — PD có global scope hay scope Project trong TASK-11?
Quality hiện scoped, diary TASK-10 global. **A:** giữ Quality scoped (tương thích). **B:** PD global ở TASK-11 trừ CR đa-role (quản lý rộng, đổi phạm vi truy cập). **C:** scope theo Site/Task mới (chi tiết, chưa có entity). **Khuyến nghị:** A cho phase đầu; B/C cần quyết định rõ, không đồng bộ các module tự ý.

### Q44 — CR đơn/đa-role được xem và ghi hồ sơ nào?
CR đơn chỉ inspection; CR đa-role hợp quyền Quality trong scope tổ chức/member. **A:** giữ hiện trạng (test tương thích, có thể rộng hơn mong muốn). **B:** CR luôn giới hạn chức năng dù thêm role (chặt, phá kỳ vọng union hiện có nếu không gate). **C:** CR tham gia RFI/acceptance theo assignment/status phát hành (sát hợp đồng, cần matrix). **Khuyến nghị:** xác nhận C nếu cần, giữ A trước khi chốt; không áp quy tắc diary mặc định.

### Q45 — Admin có quyền nghiệp vụ và cấm tự kiểm tra/phê duyệt tới mức nào?
Hiện Admin create/respond/inspect được, không self-inspection guard. **A:** giữ quyền nhưng audit đầy đủ (tương thích, vẫn thiếu độc lập). **B:** Admin chỉ quản trị/ngoại lệ, requester/inspector/approver tách theo action (kiểm soát tốt, thay behavior). **C:** cấm cùng người trong mọi bước kể cả nháp (quá chặt). **Khuyến nghị:** B cho formal acceptance, điều kiện cụ thể theo hồ sơ; chỉ đổi sau duyệt và test.

## 16. Liên kết TASK-01 đến TASK-10

### Q46 — Incident/RFI mở có chặn Task/inspection/acceptance không?
Hiện TaskLifecycle chỉ dependency và inspection result, Archive kiểm hồ sơ Quality. **A:** reference/cảnh báo, không tự đổi Task (non-breaking). **B:** explicit blocking flag có authority/release reason (kiểm soát, thêm integration). **C:** mọi hồ sơ mở đều chặn (dễ đình trệ). **Khuyến nghị:** A trước, B cho loại đã duyệt; giữ TaskLifecycle là nguồn state/%.

### Q47 — Diary Issues/TaskComment liên kết hồ sơ Quality theo cách nào?
Hiện chỉ text/blocker, không FK. **A:** tạo hồ sơ chính thủ công và link các nhật ký/comment (không trùng, cần chọn reference). **B:** gợi ý tạo hồ sơ từ nội dung, người dùng xác nhận (thuận, thêm UX). **C:** tự tạo Incident mỗi lần ghi Issues (nhân đôi). **Khuyến nghị:** A/B, nhiều diary tham chiếu một Incident; giữ mọi text legacy.

### Q48 — Kiểm tra vật tư/thiết bị thuộc TASK-11 hay module hiện có?
TASK-09 có MaintenanceType Inspection; TASK-08 quản lý kho/giao dịch. **A:** Quality chỉ link kết quả/tài liệu và theo dõi issue (ít xung đột). **B:** Quality có yêu cầu kiểm tra riêng, status/kho vẫn xử lý qua module chủ sau phê duyệt (rõ nhưng thêm workflow). **C:** Quality tự trừ/hoàn tồn/thu hồi/bảo trì (phá ranh giới). **Khuyến nghị:** A hoặc B, không C.

## 17. Database và lưu trữ

### Q49 — Concurrency và cập nhật phản hồi/hồ sơ phát hành xử lý thế nào?
Chỉ Task token bảo vệ một phần inspection, RFI chưa token. **A:** aggregate token/form version, stale write từ chối có thông báo (rõ, thêm field/test). **B:** khóa pessimistic phiên chỉnh sửa (ít race, tăng lock vận hành). **C:** last write wins (đơn giản, mất dữ liệu). **Khuyến nghị:** A + immutable response/history, dùng lock chỉ khi đã có nhu cầu.

### Q50 — Mã Incident/RFI/Inspection unique theo Project hay toàn hệ thống?
Hiện chỉ PK. **A:** unique `(ProjectId, Code)` có prefix/type/sequence (sát dự án, thêm cấp số cạnh tranh). **B:** global unique code (tra thuận, dài hơn). **C:** dùng Id trên UI (gọn, khó hồ sơ in). **Khuyến nghị:** A với sequence transaction/unique guard, giữ Id và giá trị legacy; mẫu mã cần người dùng chốt.

### Q51 — Dữ liệu cũ thiếu/mismatch và quan hệ master cần xử lý ra sao?
FK riêng không chứng minh same-project; Incident/RFI Task SetNull, Inspection Task Restrict. **A:** preflight + báo ngoại lệ, giữ data; backfill chỉ giá trị đã xác nhận (an toàn, cần xử lý thủ công). **B:** tự sửa/gộp/xóa để migration chạy (nhanh, mất căn cứ). **C:** bỏ FK (dễ nâng cấp, hỏng integrity). **Khuyến nghị:** A trên copy DB trước, không thay source/production trong audit này.

## 18. Báo cáo và thống kê

### Q52 — Register và bộ lọc ưu tiên những trường nào?
Index hiện Take(100) mỗi bảng. **A:** ba tab/register độc lập, paging/filter Project/site/status/owner/date/code (tra đầy đủ, thêm query/UI). **B:** một bảng tổng hợp mọi loại (gọn, khó cột riêng). **C:** giữ 100 dòng (ít việc, không đủ lịch sử). **Khuyến nghị:** A trong scope; giữ server scope trước lọc/phân trang.

### Q53 — KPI/SLA cần đo theo định nghĩa nào?
Chưa đủ deadline/stage timestamps; response có thể bị overwrite. **A:** aging/open/overdue và first/final response time riêng (minh bạch, cần dữ liệu). **B:** chỉ đếm theo status (đơn giản, không SLA). **C:** dùng CreatedAt/RespondedAt cuối làm mọi KPI (dễ sai). **Khuyến nghị:** A nếu Q22–23 được chốt, B cho phase đầu; không C.

### Q54 — Export/in/biên bản cần format và quyền nào?
Quality chưa export; Documents và diary có luồng riêng. **A:** A4/print và CSV/Excel register theo scope, có metadata/status/version (hữu ích, cần matrix). **B:** PDF biên bản chuẩn có phê duyệt/snapshot (hồ sơ đầy đủ, cần mẫu chính thức). **C:** mọi role tải mọi hồ sơ (không phù hợp scope). **Khuyến nghị:** A hoặc B theo mẫu được cung cấp, kiểm quyền server/UI; không thêm chữ ký số tự ý.

## Thứ tự trả lời đề xuất

Chốt trước Q01–03, Q31–33, Q40–45, sau đó closure Q12/Q18, integration Q46–48 và schema Q49–51. Những lựa chọn mở rộng NCR/CAPA/ITP/conditional acceptance/notification chỉ triển khai khi được xác nhận. Không có câu hỏi nào được tự coi là đã đồng ý.
