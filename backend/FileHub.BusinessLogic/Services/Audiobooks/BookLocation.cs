namespace FileHub.BusinessLogic.Services.Audiobooks;

/// <summary>
/// Where a book is: the sandbox root every track path is relative to, the book's own path under it,
/// and the name to fall back on for its title.
/// </summary>
internal sealed record BookLocation(string ResolvedRoot, string BookPath, string Name);
