import type { Place } from './place.ts'
import { type Site, tileAt } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { go } from '../sim/places.ts'
import { ownerOf } from '../rooms/dwellings.ts'
import type { Actor } from '../sim/types.ts'
import { atGate, gateOf } from '../robbers/gates.ts'
import type { Night } from '../systems/night.ts'
import { splendorOf } from '../shop.ts'
import { makeTown, trodden } from '../town.ts'
import { TABLE } from '../towns/yard.ts'

/** After dark whoever comes is met at the gate (robbers/gates.ts). */
const afterDark = (sim: Sim) => sim.area === sim.world && !sim.system<Night>('night').over
export const town: Place = {
  kind: 'town', enter: (sim, site) => (afterDark(sim) ? atGate(sim, site) : enterTown(sim, site)),
  prompt: (sim, site) => (!afterDark(sim) ? `Enter ${site.name}` : gateOf(sim, site) === 'shut' ? `Knock. ${site.name} is shut for the night` : `Go up to the gate of ${site.name}`),
  click: 1.8, tall: 3.9, mark: { small: 4, large: 5, fill: '#fff3cf', square: true, name: 16 },
}

export function enterTown(sim: Sim, site: Site) {
  const a = makeTown(site, splendorOf(sim.world, site)), folk: Actor[] = []
  // The third door, and those past the six with a purpose, lead to somebody's cottage.
  a.houses.forEach((h, i) => { const door = a.sites[i]; if (door.kind === 'door' && (door.id === 2 || door.id > 5)) h.owner = ownerOf(sim, site, door) })
  // The same people live there each time.
  const r = rng(9000 + site.id * 31)
  const names = townsfolk(r, site.region, 12), open = trodden(a)
  for (let i = 0; i < 900 && names.length; i++) {
    const x = 5 + r() * (a.w - 10), y = 7 + r() * 23
    if (!open[tileAt(a, x, y)] || folk.some(o => Math.hypot(o.x - x, o.y - y) < 2)) continue
    const one = names.pop()!, who = actor(sim, 'villager', site.region, one.name, null, x, y)
    folk.push(Object.assign(who, { variant: one.variant, size: one.size }))
  }
  // Two of them are at the first of the tables before the card shop, and stay there.
  const table = a.sites.find(s => s.piece === TABLE)
  if (table) folk.slice(0, 2).forEach((who, i) => { const x = table.x + (i ? 0.85 : -0.85); Object.assign(who, { x, y: table.y, hx: x, hy: table.y, tx: x, ty: table.y, bx: x, by: table.y, safeX: x, safeY: table.y }); who.facing = who.stays = i ? Math.PI : 0 })
  go(sim, site, a, folk)
}
