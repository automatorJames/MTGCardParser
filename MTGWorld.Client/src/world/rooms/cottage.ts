import type { Area, Site } from '../area.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { lookAt } from '../sim/places.ts'
import { HOBBIES } from './hobbies.ts'
import { type Furniture, furnished } from './plan.ts'

// The inside of a house: a cottage, which stands in for every house in every town that has nothing better behind its door.

/** A hearth in the wall behind, by its middle; the cat that goes with one; and a chest: for whatever house has room for them. What burns and what breathes is drawn by fireside (render/insides/cottage.ts). */
export const FIRE = (x: number): Furniture => (
  { piece: 'hearth', at: [x, 1.5], on: [Math.floor(x) - 1, 1, Math.floor(x) + 1, 1], use: { name: 'Fireplace', from: [x, 2.6], reach: 1.6, tall: 2.5, lines: [
    'The fire pops. Something in the pot smells of thyme.', 'You warm your hands. Your boots start to steam.', 'The clock on the mantel is seven minutes fast. It seems happy that way.'] } })
export const CAT = (x: number, y: number): Furniture => (
  { piece: 'cat', at: [x, y], on: [Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y)], use: { name: 'Cat', verb: 'Pet', act: (sim, s) => { sim.happenAt('purr', s); lookAt(sim, s) }, from: [x - 0.9, y + 0.2], reach: 1.3, tall: 0.8, lines: [
    'Purrrrr.', 'One ear turns toward you. The rest of the cat does not.', 'You are allowed three strokes. That was three.'] } })
export const CHEST = (x: number, y: number, from: [number, number] = [x - 1.5, y + 0.1]): Furniture => (
  { piece: 'chest', at: [x, y], on: [Math.floor(x) - 1, Math.floor(y), Math.floor(x), Math.floor(y)], use: { name: 'Treasure Chest', from, reach: 1.8, tall: 1.3, lines: [
    'A single card, wrapped in silk. It hums when you touch it.', 'You lower the lid, gently. It will keep.'] } })

const FURNITURE: Furniture[] = [
  FIRE(5.5),
  { piece: 'shelf', at: [2.95, 1.4], on: [2, 1, 3, 1], use: { name: 'Bookshelf', from: [2.6, 2.6], reach: 1.6, tall: 2.6, lines: [
    '\u201cA Child\u2019s First Book of Combat Tricks.\u201d Well thumbed.', '\u201cOne Hundred Soups.\u201d Ninety of them are turnip.', 'Somebody has pressed a flower between two rulebooks.'] } },
  CAT(4.4, 2.7),
  { piece: 'armchair', at: [6.65, 2.75], on: [6, 2, 6, 2], use: { name: 'Armchair', from: [6.2, 3.6], reach: 1.3, tall: 1.5, lines: [
    'It has taken the shape of whoever sits here most.', 'There is cat hair on it. There is cat hair on everything.'] } },
  { piece: 'bed', at: [9, 2.4], on: [8, 1, 9, 3], use: { name: 'Bed', from: [7.5, 2.6], reach: 1.8, tall: 1.6, lines: [
    'A patchwork quilt. No two squares are from the same shirt.', 'It looks very soft. You had better not.'] } },
  { piece: 'kitchen', at: [1.45, 4], on: [1, 3, 1, 4], use: { name: 'Kitchen', from: [2.6, 4], reach: 1.5, tall: 2.3, lines: [
    'Bread, still warm. A note says \u201cHANDS OFF.\u201d', 'Herbs hung up to dry: sage, mint, and one you can\u2019t name.'] } },
  { piece: 'table', at: [3, 6.5], on: [1, 6, 4, 6], use: { name: 'Table', from: [3, 5.5], reach: 1.5, tall: 1.5, lines: [
    'Two cups of tea and half a game of cards. Blue was winning.', 'Somebody has carved a tiny dragon into the edge.'] } },
  CHEST(9, 5.5),
  { piece: 'plant', at: [1.5, 7.5], on: [1, 7, 1, 7] },
  { piece: 'barrel', at: [9.4, 7.4], on: [9, 7, 9, 7] },
]

/** What there is in a chest that has no card in it. */
const EMPTY = ['Two moths and a button. The moths seem settled.', 'A note: \u201cGone dueling. Soup\u2019s on the stove.\u201d', 'Socks. All of them left ones.', 'Rules, in very small handwriting. Forty pages of them.', 'A deck box, with a biscuit in it.']

/** One house in each town has a card in its chest: how rare a one, or undefined for the others. */
export function prizeBehind(sim: Sim, door: Site): number | undefined {
  if (!sim.town) return undefined
  const { id } = sim.town, luck = hash2(id, 1, 77)
  return door.id === 1 + Math.floor(hash2(id, 2, 77) * 7) ? (luck < 0.45 ? 0 : luck < 0.85 ? 1 : 2) : undefined
}

/** Sees to the chest of any house in a town: whether the town's card is in it, and what is if not. */
export function stockChest(sim: Sim, room: Area, door: Site) {
  room.prize = prizeBehind(sim, door)
  room.prizeId = `chest/${sim.town?.id}`
  const chest = room.sites.find(s => s.piece === 'chest')!
  if (room.prize === undefined) chest.lines = [EMPTY[Math.floor(door.v * EMPTY.length)], chest.lines![1]]
}

export const cottageName = (n: number): string => `cottage ${n % HOBBIES.length}`
export const cottages = HOBBIES.map(({ name, tall, lines }, n) => furnished({ name: cottageName(n), furniture: [...FURNITURE, { piece: `hobby ${n}`, at: [6.55, 5.4], on: [6, 5, 6, 5], use: { name, from: [6.3, 6.8], reach: 1.6, tall, lines } }], finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0) + door.id; stockChest(sim, room, door) } }))
