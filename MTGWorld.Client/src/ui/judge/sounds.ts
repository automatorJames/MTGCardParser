import { settings } from '../../settings.ts'
import { Synth } from '../../sound/synth.ts'

/** What is heard while the judge is here. The world's own sound rests during a duel, so this has a voice to itself. */
export class Hearing {
  private readonly ctx = new AudioContext()
  private readonly synth: Synth
  constructor() {
    const out = this.ctx.createGain()
    out.gain.value = settings.get().sounds ** 2 * 1.2
    out.connect(this.ctx.destination)
    this.synth = new Synth(this.ctx, out)
  }
  /** Light, coming on from very far up: one chord, from the bottom to the top. */
  beam() { [98, 147, 220, 294, 440].forEach((f, i) => this.synth.tone({ from: f, long: 5.5 - i * 0.6, vol: 0.05, attack: 0.9, at: i * 0.35, held: true, soft: 1400, waver: [4 + i * 0.3, 0.004] })) }
  /** The way down, a stair at a time. */
  stair(n: number) { const f = [523, 494, 440, 392, 349, 330, 294, 262][n % 8]; this.synth.bell(f, 0.9, 0.045) }
  land() { this.synth.tone({ from: 82, to: 34, long: 0.9, vol: 0.5 }); this.synth.hiss({ from: 500, to: 90, long: 0.6, vol: 0.25, type: 'lowpass' }) }
  cloth() { this.synth.hiss({ from: 700, to: 1900, long: 0.9, vol: 0.05, attack: 0.3, q: 0.8 }) }
  /** One syllable of somebody old, large and polite. */
  word(k: number) { const f = 92 + (k * 37) % 22; this.synth.voice({ from: f, to: f * 0.94, long: 0.13, vol: 0.12, bands: [[480 + (k * 91) % 260, 420, 6, 1], [1050 + (k * 53) % 500, 980, 8, 0.5]] }) }
  page() { this.synth.hiss({ from: 2400, to: 5200, long: 0.16, vol: 0.09, attack: 0.03 }) }
  tear() { for (let i = 0; i < 9; i++) this.synth.hiss({ from: 1800 + i * 260, to: 2600 + i * 300, long: 0.09, vol: 0.2, at: i * 0.055 + (i % 3) * 0.012, q: 0.7 }) }
  stamp() { this.synth.tone({ from: 150, to: 52, long: 0.22, vol: 0.5 }); this.synth.hiss({ from: 900, long: 0.07, vol: 0.3, type: 'lowpass' }) }
  close() { void this.ctx.close() }
}
