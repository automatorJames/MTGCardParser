import { type Clock, swing } from './clock.ts'
import { type Backing, readChord, readTune, type Track, type Version, type Voice } from './score.ts'
import type { Synth } from './synth.ts'

// Plays a track, a little ahead of time, for as long as it is asked to.

const hz = (pitch: number) => 440 * 2 ** ((pitch - 69) / 12)

function play(s: Synth, v: Voice, pitch: number, t: number, long: number, vol: number) {
  const f = hz(pitch)
  switch (v) {
    case 'musicbox': s.bell(f, 1.1, vol, 0, t); break
    case 'bells': s.bell(f * 2, 1.6, vol * 0.5, 0, t); break
    case 'ocarina':
      s.tone({ from: f, long: long * 0.95 + 0.08, vol: vol * 0.85, attack: 0.045, waver: [5.2, 0.006] }, t)
      s.tone({ type: 'triangle', from: f, long: long * 0.9 + 0.06, vol: vol * 0.3, attack: 0.05 }, t)
      s.hiss({ from: f * 2, q: 3, long: 0.09, vol: vol * 0.22, attack: 0.02 }, t)
      break
    case 'pluck':
      s.tone({ type: 'triangle', from: f, long: 0.38, vol: vol * 1.1 }, t)
      s.tone({ from: f * 2, long: 0.12, vol: vol * 0.3 }, t)
      break
    case 'flute':
      s.tone({ from: f, long: long * 0.95 + 0.12, vol: vol * 0.8, attack: 0.06, waver: [4.6, 0.005] }, t)
      s.tone({ from: f * 2, long: long * 0.8 + 0.08, vol: vol * 0.16, attack: 0.05 }, t)
      s.hiss({ from: f * 1.5, q: 1.5, long: 0.14, vol: vol * 0.3, attack: 0.03 }, t)
      break
    case 'whistle':
      // It slides up to a note, as anyone's does.
      s.tone({ from: f * 0.965, to: f, long: 0.09, vol: vol * 0.3, attack: 0.03 }, t)
      s.tone({ from: f, long: long * 1.05 + 0.15, vol: vol * 0.72, attack: 0.08, waver: [5.6, 0.009] }, t)
      break
    case 'horn':
      for (const [n, v] of [[0.5, 0.5], [1, 0.42], [1.5, 0.14], [2, 0.1]]) s.tone({ from: f * n, long: long * 0.9 + 0.12, vol: vol * v, attack: 0.05 }, t)
      break
    case 'bassoon':
      // An octave down, and all odd partials, which is what makes it comical.
      for (const [n, v] of [[0.5, 0.62], [1.5, 0.3], [2.5, 0.16], [3.5, 0.07]]) s.tone({ from: f * n, long: Math.min(long, 1.2) * 0.85 + 0.08, vol: vol * v, attack: 0.022 }, t)
      break
    case 'marimba':
      s.tone({ from: f, long: 0.42, vol: vol * 1.1 }, t)
      s.tone({ from: f * 4, long: 0.08, vol: vol * 0.32 }, t)
      s.tone({ from: f * 0.5, long: 0.26, vol: vol * 0.3 }, t)
      break
    case 'harp':
      s.tone({ type: 'triangle', from: f, long: 1.15, vol: vol * 0.95 }, t)
      s.tone({ from: f * 2, long: 0.5, vol: vol * 0.22 }, t)
      break
    case 'felt':
      // A piano with a cloth over its strings.
      s.tone({ from: f, long: 2.2, vol: vol * 0.8, attack: 0.014 }, t)
      s.tone({ type: 'triangle', from: f, long: 0.9, vol: vol * 0.22, attack: 0.01 }, t)
      s.tone({ from: f * 2, long: 0.6, vol: vol * 0.08, attack: 0.01 }, t)
      break
    case 'chip':
      // An old game machine, with the edge taken off it.
      s.tone({ pulse: 0.25, from: f, long: Math.min(long, 1.4) * 0.86 + 0.03, vol: vol * 0.5, attack: 0.01, soft: Math.min(2600, f * 3.2), held: true }, t)
      break
    case 'glass':
      s.tone({ from: f, long: 2.8, vol: vol * 0.7, attack: 0.012 }, t)
      s.tone({ from: f * 2.76, long: 0.9, vol: vol * 0.1 }, t)
      s.tone({ from: f * 1.003, long: 2.4, vol: vol * 0.3, attack: 0.02 }, t)
      break
  }
}

