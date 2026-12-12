namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// The file names an <c>.m3u</c> lists, in its order. Only the last segment of each entry is kept:
/// a playlist often names its files by a URL or a path from the machine it was made on, and the
/// name is the part that still matches the folder it was copied into.
/// </summary>
public static class M3UPlaylist
{
    public static List<string> FileNames(string text)
    {
        var names = new List<string>();

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var lastSegment = line.Replace('\\', '/').Split('/')[^1];
            names.Add(Uri.UnescapeDataString(lastSegment));
        }

        return names;
    }
}
