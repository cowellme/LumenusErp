namespace LumenusErp.Data;

public class StudioSlot
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public string? StudentId { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}
public class FamilyLink
{
    public string ParentId { get; set; } = "";
    public string StudentId { get; set; } = "";
}
public class StudioNotice
{
    public Guid Id { get; set; }
    public string Recipient { get; set; } = "";
    public DateTime Created { get; set; }
    public string Text { get; set; } = "";
    public int Attempts { get; set; }
    public bool Sent { get; set; }
}
