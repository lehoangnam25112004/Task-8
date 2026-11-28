# 07 — Phân tích Reporting Management

## Năng lực đã có

| Chức năng | Bằng chứng | Giới hạn |
|---|---|---|
| Completion tổng hợp | [Controller](../Controllers/CompletionController.cs), dòng 29–33; [Index](../Views/Completion/Index.cshtml), dòng 6–9 | Cost gần nhất100, handover gần nhất100, open tasks100, tổng expense toàn DB; không filter/paging/kỳ/export |
| Dashboard | [Service](../Services/DashboardService.cs), dòng 13–56 | Project scope + quality record scope; không period/as-of/snapshot |
| Statistics Documents | [Controller](../Controllers/DocumentsController.cs), dòng 462–573 | Nhóm category/project/status/upload month, xuất XLSX/PDF thật; tháng theo UploadedAt chưa là chính sách kỳ TASK-12 UTC+07 |
| Documents list export | [Controller](../Controllers/DocumentsController.cs), dòng 578–658, 789–809 | Dùng filtered paging của module, lấy tất cả trang; cần cân nhắc dữ liệu đổi trong khi phân trang |
| Contracts export | [Controller](../Controllers/ContractsController.cs), dòng 423–480 | ClosedXML và QuestPDF, visibility service; không phải report bàn giao/cost |
| In diary/Quality | [Diary Details](../Views/ConstructionLogs/Details.cshtml), dòng 17–36; [Quality Print action](../Controllers/QualityController.cs), dòng 248–257; [Print view](../Views/Quality/Print.cshtml), dòng 5–14 | In theo quyền/module; browser save PDF khác binary PDF do server sinh |

[csproj](../ConstructionProjectManagement.csproj), dòng 15, 26 đã có ClosedXML và QuestPDF. Không cần cài package để khảo sát khả năng XLSX/PDF. Không tìm thấy export CSV TASK-12 trong tập source; không suy không có PDF/Excel ở toàn hệ thống chỉ vì Completion thiếu export.

## Catalog báo cáo tham khảo

| Báo cáo | Nguồn và trường cần tái sử dụng | Điều kiện/điểm còn thiếu |
|---|---|---|
| Tổng quan dự án | Project.Status/Budget, Task.Status/dates/%, Quality, Handover | Phân biệt project count đang hoạt động, đã archive và khách hàng |
| Tiến độ/WBS | WorkItem/Task/ProgressHistory, diary.ActualQuantity, latest inspection | Định nghĩa denominator, leaf/parent, cancelled, weighting; diary quantity không tự thay % |
| Nhân lực | Employee/team/project member/task assignments và diary workforce | Count nhân sự duy nhất khác tổng headcount các ca; không suy giờ/lương; scope và snapshot |
| Vật tư | Request/item/transaction by project/task/date/type | Global stock khác sử dụng project; issue khác diary consumption; không UnitPrice nên giá trị chưa định được |
| Thiết bị | Assignment/return/condition, maintenance và diary hours | Assignment duration khác operating hours; tránh cộng hai nguồn cho cùng usage |
| Quality/sự cố | Scoped Incident/RFI/Inspection/Punch + latest + Acceptance | Tổng số lịch sử khác số task có latest failed/pending; không lộ internal incident hoặc RFI ngoài quyền |
| Chi phí | Budget và ProjectExpense; optional định giá đã chốt | Recorded total chưa approved ActualCost; cùng currency/baseline/date/scope; completeness khi thiếu giá |
| Bàn giao | ProjectHandover và các link/checklist tương lai | Hiện chỉ confirmed boolean, chưa thể thống kê conditional/partial/missing document một cách đáng tin |

Nguồn model và ranh giới ở [03](03_TASK12_EXISTING_DATA_MODEL.md) và [04](04_TASK12_CROSS_MODULE_ANALYSIS.md). Catalog trên là đề xuất lựa chọn, không yêu cầu mặc định triển khai tất cả.

