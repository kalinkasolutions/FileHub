namespace FileHub.BusinessLogic.Audio;

/// <summary>What the tags and headers of one audio file say. Empty strings where a tag is missing.</summary>
public sealed record AudioFileFacts(
    long DurationMs,
    string Title,
    string Artist,
    string Album,
    bool HasEmbeddedCover,
    List<AudioChapter> Chapters);
