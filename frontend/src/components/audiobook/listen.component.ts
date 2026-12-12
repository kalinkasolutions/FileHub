import { Component, computed, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { libraryBook } from '@services/audiobook.service';
import { AudiobookPlayerComponent } from './audiobook-player.component';

/**
 * `/listen?basePathId=…&path=…`: the player for a folder of the caller's own disks. A screen of its
 * own rather than an overlay on the listing, so the browser's back button is how you leave it.
 */
@Component({
  standalone: true,
  selector: 'app-listen',
  templateUrl: './listen.component.html',
  styleUrl: './listen.component.scss',
  imports: [AudiobookPlayerComponent],
})
export class ListenComponent {
  private readonly route = inject(ActivatedRoute);

  public readonly source = computed(() => {
    const params = this.route.snapshot.queryParamMap;
    return libraryBook(params.get('basePathId') ?? '', params.get('path') ?? '');
  });
}
