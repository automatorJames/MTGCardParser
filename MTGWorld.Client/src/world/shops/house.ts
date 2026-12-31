import { type Area, rises, type Site, SOLID, type Stairs, tileAt } from '../area.ts'
import type { Furniture, Lamp } from '../rooms/plan.ts'
import { hash2 } from '../rng.ts'
import { STEP } from '../sim/types.ts'
import type { Splendor } from '../shop.ts'

// How a card shop of several rooms is put together. A land tells its rooms one by one (shops/lands), each in tiles of its own with its walls
// on the outermost of them, and says which stand side by side below and which above; here they are set into one grid. The upper story
// stands behind the lower one and higher, as steps do, so that both are seen from in front and nothing is hidden by a floor.

export interface Spot { x: number; y: number; facing: number }
const E = 0, S = Math.PI / 2, W = Math.PI, N = -Math.PI / 2
export const FACING = { E, S, W, N }
export const at = (x: number, y: number, facing: number): Spot => ({ x, y, facing })

/** What a scene is for: things on shelves, food, what hangs on a wall, animals, children at a game, somewhere to sit, old things behind glass, or anything else to look at. */
export type Kind = 'wares' | 'snack' | 'wall' | 'pet' | 'game' | 'cozy' | 'museum' | 'odd'
/** A child at a game: where, and what they say to whoever talks to them. One who runs goes round and round the table. */
export interface Kid extends Spot { says: string[]; runs?: boolean }
/** Something to look at that any shop may have (shops/scenes.ts), in tiles of its own from its northwest corner. */
export interface Scene {
  key: string; kind: Kind; size: [number, number]; furniture: Furniture[]; lamp?: Lamp; kids?: Kid[]
  /** What the children shout to each other: who of them, and what. */
  banter?: [number, string][][]
  /** Whether it needs the wall behind, on which part of it hangs. */
  hung?: boolean
  /** The lands that have it, if not all. */
  only?: readonly number[]
}
/** A place kept free in a room for one of the scenes: its northwest tile, how many tiles, and which kinds suit it. What stands along a wall has the row in front of it left free by whoever tells the room. */
export interface Nook { at: [number, number]; size: [number, number]; kinds: readonly Kind[] }

export interface Room {
  name: string
  /** Which of the floors and walls that its land has it gets (art/stores/house.ts), if not the usual ones. */
  look?: string
  size: [number, number]
  /** In the room with the counter, that comes first, and after it whatever the hand sees to. */
  furniture: Furniture[]
  lamps: Lamp[]
  /** What else can't be walked on. Corners of tiles, both included. */
  shut?: [number, number, number, number][]
  nooks?: Nook[]
  /** Where the glass cabinet goes if there is nowhere better for it upstairs: its spot, from where one looks into it, and its turn. */
  cabinet?: [[number, number], [number, number], number?]
  /** Whoever keeps the shop, whoever helps, the marshal, and the four who play for ante; the others at tables; and those who look about. */
  keeper?: Spot; hand?: Spot; marshal?: Spot; chairs?: Spot[]; seats?: Spot[]; about?: { x: number; y: number }[]
}

/** The rooms of a shop, each story from west to east. Neighbors share a wall. */
export interface House {
  ground: Room[]
  upper?: Room[]
  /** The column of the ground floor's at which the upper story begins. */
  over?: number
  /** The western of the two columns of the stairs, which begin before the wall behind and have a wall of the room on one side. The third column, on the side of the room, is taken by the bannister. Rows 1 to 3 have to be left free. */
  stairs?: number
  /** In which rows from the front the doorway between two rooms is, two tiles deep: the northern of them, counted from the front wall. */
  gap?: number
}

/** What a land knows of the town it tells the shop of. luck is a number between 0 and 1 that is the town's own, and among one of a list by that. */
export interface Town { id: number; region: number; nth: number; way: 0 | 1; tone: number; splendor: Splendor; luck(salt: number): number; among<T>(salt: number, list: readonly T[]): T }
/** A land's shops: one function, in a file of its own. */
export type Land = (town: Town) => House

