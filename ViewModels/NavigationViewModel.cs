using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;

namespace ConstructionProjectManagement.ViewModels;

public sealed record NavigationTab(string Label, string Controller, string Action = "Index",
    string? Fragment = null, bool Active = false);

public sealed record NavigationItem(string Label, string Icon, NavigationTab Link, bool Active);

public sealed class NavigationViewModel
{
    public List<NavigationItem> Common { get; } = [];
    public List<NavigationItem> Business { get; } = [];
    public List<IReadOnlyList<NavigationTab>> TabRows { get; } = [];
    public bool CanManageAccounts { get; private set; }
    public bool CanManageDepartments { get; private set; }

    public static async Task<NavigationViewModel> CreateAsync(ApplicationDbContext db, IMaterialService materials,
        ClaimsPrincipal user, string controller, string action, string? qualityKind, CancellationToken ct)
    {
        var navigation = new NavigationViewModel();
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return navigation;
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null)
        {
            navigation.Common.Add(new("Thông tin cá nhân", "person-circle",
                new NavigationTab("Thông tin cá nhân", "Account", "Profile"),
                controller.Equals("Account", StringComparison.OrdinalIgnoreCase) &&
                action.Equals("Profile", StringComparison.OrdinalIgnoreCase)));
            return navigation;
        }

        bool Is(params string[] names) => names.Contains(controller, StringComparer.OrdinalIgnoreCase);
        bool Role(params string[] names) => names.Any(access.Has);
        NavigationTab Tab(string label, string target, bool active, string? fragment = null, string targetAction = "Index") =>
            new(label, target, targetAction, fragment, active);
        void Group(string label, string icon, List<NavigationTab> tabs, bool active, params string[] aliases)
        {
            if (tabs.Count == 0) return;
            navigation.Business.Add(new NavigationItem(label, icon, tabs[0], active || Is(aliases)));
            if (active || Is(aliases)) navigation.TabRows.Add(tabs);
        }
        void Single(string label, string icon, string target, params string[] aliases)
        {
            navigation.Business.Add(new NavigationItem(label, icon, Tab(label, target, false),
                Is(new[] { target }.Concat(aliases).ToArray())));
        }

        navigation.Common.Add(new("Tổng quan", "grid-1x2", Tab("Tổng quan", "Dashboard", false), Is("Dashboard")));
        navigation.Common.Add(new("Thông tin cá nhân", "person-circle",
            Tab("Thông tin cá nhân", "Account", false, targetAction: "Profile"), Is("Account") && action == "Profile"));
        navigation.CanManageAccounts = user.IsInRole(RoleNames.Admin);
        navigation.CanManageDepartments = Role(RoleNames.Admin, RoleNames.ProjectDirector);

        Single("Quản lý dự án", "buildings", "Projects", "ProjectMembers");
        var contracts = new List<NavigationTab>();
        if (access.IsAdmin || !access.Has(RoleNames.Worker))
            contracts.Add(Tab("Hợp đồng", "Contracts", Is("Contracts")));
        contracts.Add(Tab("Tài liệu", "Documents", Is("Documents")));
        Group("Hợp đồng & Tài liệu", "files", contracts, Is("Contracts", "Documents"));
        Single("Cấu trúc WBS", "diagram-3", "Wbs");
        Single("Quản lý công việc", "list-task", "Tasks");
        Single("Theo dõi tiến độ", "graph-up", "Progress");
        Single("Nhật ký thi công", "journal-text", "ConstructionLogs");

        var equipment = new List<NavigationTab>();
        if (await materials.CanReadCatalogAsync(userId, ct))
            equipment.Add(Tab("Quản lý vật tư", "Materials", Is("Materials")));
        if (await EquipmentActorContext.LoadAsync(db, userId, ct) is not null)
            equipment.Add(Tab("Quản lý thiết bị", "Equipment", Is("Equipment")));
        Group("Vật tư & Thiết bị", "tools", equipment, Is("Materials", "Equipment"));

