import type { Synth } from '../synth.ts'

/** Brambles cut through: a snick, and a rustle as they fall. */
export function snip(s: Synth) {
  s.hiss({ from: 6200, to: 2600, q: 1.4, long: 0.07, vol: 0.2 })
  s.tone({ type: 'triangle', from: 1900, to: 700, long: 0.06, vol: 0.08 })
  for (const at of [0.06, 0.13, 0.22]) s.hiss({ from: 3400, to: 1500, q: 0.7, long: 0.13, vol: 0.09, at })
}

/** A door that hangs on one hinge: the latch, a creak, and the bang as it falls shut. */
export function latch(s: Synth) {
  s.tone({ type: 'square', from: 420, to: 300, long: 0.03, vol: 0.05 })
  s.tone({ type: 'sawtooth', from: 170, to: 330, long: 0.42, vol: 0.035, at: 0.08 })
  s.tone({ type: 'triangle', from: 120, to: 60, long: 0.14, vol: 0.2, at: 0.66 })
  s.hiss({ from: 900, to: 300, q: 0.8, long: 0.09, vol: 0.12, at: 0.66 })
}
