# 10 — 63 câu hỏi nghiệp vụ cần quyết định

## Cách sử dụng

Đủ **21 nhóm** theo yêu cầu, Q01–Q63 không trùng ID. **BẮT BUỘC**: cần chốt trước phần triển khai phụ thuộc. **GIAI ĐOẠN SAU**: có thể hoãn tính năng, không được hiểu là đã triển khai hoặc đã pass test.

Mọi câu hỏi hiện **NEED BUSINESS CONFIRMATION**. A/B/C là phương án; ưu/nhược và khuyến nghị không phải câu trả lời thay người dùng. Các ma trận ở [08](08_TASK12_ROLE_PERMISSION_PRELIMINARY.md) cũng chưa được duyệt. Không mở rộng Payment/Accounting/Invoice/Bank/Payroll/công nợ/thu chi ở bất cứ phương án nào.

## 1. Phạm vi tổng thể TASK-12

Căn cứ: [Business 12](../docs/01_Business_Analysis/Business_12_Cost_Completion_Handover_Reports.md), dòng 9–22 mới mô tả ghi chi phí, bàn giao và tổng hợp đơn giản.

### Q01 — [BẮT BUỘC] MVP gồm những phần nào?

A: Cost nhập tay + bàn giao hoàn thành dự án + báo cáo live; ưu ít phụ thuộc, nhược chưa phân bổ/partial. B: thêm budget/WBS/checklist/version; ưu kiểm soát tốt, nhược cần chốt nhiều nguồn. C: toàn bộ loại bàn giao/định giá/scheduler; ưu rộng, nhược rủi ro và thời gian cao.

**Khuyến nghị:** A với guard/audit đúng trước, chọn từng phần B có căn cứ; không mặc định C.

### Q02 — [BẮT BUỘC] Thứ tự ưu tiên khi nguồn định giá chưa đủ?

A: hoàn thiện scope/validation/handover gate rồi reporting; ưu bảo vệ lõi, nhược dashboard mới đến sau. B: mở reporting trước; ưu dễ thấy kết quả, nhược có thể tổng hợp dữ liệu sai/quá scope. C: làm song song các module; ưu nhanh nếu đặc tả đủ, nhược dễ quyết định lệch nhau.

**Khuyến nghị:** A; tính năng nhìn thấy không được ưu tiên hơn integrity.

### Q03 — [BẮT BUỘC] “Công trường” là đối tượng nào trong TASK-12?

A: dùng project và Location text chỉ để hiển thị; ưu không tạo master giả, nhược chưa lọc site chuẩn. B: master Site thuộc Project; ưu rõ phạm vi, nhược cần schema/quyền/legacy mapping. C: site xuyên nhiều project; ưu hỗ trợ phức tạp, nhược scope và tổng hợp khó.

**Khuyến nghị:** A cho MVP; B/C chỉ sau khi chốt mô hình thực tế.

## 2. Quản lý chi phí

Căn cứ: [ProjectExpense](../Models/ProjectExpense.cs), dòng 5–16 và [VM](../ViewModels/CompletionViewModels.cs), dòng 8–12; hiện không currency/status/source.

### Q04 — [BẮT BUỘC] Tiền tệ và độ chính xác của cost?

A: một tiền tệ dự án, precision(18,2), format theo tiền tệ; ưu đơn giản, nhược không đa tiền. B: một VND, ghi số nguyên; ưu dễ đối chiếu, nhược cần quy tắc legacy phần lẻ. C: đa tiền tệ có tỷ giá/basis chốt; ưu đa dự án, nhược phức tạp và không được suy tỷ giá.

**Khuyến nghị:** A hoặc B theo dữ liệu thật; không cộng khác currency. Không biến tỷ giá tham chiếu thành giao dịch ngân hàng.

### Q05 — [BẮT BUỘC] Sửa sai chi phí đã ghi nhận bằng cách nào?

A: sửa nháp, sau xác nhận tạo correction liên kết bản gốc/lý do; ưu trace đầy đủ, nhược thêm workflow. B: sửa mọi lúc nhưng lưu history; ưu thao tác nhanh, nhược report chốt kỳ dễ đổi. C: không sửa, tạo bản thay thế vô hiệu hóa bản cũ; ưu rõ version, nhược phải chốt cách tính total.

**Khuyến nghị:** A nếu có Confirm; chốt correction âm hay bản thay thế, không xóa lịch sử hoặc tạo bút toán kế toán.

### Q06 — [BẮT BUỘC] Cost trên project Completed/Cancelled nhưng chưa archived được phép làm gì?

A: read-only; ưu thống nhất lifecycle, nhược điều chỉnh bổ sung cần ngoại lệ. B: chỉ correction được cấp quyền/lý do; ưu xử lý thực tế, nhược cần kiểm soát riêng. C: tạo/sửa như project mở; ưu dễ dùng, nhược sai khóa nghiệp vụ.

**Khuyến nghị:** A, hoặc B có đặc tả ngoại lệ; không giữ C chỉ vì code hiện mới kiểm !IsArchived.

## 3. Ngân sách và chi phí kế hoạch

Căn cứ: [Project.Budget](../Models/Project.cs), dòng 25; [ProjectService](../Services/ProjectService.cs), dòng 587–590; chưa baseline/WBS cost.

### Q07 — [BẮT BUỘC] Budget là tổng nào dùng để đối chiếu?

