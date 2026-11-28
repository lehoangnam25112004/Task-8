# 09 — Khoảng trống và rủi ro

## Mức độ và căn cứ

Đánh giá tĩnh, không khai thác URL, thay đổi dữ liệu hoặc chạy test. **Cao**: nguy cơ scope/integrity hoặc kết luận nghiệp vụ sai; **Vừa**: độ đúng/UX/khả năng mở rộng. Không gọi tất cả khoảng trống là bug: feature chưa chốt là **NEED BUSINESS CONFIRMATION**.

| ID | Mức | Gap/risk và bằng chứng | Hướng xử lý sau khi được duyệt |
|---|---|---|---|
| R01 | Cao | Completion projects/expenses/handovers/total/options không scope: [Controller](../Controllers/CompletionController.cs), dòng 29–33, 89–92 | Scope từ DB trước list/sum/paging/options; assert ngoài project ở mọi tập, không chỉ open tasks |
| R02 | Cao | POST coarse cookie role, không active/member/role DB; [Controller](../Controllers/CompletionController.cs), dòng 43–84; [Service](../Services/CompletionService.cs), dòng 24–57 | Actor/current roles và project permission mỗi request/service; stale cookie/direct ID tests |
| R03 | Cao | “Project active” chỉ !archived: [Service](../Services/CompletionService.cs), dòng 26, 35 | Chốt lifecycle; không ghi Completed/Cancelled thông thường; preserve authorized historical read |
| R04 | Cao | Không receiver FK/ConfirmedBy/SoD: [Model](../Models/ProjectHandover.cs), dòng 11–17; confirm service dòng 44–50 | Bên nhận/phân công/actor độc lập; không dùng tên text như chứng minh xác nhận |
| R05 | Cao | Handover create/confirm thiếu latest Acceptance/punch/docs/Quality gate và recheck: [Service](../Services/CompletionService.cs), dòng 33–50 | Gate theo type/scope đã chốt; không thay archive guard của TASK-11 |
| R06 | Cao | Check-then-save không token/transaction bảo vệ check task/quality và confirm/archive: [Service](../Services/CompletionService.cs), dòng 37–49, 58–77 | Chốt cách serialize/revalidate; hai context thật và task reopen/inspection mới đồng thời |
| R07 | Cao | Amount form không scale/max decimal phù hợp, service không validation đủ: [VM](../ViewModels/CompletionViewModels.cs), dòng 8–21; [DbContext](../Data/ApplicationDbContext.cs), dòng 919–920 | Boundary tests decimal/date/text/FK; lỗi persistence hiển thị rõ, không tin precision SQLite |
| R08 | Cao | Expense không source/dedup/history/status: [Model](../Models/ProjectExpense.cs), dòng 5–16 | Chốt nguồn authoritative/correction và append-only; không tự gán legacy approved |
| R09 | Cao | Quantity không UnitPrice; maintenance có Cost nhưng có thể trùng manual Expense: [Material](../Models/Material.cs), [MaintenanceLog](../Models/EquipmentMaintenanceLog.cs), dòng 11–15 | Không zero-fill thiếu giá; source trace/dedup; không cộng diary+issue+manual |
| R10 | Cao | Cost total Dashboard không financial permission riêng: [Service](../Services/DashboardService.cs), dòng 53–56; [View](../Views/Dashboard/Index.cshtml), dòng 47 | Chốt field visibility từng role/client; view/aggregate/export cùng policy |
| R11 | Vừa | ActiveUserCount global; task count chỉ project không worker assignment; [Dashboard](../Services/DashboardService.cs), dòng 25, 32–38 | Chốt aggregate disclosure và KPI denominator; không gọi count là task cá nhân |
| R12 | Vừa | Total all rows khác latest100 list; N0 mất phần lẻ hiển thị: [Controller](../Controllers/CompletionController.cs), dòng 30–33; [Index](../Views/Completion/Index.cshtml), dòng 6–7 | Scoped/filter totals + paging + currency/precision rõ; >100 rows test |
| R13 | Vừa | Query tuần tự, paging export nguồn đang đổi, timezone không thống nhất: [Dashboard](../Services/DashboardService.cs), dòng 22–56; [Documents](../Controllers/DocumentsController.cs), dòng 789–809 | As-of/cutoff/snapshot hoặc ghi rõ live; date UTC+07 và export consistency |
| R14 | Vừa | Completion forms thiếu maxlen và field error spans: [VM](../ViewModels/CompletionViewModels.cs), dòng 6–21; [Expense form](../Views/Completion/CreateExpense.cshtml), dòng 5 | Đồng bộ validation/UI, thử lỗi field/service/concurrency |
| R15 | Cao nếu triển khai sai | Partial/conditional/checklist/approval chưa có schema/quy tắc | Chốt nhóm 8–13; không archive khi global guard fail, không tự sinh/đóng Punch |
| R16 | Cao nếu triển khai sai | “Approved Document” bị nhầm Passed/Accepted; [Acceptance](../Services/QualityService.cs), dòng 386–401 | Giữ latest, SoD, link, Approved version cùng project; không sửa RequestedById |
| R17 | Cao nếu triển khai sai | Dùng contract-linked projects hoặc text site để mở scope/cộng trùng: [ContractProject](../Models/ContractModels.cs), dòng 25–38; [Project](../Models/Project.cs) | Chốt hierarchy/site; giữ mỗi project authorization độc lập |
| R18 | Vừa | Tài liệu SQL Server/OLD DONE/gap Quality cũ: [System Design](../docs/02_System_Design/System_Design.md), dòng 6; [Inventory](../TASK_FUNCTION_INVENTORY.md), dòng 185–231 | Lưu historical provenance; dùng current source, không sửa docs cũ trong audit |
| R19 | Cao nếu triển khai sai | Export/snapshot download có thể rộng hơn view/file policy | Tái dùng scoped export pattern [Documents](../Controllers/DocumentsController.cs), dòng 578–658 nhưng chốt quyền TASK-12 riêng; kiểm URL/field/file |
| R20 | Vừa | Chưa có test dedicated cost/handover đầy đủ; [UI test](../tests/WbsUi.Tests/Task05UiTests.cs), dòng 262–281 chỉ open tasks | Viết test hành vi đã chốt, không xóa/skip/hạ assert hồi quy |
| R21 | Vừa | Export hợp đồng ép amount decimal sang double: [Controller](../Controllers/ContractsController.cs), dòng 441–442; có nguy cơ mất độ chính xác giá trị lớn nếu copy pattern sang Cost | Chốt kiểu dữ liệu XLSX/hiển thị, test giá trị biên; tái dùng thư viện không copy cast thiếu kiểm chứng |

