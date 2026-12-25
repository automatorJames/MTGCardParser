import { type Part, pitchOf, readChord, type Track, type TrackName, TRACKS, type Version } from './score.ts'

// What is heard from the moment the player is made to sit down until the duel begins: a few bars that go round, in the minor
// of the land. Everybody has the same tune; the stronger they are, the more of a band there is to it and the faster it
// goes, from one plucked string on tiptoe to a bass that gallops. Whoever holds a pass, a keep or the end of a dungeon has
// a piece of their own, over a bass that goes down by half steps.

/** How strong they are, from 1 to 5, or 6 for one who holds a place. */
export type Grade = 1 | 2 | 3 | 4 | 5 | 6
export const GRADES: readonly Grade[] = [1, 2, 3, 4, 5, 6]

// Both are written in D minor, and moved.
/** Going round and round one another: a figure that keeps glancing at the note under the fifth; and a call from across the street. */
const CIRCLING: Record<string, Part> = {
  A: {
    bars: 8,
    chords: ['Dm', 'Dm', 'Gm', 'Dm', 'Bb', 'Gm6', 'A7', 'A7'],
    tune: `D5/.5 _/.5 A4/.5 G#4/.5 A4/.5 _/.5 D5/.5 F5/.5 | E5/.5 D5/.5 A4/.5 G#4/.5 A4 _ | G5/.5 _/.5 D5/.5 C#5/.5 D5/.5 _/.5 G5/.5 Bb5/.5 | A5/.5 F5/.5 D5/.5 C#5/.5 D5 _
      | Bb5/.5 _/.5 F5/.5 E5/.5 F5/.5 _/.5 D5/.5 F5/.5 | E5/.5 D#5/.5 E5/.5 G5/.5 D5 _ | C#5/.5 _/.5 E5/.5 D#5/.5 E5/.5 _/.5 G5/.5 Bb5/.5 | G5/.5 A5/.5 E5/.5 C#5/.5 E5 _`,
    second: `F4/2 A4/2 | F4/2 D4/2 | D4/2 G4/2 | F4/2 A4/2 | F4/2 D4/2 | E4/2 G4/2 | E4/2 G4/2 | C#4/2 E4/2`,
  },
  B: {
    bars: 8,
    chords: ['Gm', 'Dm', 'Gm', 'Dm', 'Bb', 'F', 'Gm6', 'A7'],
    tune: `G5/.5 A5/.5 Bb5/1.5 A5/.5 G5 | A5/1.5 F5/.5 D5 _ | Bb4/.5 D5/.5 G5 Bb5/1.5 G5/.5 | F5/1.5 E5/.5 D5 _
      | D6/1.5 C6/.5 Bb5 F5 | C6/1.5 Bb5/.5 A5 F5 | Bb5/1.5 A5/.5 G5 E5 | C#5/.5 E5/.5 A5/.5 G5/.5 E5 _`,
    second: `D4/2 G4/2 | F4/2 A4/2 | G4/2 D4/2 | F4/2 A4/2 | F4/2 Bb4/2 | A4/2 C5/2 | G4/2 E4/2 | E4/2 G4/2`,
  },
}
/** Somebody of consequence comes down the stairs, and there are a good many stairs. */
const DESCENT: Record<string, Part> = {
  A: {
    bars: 8,
    chords: ['Dm', 'A7/C#', 'Dm7/C', 'G/B', 'Gm/Bb', 'Dm/A', 'Gm6', 'A7'],
    tune: `A4/1.5 A4/.5 D5 F5 | E5/1.5 F5/.5 G5 E5 | F5/1.5 G5/.5 A5/2 | G5/1.5 A5/.5 B5 D6 | D6/1.5 C6/.5 Bb5 G5 | F5/1.5 E5/.5 D5/2 | G5/1.5 F5/.5 E5 Bb5 | G5/1.5 F5/.5 E5/2`,
    second: `D4/2 F4/2 | G4/2 A4/2 | A4/2 F4/2 | D4/2 G4/2 | G4/2 D4/2 | A4/2 F4/2 | Bb4/2 E4/2 | E4/2 C#4/2`,
  },
  B: {
    bars: 8,
    chords: ['Bb', 'C', 'Dm', 'Dm', 'Bb', 'Gm', 'A7', 'A7'],
    tune: `D5/.5 F5/.5 Bb5/1.5 F5/.5 D5 | E5/.5 G5/.5 C6/1.5 G5/.5 E5 | F5/.5 A5/.5 D6/1.5 C6/.5 A5 | F5/2 D5 _ | D6/1.5 C6/.5 Bb5 F5 | Bb5/1.5 A5/.5 G5 D5 | E5/1.5 F5/.5 G5 A5/.5 Bb5/.5 | A5/1.5 G5/.5 C#5 E5`,
    second: `D4/2 Bb4/2 | G4/2 C5/2 | F4/2 A4/2 | D4/2 F4/2 | F4/2 D4/2 | G4/2 Bb4/2 | G4/2 E4/2 | C#4/2 E4/2`,
  },
}