const bass = (s: Synth, pitch: number, t: number, vol: number, long = 0.45) => {
  s.tone({ type: 'triangle', from: hz(pitch), long: long * 0.9, vol }, t)
  s.tone({ from: hz(pitch), long: long * 1.1, vol: vol * 0.8 }, t)
}
const pad = (s: Synth, pitches: number[], t: number, long: number, vol: number) => {
  for (const p of pitches) for (const off of [0.997, 1.004]) s.tone({ type: 'triangle', from: hz(p) * off, long: long * 1.5, vol, attack: long * 0.45 }, t)
}

/** A chord cut short. */
const stab = (s: Synth, over: number[], t: number, vol: number) => over.forEach(p => s.tone({ type: 'triangle', from: hz(p), long: 0.12, vol, attack: 0.008 }, t))

/** One chord's worth: where the bass lies, the notes of the chord in the middle of the keyboard, how many beats it lasts, and whether it is only the last one again within the bar; and same, whether it is, even from the bar before. */
interface Under { low: number; over: number[]; span: number; again: boolean; second: number; same: boolean }
/** Plays something at a moment, with a beat now so many seconds long. */
type Do = (s: Synth, t: number, beat: number) => void
/** What each way of playing does with a chord; each entry is a beat within it and what is played there. */
const BACKINGS: Record<Backing, (u: Under) => [number, Do][]> = {
  // Oom on the beat, and pah after it: the root, then its fifth when the chord stays.
  stroll: ({ low, over, again }) => [[0, (s, t) => bass(s, again ? low - 5 : low, t, 0.2)], [1, (s, t) => over.forEach((p, n) => play(s, 'pluck', p, t + n * 0.012, 0, 0.05))]],
  march: ({ low, over, again }) => [[0, (s, t) => bass(s, again ? low - 5 : low, t, 0.21, 0.3)], ...[0.5, 1, 1.5].map((b): [number, Do] => [b, (s, t) => over.forEach(p => s.tone({ type: 'triangle', from: hz(p), long: 0.13, vol: b === 1 ? 0.05 : 0.028 }, t))])],
  // Up over the wave and down the other side.
  waltz: ({ low, over, again }) => [[0, (s, t) => bass(s, again ? low + 7 : low, t, 0.17, 0.9)], ...[0, 1, 2, over.length - 1, 1].map((n, i): [number, Do] => [0.5 + i * 0.5, (s, t) => play(s, 'harp', over[n] + (n === 0 && i ? 12 : 0), t, 0, 0.055)])],
  tiptoe: ({ low, over, again, second }) => [[0, (s, t) => bass(s, again ? low - 5 : low, t, 0.2, 0.17)], [1, (s, t) => bass(s, low + second, t, 0.15, 0.15)], [1.5, (s, t) => over.forEach(p => s.tone({ type: 'triangle', from: hz(p), long: 0.09, vol: 0.036 }, t))]],
  dance: ({ low, over, again }) => [[0, (s, t) => bass(s, low, t, 0.21, 0.26)], [1, (s, t) => bass(s, again ? low - 5 : low + 7, t, 0.17, 0.22)], ...[0.5, 1.5].map((b): [number, Do] => [b, (s, t) => over.forEach(p => play(s, 'marimba', p, t, 0, 0.032))])],
  folk: ({ low, over, again }) => [[0, (s, t) => bass(s, again ? low - 5 : low, t, 0.17, 0.6)], ...[0, 1, 2].map((n): [number, Do] => [0.5 + n * 0.5, (s, t) => play(s, 'harp', over[n] + (again && n === 2 ? 12 : 0), t, 0, 0.062)])],
  hush: ({ low, over, span, again }) => [[0, (s, t, beat) => { pad(s, over, t, span * beat, 0.014); if (!again) bass(s, low, t, 0.1, 2.4) }]],
  glass: ({ low, over, span }) => [[0, (s, t, beat) => { pad(s, [low + 12, ...over], t, span * beat, 0.013); bass(s, low, t, 0.08, 3) }], [2.5, (s, t) => play(s, 'glass', over[over.length - 1] + 12, t, 0, 0.03)]],
  clock: ({ low, over, second }) => [
    ...[0, 1].map((b): [number, Do] => [b, (s, t) => { s.hiss({ from: b ? 2300 : 3100, q: 7, long: 0.035, vol: 0.2 }, t); s.tone({ from: b ? 880 : 1180, long: 0.03, vol: 0.028 }, t) }]),
    ...[low + 12, low + 12 + second, over[1], low + 12 + second].map((p, i): [number, Do] => [i * 0.5, (s, t) => s.tone({ type: 'triangle', from: hz(p), long: 0.16, vol: i ? 0.075 : 0.13 }, t)]),
  ],
  // Two pistons, what they drive, and a breath of steam at the end of each stroke.
  engine: ({ low, over, second, span }) => [
    [0, (s, t, beat) => { bass(s, low, t, 0.17, 0.24); pad(s, over, t, span * beat * 0.8, 0.007) }], [2, (s, t) => bass(s, low + second, t, 0.13, 0.22)],
    ...[0, 2, 1, 2].map((n, i): [number, Do] => [i + 0.5, (s, t) => s.tone({ type: 'triangle', from: hz(over[n]), long: 0.13, vol: 0.055 }, t)]),
    [3, (s, t) => s.hiss({ from: 1300, to: 600, q: 0.8, long: 0.34, vol: 0.035, attack: 0.07 }, t)],
  ],
  // And after dark. A slow bass, and a harp that has all night.
  lull: ({ low, over, again }) => [...(again ? [] : [[0, (s, t) => bass(s, low, t, 0.13, 1.7)] as [number, Do]]), ...[0, 1, 2].map((n): [number, Do] => [1 + n, (s, t) => play(s, 'harp', over[again ? 2 - n : n], t, 0, 0.042)])],
  watch: ({ low, over, span }) => [[0, (s, t, beat) => { bass(s, low, t, 0.11, 2.4); pad(s, [low + 12, low + 19], t, span * beat * 0.8, 0.011) }], [2, (s, t) => over.forEach(p => s.tone({ type: 'triangle', from: hz(p), long: 0.9, vol: 0.017, attack: 0.03 }, t))]],
  ebb: ({ low, over, again }) => [[0, (s, t) => bass(s, again ? low + 7 : low, t, 0.12, 1.5)], [1, (s, t) => play(s, 'harp', over[1], t, 0, 0.042)], [2, (s, t) => play(s, 'harp', over[again ? 0 : 2], t, 0, 0.036)]],
  creep: ({ low, over, second }) => [[0, (s, t) => bass(s, low, t, 0.17, 0.2)], [2.5, (s, t) => bass(s, low + second, t, 0.08, 0.16)], [3, (s, t) => s.tone({ type: 'triangle', from: hz(over[1]), long: 0.1, vol: 0.028 }, t)]],
  embers: ({ low, span }) => [[0, (s, t, beat) => { bass(s, low, t, 0.13, 0.8); pad(s, [low + 12, low + 19], t, span * beat * 0.8, 0.012) }], [2, (s, t) => bass(s, low + 7, t, 0.07, 0.4)]],
  idle: ({ low, over, span }) => [[0, (s, t, beat) => { bass(s, low, t, 0.1, 2.2); pad(s, [low + 12, ...over], t, span * beat, 0.01) }], [2, (s, t) => s.tone({ type: 'triangle', from: hz(over[1]), long: 0.35, vol: 0.04, attack: 0.02 }, t)]],
  // One soft note as the harmony changes, and nothing until it does again.
  lamp: ({ low, over, same }) => (same ? [] : [[0, (s, t) => { play(s, 'felt', low + 12, t, 0, 0.1); play(s, 'felt', over[1], t + 0.03, 0, 0.045) }]]),
  cave: ({ low, over, same, span }) => (same ? [] : [[0, (s, t, beat) => { bass(s, low, t, 0.07, 3); pad(s, [over[2]], t, span * beat * 1.4, 0.008) }]]),
  // Far down, two notes that are nearly the same and rub on each other, and a breath of wind.
  dread: ({ low, over, same, span }) => (same ? [] : [[0, (s, t, beat) => { for (const off of [1, 1.013]) s.tone({ type: 'triangle', from: hz(low) * off, long: span * beat * 2.1, vol: 0.055, attack: span * beat * 0.5 }, t); pad(s, [over[1] - 12], t, span * beat * 1.2, 0.006); s.hiss({ from: 260, to: 480, q: 2.5, long: span * beat * 1.8, vol: 0.022, attack: span * beat * 0.8 }, t) }]]),
  // The showdowns. The first is all heels and toes.
  sneak: ({ low, second }) => [[0, (s, t) => bass(s, low, t, 0.13, 0.16)], [2, (s, t) => bass(s, low + second, t, 0.09, 0.14)]],
  stalk: ({ low, over, second }) => [[0, (s, t) => bass(s, low, t, 0.17, 0.2)], [1.5, (s, t) => bass(s, low, t, 0.09, 0.14)], [2, (s, t) => bass(s, low + second, t, 0.14, 0.18)], ...[1, 3].map((b): [number, Do] => [b, (s, t) => stab(s, over, t, 0.022)])],
  square: ({ low, over, second }) => [...([[0, 0, 0.19], [1.5, second, 0.13], [2, 12, 0.14], [3, second, 0.14]] as const).map(([b, up, vol]): [number, Do] => [b, (s, t) => bass(s, low + up, t, vol, 0.22)]), ...[1, 2.5].map((b): [number, Do] => [b, (s, t) => stab(s, over, t, 0.027)])],
  // It gallops.
  brace: ({ low, over, second }) => [...([[0, 0, 0.19], [0.5, 0, 0.09], [1, 12, 0.13], [1.5, 0, 0.09], [2, 0, 0.16], [2.5, 0, 0.09], [3, second, 0.14], [3.5, 12, 0.1]] as const).map(([b, up, vol]): [number, Do] => [b, (s, t) => bass(s, low + up, t, vol, 0.17)]), ...[0.5, 1.5, 2.5].map((b): [number, Do] => [b, (s, t) => stab(s, over, t, 0.026)])],
  clash: ({ low, over, second, span }) => [
    [0, (s, t, beat) => pad(s, over, t, span * beat * 0.7, 0.008)],
    ...[0, 0, 12, 0, 0, 12, second, 12].map((up, i): [number, Do] => [i * 0.5, (s, t) => bass(s, low + up, t, i % 4 === 0 ? 0.2 : 0.12, 0.17)]),
    ...[0.75, 1.5, 2.75, 3.5].map((b): [number, Do] => [b, (s, t) => stab(s, over, t, 0.026)]),
  ],
  // A step to a bar, down and down, and strings that hold their breath.
  stairs: ({ low, over, span }) => [[0, (s, t, beat) => { bass(s, low, t, 0.16, 1.1); pad(s, over, t, span * beat * 0.7, 0.01) }], [2, (s, t) => bass(s, low, t, 0.12, 0.5)], [3.5, (s, t) => bass(s, low, t, 0.1, 0.2)], ...[1, 1.5, 3].map((b): [number, Do] => [b, (s, t) => stab(s, over, t, 0.024)])],
  unwound: ({ low, over }) => [[0, (s, t) => { s.hiss({ from: 2100, q: 7, long: 0.04, vol: 0.16 }, t); s.tone({ from: 760, long: 0.03, vol: 0.022 }, t); s.tone({ type: 'triangle', from: hz(low + 12), long: 0.4, vol: 0.12 }, t) }], [2, (s, t) => s.tone({ type: 'triangle', from: hz(over[1]), long: 0.3, vol: 0.05 }, t)]],
}

