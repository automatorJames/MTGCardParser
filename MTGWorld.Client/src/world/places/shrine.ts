import type { Place } from './place.ts'
import { closed } from './index.ts'

/** A ring of stones. */
export const shrine: Place = {
  kind: 'shrine', enter: closed, tall: 4.3,
  guard: (_, s, hardness) => ({ x: s.x, y: s.y, strength: hardness(s.x, s.y) }),
  mark: { small: 3.5, large: 4, fill: '#c8c2d8' },
}
