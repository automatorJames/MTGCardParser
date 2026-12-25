import type { Place } from './place.ts'
import { goInside } from '../sim/places.ts'

/** The way down into a dungeon. Which it is, and what is in it, is in rooms/. */
export const dungeon: Place = {
  kind: 'dungeon', enter: goInside, tall: 1.9,
  guard: (_, s, hardness) => ({ x: s.ex + 1, y: s.ey, strength: hardness(s.x, s.y) }),
  mark: { small: 3.5, large: 4, fill: '#3a2b48', square: true },
}
