import { descend } from '../dungeons/door.ts'
import type { Place } from './place.ts'

/** The seat of a patch of land. Its mark is in the color of whoever has it now. */
export const castle: Place = { kind: 'castle', enter: descend, mark: { small: 5, large: 6, shape: 'tower' } }