A: Project.Budget hiện hành, ghi rõ chưa baseline; ưu dùng dữ liệu có sẵn, nhược thay đổi làm variance đổi. B: budget baseline đã duyệt theo version; ưu so sánh đáng tin, nhược cần duyệt và hiệu lực. C: contract AllocatedValue; ưu có tham chiếu, nhược giá trị hợp đồng không phải cost budget.

**Khuyến nghị:** B nếu cần kiểm soát chênh lệch chính thức; A cho tham khảo, không mặc định C.

### Q08 — [BẮT BUỘC] Có phân bổ budget theo WBS/task/resource không?

A: chỉ project; ưu ít dữ liệu cần nhập, nhược không drilldown dự toán. B: WBS leaf rồi rollup; ưu phù hợp xây dựng, nhược cần kiểm tổng phân bổ. C: cả WBS/task/resource; ưu chi tiết, nhược dễ trùng allocation.

**Khuyến nghị:** B nếu WBS là đơn vị quản lý chi phí; nếu chọn C phải chỉ rõ một basis rollup.

### Q09 — [BẮT BUỘC] Điều chỉnh budget có hiệu lực và thẩm quyền thế nào?

A: PM đề xuất, PD xác nhận version mới/ngày hiệu lực; ưu tách trách nhiệm, nhược thêm bước. B: PM sửa trực tiếp có history; ưu nhanh, nhược baseline dễ mất nghĩa. C: chỉ ngoài hệ thống, nhập snapshot được kiểm; ưu không xây workflow mới, nhược cần quy trình nhập đáng tin.

**Khuyến nghị:** A hoặc C; không tự backfill người duyệt hay thay budget của legacy.

## 4. Ghi nhận chi phí thực tế

Căn cứ: [AddExpense](../Services/CompletionService.cs), dòng 24–30 và [ProjectExpense](../Models/ProjectExpense.cs), dòng 5–16.

### Q10 — [BẮT BUỘC] ActualCost lấy tất cả ghi nhận hay chỉ bản xác nhận?

A: tất cả recorded, đặt đúng tên; ưu tương thích, nhược có thể gồm dữ liệu chưa kiểm. B: chỉ Confirmed trong total chính thức, draft riêng; ưu đáng tin, nhược cần workflow. C: hai tổng recorded/confirmed; ưu minh bạch, nhược nhiều chỉ số.

**Khuyến nghị:** C nếu có workflow; không gọi mọi expense cũ là Confirmed.

### Q11 — [BẮT BUỘC] Cost cần bao nhiêu bước và có SoD không?

A: ghi nhận đơn giản có audit, không duyệt; ưu nhẹ, nhược ít kiểm soát. B: Draft→Submitted→Confirmed/Rejected, maker không confirm; ưu đủ kiểm soát, nhược cần người duyệt. C: thêm Reviewed và nhiều cấp; ưu phân tầng, nhược có thể quá mức.

**Khuyến nghị:** B cho cost cần xác nhận, A nếu chỉ tham khảo; không mặc định C.

### Q12 — [BẮT BUỘC] Ngày ghi nhận cost và nhập bổ sung được tính vào kỳ nào?

A: ExpenseDate địa phương, cho backdate có lý do/nguồn; ưu phản ánh thi công, nhược đổi kỳ cũ. B: ngày ConfirmedAt; ưu kỳ khóa rõ, nhược lệch ngày phát sinh. C: lưu cả cost date/recorded/confirmed, báo cáo chọn basis; ưu trace tốt, nhược phải ghi rõ filter.

**Khuyến nghị:** C; chốt future date, backdate và kỳ đã chốt thay vì dùng giờ server.

## 5. Phân loại chi phí

Căn cứ: [Category](../Models/ProjectExpense.cs), dòng 10 là text max100, chưa danh mục.

### Q13 — [BẮT BUỘC] Category dùng text hay danh mục?

A: text tự do có chuẩn hóa tìm kiếm; ưu giữ legacy, nhược phân loại khó. B: catalog nhân công/vật tư/thiết bị/vận hành/phát sinh/khác; ưu report nhất quán, nhược cần mapping. C: cây category nhiều cấp; ưu linh hoạt, nhược rollup/trùng phức tạp.

**Khuyến nghị:** B với “legacy chưa phân loại”, không tự gộp text gần giống.

### Q14 — [BẮT BUỘC] Chi phí chung được phân bổ vào scope nào?

A: project-only; ưu tránh chia giả, nhược không cost theo task. B: optional WBS/task thuộc project, một owner; ưu trace đơn giản, nhược cost dùng chung chưa chia. C: allocation nhiều item có tỷ lệ; ưu chi tiết, nhược cần tổng tỷ lệ và rounding.

**Khuyến nghị:** B, giữ project-only cho cost chung; C cần quy tắc tổng và chống tính hai lần.

### Q15 — [GIAI ĐOẠN SAU] Có tag cost center, direct/indirect hoặc phát sinh hợp đồng?

A: không ở MVP; ưu ít nhập liệu, nhược phân tích hạn chế. B: tag tham khảo; ưu mở rộng linh hoạt, nhược không thay nguồn cost. C: bắt buộc phân loại toàn bộ; ưu chuẩn hóa mạnh, nhược chưa có cơ sở nghiệp vụ.

**Khuyến nghị:** A/B sau khi xác định người sử dụng, không thêm quy trình thanh toán/phụ lục tự động.

