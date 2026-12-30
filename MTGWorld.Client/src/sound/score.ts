// Music as data. A track is a few parts, each some bars long, and the order they are played in. Each land has a track of
// its own, and all the towns share one. A new track is one more entry in TRACKS, and a place in LANDS.

/** One note: how many beats into the part it starts, how many it lasts, and its pitch as a MIDI number. */
export interface Note { at: number; beats: number; pitch: number }

export type Voice = 'musicbox' | 'ocarina' | 'pluck' | 'bells' | 'flute' | 'horn' | 'bassoon' | 'marimba' | 'harp' | 'whistle' | 'glass' | 'felt' | 'chip'
/** What goes on under the tune: see BACKINGS and KITS in music.ts. */
export type Backing = 'stroll' | 'march' | 'waltz' | 'tiptoe' | 'dance' | 'folk' | 'hush' | 'glass' | 'clock' | 'lull' | 'watch' | 'ebb' | 'creep' | 'embers' | 'unwound' | 'engine' | 'idle'
  /** The quiet ones (quiet.ts), and the showdowns from the least to the greatest (showdown.ts). */
  | 'lamp' | 'cave' | 'dread' | 'sneak' | 'stalk' | 'square' | 'brace' | 'clash' | 'stairs'

export interface Part {
  bars: number
  /** Spread evenly over the bars: two to a bar, or one. */
  chords: string[]
  tune: string
  /** A second line over or under the tune, if there is one. */
  second?: string
}

/** A track as it is played by day, or by night. */
export interface Version {
  /** Beats a minute. */
  tempo: number
  backing: Backing
  /** How loud it is beside the others, which is measured and not guessed. */
  vol: number
  parts: Record<string, Part>
  /** What is played, one after another and round again, and who has the tune in each. */
  form: { part: string; tune: Voice; second?: Voice; drums: boolean }[]
}

export interface Track extends Version {
  /** How late the second half of a beat falls: 0.5 is even, 0.67 a full swing. */
  swing: number
  /** Beats in a bar. */
  meter: 3 | 4
  /** The same tune after dark: slower, barer, and gone into the minor. It has as many sections, as the one gives way to the other between two of them. */
  night: Version
}

const STEPS: Record<string, number> = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 11 }

