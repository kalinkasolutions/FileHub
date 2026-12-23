import { HttpClient } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, Router } from '@angular/router';
import { ToastrService } from 'ngx-toastr';
import { firstValueFrom } from 'rxjs';
import { IMediaInfo, mediaMetaLine, sourceName } from '@models/IMediaInfo';
import { ngswBypass } from '@services/file.service';
import { IAudiobookSource, sharedBook } from '@services/audiobook.service';
import { AudiobookPlayerComponent } from '@components/audiobook/audiobook-player.component';
import { formatSize } from './formatsize';

/** Shape of `GET /public-api/share/{id}` — everything an anonymous caller is told about a link. */
export interface IPublicShare {
  id: string;
  name: string;
  /** Total bytes, read from the share row: the public routes never walk the tree. */
  size: number;
  isDir: boolean;
  /** What TMDb or IGDB said about the title the link sits in; null when nothing is known. */
  info: IMediaInfo | null;
  /** Audio, on a link with no download limit: the page offers the player. */
  isAudiobook: boolean;
}

/**
 * The share landing page — the only screen an anonymous visitor sees. It assumes no session: it
 * calls nothing but `public-api`, and the shell renders the header in its signed-out form for it,
 * so a visitor who happens to be signed in sees exactly what the stranger the link was sent to
 * does.
 *
 * A link that never existed, has expired or has been used up is not an error to report but a dead
 * end to explain, so both shapes the API answers with — a 404 and a redirect to `/404` — land on
 * the same screen.
 */
@Component({
  standalone: true,
  selector: 'public-share',
  templateUrl: './publicshare.component.html',
  styleUrl: './publicshare.component.scss',
  imports: [MatIconModule, AudiobookPlayerComponent],
})
export class PublicShareComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toastr = inject(ToastrService);

  public readonly share = signal<IPublicShare | null>(null);
  public readonly loading = signal(true);
  public readonly infoOpen = signal(false);
  public readonly listening = signal(false);
  public readonly playerSource = computed<IAudiobookSource | null>(() => {
    const share = this.share();
    return share ? sharedBook(share.id) : null;
  });

  public async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id') ?? '';

    try {
      this.share.set(await firstValueFrom(this.http.get<IPublicShare>(`/public-api/share/${id}`)));
    } catch {
      // No toast: a dead link is this page's subject, not an incident. `/404` is also where the
      // download route sends a browser, so the two dead ends look the same.
      void this.router.navigate(['/404']);
    } finally {
      this.loading.set(false);
    }
  }

  public readonly formatSize = formatSize;
  public readonly meta = mediaMetaLine;

  public source(info: IMediaInfo): string {
    return sourceName(info.source);
  }

  /** The anonymous poster route the link preview uses; the fetch time makes a refreshed one a new URL. */
  public posterUrl(shareId: string, info: IMediaInfo): string {
    return `/og/share/${shareId}/poster?v=${encodeURIComponent(info.fetchedAt)}`;
  }

  /** The file itself, for the browser: a directory's zip streams out of the API, not through the app. */
  public downloadUrl(): string {
    return `${this.directUrl()}${ngswBypass}`;
  }

  /** Copies the file's address rather than the page's, so it can be handed to curl or wget. */
  public async copyDownloadLink(event: Event): Promise<void> {
    event.preventDefault();

    try {
      await navigator.clipboard.writeText(this.directUrl());
      this.toastr.success('Download link copied');
    } catch {
      // Clipboard access is denied on any non-secure origin; the link itself is the fallback.
      this.toastr.error('Could not copy — right-click the link and copy its address instead');
    }
  }

  /** No query string: zsh treats an unquoted `?` as a wildcard and refuses to run the command. */
  private directUrl(): string {
    return `${location.origin}/public-api/share/${this.share()?.id}/download`;
  }
}
