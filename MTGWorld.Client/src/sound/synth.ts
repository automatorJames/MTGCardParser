// Every sound in the game is made here, out of plain waves and hiss; there are no recordings. All of it can be written
// to any audio context, so that it can also be rendered without being heard.

export interface Tone { type?: OscillatorType; /** Instead of a type: a wave that is up for this part of the time and down for the rest, which is thinner the less it is. */ pulse?: number; from: number; to?: number; long: number; vol: number; attack?: number; at?: number; /** Wavers so many times a second, by so much of the pitch. */ waver?: [number, number]; /** Dulls it above so many hertz. */ soft?: number; /** It is as loud to the end, and then stops, as an old machine would have it, and doesn't die away like a thing that is struck. */ held?: boolean }
export interface Hiss { from: number; to?: number; q?: number; type?: BiquadFilterType; long: number; vol: number; attack?: number; at?: number }

export class Synth {
  readonly ctx: BaseAudioContext
  readonly out: AudioNode
  private readonly noise: AudioBuffer
  /** How many seconds from now anything is heard that isn't given a time of its own. */
  private readonly later: number

  constructor(ctx: BaseAudioContext, out: AudioNode, noise = hissing(ctx), later = 0) {
    this.later = later
    this.ctx = ctx
    this.out = out
    this.noise = noise
  }

  /** The same voices, heard from somewhere else and softer. */
  at(out: AudioNode, later = 0): Synth { return new Synth(this.ctx, out, this.noise, later) }

  private get now(): number { return this.ctx.currentTime + this.later }

  private env(t: number, vol: number, attack: number, long: number): GainNode {
    const g = this.ctx.createGain()
    g.gain.setValueAtTime(0, t)
    g.gain.linearRampToValueAtTime(vol, t + attack)
    g.gain.exponentialRampToValueAtTime(0.0008, t + Math.max(attack + 0.01, long))
    g.connect(this.out)
    return g
  }

  private steady(t: number, vol: number, attack: number, long: number): GainNode {
    const g = this.ctx.createGain()
    g.gain.setValueAtTime(0, t)
    g.gain.linearRampToValueAtTime(vol, t + attack)
    g.gain.linearRampToValueAtTime(vol * 0.7, t + long * 0.6)
    g.gain.linearRampToValueAtTime(0, t + long)
    g.connect(this.out)
    return g
  }

  tone({ type = 'sine', from, to = from, long, vol, attack = 0.004, at = 0, waver, soft, held, pulse }: Tone, t0 = this.now) {
    const t = t0 + at, o = this.ctx.createOscillator()
    if (pulse) o.setPeriodicWave(pulsing(this.ctx, pulse))
    else o.type = type
    o.frequency.setValueAtTime(from, t)
    if (to !== from) o.frequency.exponentialRampToValueAtTime(to, t + long)
    if (waver) {
      const l = this.ctx.createOscillator(), d = this.ctx.createGain()
      l.frequency.value = waver[0]
      d.gain.value = from * waver[1]
      l.connect(d).connect(o.frequency)
      l.start(t); l.stop(t + long)
    }
    let through: AudioNode = o
    if (soft) {
      const f = this.ctx.createBiquadFilter()
      f.type = 'lowpass'
      f.frequency.value = soft
      f.Q.value = 0.5
      through = o.connect(f)
    }
    through.connect(held ? this.steady(t, vol, attack, long) : this.env(t, vol, attack, long))
    o.start(t); o.stop(t + long + 0.02)
  }

  hiss({ from, to = from, q = 1, type = 'bandpass', long, vol, attack = 0.004, at = 0 }: Hiss, t0 = this.now) {
    const t = t0 + at, s = this.ctx.createBufferSource(), f = this.ctx.createBiquadFilter()
    s.buffer = this.noise
    s.loop = true
    f.type = type
    f.Q.value = q
    f.frequency.setValueAtTime(from, t)
    if (to !== from) f.frequency.exponentialRampToValueAtTime(to, t + long)
    s.connect(f).connect(this.env(t, vol, attack, long))
    s.start(t, Math.random()); s.stop(t + long + 0.02)
  }

  /** A voice with nothing to say but a vowel: a buzz of a certain pitch, heard through a throat and a mouth, which are bands it passes through, each from one pitch to another, so narrow and so loud. */
  voice({ from, to, long, vol, at = 0, bands }: { from: number; to: number; long: number; vol: number; at?: number; bands: [from: number, to: number, q: number, loud: number][] }, t0 = this.now) {
    const t = t0 + at, o = this.ctx.createOscillator(), g = this.ctx.createGain()
    o.type = 'sawtooth'
    o.frequency.setValueAtTime(from, t)
    o.frequency.exponentialRampToValueAtTime(to, t + long)
    // It is held, unlike a thing that is struck, and then shut off.
    g.gain.setValueAtTime(0, t)
    g.gain.linearRampToValueAtTime(vol, t + 0.012)
    g.gain.setValueAtTime(vol, t + long * 0.45)
    g.gain.linearRampToValueAtTime(0, t + long)
    g.connect(this.out)
    for (const [a, b, q, loud] of bands) {
      const f = this.ctx.createBiquadFilter(), l = this.ctx.createGain()
      f.type = 'bandpass'
      f.Q.value = q
      f.frequency.setValueAtTime(a, t)
      f.frequency.exponentialRampToValueAtTime(b, t + long)
      l.gain.value = loud
      o.connect(f).connect(l).connect(g)
    }
    o.start(t); o.stop(t + long + 0.02)
  }

  /** A little bell: a clear note with a bright one over it that is gone at once. */
  bell(f: number, long: number, vol: number, at = 0, t0 = this.now) {
    this.tone({ from: f, long, vol, at }, t0)
    this.tone({ from: f * 4, long: long * 0.3, vol: vol * 0.22, at }, t0)
    this.tone({ from: f * 6.8, long: 0.06, vol: vol * 0.12, at }, t0)
  }
}

const pulses = new WeakMap<BaseAudioContext, Map<number, PeriodicWave>>()
function pulsing(ctx: BaseAudioContext, wide: number): PeriodicWave {
  let known = pulses.get(ctx)
  if (!known) pulses.set(ctx, (known = new Map()))
  let w = known.get(wide)
  if (!w) {
    const n = 32, up = new Float32Array(n)
    for (let k = 1; k < n; k++) up[k] = Math.sin(k * Math.PI * wide) / k
    known.set(wide, (w = ctx.createPeriodicWave(up, new Float32Array(n))))
  }
  return w
}

function hissing(ctx: BaseAudioContext): AudioBuffer {
  const b = ctx.createBuffer(1, ctx.sampleRate * 2, ctx.sampleRate), d = b.getChannelData(0)
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
  return b
}

/** The sound of a room, made of hiss that dies away. */
export function room(ctx: BaseAudioContext, long: number): ConvolverNode {
  const n = Math.floor(ctx.sampleRate * long), b = ctx.createBuffer(2, n, ctx.sampleRate)
  for (let c = 0; c < 2; c++) { const d = b.getChannelData(c); for (let i = 0; i < n; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / n) ** 3 }
  const v = ctx.createConvolver()
  v.buffer = b
  return v
}
