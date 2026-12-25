import { catsOf } from '../systems/cats.ts'
import type { Place } from './place.ts'

/** A cat. It goes where it likes, and its site goes with it (systems/cats.ts). */
export const cat: Place = { kind: 'cat', enter: (sim, s) => catsOf(sim).pet(sim, s), prompt: (_, s) => `Pet ${s.name}`, reach: 1.35, around: true, click: 0.6, tall: 1.05, near: 3.2, letters: 0.8 }
