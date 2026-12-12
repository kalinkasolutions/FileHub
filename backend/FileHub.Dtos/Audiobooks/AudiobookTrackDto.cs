namespace Dtos.Audiobooks;

public sealed class AudiobookTrackDto
{
    /// <summary>Empty for a link to the file itself.</summary>
    public string Path { get; set; }

    public string Name { get; set; }

    public long DurationMs { get; set; }

    public string MimeType { get; set; }
}
