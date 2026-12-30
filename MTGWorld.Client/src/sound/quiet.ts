import type { Track } from './score.ts'

// What is heard where one sits and thinks, or is under a roof: a few soft notes with a great deal of silence between them. No
// drums, nothing that calls for attention, and no tune to be caught by.

/** A lamp, a chair, and somebody two rooms off who plays the piano when they think of it. */
const lamplight: Track = {
  tempo: 60, swing: 0.5, meter: 4, backing: 'lamp', vol: 0.5,
  parts: {
    A: {
      bars: 16,
      chords: ['Cmaj7', 'Cmaj7', 'Fmaj7', 'Fmaj7', 'Am7', 'Am7', 'Dm7', 'G7', 'Cmaj7', 'Cmaj7', 'Fmaj7', 'Fmaj7', 'Dm7', 'Dm7', 'G7', 'Cmaj7'],
      tune: `_ E5 G5/2 | _/4 | _ A5 E5/2 | _/4 | _ C5 E5/2 | _/3 G5 | F5/3 _ | _/2 D5/2 | E5/3 _ | _/4 | _ C5 A5/2 | _/3 E5 | F5/3 _ | _/2 A4/2 | _ B4 D5/2 | C5/3 _`,
    },
    B: {
      bars: 16,
      chords: ['Fmaj7', 'Fmaj7', 'Em7', 'Em7', 'Dm7', 'Dm7', 'Cmaj7', 'Cmaj7', 'Fmaj7', 'Fmaj7', 'Em7', 'Am7', 'Dm7', 'Dm7', 'G7', 'G7'],
      tune: `A5/3 _ | _/4 | G5/3 _ | _/3 D5 | F5/3 _ | _/4 | E5/3 _ | _/3 B4 | _ C5 E5/2 | _/4 | _ B4 D5/2 | C5/3 _ | _ A4 F5/2 | _/4 | D5/3 _ | _/2 B4 _`,
    },
  },
  form: [{ part: 'A', tune: 'felt', drums: false }, { part: 'B', tune: 'felt', drums: false }, { part: 'A', tune: 'glass', drums: false }, { part: 'B', tune: 'felt', drums: false }],
  night: {
    tempo: 54, backing: 'lamp', vol: 0.5,
    parts: {
      A: {
        bars: 16,
        chords: ['Am7', 'Am7', 'Fmaj7', 'Fmaj7', 'Dm7', 'Dm7', 'E7', 'E7', 'Am7', 'Am7', 'Fmaj7', 'Fmaj7', 'Dm7', 'E7', 'Am7', 'Am7'],
        tune: `_ C5 E5/2 | _/4 | _ A4 E5/2 | _/4 | F5/3 _ | _/4 | _ B4 D5/2 | _/4 | C5/3 _ | _/4 | _ E5 A5/2 | _/4 | F5/3 _ | _/2 B4/2 | A4/3 _ | _/3 E5`,
      },
      B: {
        bars: 16,
        chords: ['Fmaj7', 'Fmaj7', 'Cmaj7', 'Cmaj7', 'Dm7', 'Dm7', 'Am7', 'Am7', 'Fmaj7', 'Fmaj7', 'Cmaj7', 'Cmaj7', 'Dm7', 'Dm7', 'E7', 'E7'],
        tune: `A5/3 _ | _/4 | G5/3 _ | _/4 | _ D5 F5/2 | _/4 | E5/3 _ | _/4 | _ C5 A5/2 | _/4 | G5/3 _ | _/3 E5 | F5/3 _ | _/4 | _ D5 B4/2 | _/3 E5`,
      },
    },
    form: [{ part: 'A', tune: 'felt', drums: false }, { part: 'B', tune: 'glass', drums: false }, { part: 'A', tune: 'felt', drums: false }, { part: 'B', tune: 'felt', drums: false }],
  },
}

