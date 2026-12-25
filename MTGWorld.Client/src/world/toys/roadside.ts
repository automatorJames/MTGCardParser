import { Ground, REGIONS, SOLID } from '../area.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'

// What stands by the roads out in the land: so far a scarecrow, one to each.

const NAMES = ['Barnaby', 'Old Flannel', 'Mister Hay', 'Cousin Wicker', 'The Deputy', 'Humphrey', 'Lord Thatch', 'Bill', 'Number Nine']

/** Stands a scarecrow by a road in each land, a walk from the nearest town, with the road in front of him. Always the same places. */
export function standScarecrows(sim: Sim) {
  const a = sim.world, { w, h, ground, blocked, hurdle, level, region, sites } = a
  if (sites.some(s => s.piece === 'scarecrow')) return
  const best: { x: number; y: number; luck: number }[] = [], towns = sites.filter(s => s.kind === 'town')
  for (let y = 6; y < h - 6; y++) for (let x = 6; x < w - 6; x++) {
    const k = y * w + x, luck = hash2(x, y, 91), land = region[k]
    if (ground[k + w] !== Ground.Road || ground[k] !== Ground.Natural || luck < (best[land]?.luck ?? 0)) continue
    if (blocked[k] || hurdle[k] || !sim.reached[k] || !sim.reached[k + w] || level[k] !== level[k + w] || !level[k]) continue
    const far = Math.min(...towns.map(t => Math.hypot(t.x - x, t.y - y)))
    if (far < 9 || far > 26 || sites.some(s => Math.hypot(s.x - x, s.y - y) < 7)) continue
    best[land] = { x, y, luck }
  }
  let id = Math.max(...sites.map(s => s.id)) + 1
  for (let land = 0; land < REGIONS.length; land++) {
    const at = best[land]
    if (!at) continue
    blocked[at.y * w + at.x] = SOLID
    a.props = a.props.filter(p => Math.hypot(p.x - at.x - 0.5, p.y - at.y - 0.5) > 1.1 || blocked[Math.floor(p.y) * w + Math.floor(p.x)])
    sites.push({ id: id++, kind: 'toy', piece: 'scarecrow', name: NAMES[land], region: land, x: at.x + 0.5, y: at.y + 0.5, ex: at.x + 0.5, ey: at.y + 1.4, v: 0, reach: 1.6, tall: 2.3, prompt: `Talk to ${NAMES[land]} the scarecrow`, act: (s, site) => { s.wants.push({ kind: 'open', screen: 'scarecrow', with: { name: site.name, land } }) } })
  }
}
