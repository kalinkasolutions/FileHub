namespace FileHub.BusinessLogic.Audio;

/// <summary>One file of a book, with what its tags say.</summary>
public sealed record BookTrack(string FileName, AudioFileFacts Facts);
