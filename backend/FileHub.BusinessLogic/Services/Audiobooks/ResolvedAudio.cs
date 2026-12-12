namespace FileHub.BusinessLogic.Services.Audiobooks;

/// <summary>An audio file the sandbox accepted, for the endpoint to stream. Never serialized.</summary>
public sealed record ResolvedAudio(string FullPath, string MimeType);
