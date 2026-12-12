import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { IAudiobook, IAudiobookTrack } from '@models/IAudiobook';

/**
 * Where one book comes from. The player does not care whether it was opened from the file browser
 * or from a link: it asks this for the book, the cover and each track, and keeps its progress
 * under `key`.
 */
export interface IAudiobookSource {
  key: string;
  bookUrl: string;
  coverUrl: string;
  streamUrl(track: IAudiobookTrack): string;
}

/** A folder or file the signed-in caller reaches under one of their base paths. */
export function libraryBook(basePathId: string, path: string): IAudiobookSource {
  const base = `/api/audiobooks/${encodeURIComponent(basePathId)}`;

  return {
    key: `library:${basePathId}:${path}`,
    bookUrl: `${base}?path=${encodeURIComponent(path)}`,
    coverUrl: `${base}/cover?path=${encodeURIComponent(path)}`,
    streamUrl: (track) => `${base}/stream?path=${encodeURIComponent(track.path)}&ngsw-bypass`,
  };
}

/** A link's target. Progress is per link, since a link is all a recipient knows the book by. */
export function sharedBook(shareId: string): IAudiobookSource {
  const base = `/public-api/share/${encodeURIComponent(shareId)}`;

  return {
    key: `share:${shareId}`,
    bookUrl: `${base}/audiobook`,
    coverUrl: `${base}/audiobook/cover`,
    streamUrl: (track) => `${base}/audio?path=${encodeURIComponent(track.path)}&ngsw-bypass`,
  };
}

/**
 * `encodeURIComponent` rather than Angular's default parameter codec, which leaves `+` alone for
 * ASP.NET to read as a space. The stream URLs carry `ngsw-bypass` for the reason downloads do: the
 * service worker would otherwise pipe every hour of audio through itself.
 */
@Injectable({ providedIn: 'root' })
export class AudiobookService {
  private readonly http = inject(HttpClient);

  public get(source: IAudiobookSource): Observable<IAudiobook> {
    return this.http.get<IAudiobook>(source.bookUrl);
  }
}
