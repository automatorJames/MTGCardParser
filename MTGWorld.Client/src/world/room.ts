import { type Area, type Site, SOLID } from './area.ts'

// The inside of a house: a cottage, which stands in for every house in every town but the card shop (shop.ts).

export type Piece = 'hearth' | 'bed' | 'shelf' | 'kitchen' | 'table' | 'armchair' | 'cat' | 'chest' | 'plant' | 'barrel' | 'boxes' | 'counter' | 'landbox' | 'cabinet' | 'duel1' | 'duel2' | 'fern'

export interface Furniture {
  piece: Piece
  /** Its middle, and the tiles it stands on: from one corner to the other, both included. */
  at: [number, number]
  on: [number, number, number, number]
  /** What the player can do with it: where they stand for that, how near its middle they must be, and how high its name hangs. */
  use?: { name: string; verb?: string; from: [number, number]; reach: number; tall: number; lines: string[] }
}

export const ROOM_W = 11, ROOM_H = 9

export const FURNITURE: Furniture[] = [
  { piece: 'hearth', at: [5.5, 1.5], on: [4, 1, 6, 1], use: { name: 'Fireplace', from: [5.5, 2.6], reach: 1.6, tall: 2.5, lines: [
    'The fire pops. Something in the pot smells of thyme.', 'You warm your hands. Your boots start to steam.', 'The clock on the mantel is seven minutes fast. It seems happy that way.'] } },
  { piece: 'shelf', at: [2.95, 1.4], on: [2, 1, 3, 1], use: { name: 'Bookshelf', from: [2.6, 2.6], reach: 1.6, tall: 2.6, lines: [
    '\u201cA Child\u2019s First Book of Combat Tricks.\u201d Well thumbed.', '\u201cOne Hundred Soups.\u201d Ninety of them are turnip.', 'Somebody has pressed a flower between two rulebooks.'] } },
  { piece: 'cat', at: [4.4, 2.7], on: [4, 2, 4, 2], use: { name: 'Cat', verb: 'Pet', from: [3.5, 2.9], reach: 1.3, tall: 0.8, lines: [
    'Purrrrr.', 'One ear turns toward you. The rest of the cat does not.', 'You are allowed three strokes. That was three.'] } },
  { piece: 'armchair', at: [6.65, 2.75], on: [6, 2, 6, 2], use: { name: 'Armchair', from: [6.2, 3.6], reach: 1.3, tall: 1.5, lines: [
    'It has taken the shape of whoever sits here most.', 'There is cat hair on it. There is cat hair on everything.'] } },
  { piece: 'bed', at: [9, 2.4], on: [8, 1, 9, 3], use: { name: 'Bed', from: [7.5, 2.6], reach: 1.8, tall: 1.6, lines: [
    'A patchwork quilt. No two squares are from the same shirt.', 'It looks very soft. You had better not.'] } },
  { piece: 'kitchen', at: [1.45, 4], on: [1, 3, 1, 4], use: { name: 'Kitchen', from: [2.6, 4], reach: 1.5, tall: 2.3, lines: [
    'Bread, still warm. A note says \u201cHANDS OFF.\u201d', 'Herbs hung up to dry: sage, mint, and one you can\u2019t name.'] } },
  { piece: 'table', at: [3, 6.5], on: [1, 6, 4, 6], use: { name: 'Table', from: [3, 5.5], reach: 1.5, tall: 1.5, lines: [
    'Two cups of tea and half a game of cards. Blue was winning.', 'Somebody has carved a tiny dragon into the edge.'] } },
  { piece: 'chest', at: [9, 5.5], on: [8, 5, 9, 5], use: { name: 'Treasure Chest', from: [7.5, 5.6], reach: 1.8, tall: 1.3, lines: [
    'A single card, wrapped in silk. It hums when you touch it.', 'You lower the lid, gently. It will keep.'] } },
  { piece: 'plant', at: [1.5, 7.5], on: [1, 7, 1, 7] },
  { piece: 'barrel', at: [9.4, 7.4], on: [9, 7, 9, 7] },
]

/** What there is in a chest that has no card in it. */
const EMPTY = ['Two moths and a button. The moths seem settled.', 'A note: \u201cGone dueling. Soup\u2019s on the stove.\u201d', 'Socks. All of them left ones.', 'Rules, in very small handwriting. Forty pages of them.', 'A deck box, with a biscuit in it.']

/** The room behind a door, called after it. prize is how rare a card its chest holds, if it holds one. */
export function makeRoom(door: Site, prize?: number): Area {
  const room = enclose(door, door.name, FURNITURE), chest = room.sites.find(s => s.piece === 'chest')!
  if (prize === undefined) chest.lines = [EMPTY[Math.floor(door.v * EMPTY.length)], chest.lines![1]]
  return { ...room, prize }
}

/** Four walls with furniture in them, open at the front, and one way out. */
export function enclose(door: Site, name: string, furniture: Furniture[]): Area {
  const w = ROOM_W, h = ROOM_H, blocked = new Uint8Array(w * h)
  const shut = (x0: number, y0: number, x1: number, y1: number) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) blocked[y * w + x] = SOLID }
  shut(0, 0, w - 1, 0); shut(0, 0, 0, h - 1); shut(w - 1, 0, w - 1, h - 1)
  // The front is open to the viewer, but there is only one way out.
  shut(0, h - 1, 4, h - 1); shut(6, h - 1, w - 1, h - 1)
  const sites: Site[] = []
  furniture.forEach(({ piece, at: [x, y], on, use }, id) => {
    shut(...on)
    if (use) sites.push({ id, kind: 'thing', name: use.name, region: door.region, x, y, ex: use.from[0], ey: use.from[1], v: 0.5, lines: use.lines, piece, reach: use.reach, tall: use.tall, verb: use.verb })
  })
  sites.push({ id: 99, kind: 'exit', name: 'Outside', region: door.region, x: 5.5, y: h - 0.5, ex: 5.5, ey: h - 0.8, v: 0 })
  return {
    kind: 'room', name, seed: 1, w, h, region: new Uint8Array(w * h).fill(door.region), level: new Uint8Array(w * h).fill(1),
    ground: new Uint8Array(w * h), blocked, hurdle: new Uint8Array(w * h), props: [], houses: [], sites, start: { x: 5.5, y: h - 1.9 },
  }
}
