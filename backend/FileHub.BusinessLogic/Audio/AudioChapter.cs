namespace FileHub.BusinessLogic.Audio;

/// <summary>A chapter marked inside one file, as an m4b or an mp3 with <c>CHAP</c> frames carries them.</summary>
public sealed record AudioChapter(string Title, long StartMs);
