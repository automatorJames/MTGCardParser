import * as THREE from 'three'
import { posterModel } from '../../art/draftposter.ts'
import { groundAt } from '../../world/area.ts'
import { STEP } from '../../world/sim.ts'
import { POSTER } from '../../world/systems/drafting.ts'
import type { Show } from './show.ts'

/** The board by the card shop's door (world/systems/drafting.ts), and its little flag. */
export const draftPoster = (): Show => ({
  name: 'draftposter',
  load(area, kit) {
    const s = area.kind === 'town' && area.sites.find(o => o.piece === POSTER)
    if (!s) return
    const g = new THREE.Group()
    g.position.set(s.x, groundAt(area, s.x, s.y) * STEP, s.y)
    kit.group.add(g)
    kit.add(posterModel(s.region), g, s)
  },
})
