import type { Place } from './place.ts'
import { leave } from '../sim/places.ts'

/** The way out of wherever one is. */
export const exit: Place = { kind: 'exit', enter: sim => leave(sim), prompt: () => 'Go outside', reach: 0.9, tall: 0.8, near: 6 }
