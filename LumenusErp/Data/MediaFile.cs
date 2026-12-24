namespace LumenusErp.Data;
/// <summary>Загруженный файл; сам файл лежит на диске под именем <see cref="StoredName"/>.</summary>
public class MediaFile
{
    public Guid Id { get; set; }
    public string OriginalName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }

    /// <summary>Имя на диске: Guid + расширение, никогда не берётся у пользователя.</summary>
    public string StoredName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
