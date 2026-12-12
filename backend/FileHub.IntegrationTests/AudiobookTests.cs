using Dtos.Files;
using FileHub.BusinessLogic.Services.Audiobooks;
using Microsoft.Extensions.DependencyInjection;
using Shared;

namespace FileHub.IntegrationTests;

/// <summary>
/// The player's server half over real audio files: what counts as a book, the order its files
/// play in, where its chapters come from, and who may stream it — signed in, and through a link.
/// </summary>
public sealed class AudiobookTests : SharesTestBase
{
    private IAudiobookService Audiobooks => Services.GetRequiredService<IAudiobookService>();

    public AudiobookTests() : base(services => services.AddMemoryCache().AddScoped<IAudiobookService, AudiobookService>())
    {
    }

    // ---- the listing ----

    [Fact]
    public async Task A_folder_with_audio_directly_or_in_disc_folders_gets_the_play_button()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Plain/01.mp3");
        Audio("Split/CD1/01.mp3");
        Audio("Author/Book One/01.mp3");
        Tree.File("Pictures/cover.jpg");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var listing = await Files.NavigateAsync(alice.Id, callerIsAdmin: false, new NavigateDto { BasePathId = basePath.Id, Path = string.Empty });

        var books = listing.Value.Entries.Where(entry => entry.IsAudiobook).Select(entry => entry.Name);
        Assert.Equal(["Plain", "Split"], books.Order());
    }

    // ---- order ----

    [Fact]
    public async Task Files_play_in_natural_order_across_disc_folders()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/CD2/Track 1.mp3");
        Audio("Book/CD1/Track 10.MP3");
        Audio("Book/CD1/Track 2.mp3");
        Tree.File("Book/notes.txt");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.True(book.IsSuccess, book.ErrorMessage);
        Assert.Equal(
            ["Book/CD1/Track 2.mp3", "Book/CD1/Track 10.MP3", "Book/CD2/Track 1.mp3"],
            book.Value.Tracks.Select(track => track.Path));
        Assert.All(book.Value.Tracks, track => Assert.Equal("audio/mpeg", track.MimeType));
    }

    [Fact]
    public async Task A_playlist_that_lists_every_file_decides_the_order()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/a.mp3");
        Audio("Book/b.mp3");
        Tree.File("Book/book.m3u", "#EXTM3U\nhttp://example.org/b.mp3\nhttp://example.org/a.mp3\n");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.Equal(["b.mp3", "a.mp3"], book.Value.Tracks.Select(track => track.Name));
    }

    [Fact]
    public async Task A_playlist_that_misses_a_file_is_ignored()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/a.mp3");
        Audio("Book/b.mp3");
        Audio("Book/c.mp3");
        Tree.File("Book/book.m3u", "c.mp3\nb.mp3\n");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.Equal(["a.mp3", "b.mp3", "c.mp3"], book.Value.Tracks.Select(track => track.Name));
    }

    // ---- what the files say ----

    [Fact]
    public async Task An_m4b_brings_its_own_chapters_title_author_and_cover()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/book.m4b", "chapters.m4b");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");
        var cover = await Audiobooks.GetCoverAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.Equal("Chaptered Book", book.Value.Title);
        Assert.Equal("Test Reader", book.Value.Author);
        Assert.Equal(["Opening", "Middle", "End"], book.Value.Chapters.Select(chapter => chapter.Title));
        Assert.Equal([0L, 1000L, 2000L], book.Value.Chapters.Select(chapter => chapter.StartMs));
        Assert.Equal("audio/mp4", Assert.Single(book.Value.Tracks).MimeType);
        Assert.True(book.Value.HasCover);
        Assert.True(cover.IsSuccess, cover.ErrorMessage);
        Assert.NotEmpty(cover.Value.Data);
    }

    [Fact]
    public async Task A_cue_sheet_beside_one_long_file_gives_it_chapters()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/Long.mp3");
        Tree.File("Book/Long.cue", "FILE \"Long.mp3\" MP3\nTRACK 01 AUDIO\nTITLE \"First\"\nINDEX 01 00:00:00\nTRACK 02 AUDIO\nTITLE \"Second\"\nINDEX 01 00:01:00\n");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.Equal(["First", "Second"], book.Value.Chapters.Select(chapter => chapter.Title));
        Assert.Equal(1000, book.Value.Chapters[1].StartMs);
    }

    [Fact]
    public async Task A_damaged_file_is_skipped_rather_than_failing_the_book()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/01.mp3");
        Tree.File("Book/02.m4a", "ftyp\0\0\0\u00ffmoov not really an mp4");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.True(book.IsSuccess, book.ErrorMessage);
        Assert.Contains(book.Value.Tracks, track => track.Name == "01.mp3");
    }

    [Fact]
    public async Task A_cover_too_large_to_serve_is_not_promised()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/01.mp3");
        Tree.FileOfSize("Book/cover.jpg", 21 * 1024 * 1024);
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");
        var cover = await Audiobooks.GetCoverAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.False(book.Value.HasCover);
        Assert.Equal(ResultCode.NotFound, cover.ResultCode);
    }

    [Fact]
    public async Task A_folder_image_is_the_cover()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/01.mp3");
        Tree.File("Book/back.jpg", "back");
        Tree.File("Book/Folder.JPG", "front");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var cover = await Audiobooks.GetCoverAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");

        Assert.Equal("front", System.Text.Encoding.UTF8.GetString(cover.Value.Data));
        Assert.Equal("image/jpeg", cover.Value.MimeType);
    }

    [Fact]
    public async Task A_folder_without_audio_is_not_found()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Tree.File("Pictures/cover.jpg");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Pictures");

        Assert.Equal(ResultCode.NotFound, book.ResultCode);
    }

    // ---- streaming, signed in ----

    [Fact]
    public async Task A_track_streams_with_its_audio_type()
    {
        var alice = await CreateUserAsync("alice@example.com");
        var path = Audio("Book/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var track = await Audiobooks.ResolveTrackAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book/01.mp3");

        Assert.Equal(new ResolvedAudio(path, "audio/mpeg"), track.Value);
    }

    [Fact]
    public async Task The_stream_route_serves_nothing_but_audio()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Tree.File("Book/secret.txt", "not audio");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var track = await Audiobooks.ResolveTrackAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book/secret.txt");

        // It writes no audit line, so it must not become a quiet second download route.
        Assert.Equal(ResultCode.NotFound, track.ResultCode);
    }

    [Fact]
    public async Task Without_a_grant_there_is_no_book_and_no_stream()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");
        var track = await Audiobooks.ResolveTrackAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book/01.mp3");

        Assert.Equal(ResultCode.NotFound, book.ResultCode);
        Assert.Equal(ResultCode.NotFound, track.ResultCode);
    }

    [Fact]
    public async Task A_link_out_of_the_base_path_is_not_a_track()
    {
        if (!TempTree.SymlinksSupported)
        {
            return;
        }

        var alice = await CreateUserAsync("alice@example.com");
        Audio("Book/01.mp3");
        var outside = Path.Combine(Tree.Outside, "private.mp3");
        File.Copy(Fixture("tone.mp3"), outside);
        Tree.Symlink("Book/02.mp3", outside, isDirectory: false);
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);

        var book = await Audiobooks.GetAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book");
        var track = await Audiobooks.ResolveTrackAsync(alice.Id, callerIsAdmin: false, basePath.Id, "Book/02.mp3");

        Assert.Equal(["01.mp3"], book.Value.Tracks.Select(t => t.Name));
        Assert.Equal(ResultCode.NotFound, track.ResultCode);
    }

    // ---- through a link ----

    [Fact]
    public async Task A_link_to_a_folder_plays_with_paths_relative_to_that_folder()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Books/Alice/CD1/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);
        var share = await ShareAsync(alice.Id, basePath.Id, "Books/Alice");

        var resolved = await Shares.ResolvePublicAsync(share.Id, callerId: null, callerIsAdmin: false);
        var book = await Audiobooks.GetSharedAsync(share.Id, callerId: null, callerIsAdmin: false);
        var track = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, "CD1/01.mp3");

        Assert.True(Audiobooks.CanPlay(resolved.Value));
        Assert.Equal("CD1/01.mp3", Assert.Single(book.Value.Tracks).Path);
        Assert.True(track.IsSuccess, track.ErrorMessage);
    }

    [Fact]
    public async Task A_link_to_one_file_is_a_book_of_that_file()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Books/Alice.m4b", "chapters.m4b");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);
        var share = await ShareAsync(alice.Id, basePath.Id, "Books/Alice.m4b");

        var book = await Audiobooks.GetSharedAsync(share.Id, callerId: null, callerIsAdmin: false);
        var track = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, string.Empty);

        Assert.Equal(string.Empty, Assert.Single(book.Value.Tracks).Path);
        Assert.Equal(3, book.Value.Chapters.Count);
        Assert.True(track.IsSuccess, track.ErrorMessage);
    }

    [Fact]
    public async Task A_link_to_a_symlinked_file_plays_by_the_links_name()
    {
        if (!TempTree.SymlinksSupported)
        {
            return;
        }

        var alice = await CreateUserAsync("alice@example.com");
        var blob = Audio("blobs/ab12", "chapters.m4b");
        Directory.CreateDirectory(Path.Combine(Tree.Root, "Books"));
        Tree.Symlink("Books/Alice.m4b", blob, isDirectory: false);
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);
        var share = await ShareAsync(alice.Id, basePath.Id, "Books/Alice.m4b");

        var book = await Audiobooks.GetSharedAsync(share.Id, callerId: null, callerIsAdmin: false);
        var track = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, string.Empty);
        var elsewhere = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, "x.mp3");

        Assert.True(book.IsSuccess, book.ErrorMessage);
        Assert.Equal(string.Empty, Assert.Single(book.Value.Tracks).Path);
        Assert.Equal("audio/mp4", track.Value.MimeType);
        Assert.Equal(ResultCode.NotFound, elsewhere.ResultCode);
    }

    [Fact]
    public async Task A_link_does_not_reach_a_track_beside_the_shared_folder()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Books/Alice/01.mp3");
        Audio("Books/Private/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);
        var share = await ShareAsync(alice.Id, basePath.Id, "Books/Alice");

        var track = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, "../Private/01.mp3");

        Assert.Equal(ResultCode.NotFound, track.ResultCode);
    }

    [Fact]
    public async Task A_link_with_a_download_limit_has_no_player()
    {
        var alice = await CreateUserAsync("alice@example.com");
        Audio("Books/Alice/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);
        await GrantAsync(basePath.Id, alice.Id);
        var share = await ShareAsync(alice.Id, basePath.Id, "Books/Alice", maxDownloads: 1);

        var resolved = await Shares.ResolvePublicAsync(share.Id, callerId: null, callerIsAdmin: false);
        var book = await Audiobooks.GetSharedAsync(share.Id, callerId: null, callerIsAdmin: false);
        var track = await Audiobooks.ResolveSharedTrackAsync(share.Id, callerId: null, callerIsAdmin: false, "01.mp3");

        // Streaming counts no downloads, so a capped link that played would have no cap at all.
        Assert.False(Audiobooks.CanPlay(resolved.Value));
        Assert.Equal("Share not found", book.ErrorMessage);
        Assert.Equal(ResultCode.NotFound, track.ResultCode);
    }

    [Fact]
    public async Task A_link_aimed_at_a_group_plays_for_a_member_only()
    {
        var admin = await CreateUserAsync("admin@example.com");
        var member = await CreateUserAsync("member@example.com");
        var stranger = await CreateUserAsync("stranger@example.com");
        Audio("Books/Alice/01.mp3");
        var basePath = await CreateBasePathAsync(Tree.Root);
        var family = await CreateGroupAsync("Family", member.Id);
        var share = await ShareAsync(admin.Id, basePath.Id, "Books/Alice", audienceGroupId: family.Id, callerIsAdmin: true);

        var forMember = await Audiobooks.ResolveSharedTrackAsync(share.Id, member.Id, callerIsAdmin: false, "01.mp3");
        var forStranger = await Audiobooks.ResolveSharedTrackAsync(share.Id, stranger.Id, callerIsAdmin: false, "01.mp3");
        var forAnonymous = await Audiobooks.GetSharedAsync(share.Id, callerId: null, callerIsAdmin: false);

        Assert.True(forMember.IsSuccess, forMember.ErrorMessage);
        Assert.Equal(ResultCode.NotFound, forStranger.ResultCode);
        Assert.Equal("Share not found", forAnonymous.ErrorMessage);
    }

    /// <summary>Copies a fixture recording to <paramref name="relativePath"/> under the tree.</summary>
    private string Audio(string relativePath, string fixture = "tone.mp3")
    {
        var target = Path.Combine(Tree.Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(Fixture(fixture), target);
        return target;
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Audio", name);
}