/** Down below: a drop here and there, and the dark taking its time to answer. */
const below: Track = {
  tempo: 66, swing: 0.5, meter: 4, backing: 'cave', vol: 0.5,
  parts: {
    A: {
      bars: 16,
      chords: ['Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'Gm7', 'Gm7', 'A7', 'A7', 'Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'Gm7', 'A7', 'Dm', 'Dm'],
      tune: `_ D5 A5/2 | _/4 | _ F5 D5/2 | _/4 | Bb5/2 G5 _ | _/4 | _/2 E5/2 | C#5/3 _ | _ A4 F5/2 | _/4 | A5/2 F5 _ | _/3 D5 | _ Bb4 D5/2 | C#5/3 _ | D5/3 _ | _/3 A4`,
    },
    B: {
      bars: 16,
      chords: ['Gm7', 'Gm7', 'Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'F', 'F', 'Gm7', 'Gm7', 'Dm', 'Dm', 'Bbmaj7', 'Gm7', 'A7', 'A7'],
      tune: `Bb5/3 _ | _/3 D5 | A5/3 _ | _/4 | _ F5 D5/2 | _/4 | C5/3 _ | _/3 A5 | G5/2 Bb5 _ | _/4 | _ D5 F5/2 | _/4 | D5/3 _ | _/2 Bb4/2 | A4/3 _ | _/2 C#5 E5`,
    },
  },
  form: [{ part: 'A', tune: 'glass', drums: false }, { part: 'B', tune: 'felt', drums: false }, { part: 'A', tune: 'felt', drums: false }, { part: 'B', tune: 'glass', drums: false }],
  night: {
    tempo: 60, backing: 'cave', vol: 0.5,
    parts: {
      A: {
        bars: 16,
        chords: ['Dm', 'Dm', 'Gm7', 'Gm7', 'Dm', 'Dm', 'A7', 'A7', 'Bbmaj7', 'Bbmaj7', 'Gm7', 'Gm7', 'A7', 'A7', 'Dm', 'Dm'],
        tune: `_ A4 D5/2 | _/4 | Bb4/3 _ | _/4 | _ D5 F5/2 | _/4 | E5/3 _ | _/4 | _ D5 A5/2 | _/4 | G5/3 _ | _/4 | E5/3 _ | _/2 C#5/2 | D5/3 _ | _/3 A4`,
      },
      B: {
        bars: 16,
        chords: ['Bbmaj7', 'Bbmaj7', 'F', 'F', 'Gm7', 'Gm7', 'Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'Gm7', 'Gm7', 'A7', 'A7', 'A7', 'A7'],
        tune: `D5/3 _ | _/4 | C5/3 _ | _/4 | _ D5 Bb5/2 | _/4 | A5/3 _ | _/4 | F5/3 _ | _/4 | _ D5 G5/2 | _/4 | E5/3 _ | _/4 | _/2 C#5/2 | _/3 E5`,
      },
    },
    form: [{ part: 'A', tune: 'glass', drums: false }, { part: 'B', tune: 'glass', drums: false }, { part: 'A', tune: 'felt', drums: false }, { part: 'B', tune: 'felt', drums: false }],
  },
}

/** Out in the wild after dark: a music box somebody has left wound up a long way off, which has forgotten most of its tune. By day nobody hears it. */
const wilds: Track = {
  tempo: 50, swing: 0.5, meter: 4, backing: 'dread', vol: 1.2,
  parts: {
    A: {
      bars: 16,
      chords: ['Am', 'Am', 'Am', 'Am', 'Fm', 'Fm', 'Am', 'Am', 'Bbmaj7', 'Bbmaj7', 'Am', 'Am', 'E7', 'E7', 'Am', 'Am'],
      tune: `E5 C5 A4/2 | _/4 | _ E5/2 D#5/.5 E5/.5 | _/4 | F5 C5 Ab4/2 | _/4 | _ E5 C5/2 | _/4 | _ D5 Bb4/2 | _/4 | C5/3 _ | _/4 | _ G#4 B4/2 | _/4 | A4/3 _ | _/3 E5`,
    },
    B: {
      bars: 16,
      chords: ['Dm', 'Dm', 'Am', 'Am', 'Fm', 'Fm', 'E7', 'E7', 'Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'E7', 'E7', 'E7', 'E7'],
      tune: `F5 D5 A4/2 | _/4 | _ E5 C5/2 | _/4 | _ Ab5 F5/2 | _/4 | G#5/2 E5 _ | _/4 | A5 F5 D5/2 | _/4 | _ F5 D5/2 | _/4 | B4 D5 G#4/2 | _/4 | _/4 | _/3 B4`,
    },
  },
  form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'glass', drums: false }],
  night: {
    tempo: 44, backing: 'dread', vol: 1.2,
    parts: {
      A: {
        bars: 16,
        chords: ['Am', 'Am', 'Am', 'Am', 'Fm', 'Fm', 'Am', 'Am', 'Bbmaj7', 'Bbmaj7', 'Am', 'Am', 'E7', 'E7', 'Am', 'Am'],
        tune: `_/4 | _ E5 C5/2 | _/4 | _/2 D#5/.5 E5/1.5 | _/4 | _ C5 Ab4/2 | _/4 | _/4 | _ D5 Bb4/2 | _/4 | _/4 | C5/3 _ | _/4 | _ G#4 B4/2 | _/4 | A4/3 _`,
      },
      B: {
        bars: 16,
        chords: ['Dm', 'Dm', 'Am', 'Am', 'Fm', 'Fm', 'E7', 'E7', 'Dm', 'Dm', 'Bbmaj7', 'Bbmaj7', 'E7', 'E7', 'E7', 'E7'],
        tune: `_/4 | F5 D5 A4/2 | _/4 | _/4 | _ Ab5 F5/2 | _/4 | _/4 | G#5/3 _ | _/4 | _ F5 D5/2 | _/4 | _ D5 Bb4/2 | _/4 | _/4 | _ B4 G#4/2 | _/4`,
      },
    },
    form: [{ part: 'A', tune: 'musicbox', drums: false }, { part: 'B', tune: 'glass', drums: false }],
  },
}

export const QUIET = { lamplight, below, wilds } satisfies Record<string, Track>
