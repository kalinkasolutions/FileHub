using ATL;

namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// The one place ATL.NET is called. It reads headers and tags, not the audio, so a book of fifty
/// files opens in well under a second.
/// </summary>
public static class AudioFileReader
{
    /// <summary>Null when the file cannot be read at all; a file with no tags still has its duration.</summary>
    public static AudioFileFacts? Read(string path)
    {
        try
        {
            var track = new Track(path);

            var chapters = (track.Chapters ?? [])
                .Select(chapter => new AudioChapter(chapter.Title ?? string.Empty, chapter.StartTime))
                .OrderBy(chapter => chapter.StartMs)
                .ToList();

            return new AudioFileFacts(
                (long)track.DurationMs,
                track.Title ?? string.Empty,
                FirstNonEmpty(track.Artist, track.AlbumArtist),
                track.Album ?? string.Empty,
                track.EmbeddedPictures.Count > 0,
                chapters);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The first picture embedded in <paramref name="path"/>, or null.</summary>
    public static CoverImage? ReadEmbeddedCover(string path)
    {
        try
        {
            var picture = new Track(path).EmbeddedPictures.FirstOrDefault();
            if (picture?.PictureData is not { Length: > 0 } data)
            {
                return null;
            }

            return new CoverImage(data, picture.MimeType ?? "image/jpeg");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string FirstNonEmpty(string? first, string? second) =>
        !string.IsNullOrWhiteSpace(first) ? first : second ?? string.Empty;
}
