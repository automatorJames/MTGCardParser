import { goInside } from '../sim/places.ts'
import type { Place } from './place.ts'

/** The house the player comes from (map/home.ts). It is open to them by day and by night. */
export const home: Place = { kind: 'home', enter: goInside, prompt: () => 'Go home', tall: 2.3, near: 9, mark: { small: 3.5, large: 4, fill: '#e8b070', square: true } }