## 6. Nguồn dữ liệu chi phí

Căn cứ: [Material](../Models/Material.cs), dòng 20–33; [MaintenanceLog](../Models/EquipmentMaintenanceLog.cs), dòng 11–15; [Diary detail](../Models/ConstructionLogDetails.cs), dòng 43–93.

### Q16 — [BẮT BUỘC] Chi phí vật tư dùng nguồn và đơn giá nào?

A: nhập expense có nguồn tham chiếu, chưa định giá tự động; ưu có căn cứ, nhược nhập tay. B: giao dịch đủ điều kiện × giá tham chiếu có hiệu lực; ưu truy xuất nguồn, nhược chưa có giá. C: diary usage × giá; ưu phản ánh tiêu thụ, nhược usage không phải issued và có thể trùng.

**Khuyến nghị:** A trước; chọn B/C chỉ với giá, loại giao dịch, cost date và nguồn duy nhất đã chốt.

### Q17 — [BẮT BUỘC] Chi phí thiết bị và bảo trì ghi nhận thế nào?

A: manual expense, maintenance chỉ tham chiếu; ưu không trùng, nhược chưa tự tổng hợp. B: maintenance Cost làm nguồn cho phần bảo trì, usage có rate riêng; ưu tận dụng số tiền có sẵn, nhược cần project allocation/dedup. C: cộng assignment duration, diary hours, maintenance và manual; ưu tưởng đủ, nhược tính đôi và thiếu rate.

**Khuyến nghị:** B khi đủ nguồn; phải xử lý Cost/ProjectId null, không chọn C.

### Q18 — [BẮT BUỘC] Có tính chi phí nhân công và xử lý nguồn thiếu giá không?

A: chỉ report nhân lực, cost nhập tay có chứng cứ; ưu không suy lương/giờ, nhược không tự định giá. B: công/giờ hợp lệ × đơn giá chi phí tham chiếu đã duyệt; ưu rõ công thức, nhược nguồn công/rate chưa đủ. C: headcount × mức giả định, dòng thiếu giá=0; ưu nhanh, nhược cost sai.

**Khuyến nghị:** A, B nếu nguồn được chốt; thiếu giá hiển thị chưa định giá/completeness, không C hoặc Payroll.

## 7. Theo dõi chênh lệch

Căn cứ: [Completion total](../Controllers/CompletionController.cs), dòng 33 hiện chỉ Sum expense; không variance.

### Q19 — [BẮT BUỘC] Variance dùng dấu và trường hợp baseline=0 thế nào?

A: Actual−Baseline, dương=vượt, % không xác định khi baseline0; ưu rõ, nhược cần diễn giải. B: Baseline−Actual, dương=còn ngân sách; ưu theo số dư, nhược dễ nhầm “variance”. C: chỉ số tiền, chưa %; ưu an toàn khi baseline thiếu, nhược ít so sánh.

**Khuyến nghị:** A, hoặc C nếu chưa baseline; không trả 0% giả.

### Q20 — [BẮT BUỘC] Vượt budget cảnh báo hay chặn ghi cost?

A: cảnh báo và yêu cầu giải trình; ưu không mất actual thật, nhược cần follow-up. B: chặn đến khi budget tăng được duyệt; ưu hạn mức mạnh, nhược che chi phí đã phát sinh. C: ngưỡng theo category/project; ưu linh hoạt, nhược nhiều cấu hình.

**Khuyến nghị:** A cho actual đã phát sinh; không biến cost recording thành cấp phép chi tiền.

### Q21 — [GIAI ĐOẠN SAU] Có forecasting/EVM hoặc so sánh theo site/resource không?

A: chỉ budget vs actual cùng basis; ưu có căn cứ, nhược chưa dự báo. B: forecast có nguồn định lượng/baseline; ưu hỗ trợ quản lý, nhược yêu cầu thêm dữ liệu. C: suy chi phí từ Task.PercentComplete; ưu nhanh, nhược % không phải giá trị tiền.

**Khuyến nghị:** A; B sau khi đủ nguồn, không C.

## 8. Các loại bàn giao

Căn cứ: [ProjectHandover](../Models/ProjectHandover.cs), dòng 5–18 chưa type/task/WBS; [EquipmentAssignment](../Models/EquipmentAssignment.cs), dòng 23–47 là luồng riêng.

### Q22 — [BẮT BUỘC] MVP bàn giao cấp project, Task hay WBS?

A: project completion; ưu tương thích model, nhược chưa partial. B: project+WBS; ưu theo hạng mục, nhược cần phạm vi tasks. C: project+WBS+Task; ưu chi tiết, nhược rollup/chống trùng phức tạp.

**Khuyến nghị:** A/B tùy thực tế; không dùng boolean project cho mọi cấp.

### Q23 — [BẮT BUỘC] Nội bộ và khách hàng có phải loại hồ sơ riêng?

A: cùng form có type/bên nhận/gate riêng; ưu tái sử dụng, nhược phải phân quyền chính xác. B: workflow riêng; ưu trách nhiệm rõ, nhược nhiều màn hình. C: một confirm chung; ưu đơn giản, nhược nhầm chuyển giao nội bộ với nhận công trình.

**Khuyến nghị:** A khi hai loại cùng MVP; không C.

### Q24 — [GIAI ĐOẠN SAU] Bàn giao site/thiết bị/vật tư/hồ sơ tích hợp đến mức nào?

