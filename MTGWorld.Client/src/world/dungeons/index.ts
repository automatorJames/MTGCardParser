import type { Area, Site } from '../area.ts'
import { type Rng, rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { lodgerOf, lordOf as lordOfKeep, postOf } from '../guardians/index.ts'
import { archive } from './archive.ts'
import { catacomb } from './catacomb.ts'
import { crypt } from './crypt.ts'
import { type Bolt, type Box, type Deep, type Kind, KIND_OF, type KindName, type Link, put, type Room, shutLink } from './deep.ts'
import { census, laid } from './keeps/drawing.ts'
import { KEEP_KINDS, KEEP_OF } from './keeps/index.ts'
import { foundry } from './foundry.ts'
import { lay } from './layout.ts'
import { library } from './library.ts'
import { hive } from './hive.ts'
import { cellar } from './cellar.ts'

// The dungeons laid out by chance, a kind to a land, each a file beside this one. How one looks is in render/insides/dungeons.

const KINDS = (): Kind[] => [
  crypt,
  library,
  catacomb,
  foundry,
  cellar,
  archive,
  hive,
  ...KEEP_KINDS(),
]
let known: Map<KindName, Kind> | null = null
export const kindOf = (name: KindName): Kind => (known ??= new Map(KINDS().map(k => [k.name, k]))).get(name)!

/** What lies behind a door, before one goes in: null for a place that is no dungeon of these, as the dragon's den. */
export interface Way { kind: KindName; land: number; depth: number; castle: boolean; key: string; /** The keep of a land. */ keep?: boolean }
export function wayInto(sim: Sim, door: Site): Way | null {
  if (door.kind === 'hive') return { kind: 'hive', land: door.region, castle: false, depth: 4, key: 'dungeon/hive' }
  // Harder than a dungeon in the same place, and never as easy as the first ones are.
  if (door.kind === 'keep') return { kind: KEEP_OF[door.region]!, land: door.region, castle: false, keep: true, depth: Math.max(2, Math.min(4, depthOf(sim, door))), key: `hold/${door.region}` }
  const castle = door.kind === 'castle', land = castle ? (sim.world.territories?.[(door.territory ?? 0) - 1]?.owner ?? door.region) : door.region, kind = KIND_OF[land]
  if (!kind || (!castle && door.kind !== 'dungeon')) return null
  return { kind, land, castle, depth: depthOf(sim, door), key: castle ? `castle/${door.id}/${land}` : `dungeon/${door.id}` }
}
/** From 1 to 5, the further from where the player began. */
export const depthOf = (sim: Sim, s: { x: number; y: number }): number => Math.max(1, Math.min(5, 1 + Math.floor((Math.hypot(s.x - sim.home.x, s.y - sim.home.y) / (sim.world.w * 0.6)) * 4.2)))

/** The champions of the castles, by the color of whose it is. */
export const CHAMPIONS = [
  { name: 'Dame Prudence Upright', look: 'knight', hail: 'I shall count to three, and then I shall be fair about it.', beaten: 'Well fought. I shall write it down exactly as it happened.', about: 'Dame Prudence Upright, who has never once started before the bell.' },
  { name: 'Admiral Puddle', look: 'wizard', hail: 'Permission to come aboard: denied. Permission to be surprised: granted.', beaten: 'Abandon castle! In an orderly fashion. Me first.', about: 'Admiral Puddle, who has never been to sea but means to bring it here.' },
  { name: 'Sir Mortimer the Late', look: 'skeleton', hail: 'Sorry I am late. I have been late since the war.', beaten: 'Killed again. One never quite gets the knack of it.', about: 'Sir Mortimer the Late. It is not a figure of speech.' },
  { name: 'Captain Kaboom\u2019s Nephew', look: 'brute', hail: 'Uncle said not to touch anything. So I touched EVERYTHING.', beaten: 'Do not tell Uncle. Which half of the castle is this?', about: 'Captain Kaboom\u2019s Nephew, who is minding the place for the week.' },
  { name: 'Lady Bramblewick', look: 'elf', hail: 'Wipe your feet. That moss is older than your family.', beaten: 'Very well, you may pick ONE flower.', about: 'Lady Bramblewick, who can hear a twig being trodden on from two rooms away.' },
]
/** Who is at the end of it. */
export const lordOf = (w: { kind: KindName; land: number; castle: boolean }) => (w.castle ? { ...CHAMPIONS[w.land], life: 28, size: 1.4, girth: [0.4, 0.4, 1.6] as [number, number, number] } : kindOf(w.kind).boss)

/** How many creatures stand in the way, how many more go about from room to room, and how many have a key without which one gets no further. */
export const many = (depth: number, castle: boolean): number => (castle ? 3 : Math.min(6, depth + 2))
export const about = (depth: number, castle: boolean): number => (castle ? 2 : 2 + (depth >> 1))
export const keyed = (depth: number, castle: boolean): number => (castle ? 2 : [1, 2, 2, 3, 3][depth - 1])

/** How many there are of each of these behind a door. */
export const crowd = (w: Way): { stay: number; about: number; keys: number } => { const p = kindOf(w.kind).drawing; return p ? census(p) : { stay: many(w.depth, w.castle), about: about(w.depth, w.castle), keys: keyed(w.depth, w.castle) } }

/** Makes a dungeon as it is when no one has been there: always the same for one world and one place. */
export function makeDeep(way: Way, name: string, seed: number): Area {
  const kind = kindOf(way.kind)
  if (kind.drawing) return makeKeep(way, kind, name, rng(seed))
  for (let turn = 0; ; turn++) { const area = attempt(way, kind, name, rng(seed + turn * 7919)); if (area) return area }
}

const bare = (way: Way, name: string, w: number, h: number, rock: Uint8Array, entry: Room): Area => ({
  kind: 'dungeon', name, seed: 1, w, h, region: new Uint8Array(w * h).fill(way.land), level: new Uint8Array(w * h).fill(1), ground: new Uint8Array(w * h),
  blocked: rock.map(v => (v ? 1 : 0)), hurdle: new Uint8Array(w * h), props: [], houses: [], sites: [], start: { x: entry.x, y: entry.y1 + 2.5 },
})
const wayOut = (area: Area, entry: Room) => { area.sites.push({ id: 0, kind: 'exit', name: 'Daylight', region: area.region[0], x: entry.x, y: area.h - 0.5, ex: entry.x, ey: area.h - 0.8, v: 0 }) }
const boxed = (d: Deep, area: Area, n: number, x: number, y: number, label: string): Box => { const b: Box = { n, open: false, site: put(area, label, x, y, { piece: 'chest', reach: 1.6, tall: 1.3 }) }; d.boxes.push(b); return b }
function basin(d: Deep, area: Area, half: Room) {
  const { w } = area, k = Math.floor(half.y) * w + Math.floor(half.x)
  d.fountain = { drunk: false, site: put(area, 'Fountain', half.x, half.y, { piece: 'fountain', reach: 2.1, tall: 2.2, ey: half.y + 1.7 }) }
  for (const o of [k - 1, k + 1, k - w, k + w]) area.blocked[o] = 1
}
/** The lock on a gate, to be read from the side one comes from. */
function locked(area: Area, link: Link, from: Room, name: string, piece: string): Site {
  shutLink(area, link)
  const back = from.x < link.x ? -1.4 : 1.4, south = from.y > link.y ? 1.4 : -1.4
  return put(area, name, link.x, link.y, { piece, reach: 2.1, tall: 2, ...(link.ns ? { ex: link.x, ey: link.y + south } : { ex: link.x + back, ey: link.y }) }, false)
}

/** The keep of a land, from its drawing (keeps/). What is the same in all six is put in here: the lord on the dais, the lodger and the trove, turnkeys, bolts, chests, and who is in the way. */
function makeKeep(way: Way, kind: Kind, name: string, r: Rng): Area {
  const { rooms: drawn, ways } = kind.drawing!, { w, h, rock, rooms, links, secret } = laid(kind.drawing!, r), of = (role: Room['role']) => rooms.find(o => o.role === role)!
  const last = of('boss'), lodging = of('lodger'), trove = of('trove'), lodger = lodgerOf(way.land), area = bare(way, name, w, h, rock, rooms[0])
  const d: Deep = {
    kind: way.kind, land: way.land, depth: way.depth, castle: false, key: way.key, end: postOf(lordOfKeep(way.land)), rooms, links, rock, secret, boxes: [], foes: [], wanderers: [], turnkeys: [], stands: [], trick: null,
    boss: [last.x, last.y0 + 1.7], fountain: null as unknown as Deep['fountain'],
    keep: { lodger: { key: lodger.key, post: postOf(lodger), room: lodging.id, x: lodging.x, y: lodging.y0 + 3.5 }, trove: links.find((_, i) => ways[i][2] === 'trove')!, bolts: [] },
  }
  area.deep = d
  wayOut(area, rooms[0])
  let common = 0
  rooms.forEach(o => { const { chest } = drawn[o.name!]; if (chest) { const n = common++, [x, y] = chest === true ? [o.x, o.y0 + 1.5] : [o.x + chest[0], o.y + chest[1]]; boxed(d, area, n < 2 ? n : 8 + n, x, y, 'Chest') } })
  boxed(d, area, 2, secret.x0 + 1.5, secret.y0 + 0.5, 'Dusty Chest')
  boxed(d, area, 3, last.x + Math.min(5, (last.x1 - last.x0) / 2 - 0.5), last.y0 + 1.5, 'Royal Chest')
  for (const n of [0, 1, 2]) boxed(d, area, 7 + n, trove.x + (n - 1) * 3, trove.y0 + 1.5, ['Iron Strongbox', 'Glass Case', 'Velvet Chest'][n])
  basin(d, area, of('fountain'))
  // The lord's seat takes up the middle of the north wall.
  put(area, 'Lord', last.x, last.y0 + 1.7, { piece: 'dais', reach: 3.6, tall: 5.4, ex: last.x, ey: last.y0 + 3.7 }, false)
  for (let y = 0; y < 3; y++) for (let x = -2; x <= 2; x++) area.blocked[(last.y0 + y) * w + Math.floor(last.x) + x] = 1
  // What stands in the hall of every keep, and lies about in every trove: how it looks is in render/insides/dungeons/keeps/dress.ts.
  const set = (what: string, x: number, y: number) => { d.stands.push({ what, x, y, v: 0 }); area.blocked[Math.floor(y) * w + Math.floor(x)] = 1 }, out = (last.x1 - last.x0) / 2 - 1
  for (const s of [-1, 1]) { for (const v of [3.5, 7.5]) set('hall column', last.x + s * out, last.y0 + v); for (const v of [5.5, 9.5]) set('hall brazier', last.x + s * 3, last.y0 + v) }
  for (const s of [-1, 1]) { set('hall hoard', trove.x + s * 4, trove.y1 - 1.5); set('hall hoard', trove.x + s * 5, trove.y0 + 0.5) }
  links.forEach((link, i) => {
    const shut = ways[i][2], from = rooms[link.from], to = rooms[link.to]
    if (shut === 'trick') shutLink(area, link)
    if (shut === 'trove') locked(area, link, from, 'Trove Door', 'trovedoor')
    if (shut === 'bolt') d.keep!.bolts.push({ link, site: locked(area, link, to, 'Bolted Door', 'bolt') } satisfies Bolt)
    if (!shut?.startsWith('gate')) return
    const n = +shut[4], room = rooms.find(o => drawn[o.name!].key === n)!, [u, v] = drawn[room.name!].stand ?? [0, 3.5 + room.y0 - room.y]
    d.turnkeys.push({ n, post: `${way.key}/turnkey${n}`, name: 'Turnkey', room: room.id, x: room.x + u, y: room.y + v, link, lock: locked(area, link, from, 'Locked Gate', 'lock') })
    boxed(d, area, 4 + n, room.x - 2, room.y0 + 1.5, 'Turnkey\u2019s Chest')
  })
  d.turnkeys.sort((a, b) => a.n - b.n)
  kind.build(d, area, r)
  const all: [number, number][] = []
  for (const o of rooms) for (let n = 0; n < (drawn[o.name!].foes ?? 0); n++) { const p = post(d, area, o, all); if (!p) throw new Error(`no room for whoever is to stand in ${o.name}`); all.push(p) }
  d.foes = all
  d.wanderers = rooms.filter(o => drawn[o.name!].walks).map(o => post(d, area, o, all) ?? (() => { throw new Error(`nobody can begin to walk in ${o.name}`) })())
  for (let y = secret.y0; y <= secret.y1; y++) for (let x = secret.x0; x <= secret.x1; x++) area.blocked[y * w + x] = 1
  return area
}

function attempt(way: Way, kind: Kind, name: string, r: Rng): Area | null {
  const { w, h, rock, rooms, links, secret } = kind.layout?.(way.depth, r) ?? lay(way.depth, way.castle, r), entry = rooms[0], last = rooms.find(o => o.role === 'boss')!
  const area = bare(way, name, w, h, rock, entry)
  const d: Deep = { kind: way.kind, land: way.land, depth: way.depth, castle: way.castle, key: way.key, keep: null, end: `${way.key}/boss`, rooms, links, rock, secret, boxes: [], foes: [], wanderers: [], turnkeys: [], stands: [], trick: null, boss: [last.x, last.y0 + 4.5], fountain: null as unknown as Deep['fountain'] }
  area.deep = d
  wayOut(area, entry)
  // The hidden room is as good as rock until somebody finds it.
  const box = (n: number, x: number, y: number, label: string) => boxed(d, area, n, x, y, label)
  const sides = rooms.filter(o => o.role === 'side'), half = rooms.find(o => o.role === 'fountain')!
  sides.slice(0, 2).forEach((o, n) => box(n, o.x, o.y0 + 1.5, 'Chest'))
  if (sides.length < 2) box(1, half.x0 + 1.5, half.y0 + 0.5, 'Chest')
  box(2, secret.x0 + 1.5, secret.y0 + 0.5, 'Dusty Chest')
  box(3, last.x, last.y0 + 1.5, 'Great Chest')
  basin(d, area, half)
  const keys = keyed(way.depth, way.castle), minded = kind.keeps?.(d, keys).map(room => ({ room, link: null as Link | null })) ?? gates(d, keys)
  if (minded.length < keys) return null
  minded.forEach(({ room, link }, n) => {
    const [x, y] = !link || link.from !== room.id ? [room.x, room.y0 + 3.5] : link.ns ? [room.x, room.y0 + 2.5] : [link.x < room.x ? room.x0 + 2.5 : room.x1 - 1.5, room.y]
    let lock: Site | null = null
    if (link) lock = locked(area, link, rooms[link.from], 'Locked Gate', 'lock')
    d.turnkeys.push({ n, post: `${way.key}/turnkey${n}`, name: 'Turnkey', room: room.id, x, y, link, lock })
    box(4 + n, room.x + (kind.keeps && room.x < w / 2 ? 2 : -2), room.y0 + 1.5, 'Turnkey\u2019s Chest')
  })
  kind.build(d, area, r)
  const stay = many(way.depth, way.castle), all = posts(d, area, stay + about(way.depth, way.castle))
  d.foes = all.slice(0, stay)
  d.wanderers = all.slice(stay)
  for (let y = secret.y0; y <= secret.y1; y++) for (let x = secret.x0; x <= secret.x1; x++) area.blocked[y * w + x] = 1
  return d.foes.length >= stay ? area : null
}

/**
 * Which ways on are shut by a gate, and in which room whoever has the key to each is to be found: in a room to the side that one can
 * have been to by then, or, where there is none, in a hall. No gate is where the kind plays its trick, nor before the last room.
 */
function gates(d: Deep, n: number): { room: Room; link: Link }[] {
  const ways = d.links.filter(l => ['hall', 'fountain'].includes(d.rooms[l.from].role) && !['side', 'boss'].includes(d.rooms[l.to].role)).sort((a, b) => d.rooms[a.from].step - d.rooms[b.from].step)
  const found: { room: Room; link: Link }[] = []
  for (let i = 0; i < n && ways.length >= n; i++) {
    const link = ways[Math.floor(((i + 0.5) * ways.length) / n)], till = d.rooms[link.from].step, free = d.rooms.filter(o => o.step <= till && !found.some(f => f.room === o)), last = (role: string) => free.filter(o => o.role === role).sort((a, b) => b.step - a.step || b.id - a.id)[0]
    const room = last('side') ?? last('hall')
    if (room) found.push({ room, link })
  }
  return found
}

/** Where those in the way stand: in the halls first, over the chests, and by the fountain; in the rooms with a trick to them only if they must. */
function posts(d: Deep, area: Area, n: number): [number, number][] {
  const order = ['hall', 'side', 'fountain'], all: [number, number][] = [], rooms = d.rooms.filter(o => order.includes(o.role)).sort((a, b) => order.indexOf(a.role) - order.indexOf(b.role))
  // Whoever has a key has the room to themselves, as long as there are others.
  for (const some of [rooms.filter(o => !d.turnkeys.some(t => t.room === o.id)), rooms, d.rooms.filter(o => o.role === 'trick'), rooms]) for (const o of some) { if (all.length >= n) break; const p = post(d, area, o, all); if (p) all.push(p) }
  return all
}

/** Where somebody may stand in a room, clear of whatever else is there and of whoever does already. */
function post(d: Deep, area: Area, o: Room, all: readonly [number, number][]): [number, number] | undefined {
  const fits = (x: number, y: number) => { const k = Math.floor(y) * area.w + Math.floor(x); return !area.blocked[k] && !area.hurdle[k] && !area.sites.some(s => Math.hypot(s.x - x, s.y - y) < 1.1) && ![...all, ...d.turnkeys.map(t => [t.x, t.y])].some(o => Math.hypot(o[0] - x, o[1] - y) < 2.5) }
  return ([[0, 1], [0, -2], [2, 0], [-2, 0], [2, 2], [-2, 2], [3, -1], [-3, -1]] as const).map(([u, v]) => [o.x + u, o.y + v] as [number, number]).find(p => fits(...p))
}

/** The hidden room is found: its wall comes down, and there is floor behind it. */
export function reveal(area: Area) {
  const d = area.deep!, { secret: s } = d
  s.found = true
  area.blocked[s.k] = 0
  for (let y = s.y0; y <= s.y1; y++) for (let x = s.x0; x <= s.x1; x++) area.blocked[y * area.w + x] = 0
  const chest = d.boxes.find(b => b.n === 2)!.site
  area.blocked[Math.floor(chest.y) * area.w + Math.floor(chest.x)] = 1
}

/**
 * Where a thing may lie in a dungeon, for whoever has something to lay there: one free spot to a room, those furthest from the way in
 * first, clear of doors, plates, holes (bridged at the moment or not) and whoever stands about. The room at the end is among them only if it is asked for.
 */
export function restingPlaces(area: Area, ends = false): { x: number; y: number; room: number }[] {
  const d = area.deep
  if (!d) return []
  const free = (x: number, y: number) => { const k = Math.floor(y) * area.w + Math.floor(x); return !area.blocked[k] && !area.hurdle[k] && d.rock[k] !== 2 && !area.sites.some(s => s.kind !== 'exit' && Math.hypot(s.x - x, s.y - y) < 1.5) }
  return d.rooms.filter(o => !['entry', 'lodger', 'trove'].includes(o.role) && (ends || o.role !== 'boss')).sort((a, b) => b.step - a.step || a.id - b.id).flatMap(o => {
    for (let y = o.y1 - 0.5; y > o.y0 + 1; y--) for (let x = o.x1 - 0.5; x > o.x0 + 1; x--) if (free(x, y) && free(x, y + 1) && free(x - 1, y)) return [{ x, y, room: o.id }]
    return []
  })
}