/** A room where it stands. */
export interface Stand { name: string; look: string; x: number; y: number; w: number; h: number; level: number; counter: boolean }
/** A shop, put together. What is upstairs is told in the same grid. */
export interface Shop {
  region: number; tone: number; splendor: Splendor; w: number; h: number
  /** Whether it is the other way about from how its land tells it. */
  mirrored: boolean
  rooms: Stand[]
  /** The row that the ground floor begins with, which is 0 where nothing is above it. */
  ground: number
  furniture: Furniture[]
  lamps: Lamp[]
  shut: [number, number, number, number][]
  /** The doorways: the column of a wall, and its rows. */
  gaps: { x: number; y0: number; y1: number }[]
  stairs?: Stairs & { bannister: number }
  door: number
  keeper: Spot; hand?: Spot; marshal: Spot; chairs: Spot[]; seats: Spot[]; about: { x: number; y: number }[]
  kids: Kid[]
  /** What they shout, by their numbers in kids. */
  banter: [number, string][][]
  scenes: string[]
}

/** Whether children play in a town's shop at all, where there is room for them. Whoever tells a room can ask as well, and give it to them. */
export const childish = (t: Town): boolean => t.luck(900) < 0.72

/** How many levels the upper story is over the lower one, and how many rows its stairs take. */
export const STORY = 6, FLIGHT = 4

const moved = (f: Furniture, x: number, y: number): Furniture => ({ ...f, at: [f.at[0] + x, f.at[1] + y], on: [f.on[0] + x, f.on[1] + y, f.on[2] + x, f.on[3] + y], use: f.use && { ...f.use, from: [f.use.from[0] + x, f.use.from[1] + y] } })

/** Puts a shop together of its rooms, with scenes in its nooks. again is for a town that would have the same ones as another. */
export function build(house: House, town: Town, scenes: readonly Scene[], again = 0): Shop {
  const { ground, upper, over = 0, gap = 4 } = house
  const wide = (rooms: Room[]) => rooms.reduce((n, r) => n + r.size[0] - 1, 1), deep = upper ? upper[0].size[1] - 1 : 0, w = Math.max(wide(ground), upper ? over + wide(upper) : 0), h = deep + ground[0].size[1]
  const shop: Shop = {
    region: town.region, tone: town.tone, splendor: town.splendor, w, h, mirrored: false, rooms: [], ground: deep, furniture: [], lamps: [], shut: [], gaps: [], door: Math.floor(wide(ground) / 2),
    keeper: at(0, 0, S), marshal: at(0, 0, S), chairs: [], seats: [], about: [], kids: [], banter: [], scenes: [],
  }
  const games = childish(town) ? 1 + (town.splendor > 1 && town.luck(901) < 0.6 ? 1 : 0) : 0, taken = new Set<string>()
  let playing = 0, nth = 0, counter = 0
  /** Which scene comes into a nook: one that fits, that isn't in this shop yet, and that is as good as chance has it. */
  const fits = ({ at: nook, size: [a, b], kinds }: Nook): Scene | undefined => {
    const n = nth++, luck = (s: Scene) => hash2(town.id * 131 + n, scenes.indexOf(s), 77 + again), all = scenes.filter(s => s.size[0] <= a && s.size[1] <= b && (nook[1] === 1 || !s.hung) && kinds.includes(s.kind) && !taken.has(s.key) && (!s.only || s.only.includes(town.region)) && (s.kind !== 'game' || playing < games))
    // Where children may be they are, for as long as the shop has any.
    const here = all.some(s => s.kind === 'game') ? all.filter(s => s.kind === 'game') : all
    return here.sort((p, q) => luck(p) - luck(q))[0]
  }
  const put = (room: Room, x: number, y: number, level: number) => {
    const up = (level - 1) * STEP, spot = <T extends { x: number; y: number }>(s: T): T => ({ ...s, x: s.x + x, y: s.y + y })
    shop.rooms.push({ name: room.name, look: room.look ?? '', x, y, w: room.size[0], h: room.size[1], level, counter: !!room.keeper })
    if (room.keeper) counter = shop.furniture.length
    shop.furniture.push(...room.furniture.map(f => moved(f, x, y)))
    shop.lamps.push(...room.lamps.map(l => ({ ...spot(l), up: l.up + up })))
    shop.shut.push(...(room.shut ?? []).map(([a, b, c, d]): [number, number, number, number] => [a + x, b + y, c + x, d + y]))
    if (room.keeper) shop.keeper = spot(room.keeper)
    if (room.hand) shop.hand = spot(room.hand)
    if (room.marshal) shop.marshal = spot(room.marshal)
    shop.chairs.push(...(room.chairs ?? []).map(spot)); shop.seats.push(...(room.seats ?? []).map(spot)); shop.about.push(...(room.about ?? []).map(spot))
    for (const nook of room.nooks ?? []) {
      const s = fits(nook)
      if (!s) continue
      taken.add(s.key); shop.scenes.push(s.key)
      if (s.kind === 'game') playing++
      const u = x + nook.at[0] + Math.floor((nook.size[0] - s.size[0]) / 2), v = y + nook.at[1] + (nook.at[1] === 1 ? 0 : Math.floor((nook.size[1] - s.size[1]) / 2)), first = shop.kids.length
      shop.furniture.push(...s.furniture.map(f => moved(f, u, v)))
      if (s.lamp) shop.lamps.push({ ...s.lamp, x: s.lamp.x + u, y: s.lamp.y + v, up: s.lamp.up + up })
      shop.kids.push(...(s.kids ?? []).map(k => ({ ...k, x: k.x + u, y: k.y + v })))
      shop.banter.push(...(s.banter ?? []).map(talk => talk.map(([who, says]): [number, string] => [who + first, says])))
    }
  }
  const row = (rooms: Room[], x: number, y: number, level: number) => {
    rooms.forEach((room, i) => {
      put(room, x, y, level)
      x += room.size[0] - 1
      if (i < rooms.length - 1) shop.gaps.push({ x, y0: y + room.size[1] - gap, y1: y + room.size[1] - gap + 1 })
    })
  }
  row(ground, 0, deep, 1)
  if (upper) row(upper, over, 0, 1 + STORY)
  // Whoever looks about gives way to what came to stand there.
  for (const o of shop.about) {
    const stood = (x: number, y: number) => shop.furniture.some(f => x >= f.on[0] && x < f.on[2] + 1 && y >= f.on[1] && y < f.on[3] + 1) || [...shop.kids, ...shop.chairs, ...shop.seats, shop.keeper, shop.hand ?? shop.keeper, shop.marshal, ...shop.about.filter(p => p !== o)].some(k => Math.hypot(k.x - x, k.y - y) < 0.8)
    const by = [[0, 0], [0, 1], [-1, 0], [1, 0], [0, -1], [1, 1], [-1, 1], [0, 2], [-2, 0], [2, 0]].find(([u, v]) => !stood(o.x + u, o.y + v) && !stood(o.x + u, o.y + v + 0.4))
    if (by) { o.x += by[0]; o.y += by[1] }
  }
  // The counter comes first, and then what the hand sees to, as they are known by their numbers (stores.ts).
  shop.furniture.unshift(...shop.furniture.splice(counter, shop.hand ? 2 : 1))
  if (house.stairs !== undefined) {
    const x0 = house.stairs, west = [0, ...shop.gaps.filter(g => g.y0 >= deep).map(g => g.x)].includes(x0 - 1)
    shop.stairs = { x0, x1: x0 + 1, y0: deep, y1: deep + FLIGHT - 1, low: 1, high: 1 + STORY, bannister: west ? x0 + 2 : x0 - 1 }
  }
  fill(shop)
  return town.luck(902) < 0.5 ? mirrored(shop) : shop
}