A: link minh chứng tới module sở hữu; ưu không lặp nghiệp vụ, nhược chưa điều phối. B: checklist theo loại và deep-link; ưu theo dõi đầy đủ, nhược cần mapping. C: tạo lại phiếu/return/upload trong Handover; ưu một màn hình, nhược phá ranh giới.

**Khuyến nghị:** A/B; không C và không tự biến động kho/thiết bị.

## 9. Quy trình bàn giao

Căn cứ: [Confirm](../Services/CompletionService.cs), dòng 44–50 chỉ boolean/time và không actor.

### Q25 — [BẮT BUỘC] Trạng thái tối thiểu và reject/revision?

A: Draft→Submitted→Accepted, reject/revision có lý do; ưu đủ rõ, nhược ít tầng. B: thêm Prepared/UnderReview/Completed/Archived; ưu nhiều trách nhiệm, nhược có thể thừa. C: giữ boolean chỉ thêm actor/history; ưu tương thích nhẹ, nhược không thể hiện trả hồ sơ.

**Khuyến nghị:** A nếu cần review; giữ mapping legacy boolean riêng, không tự enum backfill.

### Q26 — [BẮT BUỘC] Ai là bên giao/nhận thực và có được tự xác nhận?

A: actor bên giao khác receiver được phân công, review kỹ thuật độc lập nếu cần; ưu SoD, nhược cần đủ nhân sự. B: PM confirm thay mọi bên có biên bản approved; ưu gọn, nhược phải có ủy quyền rõ. C: người lập tự confirm tên receiver text; ưu nhanh, nhược không chứng minh sự đồng ý.

**Khuyến nghị:** A; B chỉ nếu đặc tả ủy quyền cụ thể, không C.

### Q27 — [BẮT BUỘC] Sau Accepted có sửa/reopen và tự archive không?

A: khóa nội dung, reopen/correction có lý do/version, archive project là thao tác riêng; ưu an toàn, nhược thêm bước. B: sửa có history và tự archive; ưu nhanh, nhược có thể thay hồ sơ/né gate. C: bất biến vĩnh viễn, chỉ hồ sơ bổ sung; ưu trace mạnh, nhược thao tác sửa sai khó.

**Khuyến nghị:** A hoặc C; archive luôn kiểm guard riêng, không tự hoàn thành task.

## 10. Checklist bàn giao

Căn cứ: [Process Handover](../docs/06_Diagrams/12_Process_06_Project_Handover.mmd), dòng 2–9 có checklist ý tưởng; model hiện chưa có item.

### Q28 — [BẮT BUỘC] Checklist dùng chung hay theo type/scope?

A: mẫu theo loại/phạm vi, version khi phát hành; ưu phù hợp công trình, nhược cần quản trị mẫu. B: một mẫu chung mọi loại; ưu dễ, nhược quá chặt hoặc thiếu. C: free text Notes; ưu giữ hiện trạng, nhược không kiểm missing item.

**Khuyến nghị:** A; không coi Notes là checklist kiểm soát đủ.

### Q29 — [BẮT BUỘC] Item checklist được chứng minh bằng gì?

A: outcome+source link/version+người/thời điểm kiểm; ưu trace, nhược cần scope source. B: tick thủ công có comment; ưu nhanh, nhược không chứng cứ bắt buộc. C: tự tick từ trạng thái nguồn; ưu ít nhập, nhược trạng thái chưa đủ Acceptance/document.

**Khuyến nghị:** A; có thể hỗ trợ C như gợi ý, vẫn kiểm gate đúng.

### Q30 — [GIAI ĐOẠN SAU] Ai quản trị template và xử lý “không áp dụng”?

A: người quản trị nghiệp vụ được phân công, N/A có lý do; ưu kiểm soát, nhược thêm quyền. B: mỗi PM tự tạo; ưu linh hoạt, nhược mẫu không thống nhất. C: hardcode template, không N/A; ưu dễ xây, nhược không phù hợp loại bàn giao.

**Khuyến nghị:** A nếu dùng template động; MVP cần danh sách bắt buộc được chốt, không hardcode suy đoán.

## 11. Điều kiện bàn giao

Căn cứ: [Create/Archive](../Services/CompletionService.cs), dòng 33–78; [Acceptance](../Services/QualityService.cs), dòng 386–401; [TaskLifecycle](../Services/TaskLifecycle.cs), dòng 69–80.

### Q31 — [BẮT BUỘC] Latest Passed và Acceptance bắt buộc ở bước nào?

A: latest Passed theo TaskLifecycle; Acceptance chính thức cho tập item cần nghiệm thu trước Accepted; ưu giữ ranh giới, nhược cần chọn item. B: mọi task kể cả RequiresInspection=false đều phải Acceptance; ưu chặt, nhược đổi nghiệp vụ. C: chỉ Task=Completed hoặc document Approved; ưu đơn giản, nhược bỏ gate.

**Khuyến nghị:** A; không thay RequiresInspection/latest/SoD bằng B/C.

### Q32 — [BẮT BUỘC] Incident/RFI/Punch/hồ sơ còn mở chặn Create, Submit hay Accepted?

A: cho draft, chặn Accepted theo checklist đã chốt; ưu chuẩn bị hồ sơ sớm, nhược cần status/gate. B: chặn từ Create; ưu đơn giản, nhược không chuẩn bị được khi còn việc. C: cho Accepted nếu chưa nghiêm trọng; ưu linh hoạt, nhược cần conditional policy và không được nới archive.

