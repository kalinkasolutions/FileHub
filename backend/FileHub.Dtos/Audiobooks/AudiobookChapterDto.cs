namespace Dtos.Audiobooks;

public sealed class AudiobookChapterDto
{
    public string Title { get; set; }

    /// <summary>Index into <see cref="AudiobookDto.Tracks"/>.</summary>
    public int TrackIndex { get; set; }

    /// <summary>Where the chapter starts within its track.</summary>
    public long StartMs { get; set; }
}
