import { type Site, SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { WORK } from './callings.ts'
import { prizeBehind } from './cottage.ts'
import { type Furniture, furnished } from './plan.ts'

// The smithy behind a town's fifth door. The smith does horseshoes; but flat is flat, and there is a bench where cards are pressed, and, if one asks, made.

const bench = (sim: Sim) => { sim.wants.push({ kind: 'open', screen: 'bench' }) }

const FURNITURE: Furniture[] = [
  { piece: 'forge', at: [3, 1.55], on: [2, 1, 3, 1], use: { name: 'Forge', from: [3, 2.7], reach: 1.6, tall: 2.6, lines: [
    'Somebody has toasted bread in it. There are crumbs, and no shame at all.', 'The coals breathe in. The coals breathe out. You find you\u2019re doing it too.'] } },
  { piece: 'coals', at: [1.5, 3.4], on: [1, 3, 1, 3] },
  { piece: 'smithsbench', at: [7.7, 1.6], on: [6, 1, 9, 1], use: { name: 'Bench', from: [7.7, 2.75], reach: 1.9, tall: 2.1, lines: [], act: bench, prompt: () => 'Use the bench' } },
  { piece: 'anvil', at: [5, 3.75], on: [5, 3, 5, 3], use: { name: 'Anvil', from: [5, 4.8], reach: 1.4, tall: 1.4, lines: [
    'It says \u201cNOT A SEAT,\u201d in letters worn smooth by people sitting on it.', 'You give it a tap with one knuckle. It gives you one back.'] } },
  { piece: 'mail', at: [1.55, 6.2], on: [1, 6, 1, 6], use: { name: 'Suit of Mail', from: [2.7, 6.2], reach: 1.4, tall: 2.2, lines: [
    'Made for a knight who never came back for it. They\u2019re well. They just got a coat.', 'You could swear the helmet was looking the other way before.'] } },
  { piece: 'chest', at: [9, 5.5], on: [8, 5, 9, 5], use: { name: 'Strongbox', from: [7.5, 5.6], reach: 1.8, tall: 1.3, lines: [
    'Nails, by size. Then nails by color. Somebody has had a slow winter.', 'You lower the lid, gently. It will keep.'] } },
  { piece: 'barrel', at: [9.4, 7.4], on: [9, 7, 9, 7] },
]
const SAYS = [
  'I straighten things. Swords, gates, cards. People have to do it themselves.', 'Half this town\u2019s cards have been under my iron. The other half should have been.',
  'Bring me one that\u2019s creased and I\u2019ll press it flat. It won\u2019t forget, but it\u2019ll stop talking about it.', 'You didn\u2019t hear about the other end of the bench from me.',
]

export const smithyName = (region: number): string => `smithy ${region}`
export const smithies = WORK.map(({ name, tall, lines }, n) => furnished({
  name: smithyName(n), furniture: [...FURNITURE, { piece: `work ${n}`, at: [4.1, 6.3], on: [3, 6, 4, 6], use: { name, from: [5.5, 6.4], reach: 1.7, tall, lines } }],
  finish(sim, room, door) {
    // It is a house like the others as far as its chest goes: one in the town has a card in it.
    room.prize = prizeBehind(sim, door)
    room.prizeId = `chest/${sim.town?.id}`
    room.blocked[2 * room.w + 9] = SOLID
  },
  people(sim, room) {
    const { id, region } = sim.town ?? { id: 0, region: room.region[0] }, r = rng(9100 + id * 17), one = townsfolk(r, (region + 3) % 9, sim.town?.name ?? '', 'the next town', 14).find(o => Math.floor(o.variant / 1000) === 1)
    if (!one) return []
    const who = Object.assign(actor(sim, 'villager', region, `${one.name.split(' ')[0]} the Smith`, null, 5.05, 2.65), { variant: one.variant, lines: [0, 1].map(n => SAYS[(id + n * 2 + Math.floor(r() * 2)) % 4]), size: one.size })
    who.facing = who.stays = Math.PI / 2
    return [who]
  },
  lamps: [{ x: 7.7, y: 2.6, up: 1.7 }, { x: 5.1, y: 6.8, up: 2.2, strong: 8 }],
}))

export const isSmithy = (door: Site) => door.kind === 'door' && door.name === 'Smithy'
