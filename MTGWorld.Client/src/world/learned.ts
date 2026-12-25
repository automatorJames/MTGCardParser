import type { Look } from './sim/types.ts'

// Creatures that keep up. One of the first seven sets has learned from later ones by the time the sixth after its own is out: it plays a
// second deck (MTGWorld.Server/Rivals/Learned.cs, which goes by the same sets), counts as one stronger, and wears a rosette for it.

/** The place of the last set whose creatures do, Ice Age's, and so many sets after its own. */
export const LEARNERS = 6, AFTER = 6

/** Whether a creature of the set at that place has learned, once so many are out. */
export const hasLearned = (set: number, released: number): boolean => set >= 0 && set <= LEARNERS && set + AFTER <= released

export const ROSETTE = '+rosette'

/** A creature as it is then. */
export const grown = <K extends { look: Look; strength: number }>(k: K): K => ({ ...k, look: `${k.look}${ROSETTE}` as Look, strength: Math.min(5, k.strength + 1) })
