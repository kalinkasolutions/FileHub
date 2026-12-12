namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// Reads the chapters out of a cue sheet. Pure, and forgiving: a line it does not understand is
/// skipped, and a track with no <c>INDEX 01</c> is dropped rather than guessed at.
/// </summary>
public static class CueSheet
{
    // An INDEX time is minutes:seconds:frames, at 75 frames a second (the CD sector rate).
    private const int FramesPerSecond = 75;

    public static List<CueTrack> Parse(string text)
    {
        var tracks = new List<CueTrack>();
        var fileName = string.Empty;
        var title = string.Empty;
        var inTrack = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            var keyword = FirstWord(line);
            var rest = line[keyword.Length..].Trim();

            if (keyword.Equals("FILE", StringComparison.OrdinalIgnoreCase))
            {
                fileName = Path.GetFileName(QuotedOrFirstWord(rest).Replace('\\', '/'));
                inTrack = false;
                continue;
            }

            if (keyword.Equals("TRACK", StringComparison.OrdinalIgnoreCase))
            {
                inTrack = true;
                title = string.Empty;
                continue;
            }

            if (inTrack && keyword.Equals("TITLE", StringComparison.OrdinalIgnoreCase))
            {
                title = QuotedOrFirstWord(rest);
                continue;
            }

            if (inTrack && keyword.Equals("INDEX", StringComparison.OrdinalIgnoreCase) && IsIndexOne(rest))
            {
                var start = ParseTime(rest[2..].Trim());
                if (start is not null)
                {
                    tracks.Add(new CueTrack(fileName, title, start.Value));
                }
            }
        }

        return tracks;
    }

    private static bool IsIndexOne(string rest) => rest.StartsWith("01", StringComparison.Ordinal);

    private static long? ParseTime(string text)
    {
        var parts = text.Split(':');
        if (parts.Length != 3
            || !int.TryParse(parts[0], out var minutes)
            || !int.TryParse(parts[1], out var seconds)
            || !int.TryParse(parts[2], out var frames))
        {
            return null;
        }

        return (minutes * 60L + seconds) * 1000 + frames * 1000L / FramesPerSecond;
    }

    private static string FirstWord(string line)
    {
        var space = line.IndexOf(' ');
        return space < 0 ? line : line[..space];
    }

    private static string QuotedOrFirstWord(string text)
    {
        if (!text.StartsWith('"'))
        {
            return FirstWord(text);
        }

        var closing = text.IndexOf('"', 1);
        return closing < 0 ? text[1..] : text[1..closing];
    }
}