## Dashboard: đúng chỗ nào, cần lưu ý gì

Theo [DashboardService](../Services/DashboardService.cs):

- Dòng 13–21: project chưa archived trong access, QualityAccess lọc từng hồ sơ.
- Dòng 25: ActiveUserCount **toàn hệ thống**, không cùng project scope.
- Dòng 32–38: tasks theo project, không áp `CanViewTrackingTask` assignment predicate. Worker có thể thấy count rộng hơn danh sách task được giao; cần quyết định aggregate permission.
- Dòng 39–41: pending material count theo project, chưa thể hiện material field/record policy từng vai trò.
- Dòng 53–56 và [View](../Views/Dashboard/Index.cshtml), dòng 47: TotalExpense trong project scope nhưng hiển thị cho mọi user active vào Dashboard, chưa cost permission riêng (gồm Worker/MS/CR).
- CompletedProjectCount chỉ xét tập **chưa archive**; số dự án completed+archived không nằm trong total này, nên không gọi là tổng lịch sử đã hoàn thành.
- Query nối tiếp không snapshot chung, `now` UTC, overdue so datetime đầy đủ. Có thể khác “quá hạn cuối ngày UTC+07”.

Không sửa các KPI trong audit. Quyền aggregate/financial field và định nghĩa từng KPI phải chốt riêng, không copy quyền toàn màn hình.

## Kỳ, filter và nhất quán

Hiện Completion/Dashboard chưa có daily/weekly/monthly/quarterly/custom period hoặc chốt báo cáo. Khi triển khai cần quyết định:

1. Calendar `Asia/Ho_Chi_Minh`, tuần bắt đầu ngày nào, expense date so với recorded/confirmed date, report cutoff UTC.
2. Dùng khoảng `[start, end)` khi chuyển ngày địa phương sang UTC; không dùng tùy ý giờ server.
3. Live hay frozen/as-of; nguồn thay đổi trong khi aggregate/export phải có nhất quán hoặc ghi rõ thời điểm/giới hạn.
4. Filter project/site/WBS/task/status/resource chỉ trên scope được phép; tổng, biểu đồ, drilldown và export cùng tập dữ liệu.
5. Dự án archived có được chọn cho báo cáo lịch sử không; quyền đọc khác quyền ghi.
6. Lịch tự động/review/approve report chỉ nếu có nhu cầu, không mặc định background scheduler hoặc bảng aggregate mới.

## Xuất và tái sử dụng

- XLSX/PDF đã có thư viện và pattern thật; CSV có thể xem xét nhưng phải chống formula injection và bảo vệ trường nhạy cảm.
- [Contracts export](../Controllers/ContractsController.cs), dòng 441–442 ép giá trị decimal sang double. Tái sử dụng thư viện không có nghĩa bảo toàn mọi amount lớn; cần chốt kiểu xuất/hiển thị chính xác và test biên số tiền, không copy cast này mặc định.
- Dữ liệu >100 phải export đủ tập đã lọc, không dùng danh sách gần nhất100 làm toàn bộ report.
- Quyền download phải kiểm lại user active/role/scope/field/document hiện tại, kể cả file snapshot đã sinh hoặc URL trực tiếp.
- Chốt numeric precision, format/currency, tiếng Việt, A4, repeated header, page numbers, giới hạn dòng/dung lượng/timeouts; không cắt âm thầm.
- “Review/Approve report” khác duyệt document và khác xác nhận cost; không dùng role quản lý kỹ thuật để thay thẩm quyền nghiệp vụ.
- Reporting live nên query/DTO từ nguồn sở hữu. Snapshot chỉ phục vụ chốt kỳ/phát hành nếu được chọn, không giữ bản sao toàn bộ task/kho/Quality.

Các vấn đề cần quyết định tập trung ở nhóm 14–18, 20–21 trong [10](10_TASK12_BUSINESS_QUESTIONS.md). Audit không tạo/export báo cáo chứa dữ liệu kinh doanh.
