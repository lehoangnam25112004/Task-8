# 02 — Audit mã nguồn TASK-12

## Phạm vi và số lượng

Đã quét nội dung **365 source/config thuộc dự án**, loại `bin/obj`, runtime DB/upload và JS/CSS vendor. Bao gồm C#, Razor, project/config và JS/CSS ứng dụng; không gọi 365 file này là 365 file C#.

Phân loại không trùng: **37 trực tiếp / 112 gián tiếp / 216 không thuộc tập ứng viên TASK-12**. Với 144 tài liệu ở [01](01_TASK12_DOCUMENTATION_INVENTORY.md), tổng 509 file nội dung: **68 trực tiếp / 221 gián tiếp / 220 còn lại**.

Trực tiếp dùng quy tắc mã định danh tại báo cáo 01, bổ sung ba view Completion và layout có menu Completion. Gián tiếp dùng tín hiệu nội dung cost/budget/handover/report và các phụ thuộc model/access/lifecycle cụ thể được đọc sâu. Migration designer/snapshot, test và seeder có nhắc entity cũng được tính; không đồng nhất số file với số chức năng hoàn thiện. Không thực thi seeder.

Các phụ thuộc bổ sung không có tín hiệu từ khóa gồm các model user/role/project member/phase/task/assignment/progress/WBS/nhân sự/đội/kho/tài liệu/Quality/diary và các service TaskAccess, TaskLifecycle, QualityAccess, QualityService, ConstructionLogAccessService. Entity DocumentVersion nằm trong [DocumentModels](../Models/DocumentModels.cs), dòng 5–35, không phải file DocumentVersion riêng; file này cũng được tính gián tiếp.

## Inventory lõi và bằng chứng

| Thành phần | Hiện trạng, vị trí |
|---|---|
| Entity chi phí | [ProjectExpense](../Models/ProjectExpense.cs), dòng 5–16: 7 trường scalar, Project và người ghi |
| Entity bàn giao | [ProjectHandover](../Models/ProjectHandover.cs), dòng 5–18: 9 trường scalar, người nhận là text |
| DbContext | [ApplicationDbContext](../Data/ApplicationDbContext.cs), dòng 121–123, 919–933: DbSet, amount precision, FK Restrict |
| SQLite schema nguồn | [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs), dòng 26–27, 91–94: hai bảng đã được tạo từ đầu |
| SQL Server lịch sử | [AddCompletionAndReporting](../Migrations.SqlServer/20261111085555_AddCompletionAndReporting.cs), dòng 11–98; không compile vào provider hiện tại |
| Snapshot | [Current snapshot](../Migrations/ApplicationDbContextModelSnapshot.cs): mô hình EF hiện hành; không chứng minh migration đã áp vào DB đang chạy |
| DI/provider | [Program](../Program.cs), dòng 12–16, 49, 65: DefaultConnection, SQLite, đăng ký dashboard và Completion |
| Controller | [CompletionController](../Controllers/CompletionController.cs), dòng 14–93 |
| Interface | [ICompletionService](../Services/Interfaces/ICompletionService.cs), dòng 5–12 |
| Service | [CompletionService](../Services/CompletionService.cs), dòng 10–79 |
| ViewModel | [CompletionViewModels](../ViewModels/CompletionViewModels.cs), dòng 6–31 |
| UI | [Index](../Views/Completion/Index.cshtml), dòng 4–9; [CreateExpense](../Views/Completion/CreateExpense.cshtml), dòng 1–5; [CreateHandover](../Views/Completion/CreateHandover.cshtml), dòng 1–5 |
| Menu | [Layout](../Views/Shared/_Layout.cshtml), dòng 50: tên menu “Chi phí, bàn giao và báo cáo”, không tự chứng minh mọi vai trò có quyền action |
| Dashboard | [Controller](../Controllers/DashboardController.cs), dòng 9–28; [Service](../Services/DashboardService.cs), dòng 9–57; [View](../Views/Dashboard/Index.cshtml), dòng 47 |
| Xuất báo cáo hiện có | [ContractsController](../Controllers/ContractsController.cs), dòng 423–480; [DocumentsController](../Controllers/DocumentsController.cs), dòng 484–658 |

## Chức năng thực sự đã có