const thump = (from: number, vol: number): Do => (s, t) => { s.tone({ from, to: from * 0.45, long: 0.16, vol }, t); s.hiss({ from: from * 6, q: 1, long: 0.03, vol: vol * 0.3 }, t) }
const tick = (vol: number): Do => (s, t) => s.hiss({ type: 'highpass', from: 7500, long: 0.05, vol }, t)
const snare = (vol: number): Do => (s, t) => { s.hiss({ from: 2600, q: 0.7, long: 0.09, vol }, t); s.tone({ from: 240, to: 170, long: 0.06, vol: vol * 0.5 }, t) }
const block = (from: number, vol: number): Do => (s, t) => s.tone({ from, to: from * 0.87, long: 0.05, vol }, t)
const cricket = (vol: number): Do => (s, t) => { for (let i = 0; i < 3; i++) s.tone({ from: 4350, to: 4150, long: 0.035, vol, at: i * 0.05, attack: 0.008 }, t) }
/** What each has to beat time with, as beats within two bars. */
const KITS: Record<Backing, [number, Do][]> = {
  stroll: [...Array.from({ length: 8 }, (_, b): [number, Do] => [b + 0.5, tick(0.035)]), [3, block(1050, 0.05)], [7, block(1050, 0.05)], [7.5, block(1400, 0.05)]],
  march: [0, 4].flatMap((b): [number, Do][] => [[b, thump(130, 0.17)], [b + 1, snare(0.06)], [b + 1.5, snare(0.03)], [b + 2, thump(130, 0.13)], [b + 3, snare(0.06)], ...(b ? [3.25, 3.5, 3.75] : [3.5]).map((o): [number, Do] => [b + o, snare(0.032)])]),
  waltz: [0, 3].flatMap((b): [number, Do][] => [[b + 1, tick(0.03)], [b + 2, tick(0.022)], ...(b ? [[b + 2.5, block(1700, 0.02)] as [number, Do]] : [])]),
  tiptoe: [...Array.from({ length: 8 }, (_, b): [number, Do] => [b + 0.5, tick(0.02)]), [2, block(620, 0.055)], [6, block(620, 0.055)], [6.5, block(500, 0.05)]],
  dance: [0, 4].flatMap((b): [number, Do][] => [[b, thump(170, 0.2)], [b + 1.5, thump(170, 0.13)], [b + 2, thump(130, 0.16)], [b + 1, thump(330, 0.09)], [b + 3, thump(330, 0.1)], ...(b ? [[b + 3.5, thump(400, 0.09)] as [number, Do]] : []), ...[0.5, 1.5, 2.5, 3.5].map((o): [number, Do] => [b + o, tick(0.03)])]),
  folk: [0, 4].flatMap((b): [number, Do][] => [[b, thump(120, 0.13)], [b + 2, thump(120, 0.09)], [b + 3.5, thump(150, 0.07)], [b + 1, tick(0.024)], [b + 3, tick(0.03)], ...(b ? [[b + 2.5, block(900, 0.03)] as [number, Do]] : [])]),
  hush: [[0, (s, t) => s.hiss({ from: 420, to: 760, q: 0.9, long: 3.4, vol: 0.035, attack: 1.5 }, t)]],
  glass: [],
  clock: [[3.5, block(2400, 0.02)], [4, thump(110, 0.1)], [7, block(1500, 0.035)], [7.5, block(2000, 0.03)]],
  engine: [0, 4].flatMap((b): [number, Do][] => [[b, thump(105, 0.12)], [b + 1, tick(0.02)], [b + 2, thump(140, 0.07)], [b + 3, block(1250, 0.03)], ...(b ? [[b + 3.5, block(1650, 0.025)] as [number, Do]] : [])]),
  idle: [[0, (s, t) => s.hiss({ from: 260, to: 520, q: 0.8, long: 2.8, vol: 0.028, attack: 1.2 }, t)], [6, block(1250, 0.014)]],
  lamp: [], cave: [], dread: [], sneak: [],
  stalk: [...[0.5, 1.5, 2.5, 3.5, 4.5, 5.5, 6.5, 7.5].map((b): [number, Do] => [b, tick(0.016)]), [2, block(900, 0.035)], [6, block(900, 0.035)], [7.5, block(1200, 0.035)]],
  square: [0, 4].flatMap((b): [number, Do][] => [[b, thump(130, 0.16)], [b + 1.5, thump(130, 0.09)], [b + 2, block(900, 0.045)], ...[0.5, 1, 2.5, 3.5].map((o): [number, Do] => [b + o, tick(0.022)]), ...(b ? [[b + 3, thump(210, 0.08)], [b + 3.5, thump(260, 0.08)]] as [number, Do][] : [])]),
  brace: [0, 4].flatMap((b): [number, Do][] => [[b, thump(130, 0.19)], [b + 1.5, thump(130, 0.1)], [b + 2, thump(130, 0.14)], [b + 1, snare(0.05)], [b + 3, snare(0.055)], ...[0.5, 1.5, 2.5, 3.5].map((o): [number, Do] => [b + o, tick(0.022)]), ...(b ? [[b + 3.5, snare(0.035)] as [number, Do]] : [])]),
  clash: [0, 4].flatMap((b): [number, Do][] => [[b, thump(130, 0.23)], [b + 0.75, thump(130, 0.1)], [b + 2, thump(130, 0.18)], [b + 2.75, thump(130, 0.1)], [b + 1, snare(0.065)], [b + 3, snare(0.07)], ...[0, 0.5, 1.5, 2, 2.5].map((o): [number, Do] => [b + o, tick(0.02)]), ...(b ? [[b + 3.25, thump(330, 0.1)], [b + 3.5, thump(260, 0.11)], [b + 3.75, thump(210, 0.12)]] as [number, Do][] : [[b + 3.5, tick(0.03)]] as [number, Do][])]),
  // Two kettledrums, and a side drum some way off.
  stairs: [0, 4].flatMap((b): [number, Do][] => [[b, thump(100, 0.18)], [b + 2, thump(100, 0.12)], [b + 3, snare(0.03)], [b + 3.5, snare(0.03)], ...(b ? [[b + 3.25, snare(0.022)], [b + 3.75, snare(0.03)], [b + 3, thump(140, 0.12)]] as [number, Do][] : [])]),
  lull: [[2, cricket(0.011)], [6, cricket(0.014)], [7, cricket(0.008)]],
  // A heart, or a drum a long way off.
  watch: [0, 4].flatMap((b): [number, Do][] => [[b, thump(95, 0.13)], [b + 0.5, thump(85, 0.07)]]),
  ebb: [[0, (s, t) => s.hiss({ from: 300, to: 620, q: 0.8, long: 2.6, vol: 0.03, attack: 1.1 }, t)]],
  creep: [[4, block(420, 0.045)], [7.5, block(330, 0.03)]],
  embers: [[0, thump(100, 0.14)], [1.5, thump(85, 0.08)], [4, thump(100, 0.12)], [5.5, thump(85, 0.07)], [3.25, tick(0.014)], [6.75, tick(0.018)], [7, tick(0.01)]],
  unwound: [[4, thump(90, 0.08)], [7, block(1100, 0.025)]],
}

