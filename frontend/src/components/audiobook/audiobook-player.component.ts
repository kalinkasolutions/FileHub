import {
  Component,
  ElementRef,
  HostListener,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChildren,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import {
  IAudiobook,
  IBookPosition,
  chapterIndexAt,
  chapterSpan,
  elapsedSeconds,
  formatClock,
} from '@models/IAudiobook';
import { AudiobookService, IAudiobookSource } from '@services/audiobook.service';
import {
  forgetProgress,
  loadProgress,
  loadSpeed,
  saveProgress,
  saveSpeed,
} from '@services/listening-progress';

type SleepTimer =
  | { kind: 'off' }
  | { kind: 'minutes'; minutes: number; endsAt: Date }
  | { kind: 'chapter'; chapterIndex: number };

const skipSeconds = 30;
const saveEverySeconds = 5;
// "Previous chapter" a few seconds in restarts this one, the way every player's back button does.
const restartThresholdSeconds = 3;
// Enough for the request and a first buffer, even on a phone.
const preloadNextWithinSeconds = 30;

/**
 * Plays one book: the file browser's `/listen` screen and the share page both embed it. It plays
 * the book's files one after the other through two `<audio>` elements: near the end of a file the
 * idle one loads the next, and the two swap when the file ends, so there is no pause between files.
 * Where the listener is goes to localStorage under the source's key, so a book reopens there.
 */
@Component({
  standalone: true,
  selector: 'app-audiobook-player',
  templateUrl: './audiobook-player.component.html',
  styleUrl: './audiobook-player.component.scss',
  imports: [FormsModule, MatIconModule],
})
export class AudiobookPlayerComponent implements OnInit, OnDestroy {
  public readonly source = input.required<IAudiobookSource>();

  private readonly service = inject(AudiobookService);
  private readonly audioRefs = viewChildren<ElementRef<HTMLAudioElement>>('audio');

  public readonly book = signal<IAudiobook | null>(null);
  public readonly failed = signal(false);
  public readonly trackIndex = signal(0);
  public readonly seconds = signal(0);
  public readonly trackSeconds = signal(0);
  public readonly playing = signal(false);
  public readonly speed = signal(loadSpeed());
  public readonly sleep = signal<SleepTimer>({ kind: 'off' });
  public readonly unplayable = signal<string | null>(null);
  /** The slider's value while a finger is on it, so playback does not pull it back mid-drag. */
  public readonly dragging = signal<number | null>(null);

  public readonly audioSlots = [0, 1];
  public readonly speeds = [0.8, 1, 1.1, 1.25, 1.5, 1.75, 2];
  public readonly sleepMinutes = [5, 15, 30, 45, 60, 90];

  private pendingSeek: number | null = null;
  private playWhenLoaded = false;
  private lastSavedAt = 0;
  private sleepTimeout: ReturnType<typeof setTimeout> | null = null;
  // Set once the last file ends, so leaving the screen does not save the end back over the forgetting.
  private finished = false;
  private activeSlot = 0;
  /** The track the idle element holds, ready to take over when the playing one ends. */
  private preloadedTrack: number | null = null;

  public readonly position = computed<IBookPosition>(() => ({
    trackIndex: this.trackIndex(),
    seconds: this.seconds(),
  }));

  public readonly chapterIndex = computed(() => {
    const book = this.book();
    return book ? chapterIndexAt(book, this.position()) : 0;
  });

  public readonly chapter = computed(() => this.book()?.chapters[this.chapterIndex()] ?? null);

  public readonly span = computed(() => {
    const book = this.book();
    if (!book) {
      return { start: 0, end: 0 };
    }

    // The tags' length until the browser has read the file's own.
    const tagged = (book.tracks[this.trackIndex()]?.durationMs ?? 0) / 1000;
    return chapterSpan(book, this.chapterIndex(), this.trackSeconds() || tagged);
  });

  public readonly chapterLength = computed(() => this.span().end - this.span().start);

  public readonly chapterElapsed = computed(() =>
    Math.min(this.chapterLength(), Math.max(0, this.seconds() - this.span().start)),
  );

  public readonly sliderValue = computed(() => this.dragging() ?? this.chapterElapsed());

  public readonly elapsedTotal = computed(() => {
    const book = this.book();
    return book ? elapsedSeconds(book, this.position()) : 0;
  });

  public readonly sleepChoice = computed(() => {
    const sleep = this.sleep();
    return sleep.kind === 'minutes' ? String(sleep.minutes) : sleep.kind;
  });

  public readonly clock = formatClock;

  public constructor() {
    effect(() => this.describeToLockScreen());
  }

  public ngOnInit(): void {
    this.registerLockScreenControls();

    this.service.get(this.source()).subscribe({
      next: (book) => {
        this.book.set(book);
        this.restore(book);
      },
      error: () => this.failed.set(true),
    });
  }

  public ngOnDestroy(): void {
    this.save();
    this.clearSleepTimeout();
    this.audioRefs().forEach((ref) => this.release(ref.nativeElement));
    this.releaseLockScreen();
  }

  @HostListener('window:pagehide')
  public onPageHide(): void {
    this.save();
  }

  public toggle(): void {
    const audio = this.audio();

    if (audio.paused) {
      this.play();
      return;
    }

    audio.pause();
  }

  /** Back or forward by `delta` seconds, across a file boundary when it runs off either end. */
  public skip(delta: number): void {
    const book = this.book();
    if (!book) {
      return;
    }

    const index = this.trackIndex();
    const target = this.seconds() + delta;
    const length = this.trackSeconds() || book.tracks[index].durationMs / 1000;

    if (target < 0 && index > 0) {
      const previousLength = book.tracks[index - 1].durationMs / 1000;
      this.seekTo(index - 1, Math.max(0, previousLength + target), !this.audio().paused);
      return;
    }

    if (target > length && index < book.tracks.length - 1) {
      this.seekTo(index + 1, target - length, !this.audio().paused);
      return;
    }

    this.seekTo(index, Math.min(Math.max(0, target), length), !this.audio().paused);
  }

  public previousChapter(): void {
    const index = this.chapterIndex();
    const intoChapter = this.seconds() - this.span().start;

    if (intoChapter > restartThresholdSeconds || index === 0) {
      this.goToChapter(index);
      return;
    }

    this.goToChapter(index - 1);
  }

  public nextChapter(): void {
    const book = this.book();
    const index = this.chapterIndex();

    if (book && index < book.chapters.length - 1) {
      this.goToChapter(index + 1);
    }
  }

  public goToChapter(index: number): void {
    const chapter = this.book()?.chapters[index];
    if (!chapter) {
      return;
    }

    this.seekTo(chapter.trackIndex, chapter.startMs / 1000, true);
  }

  public onSliderInput(value: string): void {
    this.dragging.set(Number(value));
  }

  public onSliderChange(value: string): void {
    this.dragging.set(null);
    this.seekTo(this.trackIndex(), this.span().start + Number(value), !this.audio().paused);
  }

  public setSpeed(value: string | number): void {
    const speed = Number(value);
    this.speed.set(speed);
    for (const ref of this.audioRefs()) {
      ref.nativeElement.playbackRate = speed;
      ref.nativeElement.defaultPlaybackRate = speed;
    }
    saveSpeed(speed);
  }

  public setSleep(choice: string): void {
    this.clearSleepTimeout();

    if (choice === 'off') {
      this.sleep.set({ kind: 'off' });
      return;
    }

    if (choice === 'chapter') {
      this.sleep.set({ kind: 'chapter', chapterIndex: this.chapterIndex() });
      return;
    }

    const minutes = Number(choice);
    this.sleep.set({ kind: 'minutes', minutes, endsAt: new Date(Date.now() + minutes * 60_000) });
    this.sleepTimeout = setTimeout(() => this.fallAsleep(), minutes * 60_000);
  }

  public sleepHint(): string {
    const sleep = this.sleep();

    if (sleep.kind === 'minutes') {
      return `Stops at ${sleep.endsAt.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}`;
    }

    if (sleep.kind === 'chapter') {
      return 'Stops at the end of this chapter';
    }

    return '';
  }

  /** Where a chapter starts in the whole book, for the chapter list. */
  public chapterStart(index: number): number {
    const book = this.book();
    const chapter = book?.chapters[index];

    return book && chapter
      ? elapsedSeconds(book, { trackIndex: chapter.trackIndex, seconds: chapter.startMs / 1000 })
      : 0;
  }

  public onLoadedMetadata(element: HTMLAudioElement): void {
    const audio = this.audio();
    if (element !== audio) {
      return;
    }

    // A new source resets the rate, so it is set again on every file.
    audio.playbackRate = this.speed();
    audio.defaultPlaybackRate = this.speed();
    this.trackSeconds.set(Number.isFinite(audio.duration) ? audio.duration : 0);

    if (this.pendingSeek !== null) {
      audio.currentTime = this.pendingSeek;
      this.pendingSeek = null;
    }

    if (this.playWhenLoaded) {
      this.playWhenLoaded = false;
      this.play();
    }
  }

  public onTimeUpdate(element: HTMLAudioElement): void {
    const audio = this.audio();
    if (element !== audio || this.pendingSeek !== null) {
      return;
    }

    this.seconds.set(audio.currentTime);
    this.updateLockScreenPosition();
    this.stopAtChapterEnd();
    this.preloadNextNearTheEnd();

    if (Date.now() - this.lastSavedAt > saveEverySeconds * 1000) {
      this.save();
    }
  }

  public onPlay(element: HTMLAudioElement): void {
    if (element === this.audio()) {
      this.playing.set(true);
    }
  }

  public onPause(element: HTMLAudioElement): void {
    if (element !== this.audio()) {
      return;
    }

    this.playing.set(false);
    this.save();
  }

  public onEnded(element: HTMLAudioElement): void {
    const book = this.book();
    if (!book || element !== this.audio()) {
      return;
    }

    const next = this.trackIndex() + 1;

    if (next < book.tracks.length) {
      // A chapter timer ends with its file when the file is one chapter.
      const sleepsHere = this.sleep().kind === 'chapter';
      if (sleepsHere) {
        this.sleep.set({ kind: 'off' });
      }

      this.advanceTo(next, !sleepsHere);
      return;
    }

    this.playing.set(false);
    this.sleep.set({ kind: 'off' });
    this.finished = true;
    forgetProgress(this.source().key);
  }

  public onError(element: HTMLAudioElement): void {
    const audio = this.audio();
    const track = this.book()?.tracks[this.trackIndex()];
    // The idle element's failure surfaces when it takes over, which then loads the file afresh.
    if (!track || element !== audio || !audio.getAttribute('src')) {
      return;
    }

    const cannotDecode =
      audio.canPlayType(track.mimeType) === '' || audio.error?.code === MediaError.MEDIA_ERR_DECODE;

    this.playing.set(false);
    // A refused or dropped request (a revoked link, the rate limit) is not a codec problem.
    this.unplayable.set(
      cannotDecode ? `This browser cannot play ${track.name}.` : `Could not load ${track.name}.`,
    );
  }

  private restore(book: IAudiobook): void {
    const saved = loadProgress(this.source().key);
    const fits = saved !== null && saved.trackIndex < book.tracks.length;

    this.load(fits ? saved.trackIndex : 0, fits ? saved.seconds : 0, false);
  }

  private seekTo(trackIndex: number, seconds: number, play: boolean): void {
    const audio = this.audio();
    this.finished = false;
    this.moveChapterTimer({ trackIndex, seconds });

    if (trackIndex !== this.trackIndex() || audio.readyState === HTMLMediaElement.HAVE_NOTHING) {
      this.load(trackIndex, seconds, play);
      return;
    }

    audio.currentTime = seconds;
    this.seconds.set(seconds);
    this.save();

    if (play) {
      this.play();
    }
  }

  private load(trackIndex: number, seconds: number, play: boolean): void {
    const book = this.book();
    if (!book) {
      return;
    }

    const audio = this.audio();
    this.dropPreloaded();
    this.trackIndex.set(trackIndex);
    this.seconds.set(seconds);
    this.trackSeconds.set(0);
    this.unplayable.set(null);
    this.pendingSeek = seconds;
    this.playWhenLoaded = play;

    audio.src = this.source().streamUrl(book.tracks[trackIndex]);
    audio.load();
  }

  /** The next file, from the idle element when it already holds it — the case with no pause. */
  private advanceTo(trackIndex: number, play: boolean): void {
    const next = this.idle();
    if (this.preloadedTrack !== trackIndex || next.error) {
      this.load(trackIndex, 0, play);
      return;
    }

    const ended = this.audio();
    this.activeSlot = 1 - this.activeSlot;
    this.preloadedTrack = null;
    this.release(ended);

    const ready = next.readyState >= HTMLMediaElement.HAVE_METADATA;
    next.playbackRate = this.speed();
    next.defaultPlaybackRate = this.speed();
    this.trackIndex.set(trackIndex);
    this.seconds.set(0);
    this.trackSeconds.set(ready && Number.isFinite(next.duration) ? next.duration : 0);
    this.unplayable.set(null);
    // Still loading: onLoadedMetadata, now listening to it, finishes the job.
    this.pendingSeek = ready ? null : 0;
    this.playWhenLoaded = !ready && play;

    if (ready && play) {
      this.play();
    }
  }

  private preloadNextNearTheEnd(): void {
    const book = this.book();
    const audio = this.audio();
    const next = this.trackIndex() + 1;

    const due =
      book !== null &&
      next < book.tracks.length &&
      this.preloadedTrack !== next &&
      Number.isFinite(audio.duration) &&
      audio.duration - audio.currentTime <= preloadNextWithinSeconds;
    if (!due) {
      return;
    }

    const idle = this.idle();
    this.preloadedTrack = next;
    idle.preload = 'auto';
    idle.src = this.source().streamUrl(book.tracks[next]);
    idle.load();
  }

  private dropPreloaded(): void {
    if (this.preloadedTrack === null) {
      return;
    }

    this.preloadedTrack = null;
    this.release(this.idle());
  }

  private release(element: HTMLAudioElement): void {
    element.pause();
    element.removeAttribute('src');
    element.load();
  }

  private play(): void {
    this.finished = false;
    this.audio()
      .play()
      .then(() => this.playing.set(true))
      .catch(() => {
        // Refused (no user gesture yet) or the source failed, which `error` reports.
        this.playing.set(false);
      });
  }

  private save(): void {
    if (!this.book() || this.finished) {
      return;
    }

    this.lastSavedAt = Date.now();
    saveProgress(this.source().key, this.position());
  }

  private stopAtChapterEnd(): void {
    const sleep = this.sleep();

    if (sleep.kind === 'chapter' && this.chapterIndex() !== sleep.chapterIndex) {
      this.fallAsleep();
    }
  }

  /** A jump to another chapter takes the chapter timer along, rather than counting as reaching the end. */
  private moveChapterTimer(position: IBookPosition): void {
    const book = this.book();
    if (!book || this.sleep().kind !== 'chapter') {
      return;
    }

    this.sleep.set({ kind: 'chapter', chapterIndex: chapterIndexAt(book, position) });
  }

  private fallAsleep(): void {
    this.clearSleepTimeout();
    this.sleep.set({ kind: 'off' });
    this.audio().pause();
  }

  private clearSleepTimeout(): void {
    if (this.sleepTimeout !== null) {
      clearTimeout(this.sleepTimeout);
      this.sleepTimeout = null;
    }
  }

  private audio(): HTMLAudioElement {
    return this.audioRefs()[this.activeSlot].nativeElement;
  }

  private idle(): HTMLAudioElement {
    return this.audioRefs()[1 - this.activeSlot].nativeElement;
  }

  /** The lock screen, the notification shade and headphone buttons all read the Media Session. */
  private registerLockScreenControls(): void {
    if (!('mediaSession' in navigator)) {
      return;
    }

    const session = navigator.mediaSession;
    const handlers: [MediaSessionAction, MediaSessionActionHandler][] = [
      ['play', () => this.play()],
      ['pause', () => this.audio().pause()],
      ['seekbackward', () => this.skip(-skipSeconds)],
      ['seekforward', () => this.skip(skipSeconds)],
      ['previoustrack', () => this.previousChapter()],
      ['nexttrack', () => this.nextChapter()],
      [
        'seekto',
        (details) => this.seekTo(this.trackIndex(), details.seekTime ?? 0, !this.audio().paused),
      ],
    ];

    for (const [action, handler] of handlers) {
      try {
        session.setActionHandler(action, handler);
      } catch {
        // An action this browser does not know; the others still work.
      }
    }
  }

  private describeToLockScreen(): void {
    const book = this.book();
    const chapter = this.chapter();
    if (
      !book ||
      !chapter ||
      !('mediaSession' in navigator) ||
      typeof MediaMetadata === 'undefined'
    ) {
      return;
    }

    // Absolute: the lock screen fetches the artwork outside the page.
    const artwork = book.hasCover
      ? [{ src: new URL(this.source().coverUrl, location.href).href }]
      : [];
    navigator.mediaSession.metadata = new MediaMetadata({
      title: chapter.title,
      artist: book.author,
      album: book.title,
      artwork,
    });
  }

  private updateLockScreenPosition(): void {
    const audio = this.audio();
    if (!('mediaSession' in navigator) || !Number.isFinite(audio.duration)) {
      return;
    }

    try {
      navigator.mediaSession.setPositionState({
        duration: audio.duration,
        playbackRate: audio.playbackRate,
        position: Math.min(audio.currentTime, audio.duration),
      });
    } catch {
      // Rejected for a position the browser considers out of range; the next update corrects it.
    }
  }

  private releaseLockScreen(): void {
    if (!('mediaSession' in navigator)) {
      return;
    }

    navigator.mediaSession.metadata = null;
    for (const action of [
      'play',
      'pause',
      'seekbackward',
      'seekforward',
      'previoustrack',
      'nexttrack',
      'seekto',
    ] as const) {
      try {
        navigator.mediaSession.setActionHandler(action, null);
      } catch {
        // Not supported here, so nothing was registered.
      }
    }
  }
}
