namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// Which files the player streams, and the content type each one is sent with. Safari refuses to
/// play <c>application/octet-stream</c>, so an audio file needs its real type on the wire — and
/// <c>.m4b</c> and <c>.opus</c> are missing from ASP.NET's own table.
/// </summary>
public static class AudioFormats
{
    private static readonly Dictionary<string, string> MimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp3"] = "audio/mpeg",
        [".m4a"] = "audio/mp4",
        [".m4b"] = "audio/mp4",
        [".aac"] = "audio/aac",
        [".opus"] = "audio/ogg",
        [".ogg"] = "audio/ogg",
        [".oga"] = "audio/ogg",
        [".flac"] = "audio/flac",
        [".wav"] = "audio/wav"
    };

    private static readonly HashSet<string> CoverExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public static bool IsAudio(string path) => MimeTypes.ContainsKey(Path.GetExtension(path));

    /// <summary>The content type to stream <paramref name="path"/> with, or null when it is not audio.</summary>
    public static string? MimeTypeOf(string path) => MimeTypes.GetValueOrDefault(Path.GetExtension(path));

    public static bool IsCoverImage(string path) => CoverExtensions.Contains(Path.GetExtension(path));

    public static string ImageMimeTypeOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg"
    };
}
