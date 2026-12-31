import type { Furniture, Lamp } from '../rooms/plan.ts'
import { at, childish, FACING, type House, type Kind, type Nook, type Room, type Spot, type Town } from './house.ts'
import { slot } from './slots.ts'
import { look } from './uses.ts'

// Rooms that any land may have beside the one with its counter, for as long as it has none of its own; and small words for telling rooms.
// A room of a ground floor is as deep as the shop beside it, which is h; one upstairs is eight deep. The doorways are in the fourth and
// third row from the front, so there the tiles along a side wall are left free; and upstairs so is the whole last row, where the stairs end.

const { E, S, W } = FACING

export const nook = (x: number, y: number, w: number, h: number, ...kinds: Kind[]): Nook => ({ at: [x, y], size: [w, h], kinds })
export const lamp = (x: number, y: number, up: number, strong = 7, color = 0xffc878, far = 7): Lamp => ({ x, y, up, strong, color, far })
/** The tiles a thing stands on that is so many wide and deep, by its middle. */
export const under = (x: number, y: number, w: number, d = 1): Furniture['on'] => { const u = Math.round(x - w / 2), v = Math.floor(y - (d - 1) / 2); return [u, v, u + w - 1, v + d - 1] }

/** A land's light, by which its rooms are lit, and its own tables, if it has some: what they are called, how wide they are and how far from the middle one sits. */
export interface Style { light: number; glow?: number; table?: { piece: string; sits: number; name: string; lines: string[] }[] }

const HALL = [
  { piece: 'hall table', sits: 1.5, name: 'Table', lines: ['Both players are down to two life, and both are trying to look calm.', 'The whole table shakes when somebody declares an attack.'] },
  { piece: 'hall table', sits: 1.5, name: 'Table', lines: ['Both graveyards are full, and nobody has any cards left in hand.', '\u201cIs that land tapped, or just crooked?\u201d \u201cCrooked.\u201d \u201cIt\u2019s tapped.\u201d'] },
]
/** A table for two, one in the west and one in the east. They are asked for a duel from below their chairs, so the row after it has to be free. */
export function duel(x: number, y: number, n: number, { table = HALL }: Partial<Style> = {}): { table: Furniture; chairs: Spot[] } {
  const { piece, sits, name, lines } = table[n % table.length]
  return { table: { piece, at: [x, y], on: [Math.floor(x) - 1, Math.floor(y), Math.floor(x), Math.floor(y)], use: look(name, [x, y + 1.1], 1.2, 1.3, lines, 'Watch the game') }, chairs: [at(x - sits, y, E), at(x + sits, y, W)] }
}

/** Where the four play who duel for ante, with the marshal, the sign for the tournament and the draft's. With stairs it has them along its eastern wall. */
export function playRoom(h: number, style: Style, stairs: boolean, look = ''): Room {
  const a = duel(4, h - 4.5, 0, style), b = duel(4, h - 2.5, 1, style)
  return {
    name: 'play', look, size: [9, h],
    furniture: stairs ? [a.table, b.table, slot('tourney', [3.6, 1.6], [3.6, 2.7]), slot('draft', [1.6, 3.6], [2.7, 3.8], 0.6)] : [a.table, b.table, slot('tourney', [5.6, 1.6], [5.6, 2.7]), slot('draft', [7.4, 3.6], [6.4, 3.8], -0.6)],
    marshal: stairs ? at(4.3, 3.4, S) : at(4.4, 2.6, S), chairs: [...a.chairs, ...b.chairs], about: stairs ? [] : [{ x: 2.4, y: 3.2 }],
    nooks: stairs ? [nook(1, 1, 2, 1, 'wall', 'wares')] : [nook(1, 1, 3, 1, 'wall', 'wares', 'snack'), ...(h > 11 ? [nook(1, 3, 4, 3, 'game', 'cozy')] : [])],
    lamps: [lamp(4, h - 3.4, 2.3, 9, style.light, 8), lamp(4, 2.6, 2.2, 6, style.light, 6)],
  }
}

/** Third rooms, each with a character of its own: which one a town has is its own luck. */
export function thirdRoom(t: Town, h: number, style: Style, looks: readonly string[] = ['']): Room {
  const look_ = t.among(21, looks), light = (x: number, y: number, up: number, strong = 7) => lamp(x, y, up, strong, style.light), deep = h - 6
  const all: Room[] = [
    { // The children have it.
      name: 'playroom', look: look_, size: [9, h], furniture: [], lamps: [light(4.5, 4.5, 2.4, 9), light(2.4, 2, 2)],
      nooks: [nook(1, 1, 3, 1, 'wares'), nook(5, 1, 2, 1, 'wall', 'pet'), nook(1, 3, 5, deep > 4 ? 4 : 3, 'game'), nook(1, h - 4, 4, 2, 'cozy', 'odd')], about: [{ x: 6.6, y: 3.4 }, { x: 6.4, y: h - 1.7 }],
    },
    { // Somewhere to sit and eat.
      name: 'lounge', look: look_, size: [9, h], furniture: [], lamps: [light(2.6, 2.4, 2, 8), light(5.4, h - 4, 2.2, 7)],
      nooks: [nook(1, 1, 3, 1, 'snack'), nook(5, 1, 2, 1, 'wall', 'wares'), nook(1, 4, 3, 2, 'cozy'), nook(5, 3, 2, 2, 'cozy', 'pet'), nook(1, h - 3, 4, 1, 'odd', 'pet')], about: [{ x: 4.6, y: 3.4 }, { x: 5, y: h - 3.6 }],
    },
    { // Old things, and somebody who makes new ones.
      name: 'museum', look: look_, size: [9, h], furniture: [], lamps: [light(2.6, 2.4, 2.2, 7), light(4.5, h - 4.4, 2.2, 8)],
      nooks: [nook(1, 1, 3, 1, 'museum'), nook(5, 1, 2, 1, 'museum'), nook(1, 4, 3, 1, 'museum'), nook(5, 4, 1, 1, 'museum', 'pet'), nook(1, h - 4, 3, 2, 'odd', 'cozy')], about: [{ x: 4.5, y: 3.2 }, { x: 5.4, y: h - 2.6 }],
    },
    { // A workshop: paints, books and a good lamp.
      name: 'workshop', look: look_, size: [9, h], furniture: [], lamps: [light(4, 5, 1.9, 9), light(5.6, 2.2, 2, 6)],
      nooks: [nook(1, 1, 2, 1, 'wares'), nook(4, 1, 3, 1, 'wares'), nook(1, 3, 4, 3, 'odd'), nook(1, h - 3, 3, 1, 'wares', 'museum', 'odd')], about: [{ x: 6, y: 4 }, { x: 5.6, y: h - 1.7 }],
    },
  ]
  // Half of those that have children in them give the room to them.
  return childish(t) && t.luck(23) < 0.6 ? all[0] : t.among(22, all)
}