        var quality = new List<NavigationTab>();
        var qualityAccess = QualityAccess.ForScope(access.Scope);
        if (qualityAccess.CanViewQuality)
        {
            var selected = qualityKind ?? (action.Contains("Rfi", StringComparison.OrdinalIgnoreCase) ? "Rfi" :
                action.Contains("Inspection", StringComparison.OrdinalIgnoreCase) ? "Inspection" : "Incident");
            if (qualityAccess.IsManager || qualityAccess.CanCreateIncident || Role(RoleNames.ClientRepresentative))
                quality.Add(Tab("Sự cố", "Quality", selected.Equals("Incident", StringComparison.OrdinalIgnoreCase), "quality-incident"));
            if (qualityAccess.IsManager || Role(RoleNames.MaterialsStaff, RoleNames.ClientRepresentative))
                quality.Add(Tab("RFI", "Quality", selected.Equals("Rfi", StringComparison.OrdinalIgnoreCase), "quality-rfi"));
            quality.Add(Tab("Nghiệm thu", "Quality", selected.Equals("Inspection", StringComparison.OrdinalIgnoreCase), "quality-inspection"));
        }
        Group("Sự cố, RFI & Nghiệm thu", "clipboard-check", quality, Is("Quality"));

        var liveReports = ProgressReportService.CanViewLive(access);
        var costs = new List<NavigationTab>();
        if (access.IsManager || Role(RoleNames.SiteManager, RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff))
            costs.Add(Tab("Lập chi phí", "Cost", Is("Cost")));
        if (access.IsManager) costs.Add(Tab("Dự toán", "Budget", Is("Budget")));
        costs.Add(Tab("Báo cáo chi phí", access.CanSeeMoney ? "CostReport" : "CostSnapshot",
            Is("CostReport", "CostSnapshot")));
        Group("Chi phí dự án", "cash-stack", costs, Is("Cost", "Budget", "CostReport", "CostSnapshot"));
        if (Is("CostReport", "CostSnapshot"))
        {
            var states = new List<NavigationTab>();
            if (access.CanSeeMoney) states.Add(Tab("Hiện hành", "CostReport", Is("CostReport")));
            states.Add(Tab("Đã chốt", "CostSnapshot", Is("CostSnapshot")));
            navigation.TabRows.Add(states);
        }

        var handover = new List<NavigationTab> { Tab("Phiếu bàn giao", "Handover", Is("Handover")) };
        if (liveReports) handover.Add(Tab("Báo cáo bàn giao", "HandoverReport", Is("HandoverReport")));
        if (access.IsManager) handover.Add(Tab("Hoàn thành & Lưu trữ", "Completion", Is("Completion")));
        Group("Bàn giao dự án", "box-seam", handover, Is("Handover", "HandoverReport", "Completion"));

        var reportControllers = new[] { "ProgressReport", "QualityReport", "ResourceReport",
            "ProgressSnapshot", "QualitySnapshot", "ResourceSnapshot" };
        var reportActive = Is(reportControllers);
        var snapshotMode = Is("ProgressSnapshot", "QualitySnapshot", "ResourceSnapshot") || !liveReports;
        string ReportTarget(string kind) => kind + (snapshotMode ? "Snapshot" : "Report");
        var reports = new List<NavigationTab>
        {
            Tab("Tiến độ", ReportTarget("Progress"), Is("ProgressReport", "ProgressSnapshot")),
            Tab("Chất lượng", ReportTarget("Quality"), Is("QualityReport", "QualitySnapshot")),
            Tab("Nguồn lực", ReportTarget("Resource"), Is("ResourceReport", "ResourceSnapshot"))
        };
        Group("Báo cáo", "bar-chart", reports, reportActive);
        if (reportActive)
        {
            var kind = Is("QualityReport", "QualitySnapshot") ? "Quality" :
                Is("ResourceReport", "ResourceSnapshot") ? "Resource" : "Progress";
            var states = new List<NavigationTab>();
            if (liveReports) states.Add(Tab("Hiện hành", kind + "Report", !snapshotMode));
            states.Add(Tab("Đã chốt", kind + "Snapshot", snapshotMode));
            navigation.TabRows.Add(states);
        }

        var personnel = new List<NavigationTab>();
        if (user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.ProjectDirector) || user.IsInRole(RoleNames.ProjectManager))
            personnel.Add(Tab("Nhân sự", "Employees", Is("Employees")));
        if (user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.ProjectDirector) || user.IsInRole(RoleNames.ProjectManager) ||
            user.IsInRole(RoleNames.SiteManager) || user.IsInRole(RoleNames.SupervisingEngineer) || user.IsInRole(RoleNames.Worker))
            personnel.Add(Tab("Đội thi công", "Teams", Is("Teams")));
        if (navigation.CanManageDepartments)
            personnel.Add(Tab("Quản lý phòng ban", "Departments", Is("Departments")));
        Group("Nhân sự & Đội thi công", "people", personnel, Is("Employees", "Teams", "Departments"));
        return navigation;
    }
}