| Chức năng | Kết luận source |
|---|---|
| Cost: Create, list, sum | Có. Project + category text + description + amount + date + actor; không edit/detail/workflow/export ở Completion |
| Handover: Create | Có, nếu project không archived và không còn Task khác Completed/Cancelled |
| Confirm | Có, `IsConfirmed=true`, UTC timestamp; không nhận danh tính người xác nhận |
| Archive project | Có guard xác nhận bàn giao + task + incident + RFI + inspection, sau đó Completed/IsArchived |
| Tổng hợp/dashboard | Có count và tổng recorded expense, chưa phải reporting engine theo kỳ |
| XLSX/PDF | Có **binary thật** ở Documents/Contracts dùng ClosedXML/QuestPDF; không phải HTML đổi đuôi |
| In Quality/diary | Có cơ chế riêng từng module; không phải xuất bàn giao TASK-12 |

## Phân quyền và validation hiện tại

- [Controller](../Controllers/CompletionController.cs), dòng 14 dùng `[Authorize(Roles="Admin,Project Director,Project Manager")]`. Index lấy role hiện tại từ DB cho `GetOpenTasks`; các POST không có bước kiểm role/active/member từ DB tương ứng.
- [GetOpenTasks](../Services/CompletionService.cs), dòng 12–21 dùng `TaskAccess`, lọc project trước `Take(100)`. **Không suy rộng** guard này sang Expenses/Handovers/Projects/TotalExpense.
- [Index](../Controllers/CompletionController.cs), dòng 29–33 đọc toàn bộ dự án chưa archived và expense/handover/total không scope. [LoadProjects](../Controllers/CompletionController.cs), dòng 89–92 cũng không scope.
- [AddExpense/CreateHandover](../Services/CompletionService.cs), dòng 24–41 chỉ kiểm project chưa archived, không chặn Completed/Cancelled chưa archived; không nhận roles hoặc xác minh actor hiện hành.
- [Confirm/Archive](../Services/Interfaces/ICompletionService.cs), dòng 10–11 chỉ nhận ID. Chưa có scope/SoD/người xác nhận, không kiểm lại nhiệm vụ khi confirm.
- POST có antiforgery tại [Controller](../Controllers/CompletionController.cs), dòng 43, 61, 72, 80; **antiforgery không thay thế authorization**.
- [ViewModels](../ViewModels/CompletionViewModels.cs), dòng 8–21: Required và Amount > 0 ở form, chưa đồng bộ MaxLength entity, decimal(18,2), ngày hoặc workflow. `[Required] int` không tự chặn 0; service kiểm project tồn tại nhưng chưa có quyền.
- Service dùng `Trim()` và `SaveChangesAsync()` trực tiếp, không validation đầy đủ cho caller khác, không chuyển lỗi persistence/concurrency thành lỗi form theo cơ chế hiện có.
- [Forms](../Views/Completion/CreateExpense.cshtml), dòng 5 và [CreateHandover](../Views/Completion/CreateHandover.cshtml), dòng 5 dùng ModelOnly summary; thiếu field messages nên lỗi ở trường có thể khó thấy.
- Không history/token/dedup cho hai entity. Các lần confirm/archive có check-then-write, chưa bảo vệ đồng thời với task/quality thay đổi.

## Chưa có hoặc chưa đủ căn cứ

Ngân sách phiên bản/WBS allocation, đơn giá và định giá nguồn lực; cost status/duyệt/correction; checklist bàn giao, người tiếp nhận xác thực, SoD, partial/conditional, liên kết Acceptance/DocumentVersion; report catalog/kỳ/filter/snapshot/field permission/export TASK-12.

Không tìm được luồng Payment/Accounting/Invoice/Bank/Payroll nghiệp vụ trong tập source khảo sát. Có danh mục tài liệu Payment tại [DbContext](../Data/ApplicationDbContext.cs), dòng 144: chỉ là phân loại hồ sơ, không phải chức năng thanh toán. Không mở rộng phạm vi.

## Bằng chứng test và giới hạn kết luận

- [TaskIntegrationTests](../tests/ConstructionProjectManagement.Tests/TaskIntegrationTests.cs), dòng 1346–1370: scope open tasks, CR đa vai trò/organization và inactive.
- [Task05UiTests](../tests/WbsUi.Tests/Task05UiTests.cs), dòng 262–281: ba vai trò kiểm **open tasks** ở Completion; không assert expenses/handovers/dropdown/total/confirm/archive.
- Không thấy bộ kiểm thử chuyên biệt TASK-12 cho cost write, bên nhận, checklist, scope POST, concurrent handover hoặc export bàn giao.
- Kết quả TASK-11 trong [báo cáo trước](../docs/TASK11/TASK11_IMPLEMENTATION.md) là lịch sử; không phải kết quả chạy lại hoặc chứng nhận TASK-12.
- Audit này **không chạy build/test**, vì chỉ tạo Markdown và phải tránh app/fixture migration/seed. Không có số pass mới, không ghi “đã pass TASK-12”.
