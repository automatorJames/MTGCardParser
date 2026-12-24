// Music as data. A track is a few parts, each some bars long, and the order they are played in. Each land is to have a
// track of its own one day: that is one more entry in TRACKS, and a line in trackFor.

/** One note: how many beats into the part it starts, how many it lasts, and its pitch as a MIDI number. */
export interface Note { at: number; beats: number; pitch: number }

export type Voice = 'musicbox' | 'ocarina' | 'pluck' | 'bass' | 'bells'

export interface Part {
  bars: number
  /** Two chords to a bar, or one held through it. */
  chords: string[]
  tune: string
  /** A second line over or under the tune, if there is one. */
  second?: string
}

export interface Track {
  /** Beats a minute, and how late the second half of a beat falls: 0.5 is even, 0.67 a full swing. */
  tempo: number
  swing: number
  parts: Record<string, Part>
  /** What is played, one after another and round again, and who has the tune in each. */
  form: { part: string; tune: Voice; second?: Voice; drums: boolean }[]
}

const STEPS: Record<string, number> = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 11 }

export function pitchOf(name: string): number {
  const m = /^([A-G])([#b]?)(\d)$/.exec(name)
  if (!m) throw new Error(`no such note: ${name}`)
  return 12 * (Number(m[3]) + 1) + STEPS[m[1]] + (m[2] === '#' ? 1 : m[2] === 'b' ? -1 : 0)
}

/** Reads a line such as "E5/.75 G5/.25 C6 _ | ...": a note and its beats, one if not said, with _ for a rest and a bar line that must fall on the bar. */
export function readTune(line: string): Note[] {
  const notes: Note[] = []
  let at = 0
  line.trim().split('|').forEach((bar, n) => {
    for (const word of bar.trim().split(/\s+/)) {
      const [name, long] = word.split('/'), beats = long === undefined ? 1 : Number(long)
      if (!(beats > 0)) throw new Error(`bad length: ${word}`)
      if (name !== '_') notes.push({ at, beats, pitch: pitchOf(name) })
      at += beats
    }
    if (Math.abs(at - (n + 1) * 4) > 1e-6) throw new Error(`bar ${n + 1} is ${at - n * 4} beats long`)
  })
  return notes
}

const CHORDS: Record<string, number[]> = { '': [0, 4, 7], m: [0, 3, 7], 7: [0, 4, 7, 10], m7: [0, 3, 7, 10], maj7: [0, 4, 7, 11], m6: [0, 3, 7, 9] }

/** The root of a chord such as "Am7", from 0 for C, and the notes over it. */
export function readChord(name: string): { root: number; over: number[] } {
  const m = /^([A-G])([#b]?)(.*)$/.exec(name)
  if (!m || !(m[3] in CHORDS)) throw new Error(`no such chord: ${name}`)
  return { root: (pitchOf(`${m[1]}${m[2]}4`) + 12) % 12, over: CHORDS[m[3]] }
}

/** Out for a stroll with a sandwich: a skipping tune that keeps nearly tripping over its own feet. */
const wander: Track = {
  tempo: 112,
  swing: 0.6,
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
}

export const TRACKS = { wander } satisfies Record<string, Track>
export type TrackName = keyof typeof TRACKS

/** What to play in a land. All have the one track for now. */
export function trackFor(_region: number): TrackName { return 'wander' }

export const beatsOf = (t: Track): number => t.form.reduce((n, f) => n + t.parts[f.part].bars * 4, 0)
/** When a beat falls, in seconds from the start, once swung. */
export function whenIs(t: Track, beat: number): number {
  const whole = Math.floor(beat), part = beat - whole
  return ((whole + (part < 0.5 ? part * 2 * t.swing : t.swing + (part - 0.5) * 2 * (1 - t.swing))) * 60) / t.tempo
}
