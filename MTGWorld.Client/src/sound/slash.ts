import { readChord } from './score.ts'

// A blow sounds a note, and always one that suits: it is taken from the chord the music is on. One blow after another
// goes up through the chord and down again, so that whoever strikes in time has a tune of their own over the music.

/** From which note up to which it may be, as MIDI numbers: in among the tunes, and well below what is shrill. */
const LOW = 62, HIGH = 81
/** After so many seconds without a blow it begins at the bottom again. */
const REST = 2.5

/** The notes of a chord that are in reach, from the lowest up. */
export function tonesOf(chord: string): number[] {
  const { root, over } = readChord(chord), tones: number[] = []
  for (let p = LOW; p <= HIGH; p++) if (over.includes((p - root + 120) % 12)) tones.push(p)
  return tones
}

export class Arpeggio {
  private step = 0
  private last = -Infinity

  /** The next note, over a chord, at a moment in seconds; and after it the two of the chord that lie next above. */
  next(chord: string, t: number): [note: number, ...over: number[]] {
    if (t - this.last > REST) this.step = 0
    this.last = t
    const all = tonesOf(chord), tones = all.slice(0, 5), round = tones.length * 2 - 2, i = this.step++ % round
    const n = i < tones.length ? i : round - i, up = (k: number) => all[k] ?? all[k - readChord(chord).over.length] + 12
    return [tones[n], up(n + 1), up(n + 2)]
  }
}
