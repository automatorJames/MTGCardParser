import { STEP } from '../../world/sim/types.ts'
import { type Area, groundAt } from '../../world/area.ts'
import type { Model } from '../models.ts'
import { buildHouse } from './build.ts'
import { streetOf } from './street.ts'

// The houses of the towns, from outside: street.ts says what each of them is like, build.ts puts it up, and things.ts has what is about it.

export { looksOf, streetOf } from './street.ts'

type Smoke = { x: number; y: number; up: number }
const smokes = new WeakMap<Area, Smoke[]>()

/** The nth house of a town. */
export function houseModel(area: Area, n: number): Model {
  const h = area.houses[n], { model, smoke } = buildHouse(h, streetOf(area)[n]), all = n ? (smokes.get(area) ?? []) : [], up = Math.max(1, groundAt(area, h.x, h.y)) * STEP
  smokes.set(area, [...all, ...smoke.map(([x, y, z]) => ({ x: h.x + x, y: h.y + z, up: up + y }))])
  return model
}
/** Where smoke comes out of the chimneys of a town that has been built. */
export const chimneysOf = (area: Area): readonly Smoke[] => smokes.get(area) ?? []
