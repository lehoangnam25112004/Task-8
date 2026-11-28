# 04 — Liên kết TASK-01 đến TASK-11

## Ma trận nguồn, quan hệ và trách nhiệm

“Có dữ liệu” dưới đây nghĩa là có trường/luồng source, **không xác nhận có bản ghi thực trong DB**.

| TASK | Entity/FK, service và dữ liệu nguồn | TASK-12 nên dùng; không được làm thay |
|---|---|---|
| 01 Identity | [RoleNames](../Models/RoleNames.cs), dòng 5–23; [TaskAccess](../Services/TaskAccess.cs), dòng 31–58; Expense.RecordedById, Handover.HandedOverById | Dùng actor active/role DB cho create/update/confirm/view/export. Không tạo role/user từ report; participant không đồng nghĩa quyền dự án |
| 02 Project | [Project](../Models/Project.cs), dòng 25–41; [ProjectService](../Services/ProjectService.cs), dòng 574–598; ProjectId của Expense/Handover | Budget hiện hành, trạng thái, ClientName/members. Không sửa trạng thái dự án khi chỉ phát hành báo cáo; archive qua luồng đã có |
| 03 Contract/Document | [ContractProject](../Models/ContractModels.cs), dòng 25–38; [Documents export](../Controllers/DocumentsController.cs), dòng 578–658; [QualityService](../Services/QualityService.cs), dòng 394–401 | Tham chiếu contract allocation và DocumentVersion được phép xem; hồ sơ hoàn công/kỹ thuật/vận hành/biên bản dùng Document Management. Không tạo kho file/version/duyệt tài liệu mới |
| 04 WBS | [WorkItem](../Models/WorkItem.cs), dòng 9–37; [Task](../Models/Task.cs), dòng 13–23 | Dùng ProjectId/PhaseId/parent/WbsCode phân nhóm; optional cost/handover links còn thiếu. Không tự đổi status WBS từ một Task Passed; tránh cộng task và cha WBS hai lần |
| 05 Work | [Task](../Models/Task.cs), dòng 29–57; [CompletionService](../Services/CompletionService.cs), dòng 37–38 | Task scope, completed/cancelled/open, WorkItem và assignments. Không tự tạo task/đổi assignee hoặc ép Completed từ bàn giao |
| 06 Tracking | [TaskLifecycle](../Services/TaskLifecycle.cs), dòng 61–80, 85–132; TaskProgressHistory | Report kế hoạch/thực tế, ngày, %, chậm, latest inspection. Không định giá % thành tiền hoặc ghi lại progress từ report |
| 07 Workforce | [Employee](../Models/Employee.cs), dòng 7–31; [ConstructionTeam](../Models/ConstructionTeam.cs), dòng 7–24; [Diary workforce](../Models/ConstructionLogDetails.cs), dòng 43–58 | Phân bổ nhân lực/đội và người tham gia. Headcount không phải công/giờ thực tế hoặc tiền lương; đơn giá nhân công UNKNOWN, Payroll ngoài phạm vi |
| 08 Materials | [MaterialTransaction](../Models/MaterialTransaction.cs), dòng 14–41; [MaterialRequest](../Models/MaterialRequest.cs), dòng 10–45; [Material](../Models/Material.cs), dòng 20–33 | Định lượng theo project/task/loại giao dịch, bàn giao vật tư qua phiếu có sẵn. Không trừ/hoàn kho, sinh phiếu hoặc “định giá” global stock trong TASK-12 |
| 09 Equipment | [EquipmentAssignment](../Models/EquipmentAssignment.cs), dòng 14–47; [MaintenanceLog](../Models/EquipmentMaintenanceLog.cs), dòng 7–19 | Trạng thái bàn giao/thu hồi/condition, cost bảo trì có ProjectId nếu phù hợp. Không đổi status/bảo trì/kiểm định hay thu hồi từ bàn giao dự án |
| 10 Diary | [ConstructionLogDetails](../Models/ConstructionLogDetails.cs), dòng 23–124; ConstructionLogAccessService | Hoạt động, actual quantity, lực lượng, operating hours, vật tư, ảnh, history. Không tạo lại nhật ký; quantity usage không tự là stock movement; confirmed log không thay nghiệm thu |
| 11 Quality | [InspectionRequest](../Models/InspectionRequest.cs), dòng 8–37; [Punch](../Models/PunchListItem.cs), dòng 7–23; [QualityAccess](../Services/QualityAccess.cs), dòng 33–94; [Acceptance](../Services/QualityService.cs), dòng 376–410 | Incident tồn đọng, RFI chưa Closed, latest Passed, Acceptance + approved document, punch Verified. Không tạo lại Incident/RFI/punch, đổi requester, bypass SoD hoặc sửa bất biến histories |

