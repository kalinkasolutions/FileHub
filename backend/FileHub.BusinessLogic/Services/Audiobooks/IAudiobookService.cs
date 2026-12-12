using Dtos.Audiobooks;
using FileHub.BusinessLogic.Audio;
using FileHub.BusinessLogic.Services.Shares;
using Shared;

namespace FileHub.BusinessLogic.Services.Audiobooks;

/// <summary>
/// The player's server half: a book's tracks and chapters, its cover, and the one track being
/// streamed. Signed in, a book is reached the way a listing is — through the caller's access to
/// the base path. Through a link, it is reached the way a download is, and only on a link with no
/// download limit.
/// </summary>
public interface IAudiobookService
{
    Task<OperationResult<AudiobookDto>> GetAsync(Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath);

    Task<OperationResult<CoverImage>> GetCoverAsync(Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath);

    /// <summary>An audio file under the base path. Anything that is not audio is not found: this
    /// route streams without the download route's audit line, so it must not serve other files.</summary>
    Task<OperationResult<ResolvedAudio>> ResolveTrackAsync(Guid userId, bool callerIsAdmin, Guid basePathId, string relativePath);

    /// <summary>Whether the share page should offer the player for this link.</summary>
    bool CanPlay(ResolvedShare share);

    Task<OperationResult<AudiobookDto>> GetSharedAsync(Guid shareId, Guid? callerId, bool callerIsAdmin);

    Task<OperationResult<CoverImage>> GetSharedCoverAsync(Guid shareId, Guid? callerId, bool callerIsAdmin);

    /// <summary>An audio file inside the shared folder, by its path relative to that folder.</summary>
    Task<OperationResult<ResolvedAudio>> ResolveSharedTrackAsync(
        Guid shareId, Guid? callerId, bool callerIsAdmin, string relativePath);
}
