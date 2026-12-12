namespace FileHub.BusinessLogic.Services.Audiobooks;

/// <summary>
/// Where a book is: the sandbox root every track path is relative to, the book's own path under it,
/// and the name to fall back on for its title. <paramref name="IsSharedFile"/> is a link to one
/// file, whose only track is the link itself and is asked for by the empty path.
/// </summary>
internal sealed record BookLocation(string ResolvedRoot, string BookPath, string Name, bool IsSharedFile = false);
