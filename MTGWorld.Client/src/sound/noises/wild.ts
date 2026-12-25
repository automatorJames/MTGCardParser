import type { Happening } from '../../world/sim.ts'
import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'

/** A shiny creature, near by: a few high bells, out of nowhere. */
function glitter(s: Synth) { [1568, 2093, 2637, 3136].forEach((f, i) => s.bell(f, 0.7, 0.035, i * 0.07)) }

/** Hands in the earth; and then what they were looking for. */
function dig(s: Synth) { s.hiss({ from: 900, to: 320, long: 0.17, vol: 0.2 }); s.hiss({ from: 2400, to: 1100, long: 0.12, vol: 0.06, at: 0.09 }) }
function clunk(s: Synth) { dig(s); s.tone({ type: 'triangle', from: 210, to: 150, long: 0.13, vol: 0.3, at: 0.1 }); s.tone({ from: 96, long: 0.2, vol: 0.25, at: 0.1 }); s.bell(1318, 0.5, 0.05, 0.3); s.bell(1976, 0.7, 0.05, 0.4) }

/** The five notes the stones of each land have between them, as half tones over the lowest A on a guitar: no two of any five are wrong together. */
const SCALES = [[0, 4, 7, 9, 12], [2, 5, 7, 9, 14], [0, 3, 5, 7, 10], [0, 3, 5, 6, 10], [3, 5, 7, 10, 12], [-2, 0, 5, 7, 10], [0, 2, 7, 9, 14], [0, 2, 6, 8, 12], [0, 5, 7, 12, 14]]
export const pitch = (region: number, stone: number) => 220 * 2 ** ((SCALES[region] ?? SCALES[0])[stone] / 12)
/** A stone that sings: struck, then ringing on by itself like the rim of a glass. */
function resound(s: Synth, h: Happening) {
  const f = pitch(h.region, h.force)
  s.bell(f, 1.6, 0.17)
  s.tone({ type: 'triangle', from: f, long: 0.9, vol: 0.12, attack: 0.012, waver: [5, 0.004] })
  s.tone({ from: f * 2, long: 1.3, vol: 0.04, attack: 0.08, waver: [4.2, 0.006] })
  s.hiss({ from: 1900, to: 700, long: 0.04, vol: 0.05 })
}
function bonk(s: Synth) { s.tone({ type: 'triangle', from: 150, to: 82, long: 0.16, vol: 0.32, at: 0.02 }); s.hiss({ from: 420, long: 0.05, vol: 0.12, at: 0.02 }) }
/** All of it was right: the five of them, one after another and on top of each other. */
const answered = (s: Synth, h: Happening) => [0, 2, 4].forEach((i, n) => s.bell(pitch(h.region, i) * 2, 0.6, 0.05, 0.3 + n * 0.07))
const chorus = (s: Synth, h: Happening) => { [0, 1, 2, 3, 4, 2, 4].forEach((i, n) => s.bell(pitch(h.region, i) * (n > 4 ? 2 : 1), 1.8, 0.1, 0.55 + n * 0.1)); s.tone({ from: pitch(h.region, 0) / 2, long: 2.4, vol: 0.14, attack: 0.2, at: 0.55 }) }

export const WILD: Noises = {
  hiss: s => { s.hiss({ from: 5200, to: 3400, long: 0.28, vol: 0.09, attack: 0.02 }) },
  resound, bonk, answered, chorus,
  dig, clunk,
  glitter,
}
