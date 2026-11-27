using System.ComponentModel.DataAnnotations;
using TaskEntity = ConstructionProjectManagement.Models.Task;

namespace ConstructionProjectManagement.Models;

public class MaterialRequest
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int? TaskId { get; set; }

    public TaskEntity? Task { get; set; }

    public required string RequestedById { get; set; }

    public ApplicationUser RequestedBy { get; set; } = null!;

    public string? ApprovedById { get; set; }

    public ApplicationUser? ApprovedBy { get; set; }

    public MaterialRequestStatus Status { get; set; } = MaterialRequestStatus.Pending;

    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ApprovedAt { get; set; }

    public string? RejectedById { get; set; }
    public DateTime? RejectedAt { get; set; }
    [MaxLength(500)]
    public string? RejectionReason { get; set; }
    public string? IssuedById { get; set; }
    public DateTime? IssuedAt { get; set; }
    [MaxLength(200)]
    public string? ReceiverName { get; set; }
    [MaxLength(500)]
    public string? HandoverNote { get; set; }
    [MaxLength(500)]
    public string? DocumentReference { get; set; }
    [MaxLength(36)]
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();

    [MaxLength(500)]
    public string? Notes { get; set; }

    public ICollection<MaterialRequestItem> Items { get; set; } = [];

    public ICollection<MaterialTransaction> Transactions { get; set; } = [];
}
