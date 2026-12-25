import type { Kind } from './kinds.ts'
import type { Synth } from './synth.ts'

// The first two beats of a showdown, before its tune comes in: who it is that has sat down. All of them are the dominant of
// the key, in one costume or another, so that whatever it is, the tune answers it. The stronger they are, the more there is under it.

const DOMINANT = 7, LEADING = 11, SUPERTONIC = 14, SEVENTH = 17, NINTH = 20

/** home is the note that comes home, as a MIDI number, up from which the rest is counted; beat is how long one is. */
type Sting = (s: Synth, at: (semitones: number) => number, beat: number) => void
export const STINGS: Record<Kind, Sting> = {
  // A growl with two notes to it, and a sniff.
  beast: (s, at, b) => {
    for (const [n, t, long] of [[DOMINANT - 12, 0, b * 0.8], [NINTH - 24, b, b * 0.45], [DOMINANT - 12, b * 1.5, b * 0.45]]) s.tone({ type: 'sawtooth', from: at(n) * 1.03, to: at(n) * 0.97, long, vol: 0.13, attack: 0.03, at: t, soft: 700, waver: [23, 0.02], held: true })
    s.hiss({ from: 900, to: 1500, q: 2, long: 0.1, vol: 0.06, at: b * 0.85, attack: 0.03 })
  },
  // It breathes in, and then it doesn't breathe in.
  dragon: (s, at, b) => {
    s.hiss({ from: 260, to: 1300, q: 0.8, long: b * 1.1, vol: 0.12, attack: b * 0.7 })
    for (const [n, vol] of [[DOMINANT - 24, 0.17], [DOMINANT - 12, 0.1], [SUPERTONIC - 12, 0.06]]) s.tone({ type: 'sawtooth', from: at(n) * 0.94, to: at(n), long: b * 1.95, vol, attack: b * 0.5, soft: 620, held: true })
    s.tone({ from: 95, to: 42, long: 0.45, vol: 0.24, at: b })
  },
  // Two bells that ought not to be so close together.
  grave: (s, at, b) => {
    for (const [n, t] of [[NINTH, 0], [DOMINANT + 12, b * 0.75], [LEADING, b * 1.5]]) { s.tone({ from: at(n), long: 1.1, vol: 0.1, at: t, attack: 0.008, waver: [5, 0.008] }); s.tone({ from: at(n) * 2.76, long: 0.4, vol: 0.016, at: t }) }
    s.tone({ from: at(DOMINANT - 12), long: b * 2, vol: 0.12, attack: b * 0.6 })
  },
  // A bugle, who has only the one chord but means it.
  knight: (s, at, b) => { for (const [n, t, long] of [[DOMINANT, 0, 0.4], [DOMINANT, 0.5, 0.2], [DOMINANT, 0.75, 0.2], [LEADING, 1, 0.42], [SUPERTONIC, 1.5, 0.45]]) s.tone({ pulse: 0.3, from: at(n), long: long * b, vol: 0.12, attack: 0.015, at: t * b, soft: 1700, held: true }) },
  // A ratchet, going round the chord a cog at a time.
  machine: (s, at, b) => { [DOMINANT, LEADING, SUPERTONIC, SEVENTH, NINTH, SEVENTH, SUPERTONIC, LEADING].forEach((n, i) => { s.tone({ pulse: 0.25, from: at(n), long: 0.07, vol: 0.12, at: (i * b) / 4, soft: 1600, held: true }); s.hiss({ from: i % 2 ? 2400 : 3200, q: 6, long: 0.03, vol: 0.07, at: (i * b) / 4 }) }) },
  // A chord with its fifth pulled up, which might turn into anything.
  spell: (s, at, b) => { [DOMINANT, LEADING, 15, DOMINANT + 12, LEADING + 12, 27].forEach((n, i) => s.bell(at(n), 0.7, 0.085, (i * b) / 4)); s.tone({ from: at(SUPERTONIC), long: b * 0.6, vol: 0.09, attack: 0.05, at: b * 1.4, waver: [7, 0.012] }) },
  // Up over one wave and down behind it.
  sea: (s, at, b) => {
    [DOMINANT - 12, LEADING - 12, 2, 5, 8, 5, 2, LEADING - 12].forEach((n, i) => s.tone({ type: 'triangle', from: at(n), long: 0.6, vol: 0.13 - Math.abs(i - 4) * 0.012, at: (i * b) / 4 }))
    for (let i = 0; i < 3; i++) s.tone({ from: 320 + i * 90, to: 640 + i * 160, long: 0.07, vol: 0.05, at: b * (1.1 + i * 0.22) })
    s.hiss({ from: 380, to: 900, q: 0.8, long: b * 1.8, vol: 0.05, attack: b * 0.9 })
  },
  // Somebody falls over the marimba on the way in.
  rowdy: (s, at, b) => { [DOMINANT, 6, DOMINANT, 8, DOMINANT, LEADING].forEach((n, i) => { const t = [0, 0.25, 0.5, 1, 1.25, 1.5][i] * b; s.tone({ from: at(n), long: 0.3, vol: 0.2, at: t }); s.tone({ from: at(n) * 4, long: 0.06, vol: 0.05, at: t }); s.tone({ from: 190, to: 90, long: 0.09, vol: i % 3 ? 0.08 : 0.16, at: t }) }) },
  // A trill, and wings under it.
  air: (s, at, b) => {
    for (let i = 0; i < 6; i++) s.tone({ from: at(i % 2 ? NINTH : DOMINANT + 12), long: 0.16, vol: 0.1, attack: 0.02, at: (i * b) / 6 })
    for (const [n, t, long] of [[SEVENTH, 1, 0.5], [SUPERTONIC, 1.5, 0.55]]) s.tone({ from: at(n), long: long * b + 0.1, vol: 0.14, attack: 0.03, at: t * b, waver: [5, 0.006] })
    for (const t of [0, 0.5, 1, 1.5]) s.hiss({ from: 500, to: 1100, q: 0.9, long: 0.16, vol: 0.07, attack: 0.06, at: t * b })
  },
  // A knock on a hollow log, and an old recorder.
  wood: (s, at, b) => {
    for (const [n, t, long] of [[DOMINANT, 0, 0.7], [SUPERTONIC, 0.75, 0.25], [LEADING, 1, 0.45], [DOMINANT, 1.5, 0.45]]) { s.tone({ from: at(n), long: long * b + 0.08, vol: 0.17, attack: 0.035, at: t * b, waver: [4.6, 0.006] }); s.hiss({ from: at(n) * 2, q: 3, long: 0.08, vol: 0.04, attack: 0.02, at: t * b }) }
    for (const t of [0, 1]) s.tone({ from: 430, to: 330, long: 0.07, vol: 0.12, at: t * b })
  },
}

