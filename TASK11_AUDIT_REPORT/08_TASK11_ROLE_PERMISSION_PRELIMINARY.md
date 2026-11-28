# 08 — Trách nhiệm và ma trận quyền sơ bộ tám chức vụ

**Không phải ma trận cuối cùng.** Tách quyền đang có trong code khỏi đề xuất nghiệp vụ cần người dùng xác nhận. Không tạo role/account/policy mới.

## 1. Nguồn và phạm vi hiện hành

Nguồn: [RoleNames](../Models/RoleNames.cs#L3), [TaskAccess, dòng 12–65](../Services/TaskAccess.cs#L12), [QualityController](../Controllers/QualityController.cs#L21), [QualityService](../Services/QualityService.cs#L12).

- Actor phải active; controller lấy role Identity hiện tại từ DB.
- **G:** Admin global, chỉ khi không kèm CR.
- **S:** PD/PM/SM/SE: ProjectManagerId của chính user **hoặc** ProjectMember active; không global chỉ vì PD.
- **C:** CR, kể cả đa-role: membership active **và** OrganizationName khớp ClientName (Trim, không phân biệt hoa/thường).
- Có CR + role Quality khác: scope C nhưng quyền chức năng lấy hợp role. Không áp hạn chế “CR luôn chỉ đọc” của TASK-10 sang Quality.
- Mọi ghi cần `!IsArchived` và status không Completed/Cancelled. Code không chỉ cho InProgress; Draft/Planning/OnHold vẫn có thể writable.
- Không có scope Site độc lập; không bắt TaskAssignment cho quyền ghi Quality của SE.

## 2. Hiện trạng — Incident

| Role đơn | Scope | View | Create | Edit/Submit/Assign/Review/Investigate/Verify/Approve/Reject/Correction/Close/Reopen/Export |
|---|---|---|---|---|
| Admin | G | Có | Có | Chưa có action; assignee chỉ được chọn khi tạo |
| PD | S | Có | Có | Như trên |
| PM | S | Có | Có | Như trên |
| SM | S | Có | Có | Như trên |
| SE | S | Có | Có | Như trên |
| Worker | Không vào Quality | Không | Không | Không có khả năng tương ứng |
| MS | Không vào Quality | Không | Không | Không có khả năng tương ứng |
| CR | C | Không thấy Incident | Không | Không có khả năng tương ứng |

Không có Respond/Inspect cho Incident trong interface hiện tại. Cột Assign ở đây là **chọn người khi tạo**, không phải một luồng phân công có quyền/history riêng.

## 3. Hiện trạng — RFI

| Role đơn | Scope | View/Create | Respond | Edit/Submit/Assign/Review/Approve/Reject/Correction/Close/Reopen/Export |
|---|---|---|---|---|
| Admin | G | Có | Có, nếu chưa Closed | Chưa triển khai |
| PD | S | Có | Như Admin | Chưa triển khai |
| PM | S | Có | Như Admin | Chưa triển khai |
| SM | S | Có | Như Admin | Chưa triển khai |
| SE | S | Có | Như Admin | Chưa triển khai |
| Worker | Không vào Quality | Không | Không | Chưa triển khai |
| MS | Không vào Quality | Không | Không | Chưa triển khai |
| CR | C | Không thấy RFI | Không | Chưa triển khai |

RFI đã Answered vẫn có thể Respond và ghi đè response cũ. Không có phân tách author/responder/reviewer/approver hay self-response guard.

## 4. Hiện trạng — Inspection/Acceptance

| Role đơn | Scope | View | Create request | Ghi Passed/Failed | Approve/Close/Reopen/Export riêng |
|---|---|---|---|---|---|
| Admin | G | Có | Có | Có | Chưa có |
| PD | S | Có | Có | Có | Chưa có |
| PM | S | Có | Có | Có | Chưa có |
| SM | S | Có | Có | Có | Chưa có |
| SE | S | Có | Có | Có | Chưa có |
| Worker | Không vào Quality | Không | Không | Không | Chưa có |
| MS | Không vào Quality | Không | Không | Không | Chưa có |
| CR | C | Có, chỉ inspection | Không | Không | Chưa có |

RecordInspection đồng thời là ghi kết quả và ảnh hưởng Task. Không có kiểm tra “người yêu cầu không tự inspect”, “inspector không tự approve” hay CR sign-off. `Task.Reopen` là nghiệp vụ Task, không chứng minh Quality.Reopen đã có.

## 5. Trách nhiệm ứng viên

| Chức vụ | Trách nhiệm đề xuất để thảo luận |
|---|---|
| Admin | Quản trị kỹ thuật, hỗ trợ ngoại lệ có lý do/audit; không mặc định ký nghiệm thu hay sửa kết quả chuyên môn |
| PD | Giám sát tổng hợp, escalation và phê duyệt ngoại lệ theo scope được duyệt |
| PM | Điều phối owner/deadline, approve/close theo phân quyền, quản lý tác động tiến độ |
| SM | Báo cáo hiện trường, giao việc khắc phục, tạo RFI/yêu cầu kiểm tra |
| SE | Điều tra kỹ thuật/kiểm tra chất lượng, review response, inspect/verify |
| Worker | Báo sự cố/vướng mắc, thực hiện khắc phục được giao; không approve/accept mặc định |
| MS | Báo vấn đề vật tư/thiết bị, phản hồi phần chuyên môn được giao; không accept công việc mặc định |
| CR | Xem hồ sơ nhà thầu đã phát hành, trao đổi RFI/inspection và tham gia nghiệm thu nếu được thỏa thuận |

Các trách nhiệm này **khác code hiện tại** ở một số điểm, đặc biệt Admin và Worker/MS/CR. Chỉ là đề xuất, không làm thay đổi TASK-01..10.

## 6. Ma trận sơ bộ riêng ba nhóm

Ký hiệu: **ĐX** = đề xuất cấp trong scope; **CT** = cần chốt trách nhiệm/điều kiện; **—** = chưa đề xuất, không phải quyết định từ chối cuối cùng. Mọi ô đều chịu active user, project writable khi ghi, status phù hợp, eligibility linked IDs và audit. `CT` không được tự triển khai thành quyền cho phép.

### 6.1. Incident

| Quyền | Admin | PD | PM | SM | SE | Worker | MS | CR |
|---|---|---|---|---|---|---|---|---|
| View | ĐX | ĐX | ĐX | ĐX | ĐX | CT | CT | CT |
| Create | CT | ĐX | ĐX | ĐX | ĐX | CT | CT | CT |
| Edit | CT | CT | ĐX | ĐX | CT | CT | CT | — |
| Submit | CT | CT | ĐX | ĐX | ĐX | CT | CT | CT |
| Assign | — | CT | ĐX | ĐX | CT | — | CT | — |
| Review | — | ĐX | ĐX | ĐX | ĐX | — | CT | CT |
| Investigate | — | CT | CT | CT | ĐX | CT | CT | CT |
| Respond | — | CT | CT | CT | CT | CT | CT | CT |
| Inspect | — | CT | CT | CT | ĐX | — | CT | CT |
| Verify | — | CT | ĐX | CT | ĐX | — | CT | CT |
| Approve | — | CT | CT | — | CT | — | — | CT |
| Reject | — | CT | CT | CT | CT | — | — | CT |
| Request Correction | — | CT | ĐX | CT | ĐX | — | CT | CT |
| Close | — | CT | ĐX | CT | CT | — | — | CT |
| Reopen | CT | CT | CT | — | CT | — | — | CT |
| Export | CT | ĐX | ĐX | CT | CT | — | — | CT |

Respond/Inspect là phản hồi hành động/xác minh nếu đưa vào scope, không tự tạo workflow trùng Inspection.

### 6.2. RFI thông tin

| Quyền | Admin | PD | PM | SM | SE | Worker | MS | CR |
|---|---|---|---|---|---|---|---|---|
| View | ĐX | ĐX | ĐX | ĐX | ĐX | CT | CT | CT |
| Create | CT | ĐX | ĐX | ĐX | ĐX | CT | CT | CT |
| Edit | CT | CT | ĐX | ĐX | ĐX | CT | CT | CT |
| Submit | CT | CT | ĐX | ĐX | ĐX | CT | CT | CT |
| Assign | — | CT | ĐX | CT | CT | — | — | CT |
| Review | — | CT | ĐX | CT | ĐX | — | CT | CT |
| Investigate | — | CT | CT | CT | CT | — | CT | CT |
| Respond | — | CT | CT | CT | ĐX | — | CT | CT |
| Inspect | — | — | — | — | — | — | — | — |
| Verify | — | CT | CT | CT | CT | — | CT | CT |
| Approve | — | CT | CT | — | CT | — | — | CT |
| Reject | — | CT | CT | CT | CT | — | — | CT |
| Request Correction | — | CT | ĐX | CT | ĐX | CT | CT | CT |
| Close | — | CT | ĐX | CT | CT | — | CT | CT |
| Reopen | CT | CT | CT | CT | CT | — | CT | CT |
| Export | CT | ĐX | ĐX | CT | CT | — | CT | CT |

Investigate/Verify ở đây là xác minh nội dung kỹ thuật, có thể gộp Review; không nhầm Inspect với Request for Inspection. “ĐX Respond” vẫn cần người được giao, không tất cả SE trong project được trả lời mọi RFI.

### 6.3. Inspection/Acceptance

| Quyền | Admin | PD | PM | SM | SE | Worker | MS | CR |
|---|---|---|---|---|---|---|---|---|
| View | ĐX | ĐX | ĐX | ĐX | ĐX | CT | CT | ĐX |
| Create | CT | CT | ĐX | ĐX | ĐX | — | CT | CT |
| Edit | CT | CT | ĐX | ĐX | CT | — | CT | CT |
| Submit | CT | CT | ĐX | ĐX | CT | — | CT | CT |
| Assign | — | CT | ĐX | CT | CT | — | — | CT |
| Review | — | CT | ĐX | CT | ĐX | — | CT | CT |
| Investigate | — | CT | CT | CT | CT | — | CT | CT |
| Respond | — | CT | CT | CT | CT | — | CT | CT |
| Inspect | — | CT | CT | CT | ĐX | — | CT | CT |
| Verify | — | CT | CT | CT | ĐX | — | CT | CT |
| Approve | — | CT | CT | — | CT | — | — | CT |
| Reject | — | CT | CT | CT | CT | — | CT | CT |
| Request Correction | — | CT | ĐX | CT | ĐX | — | CT | CT |
| Close | — | CT | CT | CT | CT | — | — | CT |
| Reopen | CT | CT | CT | — | CT | — | — | CT |
| Export | CT | ĐX | ĐX | CT | CT | — | CT | CT |

Approve formal acceptance không đồng nghĩa RecordInspection Passed. Chỉ chốt sau khi rõ vai trò nhà thầu/chủ đầu tư, cấp nghiệm thu và separation of duties.

## 7. Những điểm phải xác nhận trước triển khai

- Q43: global/scoped của PD trong TASK-11; không suy từ TASK-02/10.
- Q44: CR đơn/đa-role và visibility của Draft/Incident/RFI, đặc biệt quy tắc hợp quyền Quality đã có test.
- Q45: quyền Admin nghiệp vụ và tự kiểm tra/phê duyệt; code hiện không có self-approval guard.
- Q05/Q19/Q20/Q30/Q33: người báo, gửi, phản hồi, kiểm tra và nghiệm thu; có cần assignment riêng không.
- Q41: ngoại lệ dự án đóng; mặc định code hiện chặn mọi ghi Quality.

Xem [54 câu hỏi](10_TASK11_BUSINESS_QUESTIONS.md). Báo cáo này không chốt quyền cuối cùng và không đánh dấu ma trận đề xuất là đã test.
