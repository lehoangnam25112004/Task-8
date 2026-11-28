# 07 — Kiểm tra, nghiệm thu, Punch List và tái kiểm tra

Audit chỉ đọc. Kết quả kiểm tra và nghiệm thu chính thức là hai khái niệm cần tách khi chốt phạm vi; hiện code dùng chung từ “nghiệm thu”.

## 1. Nền tảng hiện có

Nguồn: [InspectionRequest](../Models/InspectionRequest.cs#L6), [InspectionHistory](../Models/InspectionHistory.cs#L5), [QualityService, dòng 62–165](../Services/QualityService.cs#L62), [TaskLifecycle](../Services/TaskLifecycle.cs#L11).

| Nghiệp vụ | Đã có | Chưa có |
|---|---|---|
| Yêu cầu kiểm tra | Một Task bắt buộc, Project từ Task, requester/time, Pending | Business code, site/location, thời gian đề nghị, scope kỹ thuật, tiêu chuẩn/ITP |
| Readiness | RequiresInspection; không Cancelled/Completed/100; chặn Pending khác; kiểm TaskLifecycle/dependency | Checklist sẵn sàng, hồ sơ bắt buộc, yêu cầu hold/witness |
| Thực hiện | Record Passed/Failed, notes, corrective text, inspector/time | Scheduled inspector/team, measurement/criteria/result từng mục |
| Hiệu lực Task | Latest Passed → Completed/100; Failed → NeedsRework; ở 100 cần % mới <100 | Không formal acceptance riêng hoặc approval đa bên |
| Lịch sử | Thêm InspectionHistory; Task progress/audit khi thay đổi | UI history, actor snapshot, corrective/evidence snapshot, immutability riêng |
| Khắc phục | CorrectiveAction text bắt buộc khi Failed | Nhiều punch item, owner/hạn/minh chứng/verification từng lỗi |
| Kiểm tra lại | Task có thể nhiều InspectionRequest; NeedsRework có thể gửi mới | Parent/reinspection round identity hay links từng punch |
| Hồ sơ | Có thể dùng Documents bên ngoài Quality | Không link/version/file/biên bản hay export Quality |

## 2. Luồng Task hiện hành cần bảo toàn

1. Task InProgress có RequiresInspection, % dưới 100, không bị tiền nhiệm chặn.
2. Gửi yêu cầu từ [Quality](../Services/QualityService.cs#L62), [Task Edit](../Services/TaskService.cs#L133) hoặc [Progress](../Services/ProgressService.cs#L89): tạo Pending request và đổi Task → PendingInspection/100 trong cùng lần lưu.
3. Không phải nhập 100 vào Task trước rồi tạo yêu cầu từ Quality: CreateInspection từ chối Task 100/Completed; luồng submit tạo request và 100 **cùng nhau**.
4. Ghi latest Passed: Completed/100, ActualEndDate và progress/audit.
5. Ghi latest Failed: bắt buộc CorrectiveAction; nếu Task đang 100 thì người ghi nhập % mới 0 đến dưới 100; Task → NeedsRework, xóa ActualEndDate.
6. Khắc phục, cập nhật Task, rồi tạo request mới; latest mới quyết định hiệu lực.

`TaskLifecycle` không cho Completed của Task RequiresInspection khi latest không Passed. Không tự bỏ chốt này để đưa vào nghiệm thu “có điều kiện”.

### Legacy và lịch sử

- Pending cũ hơn latest vẫn ghi kết quả được, không đổi Task; đây là quyết định tương thích đã có test.
- Request đã Passed/Failed không được ghi kết quả lần nữa qua service.
- Task Completed có Pending legacy được phép xử lý correction theo nhánh riêng; Failed ở 100 phải nhập % mới và audit Reopened.
- Năm DB được đọc có bốn request/ba history trong DB mặc định/backup; không xem số lượng đó là test mới hay proof mọi legacy hợp lệ.

Bằng chứng: [QualityService, dòng 112–158](../Services/QualityService.cs#L112), [test legacy, dòng 726](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L726), [test older pending, dòng 1102](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs#L1102).

## 3. Kiểm tra nội bộ, giám sát và nghiệm thu chính thức

| Cấp nghiệp vụ | Ý nghĩa | Hiện trạng / câu hỏi |
|---|---|---|
| Kiểm tra nội bộ | Tổ thi công tự kiểm tra độ sẵn sàng/chất lượng | Không có stage riêng; SM/SE/PM đều ghi cùng Result |
| Kiểm tra giám sát | Đối chiếu tiêu chí bởi người giám sát | Có actor SE trong QualityRoles, nhưng không trách nhiệm/assignment inspector riêng |
| Nghiệm thu chính thức | Xác nhận chấp nhận khối lượng/công việc theo thẩm quyền và hồ sơ | Chưa AcceptanceRecord, approver/signoff/biên bản riêng |

Không có căn cứ pháp lý/hợp đồng xác định ai được ký nghiệm thu. Tám role phần mềm không tự chứng minh thẩm quyền pháp lý; cần Q31–33. Admin hiện ghi Passed/Failed được, không có nghĩa yêu cầu nghiệp vụ cuối cùng phải cho Admin ký nghiệm thu.

## 4. Ý nghĩa kết quả: không mapping tùy ý

| Kết quả ứng viên | Ý nghĩa đề xuất | Quan hệ với Task cần chốt |
|---|---|---|
| Passed | Đáp ứng tiêu chí được chấp nhận | Hiện Completed/100; cần xác nhận đây là kiểm tra hay acceptance cuối |
| Passed with Comments | Đạt nhưng có lưu ý không làm mất điều kiện chấp nhận | Không coi mọi comment là punch blocker; cần phân biệt lưu ý và lỗi |
| Failed | Chưa đáp ứng yêu cầu | Hiện NeedsRework, corrective bắt buộc |
| Conditional Acceptance | Chấp nhận với điều kiện/tồn tại đã thỏa thuận | Không tương đương Passed with Comments hay Passed; điều kiện có owner/hạn/thẩm quyền |
| Re-inspection Required | Cần kiểm tra lại trước quyết định cuối | Có thể là disposition/workflow thay vì result; chưa tự Completed |

Hiện enum chỉ [Pending/Passed/Failed](../Models/InspectionResult.cs#L5). Không thêm/mapping các giá trị khác mà không chốt tác động latest result, TaskLifecycle và Archive.

## 5. Checklist, ITP, hold/witness point

Đề xuất:

- Template tiêu chí theo loại công việc, có revision; request phát hành lưu **snapshot** tiêu chí/tiêu chuẩn.
- Result từng item: expected/observed/measurement/unit/outcome/comment/inspector/time.
- Overall result theo quy tắc minh bạch: không tự tính Passed nếu còn tiêu chí bắt buộc Failed.
- Hold point: không vượt bước trước khi người có thẩm quyền release; witness point: thông báo/tham gia chứng kiến theo thỏa thuận, không mặc định giống hold.
- Việc vắng người chứng kiến/miễn kiểm tra cần reason/authority/audit nếu nằm trong scope.

Không tìm thấy entity ITP/checklist/inspection item/hold-point trong Models và toàn bộ source đã quét. Đây là khả năng mới cần Q28–30, không bắt buộc xây hết ngay.

## 6. Punch List và chu kỳ khắc phục

Hiện CorrectiveAction là một text tối đa 4000 ở Entity, không phải action tracking.

Nếu cần nhiều lỗi:

`Inspection Failed → PunchListItem(Open) → Assigned/InProgress → Corrected + evidence → Verified/Closed`

Mỗi item có description/location/task/WBS/owner/due date/evidence; nhiều reinspection có kết quả/time/actor được giữ riêng. Người xử lý báo “đã sửa” không mặc định được tự đóng item.

- Punch List là danh sách tồn tại cần khắc phục; không phải mọi item phải thành Incident hoặc NCR.
- NCR chỉ khi không đáp ứng requirement và cần disposition/root cause riêng.
- Không tái dùng TaskComment blocker làm punch checklist có tiêu chí/verification.
- Task Completed không tự đóng punch item; ngược lại punch item đóng không tự 100%.

Các lựa chọn Q34–36 quyết định dùng CorrectiveAction text ở phase đầu hay tracking từng item.

## 7. Tài liệu và biên bản

Tái sử dụng [ProjectDocument](../Models/ProjectDocument.cs#L5), [DocumentVersion](../Models/DocumentModels.cs#L5), category Quality/Acceptance, approval/history/file access hiện có.

Phương án liên kết biên bản/tiêu chuẩn/bản vẽ/ảnh tới phiên bản cố định khi phát hành; không tạo file manager thứ hai. Có quyền Inspection phải đồng thời có quyền Document, không cấp quyền file qua link ngầm.

Document approved chỉ là duyệt **tài liệu**, không tự chuyển Task Passed. In/Export A4 phải có scope/role tương ứng khi được chốt; chưa có export Quality hiện tại.

Không tự bổ sung chữ ký số, chứng thư hay tích hợp bên ngoài. Xác nhận qua tài khoản nội bộ và upload biên bản ký ngoài là các lựa chọn, không chứng nhận pháp lý.

## 8. Kiểm soát và test cần bổ sung

Đã có test nghiệm thu tám role, scope/read-only, Failed ở 100, latest/older legacy; xem [báo cáo 02](02_TASK11_CODEBASE_AUDIT.md#7-kiểm-thử-hiện-có--chỉ-đọc-không-chạy-lại).

Chưa đủ bằng chứng cho: separation requester/inspector/approver; checklist/result tổng; evidence/version; inspection concurrency từ form stale; nhiều punch/reinspection; conditional acceptance; hoàn thành có unresolved issue/RFI; report/export.

Task token bắt race Task lúc SaveChanges nhưng request không có token gửi từ form. Giới hạn phải thể hiện rõ, không kết luận “đã có optimistic concurrency đầy đủ cho Quality”.

Tất cả phạm vi/điều kiện/thẩm quyền chưa chốt: [Q25–42](10_TASK11_BUSINESS_QUESTIONS.md#9-quản-lý-yêu-cầu-kiểm-tra), Q43–49 và [báo cáo rủi ro](09_TASK11_GAP_AND_RISK_ANALYSIS.md).
