import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'

// What is heard below ground (world/dungeons).

const note = (n: number) => 523.25 * 2 ** (n / 12), any = (a: number, b: number) => a + Math.random() * (b - a)
/** The crypt's six bells, a scale in which no two are wrong together. */
const BELLS = [-12, -10, -7, -5, -3, 0]
/** A bell with some size to it: the hum under it, the note, and those above that die first. */
const toll = (s: Synth, n: number, long: number, vol: number, at = 0) => { const f = note(n); s.tone({ from: f / 2, long: long * 1.3, vol: vol * 0.45, at, attack: 0.01 }); s.tone({ from: f, long, vol, at }); s.tone({ from: f * 1.19, long: long * 0.7, vol: vol * 0.3, at }); s.tone({ from: f * 2, long: long * 0.5, vol: vol * 0.35, at }); s.tone({ from: f * 3.01, long: long * 0.22, vol: vol * 0.2, at }) }
const thud = (s: Synth, vol: number, at = 0) => { s.tone({ from: 130, to: 48, long: 0.16, vol, at }); s.hiss({ from: 500, to: 200, q: 0.8, long: 0.09, vol: vol * 0.5, at }) }
/** A long hinge, or the back of a door that would rather lie still. */
const groan = (s: Synth, from: number, to: number, long: number, vol: number, at = 0) => s.tone({ type: 'sawtooth', from, to, long, vol, at, attack: long * 0.3, waver: [11, 0.05], soft: 900 })

