import { type Clock, swing } from './clock.ts'
import { readChord } from './score.ts'
import type { Synth } from './synth.ts'

// What is laid over a tune while the player hops to it in time: the same tune, chords and tempo, with a hard drum on every
// beat and a bass that runs between them. It is no piece of its own, and fits whatever is on.

type Stroke = 'kick' | 'clap' | 'hat' | 'open' | 'roll' | 'bass' | 'high'
/** Under so many beats a minute there is a drum on the half beats as well, or nobody would call it hard. */
const SLOW = 84

/** What falls on a sixteenth: beat counts within two bars, and quarter from 0 to 3 within that beat. */
export function strokes(beat: number, quarter: number, meter: number, slow: boolean): Stroke[] {
  const last = beat === meter * 2 - 1, back = meter === 4 ? beat % 2 === 1 : beat % 3 > 0
  // The end of every other bar leads over into the next.
  if (last && quarter > 0) return quarter === 2 ? ['roll', 'kick', 'high'] : ['roll', 'bass']
  if (quarter === 0) return back ? ['kick', 'clap'] : ['kick']
  if (slow) return quarter === 2 ? ['kick', 'open'] : ['bass', 'hat']
  return quarter === 1 ? ['hat'] : quarter === 2 ? ['bass', 'open'] : [beat % 2 ? 'high' : 'bass', 'hat']
}

/** Where the bass lies for a chord, as a MIDI number: as low as small speakers will still have it. */
export const lowOf = (chord: string): number => 29 + ((readChord(chord).bass - 29 + 120) % 12)

/** The tune it goes over: the beat its section began on, how it swings, and the chord at some beat. */
export interface Over { began: number; late: number; meter: number; chord(beat: number): string | null }

export class Hard {
  private readonly drums: Synth
  private readonly low: Synth
  /** The next sixteenth to be written down, counted from the clock's beginning; and whether it is the first of all. */
  private next: number | null = null
  private first = false
  /** When the latest drums fall that were written down. */
  private kicks: number[] = []

  constructor(like: Synth, out: AudioNode) {
    // Both are driven until they growl, each by itself, or the drum would choke the bass.
    const driven = (much: number, vol: number) => { const s = like.ctx.createWaveShaper(), g = like.ctx.createGain(); s.curve = curve(much); s.oversample = '2x'; g.gain.value = vol; s.connect(g).connect(out); return like.at(s) }
    this.drums = driven(4, 0.3)
    this.low = driven(3, 0.17)
  }

  /** Comes in on the next beat. */
  begin(clock: Clock) { this.next = Math.ceil(clock.beatAt(this.drums.ctx.currentTime + 0.01)) * 4; this.first = true }
  rest() { this.next = null; this.kicks = [] }

  /** Writes down whatever is due before a moment. */
  upTo(clock: Clock, until: number, { began, late, meter, chord }: Over) {
    if (this.next === null) return
    const now = this.drums.ctx.currentTime, slow = clock.tempo < SLOW, beat = 60 / clock.tempo
    for (; ; this.next++) {
      const whole = Math.floor(this.next / 4), quarter = this.next % 4, t = clock.when(began + swing(whole + quarter / 4 - began, late))
      if (t >= until) return
      if (t < now - 0.02) continue
      const at = Math.max(now, t), name = chord(whole + quarter / 4)
      if (this.first) { this.first = false; this.drums.hiss({ type: 'highpass', from: 4200, long: 1.3, vol: 0.12 }, at) }
      for (const s of strokes((((whole - began) % (meter * 2)) + meter * 2) % (meter * 2), quarter, meter, slow)) this.strike(s, at, beat, name)
    }
  }

  /** The player's own landing: a drum of theirs, or, where one falls just then anyway, only more weight to that one. */
  stomp(t: number) {
    const d = this.drums, near = this.kicks.some(k => Math.abs(k - t) < 0.07)
    if (!near) this.kick(t, 0.8)
    d.tone({ from: 74, to: 38, long: 0.3, vol: near ? 0.34 : 0.24, attack: 0.006 }, t)
  }

  private kick(t: number, vol: number) {
    this.drums.tone({ from: 230, to: 44, long: 0.2, vol, attack: 0.002 }, t)
    this.drums.hiss({ from: 3600, q: 0.6, long: 0.018, vol: vol * 0.4, attack: 0.001 }, t)
  }

  private strike(what: Stroke, t: number, beat: number, chord: string | null) {
    const d = this.drums, long = Math.min(0.2, beat * 0.23)
    switch (what) {
      case 'kick': this.kick(t, 0.9); this.kicks = [...this.kicks.slice(-7), t]; break
      case 'clap': for (const at of [0, 0.011, 0.024]) d.hiss({ from: 1700, q: 0.9, long: at ? 0.1 : 0.02, vol: 0.13, at, attack: 0.002 }, t); break
      case 'hat': d.hiss({ type: 'highpass', from: 8200, long: 0.03, vol: 0.035 }, t); break
      case 'open': d.hiss({ type: 'highpass', from: 7200, long: 0.11, vol: 0.06 }, t); break
      case 'roll': d.hiss({ from: 2300, q: 0.7, long: 0.07, vol: 0.11, attack: 0.002 }, t); break
      default: {
        if (!chord) break
        const f = 440 * 2 ** ((lowOf(chord) + (what === 'high' ? 12 : 0) - 69) / 12)
        this.low.tone({ type: 'sawtooth', from: f, long, vol: 0.5, attack: 0.006, soft: 720, held: true }, t)
        this.low.tone({ from: f * 5, to: f, long: 0.05, vol: 0.4 }, t)
      }
    }
  }
}

function curve(much: number): Float32Array<ArrayBuffer> {
  const n = 1025, c = new Float32Array(n)
  for (let i = 0; i < n; i++) c[i] = Math.tanh(((i * 2) / (n - 1) - 1) * much) / Math.tanh(much)
  return c
}
