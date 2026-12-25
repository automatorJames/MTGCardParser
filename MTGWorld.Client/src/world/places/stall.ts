import type { Place } from './place.ts'

/** A stall of the night market, or somebody who stands about there (systems/market.ts): each says for itself what it does. */
export const stall: Place = { kind: 'stall', around: true, letters: 11, enter: (sim, site) => site.act?.(sim, site) }