/** What is upstairs: the glass cabinet and old things, or a loft for playing in. The western end of its last rows is where the stairs may come up, and so is the eastern. */
export function upstairs(t: Town, style: Style, wide: 15 | 23, look = ''): Room {
  const light = (x: number, y: number, up: number, strong = 8) => lamp(x, y, up, strong, style.light, 8), long = wide === 23
  const far: Nook[] = long ? [nook(15, 1, 3, 1, 'museum', 'wares'), nook(19, 1, 2, 1, 'wall', 'wares'), nook(16, 3, 5, 3, 'game', 'cozy', 'odd')] : [], more: Lamp[] = long ? [light(18, 4, 2.3)] : []
  return t.luck(31) < (childish(t) ? 0.35 : 0.7) ? {
    name: 'gallery', look, size: [wide, 8], furniture: [slot('cabinet', [7.5, 1.6], [7.5, 2.7])], lamps: [light(7.5, 2.6, 2.2), light(3.5, 4, 2.2), light(11.5, 4, 2.2), ...more],
    nooks: [nook(2, 1, 3, 1, 'museum'), nook(10, 1, 3, 1, 'museum', 'wares'), nook(2, 3, 3, 2, 'museum', 'cozy'), nook(10, 3, 3, 3, 'odd', 'museum'), ...far], about: [{ x: 6.4, y: 3.2 }, { x: 8.8, y: 4.6 }],
  } : {
    name: 'loft', look, size: [wide, 8], furniture: [slot('cabinet', [12.4, 1.6], [12.4, 2.7])], lamps: [light(4, 3.4, 2.2, 9), light(10.5, 3.6, 2.2, 9), ...more],
    nooks: [nook(2, 1, 3, 1, 'wares', 'snack'), nook(6, 1, 3, 1, 'wall', 'museum'), nook(2, 3, 5, 3, 'game', 'odd'), nook(9, 3, 3, 2, 'cozy', 'odd'), ...far], about: [{ x: 7.8, y: 3.6 }, { x: 12.8, y: 4.4 }],
  }
}
/** The smaller room upstairs that the grandest shops have beside the large one. */
export function chamber(t: Town, style: Style, look = ''): Room {
  return {
    name: 'chamber', look, size: [9, 8], furniture: [], lamps: [lamp(4.5, 3.4, 2.2, 9, style.glow ?? style.light, 8)],
    nooks: t.luck(32) < (childish(t) ? 0.3 : 0.6) ? [nook(1, 1, 3, 1, 'museum', 'wares'), nook(5, 1, 2, 1, 'wall', 'wares'), nook(3, 3, 3, 3, 'odd')] : [nook(1, 1, 2, 1, 'wares'), nook(4, 1, 3, 1, 'snack', 'museum'), nook(2, 3, 4, 3, 'game', 'cozy')], about: [{ x: 6.5, y: 2.8 }],
  }
}

/** The shops of a land that has only told the room with its counter: that one with the four at their tables beside it, and as many of the rooms above as the town has. */
export function around(t: Town, shop: Room, style: Style, looks?: { play?: string; third?: readonly string[]; upper?: string; chamber?: string }): House {
  const h = shop.size[1], two = t.splendor > 1, play = playRoom(h, style, two, looks?.play), counter: Room = two ? shop : { ...shop, furniture: [...shop.furniture, ...CABINETS(shop)] }
  if (!two) return { ground: t.splendor ? [thirdRoom(t, h, style, looks?.third), counter, play] : [counter, play] }
  const w = shop.size[0] + 8, grand = t.splendor === 3, upper = grand ? [chamber(t, style, looks?.chamber), upstairs(t, style, 15, looks?.upper)] : [upstairs(t, style, 15, looks?.upper)]
  return { ground: [counter, play], upper, over: Math.max(0, w - (grand ? 23 : 15)), stairs: w - 3 }
}
/** Where the glass cabinet stands in a shop that has no upper story: every room with a counter says so by a place it leaves free (cabinet). */
const CABINETS = (shop: Room): Furniture[] => (shop.cabinet ? [slot('cabinet', ...shop.cabinet)] : [])
