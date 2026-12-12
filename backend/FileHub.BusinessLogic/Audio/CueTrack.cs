namespace FileHub.BusinessLogic.Audio;

/// <summary>One <c>TRACK</c> of a cue sheet: the file it is in, its title, and where in that file it starts.</summary>
public sealed record CueTrack(string FileName, string Title, long StartMs);
