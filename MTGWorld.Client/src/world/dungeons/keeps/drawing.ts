import type { Rng } from '../../rng.ts'
import { type Deep, type Laid, type Link, middle, type Role, type Room } from '../deep.ts'
import { hidden } from '../layout.ts'

// A keep is drawn by hand, and is the same in every world but for who is in it. What is written down is which rooms there are, where
// on a grid of cells, and which ways lead from one to another and what shuts them. What is in them besides is the kind's (Kind.build).

/** What shuts a way: a turnkey's gate (their number), a bolt on the far side, whatever the kind has for it, or the lodger. */
export type Shut = 'gate0' | 'gate1' | 'gate2' | 'bolt' | 'trick' | 'trove'

export interface Drawn {
  role: Role
  /** Its middle, in cells from the way in: east, which may be less than 0, and north. Halves lie between two cells, for a hall as broad as both. */
  at: [number, number]
  /** Tiles of floor from west to east and from north to south, both odd. */
  size: [number, number]
  /** How many stand in the way in it. */
  foes?: number
  /** Whether one of those begins here who go about from room to room. */
  walks?: boolean
  /** Which turnkey is found here, and where they stand, in tiles from the middle. Without, a little north of it. */
  key?: 0 | 1 | 2
  stand?: [number, number]
  /** A chest that anyone may open, by the north wall or so many tiles from the middle. */
  chest?: true | [number, number]
}
export interface Drawing {
  /** In the order they are to be numbered in: the way in first. */
  rooms: Record<string, Drawn>
  /** From one room to the next, what shuts it, and how many tiles from where it would be it lies, east or south. A bolt is drawn on the side of the second. */
  ways: [from: string, to: string, shut?: Shut, off?: number][]
  /** The room in one of whose walls something is hidden, and in which: 1 is the east. Nothing else may lie within five tiles of that wall. */
  secret: [string, 1 | -1]
}

export const CELL_W = 17, CELL_H = 15

/** Who there is in it: how many stay where they are, go about, and have a key. */
export const census = (p: Drawing) => { const all = Object.values(p.rooms); return { stay: all.reduce((n, o) => n + (o.foes ?? 0), 0), about: all.filter(o => o.walks).length, keys: all.filter(o => o.key !== undefined).length } }

/** The rooms and ways of it in tiles. */
export function laid(p: Drawing, r: Rng): Laid {
  const names = Object.keys(p.rooms), of = names.map(n => p.rooms[n]), west = Math.min(...of.map(o => o.at[0])), east = Math.max(...of.map(o => o.at[0])), north = Math.max(...of.map(o => o.at[1]))
  const w = Math.ceil((east - west + 1) * CELL_W) + 14
  const rooms: Room[] = of.map((o, id) => {
    const mx = Math.floor((o.at[0] - west) * CELL_W) + (CELL_W >> 1) + 7, my = Math.floor((north - o.at[1]) * CELL_H) + (CELL_H >> 1) + 2, [wide, high] = o.size
    const box = { x0: mx - (wide >> 1), y0: my - (high >> 1), x1: mx + (wide >> 1), y1: my + (high >> 1) }
    return { id, name: names[id], role: o.role, ...box, ...middle(box), step: -1 }
  })
  const h = Math.max(...rooms.map(o => o.y1)) + 5, rock = new Uint8Array(w * h).fill(1)
  const dig = (b: { x0: number; y0: number; x1: number; y1: number }) => { for (let y = b.y0; y <= b.y1; y++) for (let x = b.x0; x <= b.x1; x++) rock[y * w + x] = 0 }
  const room = (n: string) => rooms[names.indexOf(n)] ?? (() => { throw new Error(`no room is called ${n}`) })()
  const links = p.ways.map(([from, to, , off = 0], id) => ({ ...between(room(from), room(to), w, off), id }))
  rooms.forEach(dig); links.forEach(dig)
  const mx = Math.floor(rooms[0].x)
  dig({ x0: mx - 1, y0: rooms[0].y1 + 1, x1: mx + 1, y1: h - 1 })
  // How far in each is, by the ways that lead there from the front.
  rooms[0].step = 0
  for (let n = 0; n < rooms.length; n++) links.forEach((l, i) => {
    if (p.ways[i][2] === 'bolt') return
    for (const [a, b] of [[rooms[l.from], rooms[l.to]], [rooms[l.to], rooms[l.from]]]) if (a.step >= 0 && (b.step < 0 || b.step > a.step + 1)) b.step = a.step + 1
  })
  return { w, h, rock, rooms, links, secret: hidden(room(p.secret[0]), p.secret[1], w, r) }
}

/** The straight way between two rooms, three tiles wide: where the smaller of the two has its middle. */
function between(a: Room, b: Room, w: number, off: number): Link {
  const over = (lo: 'x0' | 'y0', hi: 'x1' | 'y1') => Math.min(a[hi], b[hi]) - Math.max(a[lo], b[lo]), ns = over('x0', 'x1') >= 2
  if (!ns && over('y0', 'y1') < 2) throw new Error(`${a.name} and ${b.name} don\u2019t lie side by side`)
  const [lo, hi] = ns ? (['x0', 'x1'] as const) : (['y0', 'y1'] as const), small = a[hi] - a[lo] <= b[hi] - b[lo] ? a : b
  const mid = off + Math.min(Math.max((small[lo] + small[hi]) >> 1, Math.max(a[lo], b[lo]) + 1), Math.min(a[hi], b[hi]) - 1)
  const run = ns ? { x0: mid - 1, x1: mid + 1, y0: Math.min(a.y1, b.y1) + 1, y1: Math.max(a.y0, b.y0) - 1 } : { x0: Math.min(a.x1, b.x1) + 1, x1: Math.max(a.x0, b.x0) - 1, y0: mid - 1, y1: mid + 1 }
  const u = ns ? mid : Math.floor((run.x0 + run.x1) / 2), v = ns ? Math.floor((run.y0 + run.y1) / 2) : mid
  return { id: 0, from: a.id, to: b.id, ns, ...run, x: u + 0.5, y: v + 0.5, tiles: [-1, 0, 1].map(s => (ns ? v * w + u + s : (v + s) * w + u)), open: true }
}

/** A room of a drawing by its name, and the way between two of them. */
export const named = (d: Deep, name: string): Room => d.rooms.find(o => o.name === name)!
export const wayOf = (d: Deep, a: string, b: string): Link => { const x = named(d, a).id, y = named(d, b).id; return d.links.find(l => (l.from === x && l.to === y) || (l.from === y && l.to === x))! }
/** A spot in a room, so many tiles from its middle: the middle of a tile. */
export const spot = (d: Deep, name: string, u = 0, v = 0): [number, number] => { const o = named(d, name); return [Math.floor(o.x) + 0.5 + u, Math.floor(o.y) + 0.5 + v] }
