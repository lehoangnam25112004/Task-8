using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class RfiTaskLink
{
    public int Id { get; set; }
    public int RfiRequestId { get; set; }
    public RfiRequest RfiRequest { get; set; } = null!;
    public int TaskId { get; set; }
    public Task Task { get; set; } = null!;
    [MaxLength(1000)] public string? Note { get; set; }
}
