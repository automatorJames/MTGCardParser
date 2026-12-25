import type { Site } from '../area.ts'
import { heldBy, lordOf } from '../guardians/index.ts'
import type { Sim } from '../sim.ts'
import { meet } from '../sim/meeting.ts'
import { lord } from '../systems/guardians.ts'
import { type Furniture, furnished } from './plan.ts'

// The great hall of a keep, where its lord holds court. The same in every land as to where things stand, and in none as to how they look.

const FURNITURE: Furniture[] = [
  { piece: 'dais', at: [7.5, 2.7], on: [5, 1, 9, 3], use: { name: 'Lord', from: [7.5, 4.7], reach: 3.6, tall: 5.4, lines: [], act: audience, prompt: (_, s) => `Speak to ${s.name}` } },
  { piece: 'hall column', at: [2.5, 3.5], on: [2, 3, 2, 3] }, { piece: 'hall column', at: [12.5, 3.5], on: [12, 3, 12, 3] },
  { piece: 'hall column', at: [2.5, 6.5], on: [2, 6, 2, 6] }, { piece: 'hall column', at: [12.5, 6.5], on: [12, 6, 12, 6] },
  { piece: 'brazier', at: [4.5, 5.5], on: [4, 5, 4, 5] }, { piece: 'brazier', at: [10.5, 5.5], on: [10, 5, 10, 5] },
  { piece: 'brazier', at: [4.5, 8.5], on: [4, 8, 4, 8] }, { piece: 'brazier', at: [10.5, 8.5], on: [10, 8, 10, 8] },
]

/** Whoever comes up to the dais is met, or if all that is settled, spoken to. */
function audience(sim: Sim) { const it = sim.actors.find(a => heldBy(a.post)); if (it) meet(sim, it, 'challenge') }

export const hall = furnished({
  name: 'great hall', furniture: FURNITURE, size: [15, 12],
  finish(_, room) { room.sites.find((s: Site) => s.piece === 'dais')!.name = lordOf(room.region[0]).name },
  people: (sim, room) => [lord(sim, room, room.sites.find(s => s.piece === 'dais')!)],
  lamps: [{ x: 4.5, y: 5.6, up: 1.9, far: 8 }, { x: 10.5, y: 5.6, up: 1.9, far: 8 }, { x: 4.5, y: 8.6, up: 1.9 }, { x: 10.5, y: 8.6, up: 1.9 }, { x: 7.5, y: 4.2, up: 3.2, color: 0xfff0d8, strong: 12, far: 9 }],
})
