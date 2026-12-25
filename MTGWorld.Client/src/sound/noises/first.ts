import type { Synth } from '../synth.ts'

/** Brambles cut through: a snick, and a rustle as they fall. */
export function snip(s: Synth) {
  s.hiss({ from: 6200, to: 2600, q: 1.4, long: 0.07, vol: 0.2 })
  s.tone({ type: 'triangle', from: 1900, to: 700, long: 0.06, vol: 0.08 })
  for (const at of [0.06, 0.13, 0.22]) s.hiss({ from: 3400, to: 1500, q: 0.7, long: 0.13, vol: 0.09, at })
}
