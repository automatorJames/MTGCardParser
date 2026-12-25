import { closed } from './index.ts'
import type { Place } from './place.ts'

/** The seat of a patch of land. Its mark is in the color of whoever has it now. */
export const castle: Place = { kind: 'castle', enter: closed, mark: { small: 5, large: 6, shape: 'tower' } }
