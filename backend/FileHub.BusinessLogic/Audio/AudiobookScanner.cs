using System.Text.RegularExpressions;
using FileHub.BusinessLogic.Authorization;

namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// Finds a book's audio files and puts them in play order. A book is a folder with audio files in
/// it, or one audio file on its own. A folder's disc subfolders (<c>CD1</c>, <c>Disc 2</c>,
/// <c>Part 3</c>) belong to it; any other subfolder does not, so an author's folder of ten books is
/// not one book.
/// </summary>
public static partial class AudiobookScanner
{
    /// <summary>
    /// Whether the folder is a book, for the listing's play button. Cheap: one read of the folder,
    /// and one of each disc subfolder only when the folder itself holds no audio.
    /// </summary>
    public static bool LooksLikeBook(string directoryPath) => LooksLikeBook(EnumerateSafely(directoryPath));

    /// <summary><see cref="LooksLikeBook(string)"/> over entries the caller has already read.</summary>
    public static bool LooksLikeBook(IReadOnlyList<string> entries)
    {
        if (entries.Any(entry => AudioFormats.IsAudio(entry) && File.Exists(entry)))
        {
            return true;
        }

        return entries
            .Where(IsDiscFolder)
            .Any(disc => EnumerateSafely(disc).Any(entry => AudioFormats.IsAudio(entry) && File.Exists(entry)));
    }

    /// <summary>
    /// The book's audio files, absolute, in play order. Every one is checked against
    /// <paramref name="resolvedRoot"/> the way a listing checks its rows, so a link out of the
    /// root is not played.
    /// </summary>
    public static List<string> FindTracks(string resolvedRoot, string bookPath)
    {
        if (File.Exists(bookPath))
        {
            return AudioFormats.IsAudio(bookPath) ? [bookPath] : [];
        }

        var candidates = AudioFilesIn(bookPath)
            .Concat(EnumerateSafely(bookPath).Where(IsDiscFolder).SelectMany(AudioFilesIn));

        var tracks = candidates
            .Where(path => IsInsideRoot(resolvedRoot, path))
            .OrderBy(path => Path.GetRelativePath(bookPath, path), NaturalOrder.Instance)
            .ToList();

        return OrderByPlaylist(bookPath, tracks);
    }

    /// <summary>The cue sheets in the book's own folder, read; an unreadable one is skipped.</summary>
    public static List<CueTrack> ReadCueSheets(string bookPath)
    {
        if (!Directory.Exists(bookPath))
        {
            return [];
        }

        return EnumerateSafely(bookPath)
            .Where(path => Path.GetExtension(path).Equals(".cue", StringComparison.OrdinalIgnoreCase))
            .SelectMany(path => CueSheet.Parse(ReadTextSafely(path)))
            .ToList();
    }

    /// <summary>
    /// The folder image to show as the cover: one named cover, folder or front first, then any
    /// image at all. Null when the folder has none — the caller then looks inside the files.
    /// </summary>
    public static string? FindCoverFile(string resolvedRoot, string bookPath)
    {
        if (!Directory.Exists(bookPath))
        {
            return null;
        }

        var images = EnumerateSafely(bookPath)
            .Where(path => AudioFormats.IsCoverImage(path) && File.Exists(path) && IsInsideRoot(resolvedRoot, path))
            .OrderBy(path => path, NaturalOrder.Instance)
            .ToList();

        return images.FirstOrDefault(IsNamedCover) ?? images.FirstOrDefault();
    }

    /// <summary>
    /// A playlist decides the order only when it lists exactly the book's files. One that names
    /// files that are not there, or misses some, says nothing reliable about the rest.
    /// </summary>
    private static List<string> OrderByPlaylist(string bookPath, List<string> tracks)
    {
        var byName = tracks
            .GroupBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        // Two files of one name (CD1/Track 01, CD2/Track 01) cannot be told apart by a name.
        if (byName.Values.Any(paths => paths.Count > 1))
        {
            return tracks;
        }

        foreach (var playlist in EnumerateSafely(bookPath).Where(IsPlaylist))
        {
            var names = M3UPlaylist.FileNames(ReadTextSafely(playlist));
            var listsEveryTrackOnce = names.Count == tracks.Count
                && names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Count
                && names.All(byName.ContainsKey);

            if (listsEveryTrackOnce)
            {
                return names.Select(name => byName[name][0]).ToList();
            }
        }

        return tracks;
    }

    private static IEnumerable<string> AudioFilesIn(string directoryPath) =>
        EnumerateSafely(directoryPath).Where(path => AudioFormats.IsAudio(path) && File.Exists(path));

    // ToRelativeUnder answers empty for a path it cannot place, and empty would resolve to the root itself.
    private static bool IsInsideRoot(string resolvedRoot, string path)
    {
        var relative = PathSandbox.ToRelativeUnder(resolvedRoot, path);
        if (relative.Length == 0)
        {
            return false;
        }

        return PathSandbox.TryResolveUnder(resolvedRoot, relative, out _);
    }

    private static bool IsDiscFolder(string path) =>
        DiscFolderName().IsMatch(Path.GetFileName(path)) && Directory.Exists(path);

    private static bool IsPlaylist(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".m3u8", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNamedCover(string path) =>
        CoverName().IsMatch(Path.GetFileNameWithoutExtension(path));

    private static List<string> EnumerateSafely(string directoryPath)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(directoryPath).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Playlists and cue sheets are a few kilobytes; anything far larger is not one.
    private static string ReadTextSafely(string path)
    {
        try
        {
            return new FileInfo(path).Length > MaxSidecarBytes ? string.Empty : File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private const long MaxSidecarBytes = 1024 * 1024;

    private const int MatchTimeout = 1000;

    [GeneratedRegex(@"^(cd|disc|disk|part|teil|tape|side)[\s_.\-]*\d+\b", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, MatchTimeout)]
    private static partial Regex DiscFolderName();

    [GeneratedRegex("^(cover|folder|front)$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, MatchTimeout)]
    private static partial Regex CoverName();
}