## Những điểm không được đánh đồng

1. **Dự án chính/liên kết:** [Project](../Models/Project.cs) không có parent project FK; [ContractProject](../Models/ContractModels.cs), dòng 25–38 nối hợp đồng với nhiều project. Không dùng liên kết hợp đồng để cộng ngân sách/chi phí nhiều project hoặc mở scope. Cần quyết định nhóm 19.
2. **Công trường:** Project.Location và các field vị trí trong diary/Quality là text. Không đủ căn cứ làm khóa master công trường hay đồng nhất chuỗi bằng suy diễn.
3. **Inspection khác Acceptance:** [TaskLifecycle](../Services/TaskLifecycle.cs), dòng 69–80 yêu cầu latest Passed khi Task RequiresInspection hoàn thành. [AcceptInspection](../Services/QualityService.cs), dòng 386–401 còn latest, độc lập, punch Verified, document Approved/cùng project/quyền/link. Một PDF hoặc Task=100% không chứng minh nghiệm thu chính thức.
4. **Diary material usage khác warehouse issued:** cùng hoạt động có thể xuất hiện trong diary, transaction và expense nhập tay; cộng tất cả sẽ tính đôi.
5. **Contract value khác Budget khác ActualCost:** chỉ so sánh khi cùng basis/currency/scope và nguồn đã xác nhận, không chuyển contract total thành expense.
6. **Equipment Handover khác ProjectHandover:** dùng liên kết chứng minh hoàn tất bàn giao thiết bị nếu checklist yêu cầu, không tạo lại luồng TASK-09.

## Giữ ranh giới đã chốt

[TASK11 integration](../../task_11_cross_module_integration_notes.md), dòng 4–16 là bằng chứng bắt buộc giữ scope/active, lifecycle, version, không side effect kho/thiết bị/nhật ký và giữ archive guard.

[CompletionService](../Services/CompletionService.cs), dòng 53–78 hiện yêu cầu: có handover confirmed, không task mở (Cancelled được loại), Incident chỉ Resolved/Closed, RFI Closed, không **bất kỳ** Inspection Pending. Không thay guard này bằng “chỉ latest”, chỉ sự cố nghiêm trọng hoặc “đã có PDF” khi chưa được quyết định riêng.

Một gate handover chặt hơn, nếu được phê duyệt, phải là quy tắc được xác định rõ, không sửa âm thầm TASK-11. Reporting chỉ đọc nguồn; khi cần thay đổi nguồn phải điều hướng về module sở hữu và đi qua quyền/validation hiện có.

## Tái sử dụng kỹ thuật có điều kiện

- Dùng pattern active/project scope trong [TaskAccess](../Services/TaskAccess.cs), dòng 31–58, nhưng phải chọn quyền thao tác **riêng TASK-12**, không gọi “CanManageQuality” để duyệt cost.
- Dùng truy vấn visibility của module cho record/field nhạy cảm, không chỉ lọc ProjectId rồi lộ hồ sơ nội bộ hoặc lịch sử không được phép xem.
- Dùng [Documents all-filtered paging](../Controllers/DocumentsController.cs), dòng 789–809 và ClosedXML/QuestPDF đã cài; cần kiểm quyền export/filter riêng và tính nhất quán, không copy filter frontend rồi export toàn DB.
- Dùng pattern history bất biến tại [DbContext](../Data/ApplicationDbContext.cs), dòng 1015–1051; giữ nguyên lịch sử TASK-01..11, không backfill audit giả.

Các cơ chế này là nguồn tái sử dụng, **không phải đề xuất thay toàn bộ access service bằng một service chung ngay trong audit**.
