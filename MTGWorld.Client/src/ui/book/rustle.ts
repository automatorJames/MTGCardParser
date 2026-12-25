import { settings } from '../../settings.ts'
import { Synth } from '../../sound/synth.ts'

// The book's own noises: the world's are held while it is open.

let ctx: AudioContext | null = null, out: GainNode, synth: Synth
function ready(): Synth | null {
  const loud = settings.get().sounds
  if (!loud) return null
  if (!ctx) { ctx = new AudioContext(); out = ctx.createGain(); out.connect(ctx.destination); synth = new Synth(ctx, out) }
  out.gain.value = loud
  return synth
}
/** A page turned over: a breath of paper, no two quite alike. */
export function rustle() {
  const s = ready(), up = 0.85 + Math.random() * 0.3
  s?.hiss({ from: 900 * up, to: 3200 * up, q: 0.7, long: 0.16, vol: 0.05, attack: 0.05 })
  s?.hiss({ from: 2600 * up, to: 1100 * up, q: 0.8, long: 0.12, vol: 0.035, attack: 0.03, at: 0.13 })
}
/** A prize: the stamp comes down, and then the good part. */
export function stamped() {
  const s = ready()
  s?.tone({ from: 150, to: 60, long: 0.14, vol: 0.3 })
  ;[523.25, 659.25, 783.99, 1046.5].forEach((f, i) => s?.bell(f, 0.7, 0.08, 0.16 + i * 0.09))
}
