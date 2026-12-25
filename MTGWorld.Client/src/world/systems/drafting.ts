import { SOLID } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'

// Where one signs up for a draft: a board on two legs beside the door of every town's card shop. And the rack of packs in it.

export const POSTER = 'draftposter'

export const packRack = (sim: Sim) => { sim.wants.push({ kind: 'open', screen: 'packrack', with: { shop: sim.area.name } }) }

export const drafting = (): System => ({
  name: 'drafting',
  // Whoever was in the middle of a draft is back at its table. The page knows whether they were.
  begin(sim) { sim.wants.push({ kind: 'ask', ask: 'draftWaiting' }) },
  entered(_, area) {
    const door = area.kind === 'town' && !area.sites.some(s => s.piece === POSTER) && area.sites.find(s => s.kind === 'door' && s.id === 0)
    if (!door) return
    const x = Math.floor(door.x) + 1.5, y = Math.floor(door.y + 0.3) + 0.5
    area.blocked[Math.floor(y) * area.w + Math.floor(x)] = SOLID
    area.sites.push({
      id: 80, kind: 'thing', name: 'Draft Today', region: area.region[0], x, y, ex: x, ey: y + 0.95, v: 0.5, piece: POSTER, tall: 1.9, prompt: 'Read about today\u2019s draft',
      act: s => { s.wants.push({ kind: 'open', screen: 'draft', with: { town: area.name, id: s.town?.id ?? 0, day: s.day } }) },
    })
  },
})