**Khuyến nghị:** A; giữ archive hiện yêu cầu mọi RFI Closed, Incident Resolved/Closed, không bất kỳ Pending.

### Q33 — [BẮT BUỘC] No-task/all-cancelled và WBS chưa complete có được bàn giao?

A: chỉ khi scope/checklist chứng minh đủ, cancelled có lý do và loại trừ rõ; ưu tránh “hoàn thành rỗng”, nhược cần rule. B: theo guard hiện không còn open task; ưu tương thích, nhược chưa chứng minh sản phẩm hoàn thành. C: bắt WBS/task đều Completed, kể cả cancelled; ưu chặt, nhược xung đột lifecycle.

**Khuyến nghị:** A cho gate mới; không tự sửa status WBS/cancelled để pass.

## 12. Bàn giao có điều kiện và bàn giao một phần

Căn cứ: [Handover](../Models/ProjectHandover.cs) chưa phạm vi item; [Punch](../Models/PunchListItem.cs), dòng 7–23 có tồn tại xử lý ở Quality.

### Q34 — [BẮT BUỘC] Có cho conditional trong MVP không và ai chấp nhận rủi ro?

A: chưa cho, chỉ draft đến khi đủ; ưu an toàn, nhược ít linh hoạt. B: cho phạm vi đã xác định, tồn tại/assignee/deadline/người nhận đồng ý; ưu phù hợp thực tế, nhược cần ngưỡng/rule. C: ghi Notes “có điều kiện”; ưu dễ, nhược không follow-up.

**Khuyến nghị:** A nếu chưa rule; B phải chốt trước triển khai, không C.

### Q35 — [GIAI ĐOẠN SAU] Partial tính theo item/quantity và chống nhận trùng thế nào?

A: tập WBS/task item không trùng; ưu rõ scope, nhược không chia quantity cùng item. B: quantity đã nhận/còn lại và version; ưu chi tiết, nhược cần đơn vị/khối lượng authoritative. C: phần trăm text project; ưu nhanh, nhược không kiểm cộng vượt.

**Khuyến nghị:** A trước, B nếu đủ nguồn; không C.

### Q36 — [BẮT BUỘC] Tồn tại conditional và quyền archive được quản lý ở đâu?

A: link Punch/Incident/RFI hiện có, đóng qua module sở hữu, archive chỉ khi guard pass; ưu không trùng, nhược nhiều deep-link. B: tạo tồn tại mới trong Handover có owner rõ và link source; ưu phục vụ hồ sơ, nhược cần tránh hai state độc lập. C: confirm bàn giao tự đóng tất cả; ưu nhanh, nhược phá TASK-11.

**Khuyến nghị:** A; B chỉ cho tồn tại không thuộc nguồn cũ, không C.

## 13. Hồ sơ và tài liệu bàn giao

Căn cứ: [QualityDocumentLink](../Models/QualityDocumentLink.cs), dòng 14–22 và [Acceptance](../Services/QualityService.cs), dòng 394–401.

### Q37 — [BẮT BUỘC] Dùng phiên bản tài liệu nào và trạng thái nào bắt buộc?

A: link DocumentVersion cụ thể, Approved cho hồ sơ phải duyệt và cùng project/quyền; ưu giữ chứng cứ, nhược cần chọn version. B: link current document; ưu gọn, nhược nội dung đổi sau phát hành. C: copy file sang kho Handover; ưu độc lập, nhược trùng storage/version/permission.

**Khuyến nghị:** A; không coi category/approved file tự là Acceptance.

### Q38 — [BẮT BUỘC] Receiver ngoài hệ thống và participant được ghi nhận ra sao?

A: user/party tham chiếu khi có, snapshot tên/vai trò/tổ chức khi phát hành; ưu giữ lịch sử, nhược cần quy tắc xác nhận ngoài hệ thống. B: chỉ internal user; ưu kiểm quyền rõ, nhược không đủ bên ngoài. C: chỉ free text; ưu tương thích, nhược không xác minh actor.

**Khuyến nghị:** A; dữ liệu cá nhân tối thiểu và không cấp membership từ participant.

### Q39 — [GIAI ĐOẠN SAU] Có yêu cầu ký điện tử và hồ sơ vận hành/bảo trì bắt buộc không?

A: biên bản Approved/version hiện có, checklist theo loại; ưu tái sử dụng, nhược không chữ ký điện tử mới. B: tích hợp ký số được yêu cầu riêng; ưu xác thực mạnh, nhược pháp lý/hạ tầng ngoài MVP. C: chữ ký dạng ảnh/tên text coi là đã ký; ưu dễ, nhược không đủ căn cứ.

**Khuyến nghị:** A; B tách đặc tả/phê duyệt, không C.

## 14. Các loại báo cáo

Căn cứ: [Dashboard](../Services/DashboardService.cs), dòng 24–56 và [Documents statistics](../Controllers/DocumentsController.cs), dòng 484–573.

### Q40 — [BẮT BUỘC] Catalog MVP cần những report nào?

A: project/progress/Quality/cost recorded/handover; ưu dùng nguồn hiện có, nhược resource detail còn hạn chế. B: thêm nhân lực/vật tư/thiết bị chi tiết; ưu quản lý đa chiều, nhược định nghĩa và quyền rộng. C: mọi loại và custom report builder; ưu linh hoạt, nhược quá phạm vi.