export const deep: Noises = {
  ...Object.fromEntries(BELLS.map((n, i) => [`bell${i}`, (s: Synth) => toll(s, n, 1.9, 0.16)])),
  // The wrong one: all the wind goes out of it.
  thunk: s => { s.tone({ type: 'triangle', from: 210, to: 150, long: 0.12, vol: 0.24 }); s.hiss({ from: 900, q: 1.5, long: 0.05, vol: 0.16 }) },
  peal: s => { for (let i = 0; i < 12; i++) toll(s, BELLS[(i * 5) % 6] + (i > 5 ? 12 : 0), 1.3, 0.085, i * 0.105) },
  // The water comes up in bubbles, and goes down as in a bath.
  flood: s => { s.hiss({ from: 300, to: 1300, q: 0.6, long: 1.7, vol: 0.32, attack: 0.5 }); for (let i = 0; i < 13; i++) s.tone({ from: any(260, 420) + i * 26, to: any(520, 760) + i * 34, long: 0.08, vol: 0.085, at: 0.12 + i * 0.12 }) },
  drain: s => { s.hiss({ from: 1300, to: 260, q: 0.6, long: 1.5, vol: 0.28, attack: 0.2 }); for (let i = 0; i < 7; i++) s.tone({ from: 420 - i * 34, to: 210 - i * 14, long: 0.13, vol: 0.12, at: 1.05 + i * 0.1 }) },
  flutter: s => { for (let i = 0; i < 9; i++) s.hiss({ from: any(1500, 2600), q: 1.1, long: 0.035, vol: 0.24 - i * 0.018, at: i * 0.052, attack: 0.008 }) },
  // A candle takes, and says so.
  catch: s => { s.hiss({ from: 900, to: 2600, q: 0.8, long: 0.12, vol: 0.055, attack: 0.02 }); s.bell(note([0, 3, 5, 7, 10, 12][Math.floor(Math.random() * 6)] + 12), 0.5, 0.03, 0.03) },
  chatter: s => { for (let i = 0; i < 17; i++) s.tone({ type: 'square', from: any(900, 1500), long: 0.018, vol: 0.05, at: i * 0.062 + any(0, 0.02), soft: 2600 }) },
  tick: s => { s.tone({ type: 'triangle', from: 320, to: 250, long: 0.05, vol: 0.13 }); s.hiss({ from: 3200, q: 2, long: 0.025, vol: 0.055 }) },
  stampdown: s => { thud(s, 0.3); s.tone({ type: 'triangle', from: 640, to: 610, long: 0.35, vol: 0.06, at: 0.01 }); s.hiss({ from: 4200, to: 1500, q: 0.6, long: 0.45, vol: 0.12, attack: 0.03, at: 0.09 }) },
  singe: s => { s.hiss({ from: 5200, to: 1800, q: 0.7, long: 0.5, vol: 0.24 }); [[7, 0], [12, 0.07], [9, 0.17]].forEach(([n, at]) => s.tone({ type: 'triangle', from: note(n), to: note(n + 3), long: 0.08, vol: 0.12, at })) },
  yawn: s => { s.voice({ from: 82, to: 58, long: 1.7, vol: 0.5, bands: [[320, 780, 5, 1], [820, 1180, 7, 0.5]] }); s.hiss({ from: 300, to: 900, q: 1, long: 1.4, vol: 0.12, attack: 0.6 }) },
  rap: s => { for (const at of [0, 0.13]) { s.tone({ type: 'triangle', from: 260, to: 170, long: 0.075, vol: 0.32, at }); s.hiss({ from: 1100, q: 1.4, long: 0.03, vol: 0.14, at }) } },
  unbar: s => { groan(s, 110, 250, 0.7, 0.13); groan(s, 190, 140, 0.55, 0.1, 0.62); s.hiss({ from: 700, q: 0.8, long: 0.2, vol: 0.1, at: 0.7 }) },
  // Its one word, on two small pipes with a breath in them: a third down.
  cuckoo: s => { for (const [n, at, long] of [[9, 0, 0.2], [5, 0.3, 0.34]] as const) { s.tone({ type: 'triangle', from: note(n), long, vol: 0.2, at, attack: 0.02 }); s.tone({ from: note(n + 12), long: long * 0.7, vol: 0.05, at, attack: 0.02 }); s.hiss({ from: note(n) * 2, q: 3, long: 0.08, vol: 0.06, at }) } },
  gulp: s => { s.tone({ from: 330, to: 92, long: 0.15, vol: 0.32 }); s.tone({ from: 140, to: 230, long: 0.09, vol: 0.16, at: 0.17 }) },
  depart: s => { s.bell(note(12), 0.5, 0.08); s.tone({ type: 'triangle', from: 62, to: 150, long: 0.95, vol: 0.24, attack: 0.2, at: 0.1 }); s.hiss({ from: 240, to: 800, q: 0.7, long: 0.9, vol: 0.13, attack: 0.3, at: 0.1 }) },
  halt: s => { s.tone({ type: 'triangle', from: 150, to: 60, long: 0.35, vol: 0.24 }); thud(s, 0.3, 0.3); s.bell(note(12), 0.6, 0.08, 0.34); s.bell(note(7), 0.8, 0.08, 0.5) },
  clack: s => { for (const at of [0, 0.085]) { s.hiss({ from: 1900, q: 2.5, long: 0.03, vol: 0.13, at }); s.tone({ from: 190, to: 130, long: 0.045, vol: 0.12, at }) } },
  stamped: s => { groan(s, 300, 420, 0.16, 0.07); thud(s, 0.4, 0.22); s.bell(note(16), 0.6, 0.09, 0.36) },
  drink: s => { for (let i = 0; i < 4; i++) s.tone({ from: 300 + i * 40, to: 620 + i * 60, long: 0.085, vol: 0.16, at: i * 0.17 }); [0, 4, 7, 12].forEach((n, i) => s.bell(note(n), 1.1, 0.1, 0.72 + i * 0.09)) },
  crumble: s => { for (let i = 0; i < 9; i++) thud(s, any(0.1, 0.24), i * 0.07 + any(0, 0.04)); s.hiss({ from: 1600, to: 300, q: 0.5, long: 0.9, vol: 0.24, attack: 0.02 }); [7, 11, 14, 19].forEach((n, i) => s.bell(note(n), 0.7, 0.07, 0.75 + i * 0.07)) },
  triumph: s => { for (const [n, at, long] of [[0, 0, 0.12], [0, 0.14, 0.12], [0, 0.28, 0.12], [5, 0.42, 0.3], [4, 0.74, 0.12], [5, 0.88, 0.12], [12, 1.02, 0.8]] as const) for (const over of [0, -5, -12]) s.tone({ type: over ? 'triangle' : 'square', from: note(n + over - 5), long, vol: over ? 0.1 : 0.06, at, attack: 0.012, soft: 2200, held: true }) },
}
