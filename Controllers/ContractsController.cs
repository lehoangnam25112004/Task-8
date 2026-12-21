using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class ContractsController(
    IContractService contractService,
    IProjectDocumentService documentService,
    IProjectService projectService,
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index(
        string? keyword,
        ContractStatus? status,
        ContractType? contractType,
        bool showArchived,
        CancellationToken cancellationToken,
        int page = 1,
        int? projectId = null,
        ContractValueRange? valueRange = null,
        int? effectiveYear = null)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid ||
            (status.HasValue && !Enum.IsDefined(status.Value)) ||
            (contractType.HasValue && !Enum.IsDefined(contractType.Value)) ||
            (valueRange.HasValue && !Enum.IsDefined(valueRange.Value)) ||
            (effectiveYear.HasValue && (effectiveYear.Value < 1 || effectiveYear.Value > 9999)))
            return BadRequest("Bộ lọc không hợp lệ.");

        var projects = await projectService.GetVisibleProjectsAsync(user.Id,
            User.IsInRole("Admin") || User.IsInRole("Project Director"), cancellationToken);
        if (projectId.HasValue && !projects.Any(project => project.Id == projectId.Value))
            return NotFound();
        var years = await contractService.GetVisibleEffectiveYearsAsync(user.Id, User.IsInRole("Admin"), cancellationToken);
        var filters = new List<TableFilter>
        {
            new("projectId", "Dự án", projectId?.ToString(),
                [new("", "Tất cả dự án"), .. projects.OrderBy(project => project.ProjectCode)
                    .Select(project => new TableFilterOption(project.Id.ToString(), $"{project.ProjectCode} - {project.Name}"))]),
            new("status", "Trạng thái", status.HasValue ? ((int)status.Value).ToString() : null,
                [new("", "Tất cả trạng thái"), .. Enum.GetValues<ContractStatus>().Select(value =>
                    new TableFilterOption(((int)value).ToString(), value.DisplayName()))]),
            new("contractType", "Loại hợp đồng", contractType.HasValue ? ((int)contractType.Value).ToString() : null,
                [new("", "Tất cả loại hợp đồng"), .. Enum.GetValues<ContractType>().Select(value =>
                    new TableFilterOption(((int)value).ToString(), value switch
                    {
                        ContractType.Construction => "Thi công", ContractType.DesignConsulting => "Tư vấn thiết kế",
                        ContractType.SupervisionConsulting => "Tư vấn giám sát", ContractType.Survey => "Khảo sát",
                        ContractType.ProjectManagement => "Quản lý dự án", ContractType.MaterialSupply => "Cung cấp vật tư",
                        ContractType.TestingInspection => "Thí nghiệm, kiểm định", ContractType.Maintenance => "Bảo trì",
                        ContractType.Other => "Khác", _ => value.ToString()
                    }))]),
            new("valueRange", "Mức giá trị", valueRange?.ToString(),
                [new("", "Tất cả mức giá trị"), new(nameof(ContractValueRange.Below500Million), "Dưới 500 triệu"),
                 new(nameof(ContractValueRange.From500MillionTo2Billion), "Từ 500 triệu - 2 tỷ"),
                 new(nameof(ContractValueRange.Above2Billion), "Trên 2 tỷ")]),
            new("effectiveYear", "Năm hiệu lực", effectiveYear?.ToString(),
                [new("", "Tất cả hiệu lực"), .. years.Select(year => new TableFilterOption(year.ToString(), year.ToString()))])
        };
        const int pageSize = 20;
        var (contracts, total, currentPage) = await contractService.GetVisiblePageAsync(
            user.Id, User.IsInRole("Admin"), showArchived, keyword, status, contractType, page, pageSize,
            cancellationToken, projectId, valueRange, effectiveYear);
        return View(new ContractListViewModel
        {
            Contracts = contracts,
            Keyword = keyword,
            Status = status,
            ContractType = contractType,
            ShowArchived = showArchived,
            Pagination = new() { Page = currentPage, PageSize = pageSize, TotalCount = total, Keyword = keyword,
                SearchPlaceholder = "Tìm theo số hợp đồng, tên/mã dự án, đối tác...",
                Filters = filters, CheckboxFilters = [new("showArchived", "Hiện hợp đồng đã lưu trữ", showArchived)] }
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var contract = await contractService.GetByIdAsync(
            id,
            user.Id,
            User.IsInRole("Admin"),
            cancellationToken);
        if (contract is null)
        {
            return await NotFoundOrForbidAsync(id, cancellationToken);
        }

        string Selected(string name) => Request.Query[name].ToString();
        TableFilter Choices(string name, string label, params TableFilterOption[] options) =>
            new(name, label, Selected(name), new[] { new TableFilterOption("", $"Tất cả {label.ToLowerInvariant()}") }.Concat(options).ToArray());
        TableFilter AdjustmentFilter(string name) => Choices(name, "Giá trị điều chỉnh",
            new("increase", "Tăng giá trị"), new("decrease", "Giảm giá trị"), new("unchanged", "Không đổi"));
        TableFilter TimeFilter(string name) => Choices(name, "Khoảng thời gian",
            new("7", "7 ngày gần đây"), new("30", "30 ngày gần đây"), new("90", "90 ngày gần đây"));
        TableFilter ActorFilter(string name, IEnumerable<ApplicationUser> actors) => Choices(name, "Người ghi nhận",
            actors.DistinctBy(actor => actor.Id).OrderBy(actor => actor.FullName ?? actor.Email)
                .Select(actor => new TableFilterOption(actor.Id, actor.FullName ?? actor.Email ?? actor.Id)).ToArray());
        var amendmentFilters = new[]
        {
            Choices("amendmentStatus", "Trạng thái", Enum.GetValues<AmendmentApprovalStatus>()
                .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())).ToArray()),
            AdjustmentFilter("amendmentAdjustment"),
            Choices("amendmentExpiration", "Ngày hết hạn mới", new("yes", "Có"), new("no", "Chưa có"))
        };
        var documentFilters = new[]
        {
            TableFilter.FromValues("documentCategory", "Loại / Danh mục", Selected("documentCategory"), contract.Documents.Select(item => item.Category), Helpers.UiDisplay.Category),
            Choices("documentStatus", "Trạng thái duyệt", Enum.GetValues<DocumentApprovalStatus>()
                .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())).ToArray()),
            Choices("documentEffect", "Hiệu lực", new("current", "Hiện hành"), new("archived", "Đã lưu trữ"))
        };
        var valueFilters = new[]
        {
            AdjustmentFilter("valueHistoryAdjustment"), TimeFilter("valueHistoryRange"),
            ActorFilter("valueHistoryActor", contract.ValueHistories.Select(item => item.RecordedBy))
        };
        var auditFilters = new[]
        {
            TableFilter.FromValues("auditAction", "Thao tác", Selected("auditAction"), contract.AuditLogs.Select(item => item.Action), Helpers.UiDisplay.Action),
            TimeFilter("auditRange"), ActorFilter("auditActor", contract.AuditLogs.Select(item => item.PerformedBy))
        };
        if (amendmentFilters.Concat(documentFilters).Concat(valueFilters).Concat(auditFilters)
            .Any(filter => !filter.Options.Any(option => option.Value == filter.Value)))
            return BadRequest("Bộ lọc không hợp lệ.");
        bool Matches(string name, string value) => string.IsNullOrEmpty(Selected(name)) || Selected(name) == value;
        bool MatchesAdjustment(string name, decimal value) =>
            Matches(name, value > 0 ? "increase" : value < 0 ? "decrease" : "unchanged");
        var now = DateTime.UtcNow;
        bool MatchesTime(string name, DateTime timestamp) =>
            string.IsNullOrEmpty(Selected(name)) || timestamp >= now.AddDays(-int.Parse(Selected(name)));

        if (!PagedTableViewModel<ContractAmendment>.TryFromQuery(contract.Amendments.Where(item =>
                Matches("amendmentStatus", item.ApprovalStatus.ToString()) &&
                MatchesAdjustment("amendmentAdjustment", item.ValueAdjustment) &&
                Matches("amendmentExpiration", item.NewExpirationDate.HasValue ? "yes" : "no")),
                Request.Query, "amendment", "amendments",
                item => [item.AmendmentNumber, item.Title, item.ValueAdjustment.ToString(),
                    item.NewExpirationDate?.ToString("dd/MM/yyyy"), item.ApprovalStatus.ToString()], out var amendments, amendmentFilters) ||
            !PagedTableViewModel<ProjectDocument>.TryFromQuery(contract.Documents.Where(item =>
                Matches("documentCategory", item.Category) && Matches("documentStatus", item.ApprovalStatus.ToString()) &&
                Matches("documentEffect", item.IsArchived ? "archived" : "current")), Request.Query, "document", "documents",
                item => [item.DocumentCode, item.Title, item.FileName, item.Category], out var documents, documentFilters) ||
            !PagedTableViewModel<ContractValueHistory>.TryFromQuery(contract.ValueHistories.Where(item =>
                    MatchesAdjustment("valueHistoryAdjustment", item.AdjustmentAmount) &&
                    MatchesTime("valueHistoryRange", item.RecordedAt) && Matches("valueHistoryActor", item.RecordedById))
                .OrderByDescending(item => item.RecordedAt),
                Request.Query, "valueHistory", "history-values",
                item => [item.RecordedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), item.PreviousValue.ToString(),
                    item.AdjustmentAmount.ToString(), item.NewValue.ToString(), item.RecordedBy.FullName,
                    item.RecordedBy.Email, item.Note], out var values, valueFilters) ||
            !PagedTableViewModel<ContractAuditLog>.TryFromQuery(contract.AuditLogs.Where(item =>
                    Matches("auditAction", item.Action) && MatchesTime("auditRange", item.PerformedAt) &&
                    Matches("auditActor", item.PerformedById)).OrderByDescending(item => item.PerformedAt),
                Request.Query, "audit", "history-audits",
                item => [item.PerformedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), item.Action,
                    item.PerformedBy.FullName, item.PerformedBy.Email, item.Comment, Helpers.UiDisplay.Action(item.Action)], out var audit, auditFilters))
            return BadRequest("Trang không hợp lệ.");
        ViewData["AmendmentPage"] = amendments;
        ViewData["DocumentPage"] = documents;
        ViewData["ValuePage"] = values;
        ViewData["AuditPage"] = audit;
        return View(new ContractDetailsViewModel { Contract = contract });
    }

    [Authorize(Roles = "Project Director,Project Manager")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await LoadProjectsAsync(cancellationToken);
        return View(new ContractEditViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Project Director,Project Manager")]
    public async Task<IActionResult> Create(
        ContractEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadProjectsAsync(cancellationToken);
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await contractService.CreateAsync(
            ToEntity(model),
            user.Id,
            User.IsInRole("Admin"),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadProjectsAsync(cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã tạo hợp đồng.";
        return RedirectToAction(nameof(Details), new { id = result.Contract!.Id });
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var contract = await contractService.GetByIdAsync(
            id,
            user.Id,
            User.IsInRole("Admin"),
            cancellationToken);
        if (contract is null)
        {
            return await NotFoundOrForbidAsync(id, cancellationToken);
        }
        if (contract.IsArchived) return Forbid();

        await LoadProjectsAsync(cancellationToken);
        return View(ToViewModel(contract));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(
        int id,
        ContractEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadProjectsAsync(cancellationToken);
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var contract = await contractService.GetByIdAsync(
            id, user.Id, User.IsInRole("Admin"), cancellationToken);
        if (contract is null)
        {
            return await NotFoundOrForbidAsync(id, cancellationToken);
        }
        if (contract.IsArchived) return Forbid();

        var result = await contractService.UpdateAsync(
            ToEntity(model, id),
            user.Id,
            User.IsInRole("Admin"),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadProjectsAsync(cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã cập nhật hợp đồng.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> UploadDocument(
        int contractId,
        string category,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var contract = await contractService.GetByIdAsync(
            contractId,
            user.Id,
            User.IsInRole("Admin"),
            cancellationToken);
        if (contract is null)
        {
            return await NotFoundOrForbidAsync(contractId, cancellationToken);
        }
        if (contract.IsArchived) return Forbid();

        var result = await documentService.UploadAsync(
            contract.ProjectId,
            contract.Id,
            category,
            file,
            user.Id,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.Error;
        }
        else
        {
            TempData["SuccessMessage"] = "Đã tải tài liệu lên.";
        }

        return RedirectToAction(nameof(Details), new { id = contractId });
    }

    public async Task<IActionResult> DownloadDocument(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await documentService.GetDownloadAsync(
            id,
            user.Id,
            User.IsInRole("Admin") || User.IsInRole("Project Director"),
            cancellationToken);
        if (result.Document is null || result.FilePath is null)
        {
            return NotFound();
        }

        return PhysicalFile(result.FilePath, result.Document.ContentType, result.Document.FileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.SubmitAsync(id, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã gửi hợp đồng duyệt." : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.ReviewAsync(id, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã kiểm tra bước 1." : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.ApproveAsync(id, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã phê duyệt hợp đồng." : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string reason, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.RejectAsync(id, reason, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã từ chối hợp đồng." : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Project Director,Project Manager")]
    public async Task<IActionResult> CreateAmendment(
        int contractId,
        string title,
        DateTime effectiveDate,
        decimal valueAdjustment,
        DateTime? newExpirationDate,
        string changeDescription,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var amendment = new ContractAmendment
        {
            ContractId = contractId,
            AmendmentNumber = "Tự động",
            Title = title,
            EffectiveDate = effectiveDate,
            ValueAdjustment = valueAdjustment,
            NewExpirationDate = newExpirationDate,
            ChangeDescription = changeDescription,
            CreatedById = user.Id
        };
        var result = await contractService.CreateAmendmentAsync(amendment, user.Id, false, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã tạo phụ lục hợp đồng." : result.Error;
        return RedirectToAction(nameof(Details), new { id = contractId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitAmendment(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.SubmitAmendmentAsync(id, user.Id, false, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã gửi phụ lục duyệt." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewAmendment(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.ReviewAmendmentAsync(id, user.Id, false, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã kiểm tra phụ lục." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAmendment(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.ApproveAmendmentAsync(id, user.Id, false, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã phê duyệt phụ lục." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectAmendment(int id, string reason, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.RejectAmendmentAsync(id, reason, user.Id, false, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã từ chối phụ lục." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Project Director,Project Manager")]
    public async Task<IActionResult> Archive(int id, string reason, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await contractService.ArchiveAsync(id, reason, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã lưu trữ hợp đồng." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Restore(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var contract = await contractService.GetByIdAsync(
            id, user.Id, User.IsInRole("Admin"), cancellationToken);
        if (contract is null)
        {
            return await NotFoundOrForbidAsync(id, cancellationToken);
        }

        var result = await contractService.RestoreAsync(id, user.Id, User.IsInRole("Admin"), cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã khôi phục hợp đồng." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Statistics(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var contracts = await contractService.GetVisibleAsync(user.Id, User.IsInRole("Admin"), cancellationToken);
        ViewBag.ByStatus = contracts.GroupBy(item => item.Status)
            .ToDictionary(item => item.Key.ToString(), item => item.Count());
        ViewBag.ByType = contracts.GroupBy(item => item.ContractType)
            .ToDictionary(item => item.Key.ToString(), item => item.Count());
        ViewBag.OriginalValue = contracts.Sum(item => item.OriginalValue);
        ViewBag.CurrentValue = contracts.Sum(item => item.CurrentValue);
        ViewBag.Upcoming = contracts.Count(item => item.EndDate.HasValue &&
            item.EndDate.Value.Date >= DateTime.Today &&
            item.EndDate.Value.Date <= DateTime.Today.AddDays(30));
        ViewBag.Expired = contracts.Count(item => item.EndDate.HasValue && item.EndDate.Value.Date < DateTime.Today);
        return View(contracts);
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> ExportExcel(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var contracts = await contractService.GetVisibleAsync(user.Id, User.IsInRole("Admin"), cancellationToken);
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("HopDong");
        sheet.Cell(1, 1).Value = "So hop dong";
        sheet.Cell(1, 2).Value = "Ten";
        sheet.Cell(1, 3).Value = "Trang thai";
        sheet.Cell(1, 4).Value = "Gia tri goc";
        sheet.Cell(1, 5).Value = "Gia tri hien tai";
        var row = 2;
        foreach (var contract in contracts)
        {
            sheet.Cell(row, 1).Value = contract.ContractNumber;
            sheet.Cell(row, 2).Value = contract.Title;
            sheet.Cell(row, 3).Value = contract.Status.ToString();
            sheet.Cell(row, 4).Value = (double)contract.OriginalValue;
            sheet.Cell(row, 5).Value = (double)contract.CurrentValue;
            row++;
        }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "fake-task03-contracts.xlsx");
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> ExportPdf(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var contracts = await contractService.GetVisibleAsync(user.Id, User.IsInRole("Admin"), cancellationToken);
        var document = QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Header().Text("Bao cao hop dong [FAKE-TASK03]").FontSize(18);
                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.RelativeColumn(); columns.RelativeColumn(); });
                    table.Header(header =>
                    {
                        header.Cell().Text("So hop dong");
                        header.Cell().Text("Ten");
                        header.Cell().Text("Trang thai");
                    });
                    foreach (var contract in contracts)
                    {
                        table.Cell().Text(contract.ContractNumber);
                        table.Cell().Text(contract.Title);
                        table.Cell().Text(contract.Status.ToString());
                    }
                });
            });
        });
        using var stream = new MemoryStream();
        document.GeneratePdf(stream);
        return File(stream.ToArray(), "application/pdf", "fake-task03-contracts.pdf");
    }

    private async Task LoadProjectsAsync(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return;
        }

        ViewBag.Projects = await projectService.GetVisibleProjectsAsync(
            user.Id,
            User.IsInRole("Admin") || User.IsInRole("Project Director"),
            cancellationToken);
        ViewBag.Parties = await dbContext.ContractParties
            .Where(item => item.IsActive)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
    }

    private static Contract ToEntity(ContractEditViewModel model, int? id = null)
    {
        return new Contract
        {
            Id = id ?? 0,
            ContractNumber = model.ContractNumber,
            Title = model.Title,
            ContractType = model.ContractType,
            ClientPartyId = model.ClientPartyId,
            ContractorPartyId = model.ContractorPartyId,
            OriginalValue = model.ContractValue,
            CurrentValue = model.ContractValue,
            ContractValue = model.ContractValue,
            Currency = model.Currency,
            ScopeOfWork = model.ScopeOfWork,
            ProgressPercentage = model.ProgressPercentage,
            SignedDate = model.SignedDate,
            EffectiveDate = model.EffectiveDate,
            EndDate = model.EndDate,
            Status = model.Status,
            ContractProjects = model.ProjectIds.Select(projectId => new ContractProject
            {
                ProjectId = projectId,
                AllocatedValue = model.AllocatedValues.TryGetValue(projectId, out var value) ? value : 0
            }).ToList()
        };
    }

    private static ContractEditViewModel ToViewModel(Contract contract)
    {
        return new ContractEditViewModel
        {
            Id = contract.Id,
            ContractNumber = contract.ContractNumber,
            Title = contract.Title,
            ContractType = contract.ContractType,
            ClientPartyId = contract.ClientPartyId,
            ContractorPartyId = contract.ContractorPartyId,
            ContractValue = contract.CurrentValue,
            Currency = contract.Currency,
            ScopeOfWork = contract.ScopeOfWork,
            ProgressPercentage = contract.ProgressPercentage,
            SignedDate = contract.SignedDate,
            EffectiveDate = contract.EffectiveDate,
            EndDate = contract.EndDate,
            ProjectIds = contract.ContractProjects.Select(item => item.ProjectId).ToList(),
            AllocatedValues = contract.ContractProjects.ToDictionary(item => item.ProjectId, item => item.AllocatedValue),
            Status = contract.Status
        };
    }

    private async Task<IActionResult> NotFoundOrForbidAsync(int id, CancellationToken cancellationToken)
    {
        return await contractService.ExistsAsync(id, cancellationToken)
            ? Forbid()
            : NotFound();
    }
}
