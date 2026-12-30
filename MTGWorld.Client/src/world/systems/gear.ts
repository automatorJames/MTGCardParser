import { sumOf } from '../gear/goods.ts'
import type { Sim } from '../sim.ts'
import { BARE, type Kit } from '../sim/types.ts'
import type { System } from './system.ts'

export interface GearSystem extends System {
  /** What is worn, by key. That one has it is for others to see to. */
  worn: readonly string[]
  /** Whether the player has been told of what they had from the start. */
  shownFirst: boolean
  wear(sim: Sim, worn: readonly (string | null)[]): void
}
export const gearOn = (sim: Sim): GearSystem => sim.system<GearSystem>('gear')

/** What it all does for somebody on foot. */
export const kitOf = (worn: readonly string[]): Kit => !worn.length ? BARE : {
  pace: 1 + sumOf(worn, 'speed') / 100, road: 1 + sumOf(worn, 'road') / 100, wade: Math.min(1, sumOf(worn, 'wade') / 100), seen: 1 - Math.min(80, sumOf(worn, 'seen')) / 100,
  light: 1 + sumOf(worn, 'light') / 100, chart: 1 + sumOf(worn, 'chart') / 100, calm: sumOf(worn, 'calm'), stun: 1 + sumOf(worn, 'stun') / 100,
}

/** The equipment the player wears, as far as it is of use on the way about the world. */
export function gear(): GearSystem {
  const me: GearSystem = {
    name: 'gear', worn: [], shownFirst: false,
    wear(sim, worn) { me.worn = worn.filter(k => k !== null); sim.kit = kitOf(me.worn) },
    save: () => ({ worn: me.worn, shownFirst: me.shownFirst }),
    load(sim, saved) { const { worn, shownFirst } = saved as { worn: string[]; shownFirst: boolean }; me.shownFirst = shownFirst; me.wear(sim, worn) },
  }
  return me
}
