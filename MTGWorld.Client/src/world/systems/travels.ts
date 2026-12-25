import type { Sim } from '../sim.ts'
import type { System } from './system.ts'

/** What the player's legs have been through, for the book of records. */
export interface Travels extends System {
  count: Counts
}
export interface Counts {
  /** Tiles gone on foot, and of those, the ones in water. */
  far: number
  waded: number
  jumps: number
  /** The most jumps that followed one another without a pause. */
  row: number
  falls: number
  oofs: number
  splashes: number
  parries: number
  /** The numbers of the towns the player has been in. */
  towns: number[]
}
export const travelsOf = (sim: Sim): Travels => sim.system<Travels>('travels')

/** No step is as long as this many tiles: whoever goes further at once was put there. */
const STRIDE = 1

/** Counts, and says nothing about it. */
export function travels(): Travels {
  let at: { x: number; y: number; area: unknown } | null = null
  const me: Travels = {
    name: 'travels', count: { far: 0, waded: 0, jumps: 0, row: 0, falls: 0, oofs: 0, splashes: 0, parries: 0, towns: [] },
    step(sim) {
      const { x, y } = sim.player, gone = at?.area === sim.area ? Math.hypot(x - at.x, y - at.y) : 0
      if (gone < STRIDE && !sim.blown) { me.count.far += gone; if (sim.wading) me.count.waded += gone }
      at = { x, y, area: sim.area }
    },
    happened(sim, h) {
      if (h.kind === 'parry') { me.count.parries++; return }
      if (h.actor !== sim.player) return
      if (h.kind === 'jump') { me.count.jumps++; me.count.row = Math.max(me.count.row, h.force + 1) }
      else if (h.kind === 'fall') me.count.falls++
      else if (h.kind === 'oof') me.count.oofs++
      else if (h.kind === 'splash') me.count.splashes++
    },
    entered(sim, area) {
      const id = area.kind === 'town' ? sim.town?.id : undefined
      if (id !== undefined && !me.count.towns.includes(id)) me.count.towns.push(id)
    },
    save: () => ({ ...me.count, far: Math.round(me.count.far), waded: Math.round(me.count.waded) }),
    load(_, saved) { me.count = { ...me.count, ...(saved as Partial<Counts>) } },
  }
  return me
}
