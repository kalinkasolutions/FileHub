using FileHub.BusinessLogic.Audio;

namespace FileHub.IntegrationTests;

public sealed class CueSheetTests
{
    [Fact]
    public void Tracks_carry_their_file_title_and_start()
    {
        const string sheet = """
            PERFORMER "Lewis Carroll"
            TITLE "Alice"
            FILE "Alice in Wonderland.mp3" MP3
              TRACK 01 AUDIO
                TITLE "Down the Rabbit-Hole"
                INDEX 01 00:00:00
              TRACK 02 AUDIO
                TITLE "The Pool of Tears"
                INDEX 00 10:38:00
                INDEX 01 10:40:37
            """;

        var tracks = CueSheet.Parse(sheet);

        Assert.Equal(
            [
                new CueTrack("Alice in Wonderland.mp3", "Down the Rabbit-Hole", 0),
                new CueTrack("Alice in Wonderland.mp3", "The Pool of Tears", 640_493)
            ],
            tracks);
    }

    [Fact]
    public void The_sheet_title_is_not_taken_for_a_track_title()
    {
        var tracks = CueSheet.Parse("TITLE \"Book\"\r\nFILE \"a.mp3\" MP3\r\nTRACK 01 AUDIO\r\nINDEX 01 00:01:00\r\n");

        Assert.Equal([new CueTrack("a.mp3", string.Empty, 1000)], tracks);
    }

    [Fact]
    public void A_file_named_by_a_path_keeps_only_its_name()
    {
        var tracks = CueSheet.Parse("FILE \"C:\\rips\\book.flac\" WAVE\nTRACK 01 AUDIO\nINDEX 01 00:00:00\n");

        Assert.Equal("book.flac", Assert.Single(tracks).FileName);
    }

    [Fact]
    public void A_track_without_a_readable_start_is_dropped()
    {
        var tracks = CueSheet.Parse("FILE \"a.mp3\" MP3\nTRACK 01 AUDIO\nINDEX 01 nonsense\nTRACK 02 AUDIO\n");

        Assert.Empty(tracks);
    }
}