type Band = Pick<Version, 'tempo' | 'backing' | 'vol' | 'form'> & { swing: number }
const BANDS: Record<Grade, Band> = {
  1: { tempo: 100, swing: 0.6, backing: 'sneak', vol: 1, form: [{ part: 'A', tune: 'pluck', drums: false }, { part: 'A', tune: 'pluck', drums: false }, { part: 'B', tune: 'musicbox', drums: false }] },
  2: { tempo: 108, swing: 0.58, backing: 'stalk', vol: 1.1, form: [{ part: 'A', tune: 'pluck', drums: true }, { part: 'A', tune: 'marimba', second: 'pluck', drums: true }, { part: 'B', tune: 'whistle', drums: true }] },
  3: { tempo: 116, swing: 0.55, backing: 'square', vol: 1.06, form: [{ part: 'A', tune: 'marimba', drums: true }, { part: 'A', tune: 'marimba', second: 'bassoon', drums: true }, { part: 'B', tune: 'whistle', second: 'harp', drums: true }] },
  4: { tempo: 124, swing: 0.5, backing: 'brace', vol: 1.38, form: [{ part: 'A', tune: 'chip', drums: true }, { part: 'A', tune: 'chip', second: 'horn', drums: true }, { part: 'B', tune: 'horn', second: 'pluck', drums: true }] },
  5: { tempo: 132, swing: 0.5, backing: 'clash', vol: 1.36, form: [{ part: 'A', tune: 'chip', second: 'horn', drums: true }, { part: 'A', tune: 'chip', second: 'bassoon', drums: true }, { part: 'B', tune: 'horn', second: 'chip', drums: true }] },
  6: { tempo: 96, swing: 0.5, backing: 'stairs', vol: 1.2, form: [{ part: 'A', tune: 'horn', second: 'bassoon', drums: true }, { part: 'B', tune: 'chip', second: 'horn', drums: true }] },
}

/** The minor a land goes into after dark, as what it begins on, from 0 for C: every showdown there is in that. */
export const homeOf = (land: TrackName): number => { const { night } = TRACKS[land]; return readChord(night.parts[night.form[0].part].chords[0]).root }

const NAMES = ['C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'B']
const named = (pitch: number) => `${NAMES[pitch % 12]}${Math.floor(pitch / 12) - 1}`
const tuneBy = (line: string, by: number) => line.replace(/[A-G][#b]?\d/g, w => named(pitchOf(w) + by))
const chordBy = (name: string, by: number) => name.replace(/[A-G][#b]?/g, w => NAMES[(pitchOf(`${w}4`) + by) % 12])
const moved = (parts: Record<string, Part>, by: number) => Object.fromEntries(Object.entries(parts).map(([k, p]) => [k, { bars: p.bars, chords: p.chords.map(c => chordBy(c, by)), tune: tuneBy(p.tune, by), second: p.second && tuneBy(p.second, by) }]))

/** By day and by night it is the same. */
export function showdown(land: TrackName, grade: Grade): Track {
  // Down to A, or up to E: never far, so that the band stays where it sounds well.
  const { swing, ...band } = BANDS[grade], up = (homeOf(land) - 2 + 12) % 12, v: Version = { ...band, parts: moved(grade === 6 ? DESCENT : CIRCLING, up > 4 ? up - 12 : up) }
  return { ...v, swing, meter: 4, night: v }
}
