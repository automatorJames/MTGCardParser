import { type Area, Black, Blue, Colorless, Green, Hurdle, Red, type Site, SOLID, White } from '../area.ts'
import type { Look } from '../sim/types.ts'
import type { Rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import type { Drawing } from './keeps/drawing.ts'

// What every dungeon has, whatever its kind: rooms one after another with ways between them, creatures in the way, chests, a
// fountain halfway, something hidden, and whoever is at the end of it. What sets the kinds apart is in files of their own.

export type KindName = 'crypt' | 'library' | 'catacomb' | 'foundry' | 'cellar' | 'archive' | 'hive' | KeepKind
/** The six keeps, each a kind to itself (dungeons/keeps). */
export type KeepKind = 'citadel' | 'spire' | 'bones' | 'cinders' | 'rootwood' | 'engine'

/** trick is where the kind plays its trick; hall is only on the way; side leads nowhere. In a keep somebody lodges in one, with a trove behind it. */
export type Role = 'entry' | 'trick' | 'hall' | 'fountain' | 'side' | 'boss' | 'lodger' | 'trove'
export interface Room {
  id: number
  role: Role
  /** What a drawing calls it (keeps/drawing.ts). */
  name?: string
  /** The floor from one corner tile to the other, both included, and the middle of it. */
  x0: number; y0: number; x1: number; y1: number
  x: number; y: number
  /** How far along it is, from 0 at the way in: a side room is as far as the one it hangs on. */
  step: number
}
/** A way from one room to the next, three tiles wide, and where a door would stand in it. */
export interface Link {
  id: number
  from: number
  to: number
  /** Whether one goes north or south through it, and not east or west. */
  ns: boolean
  x0: number; y0: number; x1: number; y1: number
  /** The middle of the door, and the tiles it stands on. */
  x: number; y: number
  tiles: number[]
  /** A way with no door in it is always open. */
  open: boolean
}
/** A chest: 0 and 1 lie about, 2 is hidden, 3 is what one came for, and from 4 on they are the turnkeys', one each. In a keep 7 to 9 are the trove, and from 10 on more lie about. */
export interface Box { n: number; site: Site; open: boolean }
/**
 * Somebody with a key: until they are beaten the way on stays shut, and so does their chest. Once they are, both stay open for good,
 * however often one is put out or goes home.
 */
export interface Turnkey {
  n: number
  /** What they are remembered by (Actor.post), and what they are called, once they are there. */
  post: string
  name: string
  room: number
  x: number; y: number
  /** The gate they have the key to, and the lock on it; or null where the kind has something else for them to mind (Kind.keeps). */
  link: Link | null
  lock: Site | null
}
export interface Deep {
  kind: KindName
  /** The land in whose manner it is built, which for a castle is that of whoever has it now. */
  land: number
  /** How deep and hard it is, from 1 to 5; a castle is small. */
  depth: number
  castle: boolean
  /** What only a keep has, or null. */
  keep: Keep | null
  /** What whoever is at the end is remembered by (Actor.post). */
  end: string
  /** What it is called to the game's server, and to whoever remembers what was done in it. */
  key: string
  rooms: Room[]
  links: Link[]
  /** For each tile: 1 is rock, 0 is a floor or something that stands on one, and 2 a drop with no bottom to it. */
  rock: Uint8Array
  boxes: Box[]
  fountain: { site: Site; drunk: boolean }
  /** A wall that isn't one: its tile, the little room behind it, and which way that lies. */
  secret: { x: number; y: number; k: number; way: 1 | -1; x0: number; y0: number; x1: number; y1: number; found: boolean }
  /** Where those stand who stay in their rooms, and where those begin who go from one room to another. */
  foes: [number, number][]
  wanderers: [number, number][]
  turnkeys: Turnkey[]
  boss: [number, number]
  /** Tiles with something on them that is only to be seen, for the kind to say what. */
  stands: { what: string; x: number; y: number; v: number }[]
  /** What the kind needs for its trick. */
  trick: unknown
}

/** What a keep has besides: somebody who lodges there and is no part of the way to its lord, a trove behind them, and doors that are barred from one side. */
export interface Keep {
  /** Who it is (guardians/lodgers.ts), what they are remembered by, and where they stand. */
  lodger: { key: string; post: string; room: number; x: number; y: number }
  /** The way to the trove, which is open once they are beaten. */
  trove: Link
  bolts: Bolt[]
}
/** A door with a bolt on one side of it: from there it is opened, for as long as one is in there, and is a short way back. */
export interface Bolt { link: Link; site: Site }

/** Whoever is at the end of it. */
export interface Boss {
  name: string
  look: Look
  /** Its body, from which come its size and part of its life. */
  life: number
  size: number
  girth: [number, number, number]
  /** What the door says of it, and what it says when one comes up to it and when it has lost. */
  about: string
  hail: string
  beaten: string
}

export interface Kind {
  name: KindName
  land: number
  /** What it is, in a word, and what is known of its trick at the door. */
  title: string
  rumor: string
  boss: Boss
  /** Who stands in the way in it, by the name of their card, if it isn't whoever roams its land. */
  brood?: string
  /** A keep's rooms and ways, drawn by hand. */
  drawing?: Drawing
  /** Lays it out in a way of its own, if not as the others are. */
  layout?(depth: number, r: Rng): Laid
  /** The rooms in which so many turnkeys stand, if it has something of its own that they mind, and not a gate. */
  keeps?(d: Deep, many: number): Room[]
  /** Fits it out: doors shut, things to do put up. sites and floors may be added to. */
  build(d: Deep, area: Area, r: Rng): void
  step?(d: Deep, sim: Sim, dt: number): void
  /** While a blow is being struck. */
  struck?(d: Deep, sim: Sim, touched: (x: number, y: number) => boolean): void
  /** The player has come in. */
  entered?(d: Deep, sim: Sim): void
  save?(d: Deep): unknown
  load?(d: Deep, area: Area, saved: unknown): void
}

/** Rooms and ways on a grid, before anything is put into them. */
export interface Laid { w: number; h: number; rock: Uint8Array; rooms: Room[]; links: Link[]; secret: Deep['secret'] }

export const KIND_OF: Partial<Record<number, KindName>> = { [White]: 'crypt', [Blue]: 'library', [Black]: 'catacomb', [Red]: 'foundry', [Green]: 'cellar', [Colorless]: 'archive' }

export const middle = (r: { x0: number; y0: number; x1: number; y1: number }) => ({ x: (r.x0 + r.x1 + 1) / 2, y: (r.y0 + r.y1 + 1) / 2 })
export const within = (r: { x0: number; y0: number; x1: number; y1: number }, x: number, y: number, edge = 0) => x >= r.x0 - edge && x < r.x1 + 1 + edge && y >= r.y0 - edge && y < r.y1 + 1 + edge
export const roomAt = (d: Deep, x: number, y: number): Room | undefined => d.rooms.find(r => within(r, x, y))
/** The way on from a room, and the ways to and from it. */
export const onward = (d: Deep, room: Room): Link | undefined => d.links.find(l => l.from === room.id && d.rooms[l.to].role !== 'side')
export const waysOf = (d: Deep, room: Room): Link[] => d.links.filter(l => l.from === room.id || l.to === room.id)

/** Puts up something to do something with, which one can't walk through. */
export function put(area: Area, name: string, x: number, y: number, more: Partial<Site>, solid = true): Site {
  const s: Site = { id: area.sites.length + 1, kind: 'thing', name, region: area.region[0], x, y, ex: x, ey: y + 0.95, v: 0.5, ...more }
  area.sites.push(s)
  if (solid) area.blocked[Math.floor(y) * area.w + Math.floor(x)] = SOLID
  return s
}

/** Whether a tile lies on the straight ways across a room from door to door, which are to be left free. */
export const crossed = (d: Deep, room: Room, x: number, y: number): boolean => {
  const u = Math.floor(x), v = Math.floor(y), mx = Math.floor(room.x), my = Math.floor(room.y)
  // A way need not be in the middle of the wall where a room is wider than its neighbor.
  return waysOf(d, room).some(l => (l.ns ? Math.abs(u - Math.floor(l.x)) <= 1 && (l.y < room.y ? v <= my + 1 : v >= my - 1) : Math.abs(v - Math.floor(l.y)) <= 1 && (l.x < room.x ? u <= mx + 1 : u >= mx - 1)))
}

/** Stands something in a room where it is in nobody's way. False where there is no room for it. */
export function stand(d: Deep, area: Area, room: Room, what: string, i: number, j: number, r: Rng, solid = true): boolean {
  const k = j * area.w + i
  if (d.rock[k] || area.blocked[k] || area.hurdle[k] || crossed(d, room, i, j)) return false
  // Nor before the wall that isn't one.
  if (Math.hypot(d.secret.x - i - 0.5, d.secret.y - j - 0.5) < 2.2) return false
  if (area.sites.some(s => Math.abs(s.x - i - 0.5) < 1.2 && Math.abs(s.y - j - 0.5) < 1.6)) return false
  d.stands.push({ what, x: i + 0.5, y: j + 0.5, v: r() })
  if (solid) area.blocked[k] = SOLID
  return true
}

export function shutLink(area: Area, l: Link) { l.open = false; for (const k of l.tiles) area.blocked[k] = SOLID }
export function freeLink(area: Area, l: Link) { l.open = true; for (const k of l.tiles) area.blocked[k] = 0 }
/** A turnkey's gate stands open, and its lock is gone. */
export function unlock(area: Area, t: Turnkey) {
  if (!t.link || t.link.open) return
  freeLink(area, t.link)
  area.sites = area.sites.filter(s => s !== t.lock)
}
/** Whether a turnkey has been beaten, or the one at the end, after whom nobody is left. */
export const passed = (sim: Sim, d: Deep, t: Turnkey): boolean => sim.beaten.has(t.post) || sim.beaten.has(d.end)
/** A door opens, which is heard and felt. */
export function openLink(sim: Sim, l: Link, how = 'gate') {
  if (l.open) return
  freeLink(sim.area, l)
  sim.happenAt(how, { x: l.x, y: l.y, region: sim.regionHere })
}

export function pit(area: Area, k: number, on = true) { area.hurdle[k] = on ? Hurdle.Pit : Hurdle.None }

/** Calls this once so many seconds have gone by, for as long as it is asked. */
export const every = (sim: Sim, dt: number, seconds: number, off = 0): boolean => Math.floor((sim.time + off) / seconds) !== Math.floor((sim.time + off - dt) / seconds)
