import type { Place } from './place.ts'
import { descend } from '../dungeons/door.ts'

export const keep: Place = {
  kind: 'keep', enter: descend, held: true, reach: 1.5, click: 1.9, tall: 7.2, letters: 19,
  guard: (_, s) => ({ x: s.ex + 1.1, y: s.ey + 0.2, strength: 5 }),
  mark: { small: 7, large: 8, square: true, name: 19, under: true },
}