interface Event { beat: number; do: Do }
/** One section of a track: how long it is, and everything there is to play in it, in order. */
interface Section { beats: number; events: Event[]; chords: string[] }

/** Where a bass goes that is meant to be heard as a line, as wherever a chord has something other than its root in it: to the nearest of its notes, and not down to the bottom of the keyboard each time. */
const nearest = (bass: number, last: number | null): number => {
  if (last === null) return 45 + ((bass - 45 + 120) % 12)
  const by = (bass - last + 120) % 12, up = by > 6 ? by - 12 : by
  return last + up < 36 ? last + up + 12 : last + up
}

/** The lowest of what goes under each chord of a version, one after another. */
export function lows(v: Version): number[] {
  const line = Object.values(v.parts).some(p => p.chords.some(c => c.includes('/')))
  return v.form.flatMap(f => {
    let last: number | null = null
    return v.parts[f.part].chords.map(name => { const { bass } = readChord(name); return (last = line ? nearest(bass, last) : 36 + (bass < 4 ? bass + 12 : bass)) })
  })
}

export function arrange(v: Version, meter: number): Section[] {
  const deep = lows(v)
  let nth = 0
  return v.form.map(f => {
    const p = v.parts[f.part], beats = p.bars * meter, events: Event[] = []
    const voice = (text: string, by: Voice, vol: number) => {
      for (const n of readTune(text, meter)) events.push({ beat: n.at, do: (s, t, beat) => play(s, by, n.pitch, t, n.beats * beat, vol) })
    }
    voice(p.tune, f.tune, 0.2)
    if (p.second && f.second) voice(p.second, f.second, 0.1)
    const span = beats / p.chords.length
    p.chords.forEach((name, i) => {
      const { root, over } = readChord(name)
      const again = p.chords[i - 1] === name && (i * span) % (meter === 4 ? meter : meter * 2) > 0
      const under = { low: deep[nth++], over: over.map(o => 55 + ((root + o - 55 + 120) % 12)), span, again, second: over[2], same: i > 0 && p.chords[i - 1] === name }
      for (const [b, play] of BACKINGS[v.backing](under)) events.push({ beat: i * span + b, do: play })
    })
    if (f.drums) for (let b = 0; b < beats; b += meter * 2) for (const [at, play] of KITS[v.backing]) events.push({ beat: b + at, do: play })
    return { beats, events: events.sort((a, b) => a.beat - b.beat), chords: p.chords }
  })
}

