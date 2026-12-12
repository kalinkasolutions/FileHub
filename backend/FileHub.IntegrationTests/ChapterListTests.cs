using FileHub.BusinessLogic.Audio;

namespace FileHub.IntegrationTests;

public sealed class ChapterListTests
{
    [Fact]
    public void Chapters_marked_in_a_file_win()
    {
        var tracks = new[] { Track("book.m4b", chapters: [new AudioChapter("Opening", 0), new AudioChapter("", 5000)]) };
        var cues = new[] { new CueTrack("book.m4b", "From the cue", 0) };

        var chapters = ChapterList.Build(tracks, cues, "Book");

        Assert.Equal([new BookChapter("Opening", 0, 0), new BookChapter("Chapter 2", 0, 5000)], chapters);
    }

    [Fact]
    public void A_cue_sheet_names_the_chapters_of_the_file_it_names()
    {
        var tracks = new[] { Track("Book.MP3"), Track("bonus.mp3", title: "Bonus") };
        var cues = new[] { new CueTrack("book.mp3", "One", 0), new CueTrack("book.mp3", "Two", 60_000) };

        var chapters = ChapterList.Build(tracks, cues, "Book");

        Assert.Equal(
            [new BookChapter("One", 0, 0), new BookChapter("Two", 0, 60_000), new BookChapter("Bonus", 1, 0)],
            chapters);
    }

    [Fact]
    public void A_files_first_chapter_starts_at_its_beginning_even_after_a_pregap()
    {
        var tracks = new[] { Track("one.mp3"), Track("two.mp3") };
        var cues = new[] { new CueTrack("two.mp3", "Late", 120_000), new CueTrack("two.mp3", "Later", 300_000) };

        var chapters = ChapterList.Build(tracks, cues, "Book");

        Assert.Equal([0L, 0L, 300_000L], chapters.Select(chapter => chapter.StartMs));
    }

    [Fact]
    public void A_lone_file_takes_a_cue_sheet_that_names_its_old_name()
    {
        var tracks = new[] { Track("renamed.mp3") };
        var cues = new[] { new CueTrack("original.mp3", "One", 0), new CueTrack("original.mp3", "Two", 1000) };

        var chapters = ChapterList.Build(tracks, cues, "Book");

        Assert.Equal(["One", "Two"], chapters.Select(chapter => chapter.Title));
    }

    [Fact]
    public void A_file_with_nothing_else_is_one_chapter_named_by_its_tag_or_its_name()
    {
        var tracks = new[] { Track("01 Intro.mp3", title: "Introduction"), Track("02 Rest.mp3") };

        var chapters = ChapterList.Build(tracks, [], "Book");

        Assert.Equal([new BookChapter("Introduction", 0, 0), new BookChapter("02 Rest", 1, 0)], chapters);
    }

    [Fact]
    public void A_book_of_one_plain_file_is_one_chapter_named_after_the_book()
    {
        var tracks = new[] { Track("book.m4a", title: "wonderland_ch_03") };

        var chapters = ChapterList.Build(tracks, [], "Alice in Wonderland");

        Assert.Equal([new BookChapter("Alice in Wonderland", 0, 0)], chapters);
    }

    private static BookTrack Track(string fileName, string title = "", List<AudioChapter>? chapters = null) =>
        new(fileName, new AudioFileFacts(10_000, title, "Author", "Album", false, chapters ?? []));
}
