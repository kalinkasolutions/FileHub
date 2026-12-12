namespace Dtos.Audiobooks;

/// <summary>
/// One book, ready to play: its files in order and its chapters. The tracks' paths are relative to
/// whatever the request named — the base path when signed in, the shared folder for a link — and
/// are what the client sends back to stream a track.
/// </summary>
public sealed class AudiobookDto
{
    public string Title { get; set; }

    /// <summary>The artist tag of the first file; empty when there is none.</summary>
    public string Author { get; set; }

    public bool HasCover { get; set; }

    public long DurationMs { get; set; }

    public List<AudiobookTrackDto> Tracks { get; set; } = [];

    /// <summary>Never empty: a file with no chapters of its own is one chapter.</summary>
    public List<AudiobookChapterDto> Chapters { get; set; } = [];
}
