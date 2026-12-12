import { describe, expect, it } from 'vitest';
import {
  forgetProgress,
  loadProgress,
  loadSpeed,
  saveProgress,
  saveSpeed,
} from '@services/listening-progress';

function memoryStorage(): Storage {
  const values = new Map<string, string>();

  return {
    get length() {
      return values.size;
    },
    clear: () => values.clear(),
    getItem: (key) => values.get(key) ?? null,
    key: (index) => [...values.keys()][index] ?? null,
    removeItem: (key) => void values.delete(key),
    setItem: (key, value) => void values.set(key, value),
  };
}

function brokenStorage(): Storage {
  const refuse = (): never => {
    throw new DOMException('denied', 'SecurityError');
  };

  return {
    length: 0,
    clear: refuse,
    getItem: refuse,
    key: refuse,
    removeItem: refuse,
    setItem: refuse,
  };
}

describe('listening progress', () => {
  it('reads back what was saved, per book', () => {
    const storage = memoryStorage();

    saveProgress('library:a:Alice', { trackIndex: 3, seconds: 61.5 }, storage);
    saveProgress('share:b', { trackIndex: 0, seconds: 5 }, storage);

    expect(loadProgress('library:a:Alice', storage)).toMatchObject({
      trackIndex: 3,
      seconds: 61.5,
    });
    expect(loadProgress('share:b', storage)).toMatchObject({ trackIndex: 0, seconds: 5 });
  });

  it('has nothing for a book never opened, or once forgotten', () => {
    const storage = memoryStorage();
    saveProgress('done', { trackIndex: 1, seconds: 2 }, storage);

    forgetProgress('done', storage);

    expect(loadProgress('never', storage)).toBeNull();
    expect(loadProgress('done', storage)).toBeNull();
  });

  it('ignores a stored value it cannot trust', () => {
    const storage = memoryStorage();
    storage.setItem('filehub.listening.garbled', '{not json');
    storage.setItem('filehub.listening.negative', '{"trackIndex":-1,"seconds":4}');
    storage.setItem('filehub.listening.fraction', '{"trackIndex":1.5,"seconds":4}');

    expect(loadProgress('garbled', storage)).toBeNull();
    expect(loadProgress('negative', storage)).toBeNull();
    expect(loadProgress('fraction', storage)).toBeNull();
  });

  it('keeps playing when storage refuses every access', () => {
    const storage = brokenStorage();

    expect(() => saveProgress('book', { trackIndex: 0, seconds: 1 }, storage)).not.toThrow();
    expect(() => forgetProgress('book', storage)).not.toThrow();
    expect(loadProgress('book', storage)).toBeNull();
    expect(loadSpeed(storage)).toBe(1);
  });

  it('remembers one speed for every book, within sane bounds', () => {
    const storage = memoryStorage();
    expect(loadSpeed(storage)).toBe(1);

    saveSpeed(1.5, storage);
    expect(loadSpeed(storage)).toBe(1.5);

    saveSpeed(40, storage);
    expect(loadSpeed(storage)).toBe(1);
  });
});