## Thứ tự giải quyết được đề xuất, không thực thi

1. Chốt phạm vi/roles/scope/SoD/lifecycle và định nghĩa cost; giữ archive/RequiresInspection/latest.
2. Hoàn thiện guard và validation lõi cùng test focused; không thêm export trước khi scope đúng.
3. Chốt nguồn định giá/budget/correction và loại/checklist/document bàn giao; additive schema, copy DB riêng có opt-in sau phê duyệt.
4. Reporting catalog/filter/currency/timezone/consistency/field permission; tái dùng export thật.
5. Snapshot/scheduler/templates nâng cao, partial/conditional và công trường nhiều tầng chỉ khi chọn.

Không triển khai “quick fix” mở global PD, bypass SoD, tự approved legacy, sửa requester, lấy quantity*0, bỏ pending inspection lịch sử hoặc coi test smoke là pass.

## Chưa thể kiểm chứng trong audit

- **UNKNOWN** DB triển khai: migration applied, số record, dữ liệu legacy/trùng/ngoài project, decimal lớn/rate/currency; không mở DB thật.
- **UNKNOWN** Rule được AGENTS dẫn tới nhưng không tồn tại.
- **UNKNOWN** 7 upload binary: chỉ inventory loại file, không đọc nội dung ngoài scope source.
- **NEED BUSINESS CONFIRMATION** 63 câu hỏi trong [10](10_TASK12_BUSINESS_QUESTIONS.md), không tự trả lời.
- Build/test không chạy cho thay đổi Markdown-only. Kết quả TASK-11 trước đó không được trình bày như kết quả TASK-12.

## Kiểm chứng read-only và bàn giao

Baseline trước audit lưu hash 501 file source/tài liệu đọc được trong repository và git status ở session workspace. Đã đối chiếu: **501/501 file giữ nguyên hash**, không file baseline bị xóa; git status ngoài thư mục báo cáo không đổi, chỉ thêm **10 báo cáo**. Inventory đủ **144 dòng duy nhất**, đúng **31 T/109 G/4 K**; đủ **63 QID duy nhất/21 nhóm**, gồm **54 bắt buộc/9 giai đoạn sau**. Liên kết file được kiểm tra và không phát hiện nội dung đăng nhập trong báo cáo. Baseline loại runtime DB/upload; không hash/mở nội dung DB thật để “kiểm tra read-only”.

Chỉ các báo cáo TASK12_AUDIT_REPORT là deliverable mới; inventory/hash dùng cho thao tác kiểm chứng nằm ngoài repository trong session workspace. Không sửa source TASK-01..11, DB/config/roles/packages; không triển khai thanh toán/kế toán; không commit/push.
