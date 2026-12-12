/** One file of a book (`AudiobookTrackDto`). `path` is what the stream route takes back. */
export interface IAudiobookTrack {
  path: string;
  name: string;
  durationMs: number;
  mimeType: string;
}

/** A chapter starts at `startMs` inside the track at `trackIndex`. A track's first chapter starts at 0. */
export interface IAudiobookChapter {
  title: string;
  trackIndex: number;
  startMs: number;
}

/** Shape of `GET /api/audiobooks/{basePathId}` and `GET /public-api/share/{id}/audiobook`. */
export interface IAudiobook {
  title: string;
  author: string;
  hasCover: boolean;
  durationMs: number;
  tracks: IAudiobookTrack[];
  /** Never empty: a file with no chapters of its own is one. */
  chapters: IAudiobookChapter[];
}

/** A place in a book: which track, and how far into it. */
export interface IBookPosition {
  trackIndex: number;
  seconds: number;
}

/** The chapter playing at `position`: the last one that starts at or before it. */
export function chapterIndexAt(book: IAudiobook, position: IBookPosition): number {
  let found = 0;

  book.chapters.forEach((chapter, index) => {
    const startsBefore =
      chapter.trackIndex < position.trackIndex ||
      (chapter.trackIndex === position.trackIndex && chapter.startMs / 1000 <= position.seconds);

    if (startsBefore) {
      found = index;
    }
  });

  return found;
}

/**
 * Where a chapter starts and ends inside its track, in seconds. A chapter ends where the next one
 * in the same track starts, or with the track; `trackSeconds` is the browser's own length for it,
 * which is more exact than the tags'.
 */
export function chapterSpan(
  book: IAudiobook,
  chapterIndex: number,
  trackSeconds: number,
): { start: number; end: number } {
  const chapter = book.chapters[chapterIndex];
  const next = book.chapters[chapterIndex + 1];
  const start = chapter.startMs / 1000;
  const end = next && next.trackIndex === chapter.trackIndex ? next.startMs / 1000 : trackSeconds;

  return { start, end: Math.max(start, end) };
}

/** How far into the whole book `position` is, in seconds. */
export function elapsedSeconds(book: IAudiobook, position: IBookPosition): number {
  const before = book.tracks
    .slice(0, position.trackIndex)
    .reduce((sum, track) => sum + track.durationMs / 1000, 0);

  return before + position.seconds;
}

/** `m:ss` under an hour, `h:mm:ss` from there on. */
export function formatClock(totalSeconds: number): string {
  const whole = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(whole / 3600);
  const minutes = Math.floor((whole % 3600) / 60);
  const seconds = String(whole % 60).padStart(2, '0');

  if (hours === 0) {
    return `${minutes}:${seconds}`;
  }

  return `${hours}:${String(minutes).padStart(2, '0')}:${seconds}`;
}
