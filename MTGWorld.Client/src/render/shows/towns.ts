import { boastParts, overhead } from '../../art/towns/boasts.ts'
import { type Going, going, setUp } from '../parts.ts'
import { STEP } from '../../world/sim.ts'
import { PLANS } from '../../world/towns/plans.ts'
import type { Show } from './show.ts'

/** What moves in the middle of a town, and over its streets (art/towns/boasts.ts). */
export function towns(): Show {
  let all: Going[] = []
  return {
    name: 'towns',
    load(area, kit) {
      all = []
      const site = area.kind === 'town' && area.sites.find(s => s.piece === 'boast')
      if (!site) return
      all = [...setUp(kit, boastParts(site.region, site.which!), [site.x, STEP, site.y], site), ...setUp(kit, overhead(site.region, area.w, site.which! % 2 === 1, PLANS[site.region].off ?? 0), [0, STEP, 0])]
    },
    frame(_, __, clock) {
      going(all, clock)
    },
  }
}
