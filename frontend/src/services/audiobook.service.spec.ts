import { describe, expect, it } from 'vitest';
import { IAudiobookTrack } from '@models/IAudiobook';
import { libraryBook, sharedBook } from '@services/audiobook.service';

const track: IAudiobookTrack = {
  path: 'Heat + DLC/CD1/01 #1.mp3',
  name: '01 #1.mp3',
  durationMs: 1000,
  mimeType: 'audio/mpeg',
};

describe('libraryBook', () => {
  const source = libraryBook('b1', 'Heat + DLC');

  it('encodes a plus, which ASP.NET would otherwise read as a space', () => {
    expect(source.bookUrl).toBe('/api/audiobooks/b1?path=Heat%20%2B%20DLC');
    expect(source.coverUrl).toBe('/api/audiobooks/b1/cover?path=Heat%20%2B%20DLC');
  });

  it('streams past the service worker', () => {
    expect(source.streamUrl(track)).toBe(
      '/api/audiobooks/b1/stream?path=Heat%20%2B%20DLC%2FCD1%2F01%20%231.mp3&ngsw-bypass',
    );
  });

  it('keeps progress per base path and folder', () => {
    expect(source.key).toBe('library:b1:Heat + DLC');
  });
});

describe('sharedBook', () => {
  it('reads everything through the link', () => {
    const source = sharedBook('s1');

    expect(source.bookUrl).toBe('/public-api/share/s1/audiobook');
    expect(source.coverUrl).toBe('/public-api/share/s1/audiobook/cover');
    expect(source.streamUrl({ ...track, path: '' })).toBe(
      '/public-api/share/s1/audio?path=&ngsw-bypass',
    );
    expect(source.key).toBe('share:s1');
  });
});
