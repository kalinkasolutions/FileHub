namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// Decides a book's chapters. Pure. For each file, the first of these that has anything wins:
/// <list type="number">
/// <item>the chapters marked inside the file (an m4b, an mp3 with <c>CHAP</c> frames);</item>
/// <item>the tracks of a cue sheet that names the file — or, for a book of one file, any cue sheet,
/// since a renamed file leaves its sheet naming the old name;</item>
/// <item>the file itself, as one chapter.</item>
/// </list>
/// </summary>
public static class ChapterList
{
    public static List<BookChapter> Build(IReadOnlyList<BookTrack> tracks, IReadOnlyList<CueTrack> cues, string bookTitle)
    {
        var chapters = new List<BookChapter>();

        for (var index = 0; index < tracks.Count; index++)
        {
            var ofTrack = ChaptersOf(tracks, index, cues, bookTitle).ToList();

            // A pregap before the first marker belongs to the first chapter; otherwise the start of
            // the file would count as the previous file's last chapter.
            if (ofTrack.Count > 0)
            {
                ofTrack[0] = ofTrack[0] with { StartMs = 0 };
            }

            chapters.AddRange(ofTrack);
        }

        return chapters;
    }

    private static IEnumerable<BookChapter> ChaptersOf(
        IReadOnlyList<BookTrack> tracks, int index, IReadOnlyList<CueTrack> cues, string bookTitle)
    {
        var track = tracks[index];

        if (track.Facts.Chapters.Count > 0)
        {
            return track.Facts.Chapters.Select((chapter, number) =>
                new BookChapter(TitleOr(chapter.Title, number), index, chapter.StartMs));
        }

        var fromCue = CuesFor(track, cues, isOnlyTrack: tracks.Count == 1);
        if (fromCue.Count > 0)
        {
            return fromCue.Select((cue, number) => new BookChapter(TitleOr(cue.Title, number), index, cue.StartMs));
        }

        return [new BookChapter(WholeFileTitle(track, tracks.Count, bookTitle), index, 0)];
    }

    private static List<CueTrack> CuesFor(BookTrack track, IReadOnlyList<CueTrack> cues, bool isOnlyTrack)
    {
        var named = cues
            .Where(cue => cue.FileName.Equals(track.FileName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (named.Count > 0 || !isOnlyTrack)
        {
            return named;
        }

        // Only trusted when every track of every sheet points at the same file.
        var fileNames = cues.Select(cue => cue.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return fileNames == 1 ? [.. cues] : [];
    }

    // A one-file book's tag title is often the name of whatever chapter was ripped last.
    private static string WholeFileTitle(BookTrack track, int trackCount, string bookTitle)
    {
        if (trackCount == 1)
        {
            return bookTitle;
        }

        return string.IsNullOrWhiteSpace(track.Facts.Title)
            ? Path.GetFileNameWithoutExtension(track.FileName)
            : track.Facts.Title;
    }

    private static string TitleOr(string title, int number) =>
        string.IsNullOrWhiteSpace(title) ? $"Chapter {number + 1}" : title;
}
