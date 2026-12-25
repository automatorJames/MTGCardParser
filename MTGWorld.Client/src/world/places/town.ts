import type { Place } from './place.ts'
import { type Site, tileAt } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { go } from '../sim/places.ts'
import { ownerOf } from '../rooms/dwellings.ts'
import type { Actor } from '../sim/types.ts'
import { makeTown, trodden } from '../town.ts'

export const town: Place = { kind: 'town', enter: enterTown, click: 1.8, tall: 3.9, mark: { small: 4, large: 5, fill: '#fff3cf', square: true, name: 16 } }

export function enterTown(sim: Sim, site: Site) {
  const a = makeTown(site), folk: Actor[] = []
  // Past the six with a purpose, a door leads to somebody's cottage.
  a.houses.forEach((h, i) => { const door = a.sites[i]; if (door.kind === 'door' && door.id > 5) h.owner = ownerOf(sim, site, door) })
  // The same people live there each time.
  const r = rng(9000 + site.id * 31)
  const names = townsfolk(r, site.region, 12), open = trodden(a)
  for (let i = 0; i < 900 && names.length; i++) {
    const x = 5 + r() * (a.w - 10), y = 7 + r() * 23
    if (!open[tileAt(a, x, y)] || folk.some(o => Math.hypot(o.x - x, o.y - y) < 2)) continue
    const one = names.pop()!, who = actor(sim, 'villager', site.region, one.name, null, x, y)
    folk.push(Object.assign(who, { variant: one.variant, size: one.size }))
  }
  go(sim, site, a, folk)
}
