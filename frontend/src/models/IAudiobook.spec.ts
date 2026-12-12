import { describe, expect, it } from 'vitest';
import {
  IAudiobook,
  chapterIndexAt,
  chapterSpan,
  elapsedSeconds,
  formatClock,
} from '@models/IAudiobook';

// Two files: the first holds two chapters, the second is one chapter on its own.
const book: IAudiobook = {
  title: 'Alice',
  author: 'Lewis Carroll',
  hasCover: false,
  durationMs: 300_000,
  tracks: [
    { path: 'a.m4b', name: 'a.m4b', durationMs: 200_000, mimeType: 'audio/mp4' },
    { path: 'b.mp3', name: 'b.mp3', durationMs: 100_000, mimeType: 'audio/mpeg' },
  ],
  chapters: [
    { title: 'One', trackIndex: 0, startMs: 0 },
    { title: 'Two', trackIndex: 0, startMs: 120_000 },
    { title: 'Three', trackIndex: 1, startMs: 0 },
  ],
};

describe('chapterIndexAt', () => {
  it('is the last chapter that starts at or before the position', () => {
    expect(chapterIndexAt(book, { trackIndex: 0, seconds: 0 })).toBe(0);
    expect(chapterIndexAt(book, { trackIndex: 0, seconds: 119.9 })).toBe(0);
    expect(chapterIndexAt(book, { trackIndex: 0, seconds: 120 })).toBe(1);
    expect(chapterIndexAt(book, { trackIndex: 1, seconds: 5 })).toBe(2);
  });
});

describe('chapterSpan', () => {
  it('ends where the next chapter in the same file starts', () => {
    expect(chapterSpan(book, 0, 200)).toEqual({ start: 0, end: 120 });
  });

  it('ends with the file when the next chapter is in another one', () => {
    expect(chapterSpan(book, 1, 201.5)).toEqual({ start: 120, end: 201.5 });
  });

  it('never ends before it starts, while the length is still unknown', () => {
    expect(chapterSpan(book, 1, 0)).toEqual({ start: 120, end: 120 });
  });
});

describe('elapsedSeconds', () => {
  it('counts the files before the current one', () => {
    expect(elapsedSeconds(book, { trackIndex: 1, seconds: 30 })).toBe(230);
  });
});

describe('formatClock', () => {
  it('drops the hours under an hour', () => {
    expect(formatClock(65)).toBe('1:05');
  });

  it('pads minutes once there are hours', () => {
    expect(formatClock(3 * 3600 + 5 * 60 + 9.8)).toBe('3:05:09');
  });

  it('shows nothing negative', () => {
    expect(formatClock(-4)).toBe('0:00');
  });
});
