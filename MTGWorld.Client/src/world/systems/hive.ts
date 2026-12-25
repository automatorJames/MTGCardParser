import { Colorless } from '../area.ts'
import { OPENS } from '../dungeons/hive.ts'
import type { System } from './system.ts'
import { tell } from './tidings.ts'

/** Whether the hive's lid is off (places/hive.ts): it comes off by itself the day Stronghold is out, and everyone hears of it. */
export interface Hill extends System { told: boolean; since: number }
export function hill(): Hill {
  const me: Hill = {
    name: 'hive', told: false, since: 99,
    step(sim, dt) {
      me.since += dt
      const s = sim.world.sites.find(o => o.kind === 'hive')
      if (me.told || !s || sim.released < OPENS || sim.area !== sim.world) return
      me.told = true
      me.since = 0
      sim.happenAt('lid', s)
      tell(sim, 'In the land of no color a hill has taken its lid off. It hums, and all of the hum is one person.', Colorless)
    },
    save: () => (me.told ? { told: true } : undefined),
    load(_, saved) { me.told = (saved as { told: boolean }).told },
  }
  return me
}
