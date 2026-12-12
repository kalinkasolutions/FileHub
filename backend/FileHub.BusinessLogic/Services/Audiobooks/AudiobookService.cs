using Dal.Repositories.BasePaths;
using Dtos.Audiobooks;
using FileHub.BusinessLogic.Audio;
using FileHub.BusinessLogic.Auditing;
using FileHub.BusinessLogic.Authorization;
using FileHub.BusinessLogic.Services.Shares;
using Microsoft.Extensions.Logging;
using Shared;

namespace FileHub.BusinessLogic.Services.Audiobooks;

public sealed class AudiobookService : IAudiobookService
{
    private readonly ILogger<AudiobookService> m_logger;
    private readonly IAuditActor m_auditActor;
    private readonly IBasePathRepository m_basePathRepository;
    private readonly IShareService m_shareService;

    public AudiobookService(
        ILogger<AudiobookService> logger,
        IAuditActor auditActor,
        IBasePathRepository basePathRepository,
        IShareService shareService)
    {
        m_logger = logger;
        m_auditActor = auditActor;
        m_basePathRepository = basePathRepository;
        m_shareService = shareService;
    }

    public async Task<OperationResult<AudiobookDto>> GetAsync(
        Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath)
    {
        var location = await LocateAsync(userId, callerIsAdmin, basePathId, relativePath);
        if (location.HasError)
        {
            return location.MapError<AudiobookDto>();
        }

        var book = Build(location.Value);
        if (book is null)
        {
            return OperationResult<AudiobookDto>.NotFound(NoAudio);
        }

        m_logger.LogInformation(
            "{Actor:l} opened the audiobook {Path:l}", m_auditActor.Describe(), location.Value.BookPath);
        return OperationResult<AudiobookDto>.Success(book);
    }

    public async Task<OperationResult<CoverImage>> GetCoverAsync(
        Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath)
    {
        var location = await LocateAsync(userId, callerIsAdmin, basePathId, relativePath);
        if (location.HasError)
        {
            return location.MapError<CoverImage>();
        }

        return CoverOf(location.Value);
    }

    public async Task<OperationResult<ResolvedAudio>> ResolveTrackAsync(
        Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath)
    {
        var location = await LocateAsync(userId, callerIsAdmin, basePathId, relativePath);
        if (location.HasError)
        {
            return location.MapError<ResolvedAudio>();
        }

        return AudioAt(location.Value.BookPath);
    }

    public bool CanPlay(ResolvedShare share)
    {
        if (share.HasDownloadLimit)
        {
            return false;
        }

        return share.IsDirectory ? AudiobookScanner.LooksLikeBook(share.FullPath) : AudioFormats.IsAudio(share.FullPath);
    }

    public async Task<OperationResult<AudiobookDto>> GetSharedAsync(Guid shareId, Guid? callerId, bool callerIsAdmin)
    {
        var location = await LocateSharedAsync(shareId, callerId, callerIsAdmin);
        if (location.HasError)
        {
            return location.MapError<AudiobookDto>();
        }

        var book = Build(location.Value);
        if (book is null)
        {
            return OperationResult<AudiobookDto>.NotFound(NoAudio);
        }

        m_logger.LogInformation("{Actor:l} opened link {ShareId} as an audiobook", m_auditActor.Describe(), shareId);
        return OperationResult<AudiobookDto>.Success(book);
    }

    public async Task<OperationResult<CoverImage>> GetSharedCoverAsync(Guid shareId, Guid? callerId, bool callerIsAdmin)
    {
        var location = await LocateSharedAsync(shareId, callerId, callerIsAdmin);
        if (location.HasError)
        {
            return location.MapError<CoverImage>();
        }

        return CoverOf(location.Value);
    }

    public async Task<OperationResult<ResolvedAudio>> ResolveSharedTrackAsync(
        Guid shareId, Guid? callerId, bool callerIsAdmin, string relativePath)
    {
        var location = await LocateSharedAsync(shareId, callerId, callerIsAdmin);
        if (location.HasError)
        {
            return location.MapError<ResolvedAudio>();
        }

        if (!PathSandbox.TryResolveUnder(location.Value.ResolvedRoot, relativePath ?? string.Empty, out var fullPath))
        {
            return OperationResult<ResolvedAudio>.NotFound(NoAudio);
        }

        return AudioAt(fullPath);
    }

    private async Task<OperationResult<BookLocation>> LocateAsync(
        Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath)
    {
        var basePath = await m_basePathRepository.GetForUserAsync(basePathId, userId, callerIsAdmin);
        if (basePath is null)
        {
            return NotGranted.BasePath<BookLocation>(m_logger, m_auditActor, userId, basePathId);
        }

        var relative = relativePath ?? string.Empty;
        var root = PathSandbox.ResolveRoot(basePath.Path);

        if (root is null || !PathSandbox.TryResolveUnder(root, relative, out var fullPath))
        {
            m_logger.LogWarning(
                "User {UserId} asked for audio outside base path {BasePathId} with \"{RelativePath}\"",
                userId, basePathId, relative);
            return OperationResult<BookLocation>.NotFound(NoAudio);
        }

        var name = relative.Length == 0 ? basePath.Name : Path.GetFileName(fullPath);
        return OperationResult<BookLocation>.Success(new BookLocation(root, fullPath, name));
    }