export class Player {
  /** As it goes by day, and by night. */
  private readonly books: [Section[], Section[]]
  private readonly track: Track
  /** The beat of the clock on which the section now being played began, if it is playing. */
  private from: number | null = null
  private section = 0
  /** The section before, which may still be sounding when the next is already being written down. */
  private before: { from: number; of: Section } | null = null
  private next = 0
  dark = false

  constructor(track: Track) {
    this.track = track
    this.books = [arrange(track, track.meter), arrange(track.night, track.meter)]
  }

  get version(): Version { return this.dark ? this.track.night : this.track }

  /** The beat of the clock on which the section began that is being played, or is about to be. */
  get began(): number { return this.from ?? 0 }

  /** Writes down whatever is due before a moment, by day in one hand and by night in the other. To be called often. Day turns to night only between two sections, as a band would do it. */
  upTo(hands: readonly [Synth, Synth], clock: Clock, until: number, dark: boolean) {
    const now = hands[0].ctx.currentTime
    // At the beginning, or after a rest, it comes in on a beat that is still to come.
    if (this.from === null) { this.from = Math.ceil(clock.beatAt(now + 0.12)); this.next = 0; this.dark = dark }
    for (;;) {
      const { beats, events } = this.books[Number(this.dark)][this.section]
      if (this.next === events.length) {
        this.before = { from: this.from, of: this.books[Number(this.dark)][this.section] }
        this.from += beats
        this.section = (this.section + 1) % this.books[0].length
        this.next = 0
        this.dark = dark
        continue
      }
      const e = events[this.next], t = clock.when(this.from + swing(e.beat, this.track.swing))
      if (t >= until) return
      if (t >= now - 0.02) e.do(hands[Number(this.dark)], Math.max(now, t), 60 / clock.tempo)
      this.next++
    }
  }

  /** Comes in on a beat that is named. */
  startAt(beat: number, dark: boolean) { this.from = beat; this.next = 0; this.dark = dark; this.before = null }

  /** Leaves off. When it is next wanted it takes up from the start of the section it was in, not from the middle of a phrase. */
  rest() { this.from = this.before = null }

  /** The chord at some beat of the clock not far from now, if it is playing. */
  chordAt(beat: number): string | null {
    if (this.from === null) return null
    const { from, of } = beat < this.from && this.before ? this.before : { from: this.from, of: this.books[Number(this.dark)][this.section] }
    return of.chords[Math.max(0, Math.min(of.chords.length - 1, Math.floor(((beat - from) / of.beats) * of.chords.length + 1e-6)))]
  }
}
