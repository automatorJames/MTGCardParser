import type { Place } from './place.ts'
import { stonesOf } from '../systems/stones.ts'

/** A ring of stones. Once nothing frightens them any more, they sing (systems/stones.ts). */
export const shrine: Place = {
  kind: 'shrine', enter: (sim, s) => stonesOf(sim).enter(sim, s), prompt: (sim, s) => stonesOf(sim).ask(sim, s), tall: 4.3,
  guard: (_, s, hardness) => ({ x: s.x, y: s.y, strength: hardness(s.x, s.y) }),
  mark: { small: 3.5, large: 4, fill: '#c8c2d8' },
}
