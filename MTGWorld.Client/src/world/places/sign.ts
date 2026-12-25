import type { Place } from './place.ts'

/** A signpost, which is only read. */
export const sign: Place = { kind: 'sign', enter: () => {}, near: 3.4, letters: 13 }
