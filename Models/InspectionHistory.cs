using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class InspectionHistory
{
    public int Id { get; set; }
    public int InspectionRequestId { get; set; }
    public InspectionRequest InspectionRequest { get; set; } = null!;
    public InspectionResult Result { get; set; }
    [MaxLength(4000)] public string? Notes { get; set; }
    public required string InspectedById { get; set; }
    public ApplicationUser InspectedBy { get; set; } = null!;
    public DateTime InspectedAt { get; set; } = DateTime.UtcNow;
    public InspectionResult? FromResult { get; set; }
    public InspectionResult? ToResult { get; set; }
    [MaxLength(4000)] public string? CorrectiveActionSnapshot { get; set; }
    [MaxLength(200)] public string? ActorDisplayName { get; set; }
    [MaxLength(50)] public string? ActionType { get; set; }
    [MaxLength(6000)] public string? SummaryVietnamese { get; set; }
}