    /// <summary>
    /// The link's target is the root here, not the base path: a track path is relative to the
    /// shared folder, and nothing above it is reachable through the link. A capped link answers
    /// like a dead one, because to this route it is one.
    /// </summary>
    private async Task<OperationResult<BookLocation>> LocateSharedAsync(Guid shareId, Guid? callerId, bool callerIsAdmin)
    {
        var resolved = await m_shareService.ResolvePublicAsync(shareId, callerId, callerIsAdmin);
        if (resolved.HasError)
        {
            return resolved.MapError<BookLocation>();
        }

        var share = resolved.Value;
        if (share.HasDownloadLimit)
        {
            return OperationResult<BookLocation>.NotFound(PublicFailure);
        }

        var root = PathSandbox.ResolveRoot(share.FullPath);
        if (root is null)
        {
            return OperationResult<BookLocation>.NotFound(PublicFailure);
        }

        return OperationResult<BookLocation>.Success(new BookLocation(root, root, share.Name));
    }

    private static OperationResult<ResolvedAudio> AudioAt(string fullPath)
    {
        var mimeType = AudioFormats.MimeTypeOf(fullPath);
        if (mimeType is null || !File.Exists(fullPath))
        {
            return OperationResult<ResolvedAudio>.NotFound(NoAudio);
        }

        return OperationResult<ResolvedAudio>.Success(new ResolvedAudio(fullPath, mimeType));
    }

    /// <summary>Null when there is nothing to play.</summary>
    private static AudiobookDto? Build(BookLocation location)
    {
        var trackPaths = AudiobookScanner.FindTracks(location.ResolvedRoot, location.BookPath);

        var tracks = trackPaths
            .Select(path => (Path: path, Facts: AudioFileReader.Read(path)))
            .Where(track => track.Facts is not null)
            .Select(track => (track.Path, Facts: track.Facts!))
            .ToList();

        if (tracks.Count == 0)
        {
            return null;
        }

        var first = tracks[0].Facts;
        var title = FirstNonEmpty(first.Album, BookName(location));

        var bookTracks = tracks.Select(track => new BookTrack(Path.GetFileName(track.Path), track.Facts)).ToList();
        var chapters = ChapterList.Build(bookTracks, AudiobookScanner.ReadCueSheets(location.BookPath), title);

        return new AudiobookDto
        {
            Title = title,
            Author = first.Artist,
            HasCover = AudiobookScanner.FindCoverFile(location.ResolvedRoot, location.BookPath) is not null
                || first.HasEmbeddedCover,
            DurationMs = tracks.Sum(track => track.Facts.DurationMs),
            Tracks = tracks.Select(track => new AudiobookTrackDto
            {
                Path = PathSandbox.ToRelativeUnder(location.ResolvedRoot, track.Path),
                Name = Path.GetFileName(track.Path),
                DurationMs = track.Facts.DurationMs,
                MimeType = AudioFormats.MimeTypeOf(track.Path)!
            }).ToList(),
            Chapters = chapters.Select(chapter => new AudiobookChapterDto
            {
                Title = chapter.Title,
                TrackIndex = chapter.TrackIndex,
                StartMs = chapter.StartMs
            }).ToList()
        };
    }

    /// <summary>
    /// A folder image wins over a picture embedded in the files, and only the first file is looked
    /// inside: reading every file of a long book for a picture none of them has is not worth it.
    /// </summary>
    private static OperationResult<CoverImage> CoverOf(BookLocation location)
    {
        var coverFile = AudiobookScanner.FindCoverFile(location.ResolvedRoot, location.BookPath);
        if (coverFile is not null)
        {
            var image = ReadImageSafely(coverFile);
            if (image is not null)
            {
                return OperationResult<CoverImage>.Success(image);
            }
        }

        var firstTrack = AudiobookScanner.FindTracks(location.ResolvedRoot, location.BookPath).FirstOrDefault();
        var embedded = firstTrack is null ? null : AudioFileReader.ReadEmbeddedCover(firstTrack);

        return embedded is null
            ? OperationResult<CoverImage>.NotFound(NoCover)
            : OperationResult<CoverImage>.Success(embedded);
    }

    private static CoverImage? ReadImageSafely(string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaxCoverBytes)
            {
                return null;
            }

            return new CoverImage(File.ReadAllBytes(path), AudioFormats.ImageMimeTypeOf(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A book of one file is named after the file, without its extension.
    private static string BookName(BookLocation location) =>
        File.Exists(location.BookPath) ? Path.GetFileNameWithoutExtension(location.Name) : location.Name;

    private static string FirstNonEmpty(string first, string fallback) =>
        string.IsNullOrWhiteSpace(first) ? fallback : first;

    private const long MaxCoverBytes = 20 * 1024 * 1024;
    private const string NoAudio = "No audio here";
    private const string NoCover = "No cover";

    // The share routes' one answer for every failure; see IShareService.ResolvePublicAsync.
    private const string PublicFailure = "Share not found";
}
