import type { Place } from './place.ts'
import { goInside } from '../sim/places.ts'

/** A door in a town. What lies behind it is in rooms/. */
export const door: Place = { kind: 'door', enter: goInside, prompt: (_, s) => `Enter the ${s.name.replace(/^The /, '')}`, click: 1.1, tall: 1.6, near: 5 }