export function pitchOf(name: string): number {
  const m = /^([A-G])([#b]?)(\d)$/.exec(name)
  if (!m) throw new Error(`no such note: ${name}`)
  return 12 * (Number(m[3]) + 1) + STEPS[m[1]] + (m[2] === '#' ? 1 : m[2] === 'b' ? -1 : 0)
}

/** Reads a line such as "E5/.75 G5/.25 C6 _ | ...": a note and its beats, one if not said, with _ for a rest and a bar line that must fall on the bar. */
export function readTune(line: string, meter = 4): Note[] {
  const notes: Note[] = []
  let at = 0
  line.trim().split('|').forEach((bar, n) => {
    for (const word of bar.trim().split(/\s+/)) {
      const [name, long] = word.split('/'), beats = long === undefined ? 1 : Number(long)
      if (!(beats > 0)) throw new Error(`bad length: ${word}`)
      if (name !== '_') notes.push({ at, beats, pitch: pitchOf(name) })
      at += beats
    }
    if (Math.abs(at - (n + 1) * meter) > 1e-6) throw new Error(`bar ${n + 1} is ${at - n * meter} beats long`)
  })
  return notes
}

const CHORDS: Record<string, number[]> = { '': [0, 4, 7], m: [0, 3, 7], 7: [0, 4, 7, 10], m7: [0, 3, 7, 10], maj7: [0, 4, 7, 11], m6: [0, 3, 7, 9] }

/** The root of a chord such as "Am7", from 0 for C, the notes over it, and what lies in the bass, which is the root unless the name says otherwise, as "A7/C#" does. */
export function readChord(name: string): { root: number; over: number[]; bass: number } {
  const m = /^([A-G])([#b]?)([^/]*)(?:\/([A-G][#b]?))?$/.exec(name)
  if (!m || !(m[3] in CHORDS)) throw new Error(`no such chord: ${name}`)
  const at = (note: string) => (pitchOf(`${note}4`) + 12) % 12, root = at(m[1] + m[2])
  return { root, over: CHORDS[m[3]], bass: m[4] ? at(m[4]) : root }
}

/** Out for a stroll with a sandwich: a skipping tune that keeps nearly tripping over its own feet. */
const wander: Track = {
  tempo: 112,
  swing: 0.6,
  meter: 4,
  backing: 'stroll',
  vol: 1,
  parts: {
    A: {
      bars: 8,
      chords: ['C', 'C', 'Am7', 'Am7', 'Dm7', 'Dm7', 'G7', 'G7', 'C', 'C', 'E7', 'E7', 'F', 'Fm', 'G7', 'C'],
      tune: `E5/.75 G5/.25 C6 B5/.5 A5/.5 G5 | A5/.75 G5/.25 E5 _ C5/.5 D5/.5 | F5/.75 E5/.25 F5/.5 A5/.5 D5 _/.5 E5/.5 | F5/.5 E5/.5 D5/.5 B4/.5 G4 _
        | E5/.75 G5/.25 C6 B5/.5 A5/.5 G5 | G#5/.75 B5/.25 E6 D6/.5 B5/.5 G#5 | A5/.5 C6/.5 A5/.5 F5/.5 Ab5/.5 C6/.5 Ab5/.5 F5/.5 | G5/.5 F5/.5 D5/.5 B4/.5 C5 _`,
      second: `_/2 G4/.5 A4/.5 B4 | C5/1.5 B4/.5 A4/2 | A4/2 _ F4 | D5/1.5 B4/.5 F4 _ | _/2 G4/.5 A4/.5 B4 | E5/2 D5 B4 | C5/2 Ab4/2 | B4 G4 E4 _`,
    },
    A2: {
      bars: 8,
      chords: ['C', 'C', 'Am7', 'Am7', 'Dm7', 'Dm7', 'G7', 'G7', 'C', 'C', 'E7', 'E7', 'F', 'Fm6', 'G7', 'C'],
      tune: `C6/.5 G5/.5 E5/.5 G5/.5 C6 D6/.5 E6/.5 | C6 A5/.5 E5/.5 A5 _ | F5/.75 E5/.25 F5/.5 A5/.5 C6 A5 | B5/.5 A5/.5 G5/.5 F5/.5 D5 _
        | E5/.75 G5/.25 C6 B5/.5 A5/.5 G5 | G#5/.75 B5/.25 E6 D6/.5 B5/.5 G#5 | A5/.5 C6/.5 F6/.5 C6/.5 Ab5/.5 C6/.5 D6/.5 F6/.5 | D6/.5 B5/.5 G5/.5 B5/.5 C6 _`,
      second: `E5/2 G4 G4 | A4/2 C5 _ | A4/2 D5/2 | F4/1.5 G4/.5 B4 _ | G4/2 E5/2 | E5/2 D5 B4 | C5/2 Ab4/2 | B4 F4 E4 _`,
    },
    B: {
      bars: 8,
      chords: ['F', 'F', 'C', 'C', 'Dm7', 'G7', 'C', 'C', 'F', 'F', 'Em7', 'A7', 'D7', 'D7', 'G7', 'G7'],
      tune: `C6/1.5 A5/.5 F5 A5 | G5/1.5 E5/.5 C5 _ | D5/.5 F5/.5 A5/.5 C6/.5 B5/.5 A5/.5 F5 | E5 G5 C5 _
        | C6/1.5 A5/.5 F5/.5 A5/.5 C6 | B5/.5 G5/.5 E5 C#6/.5 A5/.5 E5 | F#5/.5 A5/.5 C6/.5 A5/.5 F#5 D5 | G5/.5 A5/.5 B5/.5 D6/.5 F6/.5 D6/.5 B5/.5 G5/.5`,
      second: `A4/3 C5 | E4/3 _ | F4/2 G4/2 | G4 E4 E4 _ | A4/3 C5 | G4/2 G4 A4 | A4/2 C5/2 | B4/4`,
    },
  },
  form: [
    { part: 'A', tune: 'musicbox', drums: false },
    { part: 'A2', tune: 'musicbox', second: 'pluck', drums: true },
    { part: 'B', tune: 'ocarina', drums: true },
    { part: 'A', tune: 'ocarina', second: 'musicbox', drums: true },
    { part: 'B', tune: 'musicbox', second: 'ocarina', drums: false },
    { part: 'A2', tune: 'ocarina', second: 'bells', drums: true },
  ],
  night: {
    tempo: 88, backing: 'lull', vol: 1,
    parts: {
      A: {
        bars: 8, chords: ['Cm', 'Ab', 'Fm', 'G', 'Cm', 'Ab', 'G7', 'Cm'],
        tune: `Eb5/1.5 G5/.5 C6/2 | Ab5/1.5 G5/.5 Eb5 _ | F5/1.5 Eb5/.5 F5/.5 Ab5/.5 C5 | D5/2 B4 _ | Eb5/1.5 G5/.5 C6/2 | Eb6/1.5 C6/.5 Ab5/2 | F5/.5 Eb5/.5 D5 B4/2 | C5/3 _`,
        second: `_/2 G4 Eb4 | C4/2 _/2 | _/2 Ab4 F4 | _/2 D4/2 | _/2 G4 Eb4 | _/2 C5/2 | _/2 F4/2 | Eb4/2 _/2`,
      },
      B: {
        bars: 8, chords: ['Ab', 'Eb', 'Fm', 'Cm', 'Ab', 'Eb', 'G7', 'G7'],
        tune: `C6/2 Ab5/2 | Bb5/1.5 G5/.5 Eb5/2 | F5 Ab5 C6/1.5 Ab5/.5 | G5/2 Eb5 _ | C6/2 Eb6/2 | Bb5/1.5 G5/.5 Eb5/2 | D5 F5 B5/2 | G5/2 _/2`,
        second: `Eb4/2 C4/2 | G4/2 Bb4/2 | Ab4/2 F4/2 | Eb4/2 C4/2 | Ab4/2 C5/2 | G4/2 Bb4/2 | B4/2 D4/2 | F4/2 _/2`,
      },
    },
    form: [
      { part: 'A', tune: 'musicbox', drums: false }, { part: 'A', tune: 'ocarina', second: 'glass', drums: true }, { part: 'B', tune: 'flute', drums: true },
      { part: 'A', tune: 'musicbox', second: 'harp', drums: false }, { part: 'B', tune: 'musicbox', second: 'flute', drums: true }, { part: 'A', tune: 'glass', drums: true },
    ],
  },
}

/** White: a parade with nobody in it but the band, who are very pleased with themselves. */
const parade: Track = {
  tempo: 108, swing: 0.5, meter: 4, backing: 'march', vol: 1.15,
  parts: {
    A: {
      bars: 8,
      chords: ['D', 'D', 'G', 'D', 'Em', 'A7', 'D', 'A7', 'D', 'D7', 'G', 'Gm', 'D', 'A7', 'D', 'D'],
      tune: `A5/.5 A5/.25 A5/.25 D6 F#6 D6 | B5/.75 C#6/.25 D6 A5 F#5 | G5/.5 F#5/.5 E5 C#5/.5 E5/.5 A5 | F#5/.5 G5/.5 A5 E5 _
        | A5/.5 A5/.25 A5/.25 D6 F#6 C6 | B5/.5 D6/.5 G6 F6/.5 D6/.5 Bb5 | A5/.5 F#5/.5 D6 C#6/.5 B5/.5 C#6 | D6 A5/.5 F#5/.5 D5 _`,
      second: `F#4/2 A4/2 | G4/2 F#4/2 | G4/2 E4/2 | A4/2 C#5 _ | F#4/2 A4/2 | B4/2 Bb4/2 | A4/2 G4/2 | F#4/2 _/2`,
    },
    B: {
      bars: 8,
      chords: ['G', 'G', 'D', 'D', 'Em', 'A', 'D', 'D7', 'G', 'G', 'F#7', 'Bm', 'E7', 'E7', 'A7', 'A7'],
      tune: `D6/1.5 B5/.5 G5 B5 | A5/1.5 F#5/.5 D5 _ | E5/.5 G5/.5 B5 C#6/.5 B5/.5 A5 | F#5/.5 A5/.5 D6 C6 A5
        | B5/.5 D6/.5 G6 D6/.5 B5/.5 G5 | A#5/.5 C#6/.5 F#6 D6/.5 C#6/.5 B5 | G#5/.5 B5/.5 E6 D6/.5 B5/.5 G#5 | A5/.5 C#6/.5 E6 C#6/.5 A5/.5 G5`,
      second: `B4/3 D5 | A4/3 _ | G4/2 E4/2 | F#4/2 A4/2 | B4/2 D5/2 | C#5/2 B4/2 | B4/2 G#4/2 | A4/2 G4/2`,
    },
  },
  form: [
    { part: 'A', tune: 'flute', drums: true }, { part: 'A', tune: 'horn', second: 'flute', drums: true }, { part: 'B', tune: 'flute', second: 'horn', drums: false },
    { part: 'A', tune: 'musicbox', second: 'horn', drums: true }, { part: 'B', tune: 'horn', second: 'pluck', drums: true },
  ],
  night: {
    // The band has gone to bed, and left a sentry with a horn.
    tempo: 84, backing: 'watch', vol: 1.12,
    parts: {
      A: {
        bars: 8, chords: ['Dm', 'Bb', 'Gm', 'A', 'Dm', 'Bb', 'A7', 'Dm'],
        tune: `A4/1.5 A4/.5 D5/2 | F5/1.5 E5/.5 D5/2 | G5/1.5 F5/.5 D5 Bb4 | A4/3 _ | A4/1.5 A4/.5 D5/2 | F5/1.5 G5/.5 D5/2 | E5/1.5 D5/.5 C#5/2 | D5/3 _`,
        second: `_/4 | _/2 D6/2 | _/4 | _/2 E6/2 | _/4 | _/2 F6/2 | _/2 A5/2 | F5/2 _/2`,
      },
      B: {
        bars: 8, chords: ['Bb', 'F', 'Gm', 'Dm', 'Bb', 'F', 'A7', 'A7'],
        tune: `D6/1.5 C6/.5 Bb5 F5 | A5/1.5 G5/.5 F5/2 | Bb5/1.5 A5/.5 G5 D5 | F5/3 _ | D6/1.5 C6/.5 Bb5 D6 | C6/1.5 Bb5/.5 A5/2 | G5 E5 C#5 E5 | A5/2 _/2`,
        second: `F4/2 D4/2 | C4/2 F4/2 | D4/2 G4/2 | D4/2 A4/2 | F4/2 Bb4/2 | A4/2 F4/2 | E4/2 G4/2 | C#5/2 _/2`,
      },
    },
    form: [
      { part: 'A', tune: 'horn', drums: true }, { part: 'A', tune: 'horn', second: 'glass', drums: true }, { part: 'B', tune: 'flute', drums: false },
      { part: 'A', tune: 'musicbox', second: 'flute', drums: true }, { part: 'B', tune: 'flute', second: 'horn', drums: true },
    ],
  },
}

/** Blue: a small boat, not tied to anything, going up and down. */
const tide: Track = {
  tempo: 126, swing: 0.5, meter: 3, backing: 'waltz', vol: 1.05,
  parts: {
    A: {
      bars: 16,
      chords: ['Fmaj7', 'Fmaj7', 'Bbmaj7', 'Bbmaj7', 'Gm7', 'C7', 'Fmaj7', 'C7', 'Fmaj7', 'Fmaj7', 'Bbmaj7', 'Bbm6', 'Am7', 'D7', 'Gm7', 'C7'],
      tune: `C6/2 A5 | E5 F5/.5 G5/.5 A5 | D6/2 C6/.5 A5/.5 | Bb5/2 _ | G5 Bb5 D6 | E6/1.5 D6/.5 C6 | A5/3 | _ G5/.5 A5/.5 Bb5
        | C6/2 A5 | E5 F5/.5 G5/.5 A5 | D6/2 F6 | Db6/2 Bb5 | C6 E6 C6 | F#5 A5 C6 | Bb5 D6 Bb5 | G5/2 _`,
      second: `A4/3 | C5/3 | D5/3 | F4/3 | Bb4/3 | G4/3 | C5/3 | E4/3 | A4/3 | C5/3 | D5/3 | Db5/3 | C5/3 | A4/3 | Bb4/3 | G4/3`,
    },
    B: {
      bars: 16,
      chords: ['Dm7', 'Dm7', 'Am7', 'Am7', 'Bbmaj7', 'C7', 'Fmaj7', 'Fmaj7', 'Dm7', 'Dm7', 'G7', 'G7', 'Gm7', 'Gm7', 'C7', 'C7'],
      tune: `F6/2 D6 | A5 D6 F6 | E6/2 C6 | A5/2 _ | D6/2 Bb5 | G5 Bb5 E6 | C6/3 | _ A5/.5 Bb5/.5 C6
        | F6/2 D6 | A5 D6 F6 | B5 D6 G6 | F6/2 D6 | D6 Bb5 G5 | F5 G5 Bb5 | C6/3 | _ G5/.5 A5/.5 Bb5`,
      second: `A4/3 | D5/3 | C5/3 | E4/3 | F4/3 | G4/3 | A4/3 | C5/3 | A4/3 | F4/3 | B4/3 | D5/3 | Bb4/3 | D5/3 | E4/3 | G4/3`,
    },
  },
  form: [
    { part: 'A', tune: 'ocarina', drums: false }, { part: 'B', tune: 'bells', second: 'ocarina', drums: true }, { part: 'A', tune: 'musicbox', second: 'flute', drums: true },
    { part: 'B', tune: 'ocarina', second: 'bells', drums: false },
  ],
  night: {
    // The same boat, a long way out.
    tempo: 104, backing: 'ebb', vol: 1.02,
    parts: {
      A: {
        bars: 16, chords: ['Dm', 'Dm', 'Bb', 'Bb', 'Gm', 'A7', 'Dm', 'Dm', 'Bb', 'F', 'Gm', 'Dm', 'Bb', 'A7', 'Dm', 'Dm'],
        tune: `A5/2 F5 | D5/2 E5/.5 F5/.5 | F5/3 | D5/2 _ | G5/2 Bb5 | A5/1.5 G5/.5 E5 | F5/3 | _/3 | D6/2 Bb5 | A5/2 C6 | Bb5/1.5 A5/.5 G5 | A5/3 | F5/2 D5 | E5/2 C#5 | D5/3 | _/3`,
        second: `_/3 | _ A4 F4 | _/3 | _ F4 D4 | _/3 | _ C#5/2 | _/3 | A4 F4 D4 | _/3 | _/3 | _/3 | _ F5 D5 | _/3 | _ G4/2 | _/3 | A4 F4 D4`,
      },
      B: {
        bars: 16, chords: ['Gm', 'Gm', 'Dm', 'Dm', 'C', 'C', 'F', 'F', 'Gm', 'Gm', 'Dm', 'Dm', 'Bb', 'Bb', 'A7', 'A7'],
        tune: `Bb5/3 | D6/2 Bb5 | A5/3 | F5/3 | G5/2 E5 | C5/3 | A5/2 C6 | A5/3 | Bb5/3 | D6/2 G5 | F5/3 | A5/2 F5 | D5/2 F5 | Bb5/3 | A5/2 G5 | E5/3`,
      },
    },
    form: [
      { part: 'A', tune: 'ocarina', drums: false }, { part: 'B', tune: 'glass', drums: true }, { part: 'A', tune: 'flute', second: 'glass', drums: true }, { part: 'B', tune: 'whistle', drums: false },
    ],
  },
}

/** Black: somebody on tiptoe, coming home far too late, past a great many creaking doors. */
const tiptoe: Track = {
  tempo: 96, swing: 0.62, meter: 4, backing: 'tiptoe', vol: 1.35,
  parts: {
    A: {
      bars: 8,
      chords: ['Am', 'Am', 'Am', 'E7', 'Am', 'Am', 'Dm', 'E7', 'Am', 'A7', 'Dm', 'Dm', 'F', 'E7', 'Am', 'Am'],
      tune: `A4/.5 C5/.5 E5 _/.5 D#5/.5 E5 | _/.5 C5/.5 A4 B4/.5 G#4/.5 E4 | A4/.5 C5/.5 E5 _/.5 G5/.5 A5 | F5/.5 E5/.5 D5 G#4/.5 B4/.5 E5
        | A5/.5 G#5/.5 G5/.5 F#5/.5 E5/.5 C#5/.5 A4 | D5/.5 F5/.5 A5 _/.5 Ab5/.5 F5 | C5/.5 F5/.5 A5 G#5/.5 F5/.5 E5 | A4 _ E4/.5 A4/.5 _`,
      second: `_/2 _ E6/.5 C6/.5 | _/2 _ B5/.5 G#5/.5 | _/2 _ E6/.5 C6/.5 | A5 _ G#5 _ | _/2 _ C#6/.5 E6/.5 | A5 _ F5 _ | A5 _ G#5 _ | C6/.5 A5/.5 E5 _/2`,
    },
    B: {
      bars: 8,
      chords: ['Dm', 'Dm', 'Am', 'Am', 'E7', 'E7', 'Am', 'A7', 'Dm', 'Dm', 'C', 'C', 'F', 'F', 'E7', 'E7'],
      tune: `F5/1.5 E5/.5 D5 A4 | E5/1.5 D5/.5 C5 A4 | B4/.5 D5/.5 G#5 F5/.5 D5/.5 B4 | C5 _ C#5/.5 E5/.5 A5
        | F5/1.5 E5/.5 D5/.5 F5/.5 A5 | G5/1.5 E5/.5 C5 _ | A5/.5 C6/.5 A5 F5/.5 A5/.5 F5 | E5/.5 G#5/.5 B5 _/.5 B4/.5 E5`,
      second: `A4/2 F4/2 | C5/2 E4/2 | G#4/2 B4/2 | A4/2 G4/2 | A4/2 D5/2 | E5/2 G4/2 | C5/2 A4/2 | B4/2 G#4/2`,
    },
  },
  form: [
    { part: 'A', tune: 'bassoon', drums: false }, { part: 'A', tune: 'bassoon', second: 'bells', drums: true }, { part: 'B', tune: 'whistle', drums: true },
    { part: 'A', tune: 'musicbox', second: 'bells', drums: false }, { part: 'B', tune: 'bassoon', second: 'whistle', drums: true },
  ],
  night: {
    // Whoever it was has stopped to listen, and something else has not.
    tempo: 78, backing: 'creep', vol: 1.5,
    parts: {
      A: {
        bars: 8, chords: ['Am', 'Am', 'E7', 'E7', 'Am', 'F', 'Dm', 'E7'],
        tune: `A4/1.5 C5/.5 E5/2 | _/2 D#5/.5 E5/.5 _ | G#4/1.5 B4/.5 E5/2 | _/2 F5/.5 E5/.5 _ | C5/1.5 B4/.5 A4/2 | F5/1.5 E5/.5 C5 A4 | D5 F5 A5/2 | G#5 E5 _/2`,
        second: `_/4 | _/3 E6 | _/4 | _/3 B5 | _/4 | _/3 C6 | _/4 | _/3 G#4`,
      },
      B: {
        bars: 8, chords: ['Dm', 'Am', 'E7', 'Am', 'Dm', 'Am', 'E7', 'E7'],
        tune: `F5/2 D5/2 | E5/2 C5/2 | B4 D5 G#5/2 | A5/2 _/2 | A5/1.5 F5/.5 D5/2 | C5/1.5 B4/.5 A4/2 | G#4/2 B4/2 | E4/2 _/2`,
        second: `A4/2 _/2 | _/2 A4/2 | _/4 | _/2 E4/2 | _/4 | _/2 E4/2 | _/4 | _/2 D4/2`,
      },
    },
    form: [
      { part: 'A', tune: 'bassoon', drums: false }, { part: 'A', tune: 'bassoon', second: 'glass', drums: true }, { part: 'B', tune: 'whistle', drums: false },
      { part: 'A', tune: 'glass', second: 'bells', drums: true }, { part: 'B', tune: 'bassoon', second: 'glass', drums: true },
    ],
  },
}

/** Red: goblins, dancing on something that they were told not to dance on. */
const jig: Track = {
  tempo: 138, swing: 0.52, meter: 4, backing: 'dance', vol: 1,
  parts: {
    A: {
      bars: 8,
      chords: ['E', 'E', 'F', 'E', 'E', 'E', 'F', 'E', 'Am', 'Am', 'G', 'G', 'F', 'F', 'E', 'E'],
      tune: `E5/.5 E5/.5 G#5 B5/.5 A5/.5 G#5 | A5/.5 G5/.5 F5 E5 _ | E5/.5 E5/.5 G#5 B5/.5 C6/.5 B5 | A5/.5 C6/.5 A5 G#5 _
        | C6/.5 B5/.5 A5 E5/.5 A5/.5 C6 | B5/.5 A5/.5 G5 D5/.5 G5/.5 B5 | A5/.5 G5/.5 F5 C5/.5 F5/.5 A5 | G#5/.5 F5/.5 E5/.5 F5/.5 G#5 _`,
      second: `B4/2 E4/2 | A4 C5 B4 _ | B4/2 E4/2 | C5 F4 G#4 _ | A4/2 C5/2 | B4/2 D5/2 | A4/2 C5/2 | B4 G#4 E4 _`,
    },
    B: {
      bars: 8,
      chords: ['Am', 'Am', 'Am', 'Am', 'Dm', 'Dm', 'Am', 'Am', 'F', 'F', 'C', 'C', 'Dm', 'Dm', 'E7', 'E7'],
      tune: `A5 _/.5 A5/.5 C6/.5 B5/.5 A5 | E6 C6 A5 _ | D6 _/.5 D6/.5 F6/.5 E6/.5 D6 | C6 A5 E5 _
        | F5/.5 A5/.5 C6 A5/.5 C6/.5 F6 | E6/.5 C6/.5 G5 C6/.5 E6/.5 G6 | F6/.5 E6/.5 D6 A5 F5 | E5/.5 F5/.5 G#5 B5/.5 D6/.5 G#5`,
      second: `C5/2 E5/2 | A4/2 E4/2 | F4/2 A4/2 | C5/2 E4/2 | A4/2 C5/2 | G4/2 E5/2 | A4/2 D5/2 | B4/2 G#4/2`,
    },
  },
  form: [
    { part: 'A', tune: 'marimba', drums: true }, { part: 'A', tune: 'whistle', second: 'marimba', drums: true }, { part: 'B', tune: 'marimba', second: 'bassoon', drums: true },
    { part: 'A', tune: 'bassoon', second: 'marimba', drums: false }, { part: 'B', tune: 'whistle', second: 'marimba', drums: true },
  ],
  night: {
    // They have danced themselves out, and sit round what is left of the fire.
    tempo: 100, backing: 'embers', vol: 1.25,
    parts: {
      A: {
        bars: 8, chords: ['Am', 'Am', 'G', 'G', 'F', 'F', 'E', 'E'],
        tune: `A4 C5 E5/2 | _/.5 A5/.5 G5/.5 E5/.5 C5 _ | B4 D5 G5/2 | _/.5 B5/.5 A5/.5 G5/.5 D5 _ | A4 C5 F5/2 | _/.5 A5/.5 G5/.5 F5/.5 C5 _ | G#4 B4 E5/2 | F5/.5 E5/.5 B4 E4 _`,
        second: `E4/2 _/2 | _/4 | D4/2 _/2 | _/4 | C4/2 _/2 | _/4 | B3/2 _/2 | _/2 E4 _`,
      },
      B: {
        bars: 8, chords: ['Dm', 'Dm', 'Am', 'Am', 'Dm', 'F', 'E7', 'E7'],
        tune: `D6/1.5 C6/.5 A5 F5 | D5/2 _/2 | C6/1.5 B5/.5 A5 E5 | C5/2 _/2 | F5 A5 D6/2 | C6/1.5 A5/.5 F5/2 | E5/.5 F5/.5 G#5 B5 G#5 | E5/3 _`,
        second: `A4/2 F4/2 | _/4 | E4/2 C4/2 | _/4 | D4/2 F4/2 | A4/2 C5/2 | B4/2 D4/2 | G#4/2 _/2`,
      },
    },
    form: [
      { part: 'A', tune: 'marimba', drums: true }, { part: 'A', tune: 'bassoon', second: 'marimba', drums: true }, { part: 'B', tune: 'whistle', drums: false },
      { part: 'A', tune: 'marimba', second: 'bassoon', drums: true }, { part: 'B', tune: 'whistle', second: 'marimba', drums: true },
    ],
  },
}

/** Green: a long walk under tall trees with someone who knows the names of the birds. */
const glade: Track = {
  tempo: 102, swing: 0.64, meter: 4, backing: 'folk', vol: 1.1,
  parts: {
    A: {
      bars: 8,
      chords: ['G', 'G', 'F', 'G', 'G', 'Em', 'C', 'D', 'G', 'G', 'F', 'C', 'Am7', 'D7', 'G', 'G'],
      tune: `G5/.5 A5/.5 B5 D6/.5 B5/.5 G5 | A5/.5 G5/.5 F5 D5/.5 F5/.5 G5 | B5/.5 C6/.5 D6 E6/.5 D6/.5 B5 | C6/.5 B5/.5 G5 A5 _
        | G5/.5 A5/.5 B5 D6/.5 E6/.5 G6 | F6/.5 E6/.5 C6 E6/.5 C6/.5 G5 | A5/.5 C6/.5 E6 D6/.5 C6/.5 A5 | G5/.5 B5/.5 G5/.5 D5/.5 G5 _`,
      second: `D5/2 B4/2 | C5/2 B4/2 | D5/2 G4/2 | E5/2 F#4/2 | D5/2 B4/2 | A4/2 G4/2 | C5/2 F#4/2 | B4/2 _/2`,
    },
    B: {
      bars: 8,
      chords: ['Em', 'Em', 'Bm', 'Bm', 'C', 'C', 'G', 'D', 'Em', 'Em', 'A7', 'A7', 'C', 'C', 'D7', 'D7'],
      tune: `E6/1.5 D6/.5 B5 G5 | D6/1.5 B5/.5 F#5 _ | E5/.5 G5/.5 C6 B5/.5 A5/.5 G5 | B5/.5 A5/.5 G5 F#5/.5 E5/.5 D5
        | E6/1.5 D6/.5 B5 E6 | C#6/.5 B5/.5 A5 E5 G5 | C6/.5 D6/.5 E6 G6/.5 E6/.5 C6 | D6/.5 C6/.5 A5 F#5/.5 A5/.5 C6`,
      second: `G4/2 B4/2 | F#4/2 D5/2 | E4/2 G4/2 | D5/2 A4/2 | G4/2 B4/2 | E4/2 C#5/2 | G4/2 E5/2 | F#4/2 A4/2`,
    },
  },
  form: [
    { part: 'A', tune: 'flute', drums: false }, { part: 'A', tune: 'flute', second: 'harp', drums: true }, { part: 'B', tune: 'ocarina', second: 'harp', drums: true },
    { part: 'A', tune: 'harp', second: 'flute', drums: false }, { part: 'B', tune: 'flute', second: 'ocarina', drums: true },
  ],
  night: {
    // Nobody here but the owl.
    tempo: 84, backing: 'lull', vol: 1.1,
    parts: {
      A: {
        bars: 8, chords: ['Em', 'Em', 'C', 'D', 'Em', 'G', 'Am', 'B7'],
        tune: `E5 G5 B5/2 | A5/.5 G5/.5 E5 B4 _ | G5/1.5 A5/.5 C6/2 | A5/1.5 F#5/.5 D5/2 | E5 G5 B5/2 | D6/1.5 B5/.5 G5/2 | A5/1.5 C6/.5 E5/2 | D#5/2 B4 _`,
        second: `_/4 | _/3 B4 | _/4 | _/3 A4 | _/4 | _/3 D5 | _/4 | _/2 F#4/2`,
      },
      B: {
        bars: 8, chords: ['Am', 'Em', 'Am', 'Em', 'C', 'D', 'Em', 'Em'],
        tune: `C6/2 A5/2 | B5/2 G5/2 | A5 C6 E6/2 | B5/3 _ | G5/2 E5/2 | F#5/1.5 G5/.5 A5/2 | G5/1.5 F#5/.5 E5/2 | _/.5 B4/.5 E5/2 _`,
        second: `E4/2 A4/2 | G4/2 B4/2 | C5/2 A4/2 | G4/2 E4/2 | C5/2 G4/2 | D4/2 F#4/2 | B4/2 G4/2 | E4/2 _/2`,
      },
    },
    form: [
      { part: 'A', tune: 'flute', drums: true }, { part: 'A', tune: 'flute', second: 'ocarina', drums: true }, { part: 'B', tune: 'glass', drums: false },
      { part: 'A', tune: 'harp', second: 'ocarina', drums: true }, { part: 'B', tune: 'flute', second: 'harp', drums: true },
    ],
  },
}

// The three kinds of no-man's land have little to say, and say it slowly: whatever is fading out next door can be heard
// through them without a quarrel.

/** The heath: the wind, and somebody whistling a long way off. */
const heath: Track = {
  tempo: 92, swing: 0.5, meter: 3, backing: 'hush', vol: 1.1,
  parts: {
    A: {
      bars: 16,
      chords: ['Am', 'Am', 'G', 'G', 'Am', 'Am', 'Em', 'Em', 'C', 'C', 'G', 'G', 'D', 'D', 'Am', 'Am'],
      tune: `E5/2 A5 | C6/3 | B5/2 G5 | D5/3 | E5/2 A5 | C6 B5/.5 A5/.5 E5 | G5/3 | _/3 | G5/2 C6 | E6/3 | D6/2 B5 | G5/3 | A5/2 F#5 | D5 E5/.5 F#5/.5 A5 | A5/3 | _/3`,
      second: `_/3 | _ E5/.5 A5/.5 E5 | _/3 | _ G4/.5 B4/.5 D5 | _/3 | _/3 | _ G4/.5 B4/.5 E5 | B4/.5 G4/.5 E4/2 | _/3 | _ G4/.5 C5/.5 E5 | _/3 | _ B4/.5 D5/.5 G5 | _/3 | _/3 | _ A4/.5 C5/.5 E5 | A5/.5 E5/.5 C5/2`,
    },
    B: {
      bars: 8,
      chords: ['F', 'F', 'C', 'C', 'G', 'G', 'Am', 'Am'],
      tune: `A5/2 C6 | F5/3 | G5/2 E5 | C5/3 | D5/2 G5 | B5/3 | A5/3 | _/3`,
      second: `C5/3 | A4/3 | G4/3 | E4/3 | B4/3 | D5/3 | E5/3 | C5/3`,
    },
  },
  form: [{ part: 'A', tune: 'whistle', drums: false }, { part: 'B', tune: 'harp', second: 'ocarina', drums: false }, { part: 'A', tune: 'whistle', second: 'harp', drums: true }, { part: 'B', tune: 'ocarina', second: 'harp', drums: true }],
  night: {
    tempo: 78, backing: 'hush', vol: 0.95,
    parts: {
      A: {
        bars: 16, chords: ['Am', 'Am', 'Dm', 'Dm', 'Am', 'Am', 'Em', 'Em', 'F', 'F', 'Dm', 'Dm', 'E7', 'E7', 'Am', 'Am'],
        tune: `A5/3 | E5/3 | F5/2 D5 | A4/3 | C5/2 E5 | A5/3 | G5/2 E5 | B4/3 | C5/2 F5 | A5/3 | F5/2 D5 | A4/3 | B4/2 D5 | G#4/3 | A4/3 | _/3`,
        second: `_/3 | _ C6 E6 | _/3 | _ F5 A5 | _/3 | _/3 | _/3 | _ G5 B5 | _/3 | _ C6 A5 | _/3 | _/3 | _/3 | _ E5 B5 | _/3 | C6 A5 E5`,
      },
      B: { bars: 8, chords: ['F', 'F', 'Am', 'Am', 'Dm', 'Dm', 'E7', 'E7'], tune: `C6/3 | A5/3 | E5/2 C5 | A4/3 | D5/2 F5 | A5/3 | G#5/2 B5 | E5/3` },
    },
    form: [{ part: 'A', tune: 'whistle', drums: true }, { part: 'B', tune: 'glass', drums: false }, { part: 'A', tune: 'ocarina', second: 'glass', drums: true }, { part: 'B', tune: 'whistle', drums: true }],
  },
}

/** The flats: very little, a long way apart. */
const flats: Track = {
  tempo: 68, swing: 0.5, meter: 4, backing: 'glass', vol: 0.95,
  parts: {
    A: {
      bars: 8,
      chords: ['Fmaj7', 'Em7', 'Fmaj7', 'Am7', 'Dm7', 'Em7', 'Fmaj7', 'E7'],
      tune: `C6/1.5 A5/.5 E5/2 | B5/1.5 G5/.5 D5/2 | A5/.5 C6/.5 E6 _/2 | C6 G5 E5 _ | F5/1.5 A5/.5 C6/2 | B5 G5 _/2 | A5/.5 G5/.5 E5 C5 _ | E5 _ G#5 B5`,
      second: `_/2 _ C6 | _/2 _ B5 | _/2 E5 C5 | _/2 _ A5 | _/2 _ D5 | _/2 D6 B5 | _/2 _ A4 | _/4`,
    },
    B: {
      bars: 8,
      chords: ['Am7', 'Fmaj7', 'C', 'G', 'Am7', 'Fmaj7', 'Dm7', 'E7'],
      tune: `E6/2 C6 A5 | A5/2 C6 _ | G5/2 E5 G5 | D6/2 B5 _ | C6 E6 G6 _ | E6/2 C6 A5 | F5 A5 D6 _ | B5/2 G#5 _`,
    },
  },
  form: [{ part: 'A', tune: 'glass', drums: false }, { part: 'B', tune: 'glass', drums: false }, { part: 'A', tune: 'ocarina', second: 'glass', drums: false }],
  night: {
    tempo: 58, backing: 'glass', vol: 0.97,
    parts: {
      A: {
        bars: 8, chords: ['Dm7', 'Am7', 'Fmaj7', 'Em7', 'Dm7', 'Am7', 'Fmaj7', 'E7'],
        tune: `A5/2 F5/2 | E5/3 _ | C6/1.5 A5/.5 E5/2 | B4/3 _ | D5/2 F5/2 | G5 E5 C5/2 | A4/2 C5/2 | B4/2 _/2`,
        second: `_/4 | _/3 C6 | _/4 | _/3 G5 | _/4 | _/4 | _/3 E5 | _/2 G#5/2`,
      },
      B: { bars: 8, chords: ['Fmaj7', 'Fmaj7', 'Em7', 'Em7', 'Dm7', 'Dm7', 'E7', 'E7'], tune: `E6/2 C6/2 | A5/3 _ | D6/2 B5/2 | G5/3 _ | C6/2 A5/2 | F5/3 _ | E5/2 D5/2 | B4/2 _/2` },
    },
    form: [{ part: 'A', tune: 'glass', drums: false }, { part: 'B', tune: 'ocarina', drums: false }, { part: 'A', tune: 'flute', second: 'glass', drums: false }],
  },
}

/** The works: a clockwork band that nobody has wound for years, and which has kept time all the same. */
const clockwork: Track = {
  tempo: 100, swing: 0.5, meter: 4, backing: 'clock', vol: 1.05,
  parts: {
    A: {
      bars: 8,
      chords: ['Dm', 'Dm', 'Bb', 'F', 'Gm', 'Dm', 'A7', 'A7', 'Dm', 'Dm', 'Bb', 'F', 'Gm', 'A7', 'Dm', 'Dm'],
      tune: `D5/.5 F5/.5 A5/.5 F5/.5 D6 _ | Bb5/.5 D6/.5 F6 C6/.5 A5/.5 F5 | G5/.5 Bb5/.5 D6 A5/.5 F5/.5 D5 | C#5/.5 E5/.5 G5/.5 E5/.5 A5 _
        | D5/.5 F5/.5 A5/.5 F5/.5 D6 F6 | D6/.5 Bb5/.5 F5 A5/.5 C6/.5 F6 | Bb5/.5 A5/.5 G5 E5/.5 C#5/.5 A4 | D5 _ _/.5 A4/.5 D5`,
      second: `F4/2 A4/2 | D5/2 C5/2 | Bb4/2 F4/2 | E4/2 G4/2 | F4/2 A4/2 | F4/2 A4/2 | G4/2 C#5/2 | D5/2 _/2`,
    },
    B: {
      bars: 8,
      chords: ['Gm', 'Gm', 'C', 'C', 'F', 'F', 'Bb', 'Bb', 'Gm', 'Gm', 'A7', 'A7', 'Dm', 'Dm', 'A7', 'A7'],
      tune: `Bb5 G5 D5 G5 | C6/.5 Bb5/.5 G5 E5 _ | A5 F5 C5 F5 | Bb5/.5 A5/.5 F5 D5 _
        | G5 Bb5 D6 _ | C#6/.5 B5/.5 A5 E5 G5 | F5/.5 E5/.5 D5 A5/.5 F5/.5 D5 | C#5/.5 E5/.5 A5 _/.5 G5/.5 E5`,
      second: `D5/2 Bb4/2 | E4/2 G4/2 | C5/2 A4/2 | D5/2 F4/2 | Bb4/2 D5/2 | E4/2 C#5/2 | F4/2 A4/2 | E4/2 G4/2`,
    },
  },
  form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'musicbox', second: 'bassoon', drums: true }, { part: 'A', tune: 'pluck', second: 'bells', drums: true }, { part: 'B', tune: 'bassoon', second: 'musicbox', drums: false }],
  night: {
    // It has all but run down.
    tempo: 76, backing: 'unwound', vol: 1.03,
    parts: {
      A: {
        bars: 8, chords: ['Dm', 'Dm', 'Bb', 'Gm', 'Dm', 'Dm', 'A7', 'A7'],
        tune: `D5/.5 F5/.5 A5/.5 F5/.5 D5 _ | _/2 A4 _ | Bb4/.5 D5/.5 F5/.5 D5/.5 Bb4 _ | _/2 G4 _ | D5/.5 F5/.5 A5/.5 F5/.5 D6 _ | _/2 A5/.5 F5/.5 D5 | C#5/.5 E5/.5 G5/.5 E5/.5 A4 _ | _/3 E5`,
        second: `_/4 | _/4 | _/4 | _/2 Bb4/2 | _/4 | _/4 | _/4 | C#4/2 _/2`,
      },
      B: {
        bars: 8, chords: ['Gm', 'Dm', 'A7', 'Dm', 'Gm', 'Dm', 'A7', 'A7'],
        tune: `Bb5/1.5 A5/.5 G5/2 | F5/1.5 E5/.5 D5/2 | E5 G5 C#5/2 | D5/2 _/2 | G5 Bb5 D6/2 | A5/1.5 F5/.5 D5/2 | C#5/2 E5/2 | A4/2 _/2`,
        second: `D4/2 G4/2 | A4/2 F4/2 | C#4/2 E4/2 | F4/2 D4/2 | Bb4/2 G4/2 | F4/2 A4/2 | E4/2 G4/2 | C#5/2 _/2`,
      },
    },
    form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'glass', second: 'bassoon', drums: true }, { part: 'A', tune: 'musicbox', second: 'bassoon', drums: true }, { part: 'B', tune: 'musicbox', drums: false }],
  },
}

