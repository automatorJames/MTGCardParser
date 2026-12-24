import { readChord, readTune, type Track, type Voice, whenIs } from './score.ts'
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
    case 'bass':
      s.tone({ type: 'triangle', from: f, long: 0.42, vol }, t)
      s.tone({ from: f, long: 0.5, vol: vol * 0.8 }, t)
      break
  }
}

interface Event { beat: number; do: (s: Synth, t: number) => void }

/** Everything there is to play in a track, in order. */
function arrange(track: Track): Event[] {
  const all: Event[] = []
  let from = 0
  for (const f of track.form) {
    const p = track.parts[f.part]
    const line = (text: string, v: Voice, vol: number) => {
      for (const n of readTune(text)) all.push({ beat: from + n.at, do: (s, t) => play(s, v, n.pitch, t, (n.beats * 60) / track.tempo, vol) })
    }
    line(p.tune, f.tune, 0.2)
    if (p.second && f.second) line(p.second, f.second, 0.1)
    p.chords.forEach((name, i) => {
      const { root, over } = readChord(name), beat = from + i * 2, low = 36 + (root < 4 ? root + 12 : root)
      // Oom on the beat, and pah after it: the root, then its fifth when the chord stays.
      const same = i % 2 === 1 && p.chords[i - 1] === name
      all.push({ beat, do: (s, t) => play(s, 'bass', same ? low - 5 : low, t, 0, 0.2) })
      over.forEach((o, n) => { const up = 55 + ((root + o - 55 + 120) % 12); all.push({ beat: beat + 1, do: (s, t) => play(s, 'pluck', up, t + n * 0.012, 0, 0.05) }) })
    })
    if (f.drums) for (let b = 0; b < p.bars * 4; b++) {
      all.push({ beat: from + b + 0.5, do: (s, t) => s.hiss({ type: 'highpass', from: 7500, long: 0.05, vol: 0.035 }, t) })
      if (b % 4 === 3) all.push({ beat: from + b, do: (s, t) => s.tone({ from: 1050, to: 900, long: 0.05, vol: 0.05 }, t) })
      if (b % 8 === 7) all.push({ beat: from + b + 0.5, do: (s, t) => s.tone({ from: 1400, to: 1250, long: 0.05, vol: 0.05 }, t) })
    }
    from += p.bars * 4
  }
  return all.sort((a, b) => a.beat - b.beat)
}

export class Player {
  private readonly events: Event[]
  private readonly track: Track
  private readonly loop: number
  private start = -1
  private next = 0

  constructor(track: Track) {
    this.track = track
    this.events = arrange(track)
    this.loop = whenIs(track, track.form.reduce((n, f) => n + track.parts[f.part].bars * 4, 0))
  }

  /** Writes down whatever is due before a moment. To be called often. */
  upTo(s: Synth, until: number) {
    const now = s.ctx.currentTime
    // At the beginning, or after having been away, it starts afresh from a moment that is still to come.
    if (this.start < 0) this.start = now + 0.12
    for (;;) {
      const e = this.events[this.next], t = this.start + whenIs(this.track, e.beat)
      if (t >= until) return
      if (t >= now - 0.02) e.do(s, Math.max(now, t))
      if (++this.next === this.events.length) { this.next = 0; this.start += this.loop }
    }
  }
}
