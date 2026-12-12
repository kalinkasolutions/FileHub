import { IBookPosition } from '@models/IAudiobook';

/**
 * Where each book was left, kept in this browser only. Storage can be missing or refuse a write
 * (a private window, a full quota), and a player that cannot remember still has to play, so every
 * access is allowed to fail.
 */
const progressPrefix = 'filehub.listening.';
const speedKey = 'filehub.listening-speed';

export interface ISavedProgress extends IBookPosition {
  savedAt: string;
}

export function loadProgress(
  bookKey: string,
  storage: Storage | null = browserStorage(),
): ISavedProgress | null {
  const raw = read(storage, progressPrefix + bookKey);
  if (!raw) {
    return null;
  }

  try {
    const parsed = JSON.parse(raw) as Partial<ISavedProgress>;
    if (!isWholeNumber(parsed.trackIndex) || !isNonNegative(parsed.seconds)) {
      return null;
    }

    return {
      trackIndex: parsed.trackIndex,
      seconds: parsed.seconds,
      savedAt: parsed.savedAt ?? '',
    };
  } catch {
    return null;
  }
}

export function saveProgress(
  bookKey: string,
  position: IBookPosition,
  storage: Storage | null = browserStorage(),
): void {
  const saved: ISavedProgress = { ...position, savedAt: new Date().toISOString() };
  write(storage, progressPrefix + bookKey, JSON.stringify(saved));
}

/** A finished book starts again from the top next time. */
export function forgetProgress(bookKey: string, storage: Storage | null = browserStorage()): void {
  try {
    storage?.removeItem(progressPrefix + bookKey);
  } catch {
    // Nothing to do: the next save overwrites it anyway.
  }
}

/** The speed is one setting for every book, the way a podcast app keeps it. */
export function loadSpeed(storage: Storage | null = browserStorage()): number {
  const speed = Number(read(storage, speedKey));
  return speed >= 0.5 && speed <= 3 ? speed : 1;
}

export function saveSpeed(speed: number, storage: Storage | null = browserStorage()): void {
  write(storage, speedKey, String(speed));
}

function browserStorage(): Storage | null {
  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

function read(storage: Storage | null, key: string): string | null {
  try {
    return storage?.getItem(key) ?? null;
  } catch {
    return null;
  }
}

function write(storage: Storage | null, key: string, value: string): void {
  try {
    storage?.setItem(key, value);
  } catch {
    // A full or blocked storage costs the bookmark, not the listening.
  }
}

function isWholeNumber(value: unknown): value is number {
  return typeof value === 'number' && Number.isInteger(value) && value >= 0;
}

function isNonNegative(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value) && value >= 0;
}