/** Seven come in where most do, and each has to be somewhere: with too few places told, they stand about wherever is free, a room each. */
function fill(shop: Shop) {
  if (shop.seats.length + shop.about.length > 7) return
  const a = enter(shop, { region: 0 } as Site, ''), seen = new Set<number>(), todo = [tileAt(a, a.start.x, a.start.y)]
  while (todo.length) {
    const k = todo.pop()!, x = k % a.w, y = Math.floor(k / a.w)
    if (seen.has(k) || a.blocked[k]) continue
    seen.add(k)
    for (const [u, v] of [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]]) if (u >= 0 && v >= 0 && u < a.w && v < a.h && !rises(a, x + 0.5, y + 0.5, u, v)) todo.push(v * a.w + u)
  }
  const { stairs } = shop, near = (o: { x: number; y: number }, x: number, y: number) => Math.hypot(o.x - x, o.y - y)
  for (let n = 0; shop.seats.length + shop.about.length < 8 && n < 400; n++) {
    const r = shop.rooms[n % shop.rooms.length], x = r.x + 1.5 + Math.floor(hash2(n, r.w, 5) * (r.w - 2)), y = r.y + 2.5 + Math.floor(hash2(n, r.h, 6) * (r.h - 4))
    if (!seen.has(tileAt(a, x, y)) || Math.abs(x - shop.door - 0.5) < 1.2 || (stairs && Math.abs(x - stairs.x0 - 1) < 2 && y > stairs.y0 - 2 && y < stairs.y1 + 3) || shop.gaps.some(g => Math.abs(x - g.x - 0.5) < 2 && y > g.y0 - 0.5 && y < g.y1 + 1.5)) continue
    if (shop.furniture.some(f => f.use && near({ x: f.use.from[0], y: f.use.from[1] }, x, y) < 0.9) || [...shop.chairs, ...shop.seats, ...shop.about, ...shop.kids, shop.marshal].some(o => near(o, x, y) < 1.2)) continue
    shop.about.push({ x, y })
  }
}

