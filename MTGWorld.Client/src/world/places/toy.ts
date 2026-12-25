import type { Place } from './place.ts'
import { lookAt } from '../sim/places.ts'

/** Something small to do something with, out in the land or in a town (world/toys): which it is says its piece, and what it does its act. */
export const toy: Place = { kind: 'toy', around: true, reach: 1.7, click: 1, tall: 2.3, near: 6, letters: 14, enter: (sim, s) => (s.act ?? lookAt)(sim, s), prompt: (_, s) => `Look at the ${s.name.toLowerCase()}` }