**Khuyến nghị:** A, chọn phần B theo nhu cầu; không mặc định C.

### Q41 — [BẮT BUỘC] Báo cáo theo project/site/WBS/task/resource được drilldown đến đâu?

A: project với deep-link theo quyền nguồn; ưu không lặp UX, nhược ít bảng chi tiết. B: WBS/task/resource cùng filters; ưu phân tích tốt, nhược cần tránh parent/leaf/double source. C: chỉ chart tổng không detail; ưu gọn, nhược khó đối chiếu.

**Khuyến nghị:** A/B sau khi nguồn và field scope chốt; chart phải khớp số chi tiết.

### Q42 — [GIAI ĐOẠN SAU] Báo cáo nhiều project liên quan có hợp nhất không?

A: từng project và tổng trên scope được phép; ưu không mở quyền, nhược chưa consolidation. B: nhóm project có membership rõ, giữ breakdown/currency; ưu liên dự án, nhược cần hierarchy/basis. C: hợp nhất tất cả project chung contract; ưu dễ, nhược có thể vượt scope và tính trùng.

**Khuyến nghị:** A; B sau khi chốt nhóm dự án, không C.

## 15. Dashboard

Căn cứ: [Dashboard](../Services/DashboardService.cs), dòng 25, 32–56: user count global, task count project, cost chưa field policy.

### Q43 — [BẮT BUỘC] KPI tiến độ/count có tính cancelled, parent và archived?

A: định nghĩa mỗi KPI, task leaf và cancelled tách, archived theo chế độ lịch sử; ưu rõ, nhược cần xác nhận denominator. B: dùng count hiện có không đổi tên; ưu tương thích, nhược có thể hiểu sai. C: một % trung bình mọi task; ưu đơn giản, nhược parent/cancelled làm lệch.

**Khuyến nghị:** A; không gọi completed nonarchived count là tổng lịch sử.

### Q44 — [BẮT BUỘC] Worker/MS/CR được thấy aggregate rộng hơn record cá nhân không?

A: aggregate cùng record policy; ưu hạn chế lộ, nhược ít tổng quan. B: cho aggregate project đã được công bố nhưng chặn drilldown; ưu quản lý chung, nhược phải chốt disclosure. C: mọi active user thấy cost/user count toàn hệ thống; ưu đơn giản, nhược vượt mục đích.

**Khuyến nghị:** A/B theo dữ liệu; cost visibility vẫn chốt riêng Q53, không C.

### Q45 — [GIAI ĐOẠN SAU] Dashboard cập nhật live, cache hay push?

A: live theo request có timestamp; ưu đơn giản, nhược query nhiều. B: cache theo scope/field policy/filters có invalidation; ưu nhanh, nhược quyền đổi dễ stale. C: realtime push; ưu tức thời, nhược nhiều hạ tầng.

**Khuyến nghị:** A trước; B phải bảo vệ scope sau thay role/member, C chỉ nếu có nhu cầu.

## 16. Kỳ báo cáo

Căn cứ: [Dashboard](../Services/DashboardService.cs), dòng 22–56 dùng UTC now và query tuần tự; Completion không period filter.

### Q46 — [BẮT BUỘC] Calendar/kỳ chuẩn và biên ngày?

A: UTC+07, tuần thứ Hai, tháng/quý calendar, custom `[start,end)`; ưu hợp thi công Việt Nam, nhược phải chuyển UTC nhất quán. B: UTC/server timezone; ưu ít chuyển đổi, nhược lệch ngày công trường. C: calendar theo project/site; ưu đa quốc gia, nhược cần master timezone.

**Khuyến nghị:** A nếu hoạt động Việt Nam; không mặc định giờ server.

### Q47 — [BẮT BUỘC] Báo cáo là live hay frozen/as-of?

A: live có thời điểm sinh/filters và giới hạn nhất quán rõ; ưu ít lưu trữ, nhược dữ liệu đổi khi xem lại. B: frozen khi phát hành/chốt kỳ, giữ source versions và scope; ưu đối chiếu tốt, nhược thêm storage/workflow. C: lưu aggregate định kỳ không provenance; ưu nhanh, nhược khó giải thích thay đổi.

**Khuyến nghị:** A cho xem, B cho báo cáo chính thức nếu cần; không C.

### Q48 — [GIAI ĐOẠN SAU] Có tự tạo, review/approve hoặc gửi báo cáo định kỳ?

A: generate thủ công theo quyền; ưu ít hạ tầng, nhược không tự động. B: schedule theo template/phạm vi, review trước công bố; ưu đều kỳ, nhược cần job/retry/permissions. C: tự gửi mọi dữ liệu cho mọi participant; ưu tiện, nhược recipient không đồng nghĩa quyền.

**Khuyến nghị:** A trước; B cần đặc tả phát hành và quyền hiện tại, không C.

## 17. Xuất báo cáo

Căn cứ: [csproj](../ConstructionProjectManagement.csproj), dòng 15, 26 và [Documents export](../Controllers/DocumentsController.cs), dòng 578–658, 789–809 có XLSX/PDF thật.

### Q49 — [BẮT BUỘC] Format và nội dung export bắt buộc?

A: XLSX số đúng kiểu + PDF/in A4; ưu thư viện đã có, nhược cần layout từng report. B: thêm CSV; ưu dùng dữ liệu máy, nhược cần encoding/escaping/formula protection. C: HTML đổi đuôi XLS/PDF; ưu dễ, nhược không phải format thật.

