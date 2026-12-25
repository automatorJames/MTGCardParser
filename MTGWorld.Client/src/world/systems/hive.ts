import { Colorless } from '../area.ts'
import { OPENS } from '../dungeons/hive.ts'
import type { System } from './system.ts'
import { tell } from './tidings.ts'

/** Whether the hive's lid is off (places/hive.ts): it comes off by itself the day Stronghold is out, and everyone hears of it. */
export interface Hill extends System { heard: boolean; since: number }
export function hill(): Hill {
  const me: Hill = {
    name: 'hive', heard: false, since: 99,
    step(sim, dt) {
      me.since += dt
      const s = sim.world.sites.find(o => o.kind === 'hive')
      if (me.heard || !s || sim.released < OPENS || sim.area !== sim.world) return
      me.heard = true
      me.since = 0
      sim.happenAt('lid', s)
      tell(sim, 'In the colorless lands a hill has opened. There is a hive under it, and it hums.', Colorless)
    },
    save: () => (me.heard ? { heard: true } : undefined),
    load(_, saved) { me.heard = (saved as { heard: boolean }).heard },
  }
  return me
}
