using FileHub.BusinessLogic.Audio;

namespace FileHub.IntegrationTests;

public sealed class M3UPlaylistTests
{
    [Fact]
    public void Entries_keep_their_order_and_only_their_file_name()
    {
        const string playlist = """
            #EXTM3U
            #EXTINF:640,Chapter 1
            http://www.archive.org/download/alice/wonderland_ch_01_64kb.mp3

            C:\Music\Alice\wonderland_ch_02_64kb.mp3
            CD1/Chapter%203.mp3
            """;

        Assert.Equal(
            ["wonderland_ch_01_64kb.mp3", "wonderland_ch_02_64kb.mp3", "Chapter 3.mp3"],
            M3UPlaylist.FileNames(playlist));
    }
}