**Khuyến nghị:** A, B nếu có nhu cầu; không C hoặc cài package trong audit. Với amount lớn cần chọn cách giữ giá trị chính xác khi XLSX numeric không phù hợp, không ép decimal sang double mặc định.

### Q50 — [BẮT BUỘC] Export lấy đủ tập filter hay chỉ trang đang xem?

A: toàn tập scoped/filter, có giới hạn rõ và báo lỗi khi vượt; ưu đối chiếu đầy đủ, nhược tài nguyên lớn. B: trang hiện tại có nhãn; ưu nhanh, nhược người dùng có thể thiếu dữ liệu. C: latest100 như Completion; ưu hiện trạng, nhược cắt âm thầm nếu gọi “toàn bộ”.

**Khuyến nghị:** A và tùy chọn B minh bạch; không C.

### Q51 — [BẮT BUỘC] Snapshot download/link được kiểm quyền và giữ bao lâu?

A: kiểm lại user/role/member/field/document mỗi tải, retention theo loại hồ sơ; ưu an toàn, nhược thêm lookup. B: URL hết hạn sau generate nhưng không recheck; ưu tiện, nhược quyền bị thu hồi vẫn tải. C: public link/static storage; ưu dễ, nhược lộ tài liệu.

**Khuyến nghị:** A; thời hạn cụ thể cần người dùng chọn, không đưa password/private storage path vào file.

## 18. Ma trận phân quyền 8 chức vụ

Căn cứ: [ma trận sơ bộ](08_TASK12_ROLE_PERMISSION_PRELIMINARY.md), [TASK11 matrix](../../task_11_8_role_permission_matrix.md), dòng 5–12; Completion chỉ có coarse Admin/PD/PM.

### Q52 — [BẮT BUỘC] Ai được tạo/sửa/submit/review/confirm/approve/archive theo ba ma trận?

A: chốt từng ô của ma trận sơ bộ 08, Admin ngoại lệ có lý do/audit; ưu quyền tách rõ, nhược cần xác nhận nhiều ô. B: giữ mọi action cho Admin/PD/PM như hiện tại; ưu tương thích, nhược thiếu maker/receiver/tách trách nhiệm. C: role ủy quyền theo từng project/action; ưu linh hoạt, nhược chưa có mô hình delegation.

**Khuyến nghị:** A; xác định riêng create cost, review kỹ thuật, receive và archive project, không tự cấp business edit cho Admin.

### Q53 — [BẮT BUỘC] Ai thấy số tiền chi tiết/tổng và ai xuất cost report?

A: PD/PM trong scope; SM/SE/MS chỉ phần được phân công; Worker không giá; CR chỉ tập công bố đã chốt; ưu tối thiểu, nhược cần field policy. B: mọi thành viên project thấy cả cost; ưu minh bạch, nhược có thể lộ dữ liệu thương mại. C: chỉ tổng không chi tiết cho các vai trò thấp; ưu ít lộ, nhược tổng vẫn nhạy cảm.

**Khuyến nghị:** A hoặc C có quyết định explicit; cùng policy cho Dashboard/view/filter/export.

### Q54 — [BẮT BUỘC] CR có được nhận/xác nhận khách hàng và multi-role được hợp quyền thế nào?

A: CR được phân công nhận/confirm phía khách hàng, scope member+organization; multi-role hợp quyền trong scope nhưng giữ SoD/field policy; ưu theo TASK-11, nhược cần assignment. B: CR chỉ xem mọi module; ưu đơn giản, nhược không phù hợp nhận công trình. C: thêm Admin/PD thì bỏ scope CR; ưu rộng, nhược phá thu hẹp scope.

**Khuyến nghị:** A nếu CR đại diện bên nhận; không B máy móc từ nhật ký, không C.

## 19. Liên kết TASK-01 đến TASK-11

Căn cứ: [TASK11 integration](../../task_11_cross_module_integration_notes.md), dòng 4–16; [cross-module analysis](04_TASK12_CROSS_MODULE_ANALYSIS.md).

### Q55 — [BẮT BUỘC] Thao tác tích hợp chỉ link/deep-link hay gọi nghiệp vụ nguồn?

A: report/handover chỉ link và điều hướng về service/module sở hữu; ưu không side effect, nhược nhiều bước. B: gọi luồng nguồn có quyền/validation/audit và xác nhận rõ; ưu UX thống nhất, nhược cần orchestration được chốt. C: ghi trực tiếp stock/equipment/task/Quality để checklist đạt; ưu nhanh, nhược phá ranh giới.

**Khuyến nghị:** A; B chỉ yêu cầu riêng, không C và không sửa RequestedById.

### Q56 — [BẮT BUỘC] Dự án chính/liên kết và scope site được mô hình hóa bằng gì?

A: giữ project độc lập, ContractProject chỉ tham chiếu hợp đồng; ưu không mở scope, nhược chưa hierarchy. B: group/parent relation được phê duyệt và scope từng project; ưu rõ nhóm, nhược cần schema. C: tự suy tên/Location/contract thành hierarchy; ưu dễ, nhược không có khóa tin cậy.

**Khuyến nghị:** A, B khi có quy định; không C.

### Q57 — [BẮT BUỘC] Cost nguồn thay đổi/hủy sau khi report hoặc handover phát hành thì xử lý thế nào?