/** The land with no color: a machine that hums to itself as it works, in small figures that go round and round. */
const automata: Track = {
  tempo: 96, swing: 0.5, meter: 4, backing: 'engine', vol: 1.1,
  parts: {
    A: {
      bars: 8,
      chords: ['Cmaj7', 'D', 'Bm7', 'Em7', 'Cmaj7', 'D', 'G', 'G'],
      tune: `E5/.5 G5/.5 B5/.5 E5/.5 G5/.5 B5/.5 G5 | F#5/.5 A5/.5 D6/.5 F#5/.5 A5/.5 D6/.5 A5 | D5/.5 F#5/.5 B5/.5 D5/.5 F#5/.5 B5/.5 F#5 | E5/.5 G5/.5 B5 _ G5/.5 B5/.5
        | C6/1.5 B5/.5 G5 E5 | D6/1.5 A5/.5 F#5 D5 | B5/.5 D6/.5 G6 D6/.5 B5/.5 G5 | D5 _ G5/.5 B5/.5 _`,
      second: `G4/2 B4/2 | A4/2 F#4/2 | F#4/2 A4/2 | G4/2 B4/2 | E4/2 G4/2 | F#4/2 A4/2 | B4/2 D5/2 | G4/2 _/2`,
    },
    B: {
      bars: 8,
      chords: ['Em7', 'A', 'Cmaj7', 'G', 'Am7', 'Bm7', 'Cmaj7', 'D'],
      tune: `B5/1.5 G5/.5 E5/2 | C#6/1.5 A5/.5 E5/2 | E6/.5 B5/.5 G5 B5 _ | D6/1.5 B5/.5 G5/2 | C6/.5 E6/.5 A5 C6/.5 E6/.5 G5 | D6/.5 F#6/.5 B5 D6/.5 F#6/.5 A5 | E6/1.5 D6/.5 B5 G5 | A5 F#5/.5 A5/.5 D6 _`,
      second: `E4/2 G4/2 | E4/2 A4/2 | G4/2 E4/2 | D4/2 G4/2 | A4/2 C5/2 | B4/2 D5/2 | C5/2 G4/2 | F#4/2 A4/2`,
    },
  },
  form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'ocarina', second: 'musicbox', drums: true }, { part: 'A', tune: 'marimba', second: 'bells', drums: true }, { part: 'B', tune: 'musicbox', second: 'glass', drums: false }],
  night: {
    // Only the pilot light is on.
    tempo: 78, backing: 'idle', vol: 1.1,
    parts: {
      A: {
        bars: 8, chords: ['Em7', 'Cmaj7', 'Am7', 'Bm7', 'Em7', 'Cmaj7', 'D', 'Em7'],
        tune: `E5/.5 G5/.5 B5/.5 E5/.5 G5/2 | E5/.5 G5/.5 C6 _/2 | C5/.5 E5/.5 A5/.5 C5/.5 E5/2 | D5 F#5 _/2 | B5/1.5 A5/.5 G5/2 | G5/2 E5/2 | F#5 A5 D5/2 | E5/2 _/2`,
        second: `_/4 | _/2 G4/2 | _/4 | _/2 A4/2 | _/4 | _/2 G4/2 | _/4 | B4/2 G4/2`,
      },
      B: { bars: 8, chords: ['Cmaj7', 'Cmaj7', 'Bm7', 'Bm7', 'Am7', 'Am7', 'Bm7', 'Em7'], tune: `E6/2 B5/2 | G5/3 _ | D6/2 F#5/2 | B5/3 _ | C6/2 A5/2 | E5/3 _ | D5 F#5 A5/2 | G5/2 E5/2` },
    },
    form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'glass', drums: true }, { part: 'A', tune: 'ocarina', second: 'glass', drums: true }, { part: 'B', tune: 'musicbox', drums: false }],
  },
}

export const TRACKS = { wander, parade, tide, tiptoe, jig, glade, heath, flats, clockwork, automata } satisfies Record<string, Track>
export type TrackName = keyof typeof TRACKS

/** What is played in each land, in the order of REGIONS. */
export const LANDS: readonly TrackName[] = ['parade', 'tide', 'tiptoe', 'jig', 'glade', 'heath', 'flats', 'clockwork', 'automata']
/** Every town sounds like home. */
export const TOWN: TrackName = 'wander'

export const beatsOf = (v: Version, meter: number): number => v.form.reduce((n, f) => n + v.parts[f.part].bars * meter, 0)
