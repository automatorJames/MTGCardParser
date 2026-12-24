import { type Backing, beatsOf, readChord, readTune, type Track, type Voice, whenIs } from './score.ts'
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

/** One chord's worth: where the bass lies, the notes of the chord in the middle of the keyboard, how many beats it lasts, and whether it is only the last one again. */
interface Under { low: number; over: number[]; span: number; again: boolean; second: number }
type Do = (s: Synth, t: number) => void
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
  hush: ({ low, over, span, again }) => [[0, (s, t) => { pad(s, over, t, span * 0.65, 0.014); if (!again) bass(s, low, t, 0.1, 2.4) }]],
  glass: ({ low, over, span }) => [[0, (s, t) => { pad(s, [low + 12, ...over], t, span * 0.88, 0.013); bass(s, low, t, 0.08, 3) }], [2.5, (s, t) => play(s, 'glass', over[over.length - 1] + 12, t, 0, 0.03)]],
  clock: ({ low, over, second }) => [
    ...[0, 1].map((b): [number, Do] => [b, (s, t) => { s.hiss({ from: b ? 2300 : 3100, q: 7, long: 0.035, vol: 0.2 }, t); s.tone({ from: b ? 880 : 1180, long: 0.03, vol: 0.028 }, t) }]),
    ...[low + 12, low + 12 + second, over[1], low + 12 + second].map((p, i): [number, Do] => [i * 0.5, (s, t) => s.tone({ type: 'triangle', from: hz(p), long: 0.16, vol: i ? 0.075 : 0.13 }, t)]),
  ],
}

const thump = (from: number, vol: number): Do => (s, t) => { s.tone({ from, to: from * 0.45, long: 0.16, vol }, t); s.hiss({ from: from * 6, q: 1, long: 0.03, vol: vol * 0.3 }, t) }
const tick = (vol: number): Do => (s, t) => s.hiss({ type: 'highpass', from: 7500, long: 0.05, vol }, t)
const snare = (vol: number): Do => (s, t) => { s.hiss({ from: 2600, q: 0.7, long: 0.09, vol }, t); s.tone({ from: 240, to: 170, long: 0.06, vol: vol * 0.5 }, t) }
const block = (from: number, vol: number): Do => (s, t) => s.tone({ from, to: from * 0.87, long: 0.05, vol }, t)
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
}

interface Event { beat: number; do: Do }

/** Everything there is to play in a track, in order, and the beats where each of its sections begins. */
function arrange(track: Track): { events: Event[]; sections: number[] } {
  const all: Event[] = [], sections: number[] = [], bar = track.meter
  let from = 0
  for (const f of track.form) {
    const p = track.parts[f.part]
    sections.push(from)
    const line = (text: string, v: Voice, vol: number) => {
      for (const n of readTune(text, bar)) all.push({ beat: from + n.at, do: (s, t) => play(s, v, n.pitch, t, (n.beats * 60) / track.tempo, vol) })
    }
    line(p.tune, f.tune, 0.2)
    if (p.second && f.second) line(p.second, f.second, 0.1)
    const span = (p.bars * bar) / p.chords.length
    p.chords.forEach((name, i) => {
      const { root, over } = readChord(name), beat = from + i * span
      const again = p.chords[i - 1] === name && (i * span) % (bar === 4 ? bar : bar * 2) > 0
      const under = { low: 36 + (root < 4 ? root + 12 : root), over: over.map(o => 55 + ((root + o - 55 + 120) % 12)), span, again, second: over[2] }
      for (const [b, play] of BACKINGS[track.backing](under)) all.push({ beat: beat + b, do: play })
    })
    if (f.drums) for (let b = 0; b < p.bars * bar; b += bar * 2) for (const [at, play] of KITS[track.backing]) all.push({ beat: from + b + at, do: play })
    from += p.bars * bar
  }
  return { events: all.sort((a, b) => a.beat - b.beat), sections }
}

export class Player {
  private readonly events: Event[]
  private readonly sections: number[]
  private readonly track: Track
  private readonly loop: number
  private start: number | null = null
  private next = 0

  constructor(track: Track) {
    this.track = track
    const { events, sections } = arrange(track)
    this.events = events
    this.sections = sections
    this.loop = whenIs(track, beatsOf(track))
  }

  /** Writes down whatever is due before a moment. To be called often. */
  upTo(s: Synth, until: number) {
    const now = s.ctx.currentTime
    // At the beginning, or after a rest, it starts from a moment that is still to come.
    if (this.start === null) this.start = now + 0.12 - whenIs(this.track, this.events[this.next].beat)
    for (;;) {
      const e = this.events[this.next], t = this.start + whenIs(this.track, e.beat)
      if (t >= until) return
      if (t >= now - 0.02) e.do(s, Math.max(now, t))
      if (++this.next === this.events.length) { this.next = 0; this.start += this.loop }
    }
  }

  /** Leaves off. When it is next wanted it takes up from the start of the section it was in, not from the middle of a phrase. */
  rest() {
    if (this.start === null) return
    this.start = null
    const beat = this.events[this.next].beat, from = this.sections.findLast(b => b <= beat) ?? 0
    this.next = this.events.findIndex(e => e.beat >= from)
  }
}