A: live phản ánh nguồn, bản đã phát hành giữ snapshot và bổ sung/correction link; ưu trace, nhược cần trạng thái phát hành. B: sửa report/handover cũ trực tiếp; ưu gọn, nhược mất chứng cứ. C: không cập nhật hoặc cảnh báo dù source đổi; ưu bất biến, nhược báo cáo stale không rõ.

**Khuyến nghị:** A; source module giữ ownership, không tự đảo giao dịch kho hoặc đóng Quality.

## 20. Database và lưu trữ

Căn cứ: [DbContext](../Data/ApplicationDbContext.cs), dòng 919–933; [InitialSqlite](../Migrations/20261111092125_InitialSqlite.cs), dòng 26–27; [schema analysis](03_TASK12_EXISTING_DATA_MODEL.md).

### Q58 — [BẮT BUỘC] Mở rộng entity legacy hay tạo hồ sơ song song, mapping ra sao?

A: additive vào Expense/Handover hiện có và detail/link tables, giữ PK/cột/boolean/text legacy; ưu tương thích, nhược mapping status cần cẩn thận. B: bảng mới và adapter đọc legacy; ưu tách model, nhược hai nguồn tổng/report. C: thay/rename/drop cột legacy; ưu sạch model, nhược phá tương thích.

**Khuyến nghị:** A; không tự gán legacy Approved/Accepted, actor hay audit hồi tố; cần quy tắc từng trường.

### Q59 — [BẮT BUỘC] Reporting lưu gì trong DB?

A: query/DTO live, không bảng tổng hợp; ưu không trùng, nhược xem lại có thể khác. B: thêm snapshot chỉ khi chốt kỳ/phát hành, lưu filters/source revision/scope; ưu truy vết, nhược retention/permission. C: copy toàn bộ dữ liệu task/kho/Quality; ưu đọc nhanh, nhược đồng bộ/trùng.

**Khuyến nghị:** A, B nếu Q47 chọn frozen; không C.

### Q60 — [BẮT BUỘC] Quy trình migration và bảo toàn legacy khi triển khai sau audit?

A: backup nhất quán, copy TASK-12 độc lập, opt-in sau duyệt, preflight/hash/FK/integrity, rollback bằng backup; ưu an toàn, nhược thêm kiểm chứng. B: startup mặc định migrate DB đang dùng; ưu tiện, nhược vượt quyền và rủi ro production. C: chạy Down để phục hồi dữ liệu cũ; ưu dễ nghĩ, nhược mất cột/history mới.

**Khuyến nghị:** A; audit hiện không chạy bất kỳ migration/DB update nào, không B/C.

## 21. Các vấn đề bảo mật và lịch sử dữ liệu

Căn cứ: [Confirm/Archive](../Services/CompletionService.cs), dòng 44–78 thiếu actor/token; [TaskAccess](../Services/TaskAccess.cs), dòng 31–58; [history guard](../Data/ApplicationDbContext.cs), dòng 1015–1051.

### Q61 — [BẮT BUỘC] Kiểm quyền ở service và phản hồi khi role/member bị thu hồi?

A: actor active/role DB/scope/field/state mỗi request, deny trực tiếp URL/download; ưu chống stale cookie, nhược lookup. B: chỉ cookie role và nút UI; ưu nhẹ, nhược không bảo vệ POST/ID. C: cache quyền không invalidation; ưu nhanh, nhược quyền thu hồi chậm.

**Khuyến nghị:** A; chốt contract 403/404 phù hợp repository, không success-shaped fallback.

### Q62 — [BẮT BUỘC] Hai người cập nhật và nguồn task/inspection thay đổi khi confirm được xử lý thế nào?

A: optimistic token + tái kiểm gate và serialize thay đổi liên quan, báo conflict thân thiện; ưu tránh lost update/race, nhược cần chiến lược giao dịch. B: token riêng Handover nhưng không check nguồn; ưu tránh edit trùng, nhược không ngăn task reopen. C: last-write-wins/retry mù; ưu dễ, nhược xác nhận sai.

**Khuyến nghị:** A; test hai context thật và task/inspection thay đổi, không B/C.

### Q63 — [BẮT BUỘC] History/version bất biến và ngoại lệ Admin phải lưu những gì?

A: actor/name snapshot tối thiểu, timestamp UTC, action/from-to/reason/source version, append-only; ngoại lệ có quyền/lý do/audit; ưu truy vết, nhược retention cần chốt. B: chỉ UpdatedAt/By; ưu gọn, nhược mất lịch sử trạng thái. C: cho Admin sửa/xóa history; ưu hỗ trợ dễ, nhược không còn chứng cứ.

**Khuyến nghị:** A; không lưu mật khẩu/thông tin đăng nhập trong audit/report, không tạo history giả cho legacy, không C.

## Chốt trước triển khai, không tự quyết

Người dùng có thể trả lời theo QID và sửa các ô ma trận 08. Sau khi chốt, cần trace requirement→code→test, additive schema và copy DB riêng; không thay test để hợp code sai. Các câu GIAI ĐOẠN SAU nếu hoãn phải ghi ngoài MVP, không ghi đã hoàn tất.

Audit chỉ tổng hợp lựa chọn. **Chưa chọn phương án, chưa tạo migration/source/test TASK-12, chưa sửa dữ liệu hay commit/push.**
