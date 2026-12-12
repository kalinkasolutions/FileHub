namespace FileHub.BusinessLogic.Audio;

/// <summary>A book's cover, read into memory: a folder image or the picture embedded in a file.</summary>
public sealed record CoverImage(byte[] Data, string MimeType);
