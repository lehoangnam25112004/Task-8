using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class ProjectHandover
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    [MaxLength(200)] public required string Title { get; set; }
    [MaxLength(4000)] public string? Notes { get; set; }
    public required string HandedOverById { get; set; }
    public ApplicationUser HandedOverBy { get; set; } = null!;
    [MaxLength(200)] public required string ReceivedByName { get; set; }
    public DateTime HandoverDate { get; set; } = DateTime.Today;
    public bool IsConfirmed { get; set; }
    public DateTime? ConfirmedAt { get; set; }

    [MaxLength(50)] public string? HandoverCode { get; set; }
    public HandoverType HandoverType { get; set; }
    public int? WorkItemId { get; set; }
    public WorkItem? WorkItem { get; set; }
    public HandoverStatus? Status { get; set; }
    public string? AssignedReceiverId { get; set; }
    public ApplicationUser? AssignedReceiver { get; set; }
    [MaxLength(200)] public string? ReceiverOrganizationSnapshot { get; set; }
    [MaxLength(100)] public string? ReceiverRoleSnapshot { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? AcceptedById { get; set; }
    public ApplicationUser? AcceptedBy { get; set; }
    [MaxLength(1000)] public string? RejectionReason { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? ChecklistTemplateVersionId { get; set; }
    public ChecklistTemplateVersion? ChecklistTemplateVersion { get; set; }
    public int? SupplementOfHandoverId { get; set; }
    public ProjectHandover? SupplementOfHandover { get; set; }
    [ConcurrencyCheck] public Guid RowVersion { get; set; } = Guid.NewGuid();
    public ICollection<HandoverItem> Items { get; set; } = [];
    public ICollection<HandoverChecklistItem> Checklist { get; set; } = [];
    public ICollection<HandoverDocumentLink> Documents { get; set; } = [];
    public ICollection<HandoverInspectionLink> Inspections { get; set; } = [];
    public ICollection<HandoverHistory> History { get; set; } = [];
}
