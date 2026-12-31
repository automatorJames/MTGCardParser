import type { Site } from '../area.ts'
import type { Furniture } from '../rooms/plan.ts'
import { lookAt } from '../sim/places.ts'
import { about, openStall } from './uses.ts'

// Seven things stand in every store, for the parts of the game that see to them: the album on its stand, packs, the draft's
// poster, the swag, the glass cabinet, the sign for the tournament and the shelf of ready-made decks. Whoever makes one of them work gives it an act here (and a prompt, if "Look at" won't do), and
// that is all: the rooms have the places. The town is sim.town, and where one is sim.where.

export type SlotName = 'album' | 'packs' | 'draft' | 'swag' | 'cabinet' | 'tourney' | 'precons'
export interface Slot { name: string; verb?: string; lines: string[]; act?: Site['act']; prompt?: Site['prompt'] }

export const SLOTS: Record<SlotName, Slot> = {
  album: { name: 'Album', verb: 'Open', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'book' }) } },
  packs: { name: 'Booster Packs', verb: 'Look through', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'packrack', with: { shop: about(sim).name } }) } },
  draft: { name: 'Draft Poster', verb: 'Read', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'draft', with: { town: sim.town!.name, id: sim.town!.id, day: sim.day } }) } },
  swag: { name: 'Swag Rack', verb: 'Browse', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'rack', with: about(sim) }) } },
  cabinet: { name: 'Glass Cabinet', verb: 'Look into', lines: [], act: sim => openStall(sim, 'cabinet') },
  tourney: { name: 'Tournament Sign', verb: 'Read', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'tourney', with: { town: sim.town!.name, id: sim.town!.id, day: sim.day } }) } },
  precons: { name: 'Ready-Made Decks', verb: 'Look at', lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'precons', with: about(sim) }) } },
}

/** One of them in a room: where it stands, on which tile, and from where one looks at it. */
export function slot(which: SlotName, at: [number, number], from: [number, number], turn = 0): Furniture {
  const { name, verb, lines } = SLOTS[which], x = Math.floor(at[0]), y = Math.floor(at[1])
  return { piece: `store ${which}`, at, on: [x, y, x, y], turn, use: {
    name, verb, from, reach: 1.45, tall: which === 'draft' ? 2.2 : which === 'tourney' ? 2.5 : 1.7, lines,
    // Looked up as it is used, so that it may be given its act at any time.
    act: (sim, s) => { const { act } = SLOTS[which]; if (act) act(sim, s); else lookAt(sim, s) },
    prompt: (sim, s) => { const { prompt } = SLOTS[which]; return typeof prompt === 'function' ? prompt(sim, s) : prompt ?? `${SLOTS[which].verb ?? 'Look at'} the ${name.toLowerCase()}` },
  } }
}