/** The same shop as in a mirror. */
function mirrored(s: Shop): Shop {
  const { w } = s, spot = <T extends Spot>(o: T): T => ({ ...o, x: w - o.x, facing: W - o.facing }), col = (x: number) => w - 1 - x
  return {
    ...s, mirrored: true, rooms: s.rooms.map(r => ({ ...r, x: w - r.x - r.w })), door: col(s.door), gaps: s.gaps.map(g => ({ ...g, x: col(g.x) })), shut: s.shut.map(([a, b, c, d]) => [col(c), b, col(a), d]),
    lamps: s.lamps.map(l => ({ ...l, x: w - l.x })), stairs: s.stairs && { ...s.stairs, x0: col(s.stairs.x1), x1: col(s.stairs.x0), bannister: col(s.stairs.bannister) },
    furniture: s.furniture.map(f => ({ ...f, at: [w - f.at[0], f.at[1]], on: [col(f.on[2]), f.on[1], col(f.on[0]), f.on[3]], turn: f.turn && -f.turn, use: f.use && { ...f.use, from: [w - f.use.from[0], f.use.from[1]] } })),
    keeper: spot(s.keeper), hand: s.hand && spot(s.hand), marshal: spot(s.marshal), chairs: s.chairs.map(spot), seats: s.seats.map(spot), kids: s.kids.map(spot), about: s.about.map(o => ({ x: w - o.x, y: o.y })),
  }
}

/** What a piece of furniture is called in its room: its place in the list, but clear of the numbers that those at the tables have (rooms/regulars.ts) and the way out. */
export const siteId = (nth: number) => (nth < 60 ? nth : nth + 100)

/** The inside of a shop as one walks about in it. */
export function enter(shop: Shop, door: Site, name: string): Area {
  const { w, h, region } = shop, blocked = new Uint8Array(w * h).fill(SOLID), level = new Uint8Array(w * h).fill(1)
  const each = (x0: number, y0: number, x1: number, y1: number, to: (k: number) => void) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) to(y * w + x) }
  if (shop.ground) each(0, 0, w - 1, shop.ground, k => { level[k] = 1 + STORY })
  for (const r of shop.rooms) each(r.x + 1, r.y + 1, r.x + r.w - 2, r.y + r.h - 2, k => { blocked[k] = 0 })
  for (const g of shop.gaps) each(g.x, g.y0, g.x, g.y1, k => { blocked[k] = 0 })
  for (const s of shop.shut) each(...s, k => { blocked[k] = SOLID })
  const { stairs } = shop
  if (stairs) { each(stairs.bannister, stairs.y0, stairs.bannister, stairs.y1, k => { blocked[k] = SOLID }); each(stairs.x0, stairs.y0, stairs.x1, stairs.y1, k => { blocked[k] = 0 }) }
  const sites: Site[] = []
  shop.furniture.forEach(({ piece, at: [x, y], on, use }, n) => {
    each(...on, k => { blocked[k] = SOLID })
    if (use) sites.push({ id: siteId(n), kind: 'thing', name: use.name, region, x, y, ex: use.from[0], ey: use.from[1], v: 0.5, lines: use.lines, piece, reach: use.reach, tall: use.tall, verb: use.verb, act: use.act, prompt: use.prompt })
  })
  const mid = shop.door + 0.5
  blocked[(h - 1) * w + shop.door] = 0
  sites.push({ id: 99, kind: 'exit', name: 'Outside', region: door.region, x: mid, y: h - 0.5, ex: mid, ey: h - 0.8, v: 0 })
  return {
    kind: 'room', name, seed: shop.tone, w, h, region: new Uint8Array(w * h).fill(door.region), level, ground: new Uint8Array(w * h), blocked, hurdle: new Uint8Array(w * h),
    props: [], houses: [], sites, start: { x: mid, y: h - 1.9 }, ...(stairs && { stairs: [stairs] }), shop,
  }
}

/** The room a spot is in, or the nearest to it on its story. */
export function roomAt(shop: Shop, x: number, y: number): Stand {
  const off = (r: Stand) => Math.max(r.x + 0.5 - x, x - (r.x + r.w - 0.5), 0) + 3 * Math.max(r.y - y, y - (r.y + r.h - 0.5), 0)
  return shop.rooms.reduce((a, b) => (off(b) < off(a) ? b : a))
}
