import { type Site, tileAt } from '../area.ts'
import { SET_NAMES } from '../mobs.ts'
import type { Sim } from '../sim.ts'
import { landsOpen } from '../systems/links.ts'
import { type Guardian, holders, lordOf, postOf } from './index.ts'

/** The one whose fall would bring the next set nearest, of those the player can get to: the nearest guardian not beaten yet, at a gate or in a keep. Or nobody, once all are beaten or all is out. */
export function nextGoal(sim: Sim): { site: Site; guardian: Guardian } | null {
  const { world } = sim
  if (!world.cell || sim.released >= SET_NAMES.length - 1) return null
  const open = landsOpen(sim), p = sim.trail[0]?.by ?? sim.player, far = (s: Site) => Math.hypot(s.x - p.x, s.y - p.y)
  const all = [
    ...[...holders(world)].filter(([s]) => s.pass!.joins.some(j => open.has(j))).map(([site, guardian]) => ({ site, guardian })),
    ...world.sites.filter(s => s.kind === 'keep' && open.has(world.cell![tileAt(world, s.ex, s.ey + 0.5)])).map(site => ({ site, guardian: lordOf(site.region) })),
  ]
  return all.filter(o => !sim.beaten.has(postOf(o.guardian))).sort((a, b) => far(a.site) - far(b.site))[0] ?? null
}