/** Each beside the others, so that none is louder: measured (README). */
export const EVEN: Record<Kind, number> = { beast: 1.19, dragon: 0.65, grave: 1.07, knight: 1.14, machine: 1.64, spell: 1.17, sea: 1.35, rowdy: 0.92, air: 1.4, wood: 1.16 }

const hz = (pitch: number) => 440 * 2 ** ((pitch - 69) / 12)

/** by plays the flourish, to be made as loud as EVEN says, and s what is under it. root is what the key begins on, from 0 for C; grade how strong they are, up to 6. It lasts two beats, and the tune comes in on the third. */
export function sting(by: Synth, s: Synth, kind: Kind, root: number, grade: number, beat: number) {
  const home = 57 + ((root - 57 + 120) % 12), at = (n: number) => hz(home + n)
  STINGS[kind](by, at, beat)
  // From somebody of size on, a drum and a low note; from the strongest, a roll up to the tune.
  if (grade > 2) { s.tone({ from: 120, to: 48, long: 0.3, vol: 0.09 * (grade - 1) }); s.tone({ type: 'triangle', from: hz(home + DOMINANT - 24), long: beat * 1.6, vol: 0.05 * (grade - 1), attack: 0.01 }) }
  if (grade > 4) for (let i = 0; i < 6; i++) s.tone({ from: 125, to: 62, long: 0.12, vol: 0.05 + i * 0.022, at: beat * (1.25 + i * 0.125) })
}

/** What ends it as the two pick up their cards: the dominant and home, each voice going to the nearest note. */
export function cadence(s: Synth, root: number, grade: number) {
  const home = 57 + ((root - 57 + 120) % 12), chord = (notes: number[], at: number, long: number, vol: number) => { for (const n of notes) s.tone({ type: 'triangle', from: hz(home + n), long, vol, at, attack: 0.008 }) }
  const low = (n: number, at: number, long: number) => { s.tone({ type: 'triangle', from: hz(home + n - 24), long, vol: 0.1 + grade * 0.015, at }); s.tone({ from: hz(home + n - 24), long, vol: 0.08 + grade * 0.011, at }) }
  low(DOMINANT, 0, 0.3); low(12, 0.34, 1.1)
  if (grade < 2) { chord([LEADING], 0, 0.22, 0.13); chord([12], 0.34, 0.7, 0.13); return }
  // The leading note goes up, the seventh down, and the fifth stays where it is.
  chord([DOMINANT, LEADING, SUPERTONIC, SEVENTH], 0, 0.28, 0.06)
  chord([DOMINANT, 12, 12, 15], 0.34, 1.3, 0.06)
  if (grade > 2) for (const [at, vol] of [[0, 0.1], [0.34, 0.2]]) { s.tone({ from: 125, to: 50, long: 0.32, vol, at }); if (grade > 3) s.hiss({ type: 'highpass', from: 5200, long: at ? 0.8 : 0.1, vol: 0.02, at }) }
}
