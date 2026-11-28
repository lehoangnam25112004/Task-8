# 05 — Phân tích Cost Management

## Ranh giới bắt buộc

Cost phục vụ **kiểm soát chi phí dự án xây dựng**, không Payment/Accounting/Invoice/Bank/Payroll/công nợ/thu chi. “Ghi nhận chi phí” trong [Business 12](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md), dòng 9–20 và [ProjectExpense](../Models/ProjectExpense.cs) không chứng minh đã thanh toán. Không thêm tài khoản ngân hàng, sổ quỹ, hóa đơn thanh toán, bút toán hoặc bảng lương.

Danh mục tài liệu Payment ở [DbContext](../Data/ApplicationDbContext.cs), dòng 144 chỉ được ghi nhận là nhãn hồ sơ ngoài phạm vi, không triển khai nghiệp vụ tiền.

## Có gì và còn thiếu gì

| Nhóm | Hiện có | Chưa có/cần xác nhận |
|---|---|---|
| Ngân sách dự án | [Project.Budget](../Models/Project.cs), dòng 25; [ProjectService](../Services/ProjectService.cs), dòng 587–590 chặn âm | Baseline/version, currency, phạm vi chi phí và thời gian hiệu lực |
| Chi phí kế hoạch | Budget một giá trị tổng | WBS/task/resource allocation, đơn giá, hạn mức và cách sửa dự toán |
| Chi phí thực tế | [AddExpense](../Services/CompletionService.cs), dòng 24–30: nhập tay category/description/amount/date/actor | Nguồn chứng minh, status kiểm tra/xác nhận, correction, nguồn định giá tự động |
| Phân loại | Category text max100 | Danh mục và mapping; không tự gộp text legacy |
| Phân tích | [Completion Index](../Controllers/CompletionController.cs), dòng 30–33: gần nhất100 và total toàn DB | Filter/paging, scoped total, variance, budget alerts, drilldown |
| Kiểm soát | Form amount >0; project chưa archived | Service validation, Completed/Cancelled guard, dedup, lịch sử/token, role/active/member, lỗi persistence |

## Nguồn định giá

| Loại chi phí | Dữ liệu source | Điều kiện trước khi được gọi “ActualCost” |
|---|---|---|
| Nhân công | [Employee](../Models/Employee.cs), dòng 7–31; [Diary workforce](../Models/ConstructionLogDetails.cs), dòng 43–58 | Không có labor rate trong model đã đọc; headcount/absent không phải giờ tính chi phí. Cần định nghĩa thời lượng/đơn vị/rate date, không dùng lương cá nhân hoặc tự tạo Payroll |
| Vật tư | [Transaction](../Models/MaterialTransaction.cs), dòng 14–41 và [Diary material](../Models/ConstructionLogDetails.cs), dòng 79–93 | Không UnitPrice trong Material/transaction. Chốt giá tham chiếu, loại giao dịch tính cost, thời điểm ghi nhận và nguồn duy nhất; không cộng cả issued và diary usage |
| Thiết bị sử dụng | [Diary equipment](../Models/ConstructionLogDetails.cs), dòng 59–73 và [Assignment](../Models/EquipmentAssignment.cs), dòng 14–47 | Operating/downtime/assignment không có usage rate; khoảng bàn giao không tự là giờ tính phí; cần cách định giá |
| Thiết bị bảo trì | [MaintenanceLog](../Models/EquipmentMaintenanceLog.cs), dòng 11–15 | Nullable Cost/ProjectId: phân bổ khoản không project, date basis, và loại trừ khi đã nhập ProjectExpense |
| Vận hành/phát sinh/khác | ProjectExpense category/description | Từ text không suy được nguồn hay trạng thái duyệt; cần link chứng cứ và nguyên tắc ghi nhận |
| Hợp đồng | [ContractProject](../Models/ContractModels.cs), dòng 25–38 và value history dòng 73–90 | AllocatedValue/CurrentValue là giá trị hợp đồng, không expense thực tế; chỉ là tham chiếu kiểm soát |

Không có cơ sở nói vật tư/thiết bị/nhân công “tự động tính được cost” chỉ vì có quantity. Rate bên ngoài và dữ liệu thực tế: **UNKNOWN**.

## Công thức tham khảo — NEED BUSINESS CONFIRMATION

- `RecordedExpense = SUM(ProjectExpense.Amount)` trong cùng scope/filter/date basis. Đây là ý nghĩa hiện có, chưa phân biệt Approved/Confirmed.
- `Variance = ActualCost - ApprovedBudgetBaseline`; dương là vượt. Chỉ dùng khi cùng currency, phạm vi và định nghĩa ActualCost.
- `VariancePercent = Variance / Baseline * 100`; baseline = 0 thì **không xác định**, không trả 0% giả.
- Nếu định giá nguồn lực: `QuantityEligible * UnitRateEffectiveAtCostDate`, làm tròn theo quy tắc đã chốt. Dòng thiếu giá phải hiển thị “chưa định giá” và completeness, không âm thầm coi 0.
- Khi tổng WBS/task: không cộng leaf + parent rollup và không lặp cost chung trong nhiều linked projects.
- Budget không phải earned value. Không đưa EVM/CPI/SPI hay dự báo tiền từ % task nếu chưa có baseline/định lượng và nhu cầu được duyệt.

## Workflow chưa được quyết định

Entity hiện không status. Draft/Submitted/Reviewed/Confirmed/Rejected/Archived trong yêu cầu là **các trạng thái cần đánh giá**, không bắt buộc triển khai tất cả. Có thể chọn ghi nhận đơn giản có audit hoặc workflow kiểm tra/xác nhận độc lập. Nếu chọn workflow: phải chốt ai tạo/sửa/submit/review/confirm/export; dữ liệu confirmed không sửa đè, correction giữ bản gốc và lý do.

Legacy expense chỉ chứng minh “đã ghi nhận”; không tự đánh dấu approved, tự tạo reviewer hay audit quá khứ. Xem Q04–Q21 và Q58–Q63 trong [10](10_TASK12_BUSINESS_QUESTIONS.md).

## Rủi ro và kiểm thử tương lai

Ưu tiên scoped lists/totals/dropdowns/POST; active/role DB; project lifecycle; amount precision/range/ngày và độ dài; double source; budget version; correction; cùng project cho mọi FK; đồng thời hai người. Không lấy UI chỉ nhập tay hoặc full TASK-11 pass làm chứng nhận cost.

Đề nghị sau khi chốt đặc tả: test scope 8 vai trò + CR đa vai trò/stale cookie; amount 0/âm/max/scale; ngày biên UTC+07; duplicate source và correction; total vượt100 dòng/khớp filter; bảo toàn kho, thiết bị, task và legacy. **Chưa viết/chạy các test này trong audit.**
