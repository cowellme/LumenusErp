namespace LumenusErp.Data;

public class StudioEntry
{
    public Guid Id { get; set; }
    public string StudentId { get; set; } = "";
    public string AuthorId { get; set; } = "";
    public string Kind { get; set; } = "";
    public int Delta { get; set; }
    public DateOnly Day { get; set; }
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidedBy { get; set; }
}
