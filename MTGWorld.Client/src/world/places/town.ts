import type { Place } from './place.ts'
import { type Site, tileAt } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { go } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'
import { makeTown, trodden } from '../town.ts'

export const town: Place = { kind: 'town', enter: enterTown, click: 1.8, tall: 3.9, mark: { small: 4, large: 5, fill: '#fff3cf', square: true, name: 16 } }

export function enterTown(sim: Sim, site: Site) {
  const a = makeTown(site), folk: Actor[] = []
  // The same people live there each time.
  const r = rng(9000 + site.id * 31)
  const next = sim.world.sites.filter(s => s.kind === 'town' && s !== site).sort((u, v) => Math.hypot(u.x - site.x, u.y - site.y) - Math.hypot(v.x - site.x, v.y - site.y))[0]
  const names = townsfolk(r, site.region, site.name, next?.name ?? 'the next town', 12)
  const open = trodden(a)
  for (let i = 0; i < 900 && names.length; i++) {
    const x = 5 + r() * (a.w - 10), y = 7 + r() * 23
    if (!open[tileAt(a, x, y)] || folk.some(o => Math.hypot(o.x - x, o.y - y) < 2)) continue
    const one = names.pop()!, who = actor(sim, 'villager', site.region, one.name, null, x, y)
    folk.push(Object.assign(who, { variant: one.variant, lines: one.lines, size: one.size }))
  }
  go(sim, site, a, folk)
}
