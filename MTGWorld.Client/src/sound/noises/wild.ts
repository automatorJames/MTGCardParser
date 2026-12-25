import type { Synth } from '../synth.ts'
import type { Noises } from './index.ts'

/** A shiny creature, near by: a few high bells, out of nowhere. */
function glitter(s: Synth) { [1568, 2093, 2637, 3136].forEach((f, i) => s.bell(f, 0.7, 0.035, i * 0.07)) }

export const WILD: Noises = {
  glitter,
}
