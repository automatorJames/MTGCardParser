import type { Area, Site } from '../area.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { lookAt } from '../sim/places.ts'
import type { Furniture } from './plan.ts'

// What many a house has: a hearth, a cat and a chest, and what is in the chest. The cottages themselves are in dwellings.ts.

/** A hearth in the wall behind, by its middle; the cat that goes with one; and a chest: for whatever house has room for them. What burns and what breathes is drawn by fireside (render/insides/cottage.ts). */
export const FIRE = (x: number): Furniture => (
  { piece: 'hearth', at: [x, 1.5], on: [Math.floor(x) - 1, 1, Math.floor(x) + 1, 1], use: { name: 'Fireplace', from: [x, 2.6], reach: 1.6, tall: 2.5, lines: [
    'The fire pops. Something in the pot smells of thyme.', 'You warm your hands. Your boots start to steam.', 'The clock on the mantel is seven minutes fast. It seems happy that way.'] } })
export const CAT = (x: number, y: number): Furniture => (
  { piece: 'cat', at: [x, y], on: [Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y)], use: { name: 'Cat', verb: 'Pet', act: (sim, s) => { sim.happenAt('purr', s); lookAt(sim, s) }, from: [x - 0.9, y + 0.2], reach: 1.3, tall: 0.8, lines: [
    'Purrrrr.', 'One ear turns toward you. The rest of the cat does not.', 'You are allowed three strokes. That was three.'] } })
export const CHEST = (x: number, y: number, from: [number, number] = [x - 1.5, y + 0.1]): Furniture => (
  { piece: 'chest', at: [x, y], on: [Math.floor(x) - 1, Math.floor(y), Math.floor(x), Math.floor(y)], use: { name: 'Treasure Chest', from, reach: 1.8, tall: 1.3, lines: ['This chest is empty.'] } })

/** What there is in a chest that has no card in it. */
const EMPTY = [
  'There is no card in this chest, only two moths and a button.', 'There is no card in this chest, only a note: \u201cGone dueling. Soup\u2019s on the stove.\u201d', 'There is no card in this chest, only socks. All of them are left ones.',
  'There is no card in this chest, only the rules of the game: forty pages, in very small handwriting.', 'There is no card in this chest, only a deck box with a biscuit in it.',
]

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
  if (room.prize === undefined) chest.lines = [EMPTY[Math.floor(door.v * EMPTY.length)]]
}
