import { type Area, Colorless, Hurdle, type Site, SOLID, tileAt } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { grounded } from '../../sim/body.ts'
import { say } from '../../sim/places.ts'
import type { Actor } from '../../sim/types.ts'
import { stop } from '../../sim/walk.ts'
import type { Deeps } from '../../systems/deep.ts'
import { type Deep, every, freeLink, type Kind, type Link, openLink, put, roomAt, type Room, shutLink, stand } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, spot, wayOf } from './drawing.ts'

// The Quiet Engine, a house that is one great clockwork. A spring in the middle of it was wound once, and a clutch sends what is left
// in it down one shaft at a time, west, north or east. Where the shaft turns, floors move: turntables, a paternoster over a pit, a car
// on rails, a great wheel. Where it doesn't, they are as good as walls. And the king of it would like some quiet, so that some doors
// listen, and open only as long as nobody runs and nothing squeaks beside them. Felt makes no noise, and neither do gears with oil.

/** North, east, south and west, by number: a quarter turn is one more. */
export const WAYS = [[0, -1], [1, 0], [0, 1], [-1, 0]] as const

/** A round piece of floor with a walkway on it, over a drop. */
export interface Disc {
  name: 'table' | 'crossing' | 'wheel'
  /** Its middle, and how many tiles it reaches from there. */
  x: number; y: number; r: number
  /** Which ways the walkway leads as it was built, and by how many quarters it has been turned since. */
  arms: number[]
  turn: number
  /** How far it is into the next quarter, from 0 to 1, or null while it rests, and for how long it has rested. */
  going: number | null
  rest: number
  /** Whether it goes round by itself for as long as it is driven, and nobody has to ask. */
  auto: boolean
  /** The handle on it, which goes round with it. */
  hub: { site: Site; u: number; v: number } | null
  riders: Rider[]
}
/** Pieces of floor of three tiles by three that go round on a chain. */
export interface Track {
  name: 'belt' | 'car'
  /** The tiles their middles go by, once round. */
  path: [number, number][]
  /** How far along each of them is, beside the first. */
  cars: number[]
  /** How many tiles the first has gone, how far it is to the next, from 0 to 1, and where it is to stop, if it only goes when it is told to. */
  at: number
  gone: number
  to: number | null
  from: number
  stops: number[] | null
  /** How far they are unfolded: without power they hang down, and nobody can stand on them. The car never does. */
  up: number
  lever: Site | null
  riders: Rider[]
}
/** Somebody who is carried along, where they stand on it, and which way they faced. */
interface Rider { a: Actor; u: number; v: number; facing: number }
/** What a door that listens may hear besides the player. */
export type Racket = 'belt' | 'car' | 'wheel' | 'cuckoo'
export interface Ear { link: Link; site: Site; to: Racket | null; /** For how long it has heard nothing. */ hush: number; /** What it heard last, and when. */ heard: Racket | 'you' | null }
export interface Engine {
  /** Which shaft the great clutch has hold of: 0 is west, 1 north and 2 east; and the small one beyond the belt, 0 the belt itself and 1 the shutter. */
  main: 0 | 1 | 2
  second: 0 | 1
  /** When either was last thrown. */
  thrown: number
  discs: Disc[]
  tracks: Track[]
  ears: Ear[]
  shutter: Link
  /** The door that is hard of hearing, and how much it has heard, of 1. */
  deaf: { link: Link; site: Site; loud: number }
  oil: { has: boolean; can: Site; gears: { name: 'belt' | 'car' | 'wheel'; site: Site; done: boolean }[] }
  clutch: Site
  small: Site
  clock: Site
  /** The tiles with nothing under them but what moves, a room at a time, and whether there are rails along them, so that nobody can fall. */
  wells: { tiles: number[]; rails: boolean }[]
  /** Tiles laid with felt. */
  felt: Uint8Array
  /** The last sound floor the player stood on; where they were on something that moves, and where they are to be put back to. */
  shore: [number, number]
  aboard: [number, number] | null
  back: [number, number] | null
  /** Whether the lord has fallen: then everything runs at once, and no door minds. */
  over: boolean
  /** How many blows have been struck, and whether the player was in the air, when last looked at. */
  blows: number
  air: boolean
}
export const engineOf = (d: Deep) => d.trick as Engine
/** Where the bird lives, and nobody has ever asked for quiet. */
export const homely = (o: Room): boolean => ['clocks', 'nest', 'trove'].includes(o.name!)

const DRAWING: Drawing = {
  rooms: {
    porch: { role: 'entry', at: [0, 0], size: [11, 7] },
    vestibule: { role: 'hall', at: [0, 1], size: [13, 9] },
    works: { role: 'trick', at: [0, 2], size: [15, 11], foes: 1, walks: true },
    table: { role: 'trick', at: [-1, 2], size: [13, 11] },
    slippers: { role: 'side', at: [-1, 1], size: [11, 9], foes: 1 },
    spindles: { role: 'side', at: [-1, 3], size: [11, 9], key: 0 },
    ferry: { role: 'trick', at: [1, 2], size: [13, 11] },
    stores: { role: 'side', at: [1, 1], size: [11, 9], chest: true },
    pinions: { role: 'hall', at: [2, 2], size: [13, 9], foes: 2, walks: true },
    drums: { role: 'side', at: [2, 1], size: [11, 9], key: 1 },
    crossing: { role: 'trick', at: [0, 3], size: [13, 11] },
    rails: { role: 'trick', at: [1, 3], size: [13, 11] },
    oilery: { role: 'side', at: [1, 4], size: [11, 9], foes: 1, chest: [3, -2] },
    vault: { role: 'side', at: [2, 3], size: [11, 9], foes: 1, chest: true },
    choir: { role: 'trick', at: [0, 4], size: [15, 13] },
    stillroom: { role: 'side', at: [-1, 4], size: [11, 9], key: 2 },
    regulator: { role: 'hall', at: [-2, 2], size: [13, 9], foes: 2 },
    clocks: { role: 'trick', at: [-2, 3], size: [11, 9] },
    nest: { role: 'lodger', at: [-2, 4], size: [13, 11] },
    trove: { role: 'trove', at: [-2, 5], size: [11, 7] },
    basin: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['porch', 'vestibule'], ['vestibule', 'works', 'trick'],
    ['works', 'table'], ['table', 'spindles'], ['table', 'slippers'], ['vestibule', 'slippers', 'bolt'],
    ['works', 'ferry'], ['ferry', 'stores', 'trick', -4], ['vestibule', 'stores', 'bolt'],
    ['ferry', 'pinions'], ['pinions', 'drums', 'trick'], ['stores', 'drums', 'bolt'],
    ['works', 'crossing', 'gate0'], ['spindles', 'crossing', 'bolt'], ['crossing', 'rails'], ['rails', 'oilery'], ['rails', 'vault', 'trick'], ['pinions', 'vault', 'bolt'],
    ['crossing', 'choir', 'gate1'], ['oilery', 'choir', 'bolt'], ['choir', 'stillroom', 'trick'], ['spindles', 'stillroom', 'bolt'],
    ['table', 'regulator'], ['regulator', 'clocks', 'trick'], ['clocks', 'nest', 'trick'], ['nest', 'trove', 'trove'],
    ['choir', 'basin', 'gate2'], ['basin', 'throne'],
  ],
  secret: ['slippers', -1],
}

type Box = [x0: number, y0: number, x1: number, y1: number]
/** The rooms without a floor, and what there is of it at the doors, in tiles from the middle. */
const WELLS: Record<string, { rails: boolean; floor: Box[] }> = {
  table: { rails: true, floor: [[-6, -2, -4, 2], [4, -2, 6, 2], [-2, -5, 2, -4], [-2, 4, 2, 5]] },
  crossing: { rails: true, floor: [[-6, -2, -4, 2], [4, -2, 6, 2], [-2, -5, 2, -4], [-2, 4, 2, 5]] },
  rails: { rails: true, floor: [[-6, -2, -4, 2], [4, -2, 6, 2], [-2, -5, 2, -4]] },
  choir: { rails: true, floor: [[-7, -2, -5, 2], [5, -2, 7, 2], [-2, -6, 2, -5], [-2, 5, 2, 6]] },
  ferry: { rails: false, floor: [[-6, -5, -4, 5], [-3, 4, -3, 5], [4, -5, 6, 5]] },
}
/** Handles by the edge of the two tables: on each side of them, in tiles from the middle. */
const HANDLES: [number, number][] = [[2, -5], [5, -2], [2, 4], [-5, -2]]
/** Felt that is laid besides what lies before every door that listens. */
const FELT: Record<string, Box[]> = { slippers: [[-5, -4, 5, 4]], stillroom: [[-5, -4, 5, 4]], choir: [[-7, -2, -5, 2]] }
/** What stands about, in tiles from the middle. */
const DRESSING: Record<string, [what: string, u: number, v: number][]> = {
  porch: [['slippers', -4, -3], ['slippers', -3, -3], ['hush', 4, -3], ['slippers', 5, 0], ['cosy', -5, 2]],
  vestibule: [['hush', -4, -4], ['clock', 4, -4], ['clock', -6, 0], ['cosy', 6, 2], ['slippers', -6, 4], ['clock', 6, -3]],
  works: [['clock', -6, -5], ['clock', 6, -5], ['cogs', -7, 5], ['cogs', 7, 5], ['cosy', -4, -5], ['cogs', 7, -4], ['hush', 4, -5]],
  slippers: [['slippers', -4, -4], ['slippers', -3, -4], ['slippers', -2, -4], ['slippers', 3, -4], ['slippers', 4, -4], ['slippers', 5, 3], ['slippers', 5, 4], ['cosy', -3, 4], ['slippers', 3, 4]],
  spindles: [['spindle', -5, -4], ['spindle', -4, -4], ['spindle', 4, -4], ['spindle', 5, -4], ['spindle', -5, 3], ['spindle', -5, 4], ['spindle', 5, 4], ['knitting', 3, 3], ['knitting', -3, 3], ['cosy', 5, 1]],
  stores: [['crate', 4, -4], ['crate', 5, -4], ['crate', 5, -3], ['barrel', 5, 4], ['barrel', 4, 4], ['crate', -5, 4], ['cogs', -3, 4], ['shelf', 2, -4], ['shelf', 3, -4], ['shelf', -5, -1], ['shelf', 5, 1]],
  pinions: [['cogs', -6, -4], ['cogs', 6, -4], ['cogs', 6, 4], ['cogs', -6, 4], ['clock', 4, -4], ['bench', 3, 3], ['bench', -4, 3], ['bench', 5, -1]],
  drums: [['drum', -4, -4], ['drum', 4, -4], ['drum', -4, 4], ['drum', 4, 4], ['drum', 3, -4], ['drum', -3, -4]],
  oilery: [['barrel', -5, -4], ['barrel', -4, -4], ['barrel', -5, -3], ['barrel', 5, 4], ['barrel', 5, 3], ['barrel', 5, -4], ['crate', -5, 4]],
  vault: [['clock', -5, -4], ['clock', -3, -4], ['clock', 3, -4], ['clock', 5, -4], ['cosy', 5, 4], ['cogs', 5, 1], ['hush', -5, 4]],
  stillroom: [['jars', -5, -4], ['jars', -4, -4], ['jars', 3, -4], ['jars', 4, -4], ['jars', 5, -4], ['hush', 3, 4], ['cosy', -5, 2], ['cosy', -5, 4], ['jars', -3, 4]],
  regulator: [['clock', -6, -4], ['clock', -5, -4], ['cuckoos', 5, -4], ['feathers', 2, 3], ['cosy', 6, 4], ['springs', -6, 3], ['feathers', -4, 1], ['clock', 6, -3]],
  clocks: [['cuckoos', -5, -4], ['cuckoos', -3, -4], ['cuckoos', 3, -4], ['cuckoos', 5, -4], ['cuckoos', -5, -1], ['cuckoos', 5, -1], ['springs', -5, 1], ['springs', 5, 2], ['cuckoos', -4, 4], ['cuckoos', 4, 4], ['geraniums', -3, 4], ['geraniums', 3, 4], ['feathers', -3, 2], ['feathers', 3, 0], ['cuckoos', -5, 4], ['cuckoos', 5, 4]],
  nest: [['egg', -5, -4], ['springs', -6, 1], ['springs', 6, 2], ['feathers', -3, 2], ['feathers', 4, 3], ['feathers', 2, 0], ['cuckoos', 5, -5], ['cuckoos', -6, -5], ['feathers', -4, -2], ['cuckoos', 6, 5], ['egg', 5, -2], ['geraniums', -4, 5], ['geraniums', 4, 5]],
  basin: [['clock', -5, -4], ['clock', 5, -4], ['hush', -5, 4], ['cosy', 5, 4]],
}
/** What may be walked over. */
const FLAT = new Set(['feathers'])

/** How long a quarter turn takes, by hand and by itself; how long the great wheel rests between two; how long the belt is about a tile; and how many tiles a second the car goes. */
export const TURN = 1.5, WHEEL = 1.15, REST = 2.1, STRIDE = 0.42, PACE = 3.6
/** For how long it has to be quiet, and from how far off a door that listens hears a step. */
export const QUIET = 1.1, EARSHOT = 7
/** Every so many seconds it is one o'clock, and for how long. */
export const CALLS = 6, CALL = 1
export const calling = (time: number): boolean => time % CALLS < CALL

export type Shaft = 'west' | 'north' | 'east' | 'belt' | 'shutter' | 'side' | 'choir'
const discOf = (t: Engine, name: Disc['name']) => t.discs.find(o => o.name === name)!
const trackOf = (t: Engine, name: Track['name']) => t.tracks.find(o => o.name === name)!
/** The ways a disc's walkway leads just now. */
export const armsOf = (o: Disc): number[] => o.arms.map(a => (a + o.turn) % 4)
/** Whether a shaft turns. The one across the crossing lies square to its walkway, and what it doesn't meet stands still. */
export function driven(t: Engine, shaft: Shaft): boolean {
  if (t.over) return true
  const across = () => { const o = discOf(t, 'crossing'); return o.going === null ? o.turn % 2 : -1 }
  switch (shaft) {
    case 'west': return t.main === 0
    case 'north': return t.main === 1
    case 'east': return t.main === 2
    case 'belt': return t.main === 2 && t.second === 0
    case 'shutter': return t.main === 2 && t.second === 1
    case 'side': return t.main === 1 && across() === 0
    case 'choir': return t.main === 1 && across() === 1
  }
}
const SHAFT: Record<Disc['name'] | Track['name'], Shaft> = { table: 'west', crossing: 'north', wheel: 'choir', belt: 'belt', car: 'side' }
export const runs = (t: Engine, name: Disc['name'] | Track['name']): boolean => driven(t, SHAFT[name])
/** Whether one of those that run by themselves can be heard. */
export const squeaks = (t: Engine, name: 'belt' | 'car' | 'wheel'): boolean => !t.over && runs(t, name) && !t.oil.gears.find(o => o.name === name)!.done

const ease = (k: number) => k * k * (3 - 2 * k)
/** A spot on something that has been turned by so many quarters. */
const turned = (u: number, v: number, n: number): [number, number] => { for (let i = 0; i < ((n % 4) + 4) % 4; i++) [u, v] = [-v, u]; return [u, v] }
/** By how much a disc is turned, all told, in quarters. */
export const angleOf = (o: Disc): number => o.turn + (o.going === null ? 0 : ease(o.going))
/** Where the middle of one of a track's cars is. */
export function carAt(o: Track, n: number): [number, number] {
  const all = o.path.length, i = (o.at + o.cars[n]) % all, [x, y] = o.path[i], [u, v] = o.path[(i + 1) % all], k = o.stops ? o.gone : ease(Math.min(1, o.gone * 1.5))
  return [x + (u - x) * k, y + (v - y) * k]
}
const onDisc = (o: Disc, x: number, y: number): boolean => { const [u, v] = [Math.floor(x) - Math.floor(o.x), Math.floor(y) - Math.floor(o.y)]; return Math.max(Math.abs(u), Math.abs(v)) <= 1 || armsOf(o).some(a => { const [p, q] = WAYS[a], out = u * p + v * q; return out > 0 && out <= o.r && Math.abs(u * q) + Math.abs(v * p) <= 1 }) }

/** Makes the floor what it is just now: nothing at all over the wells but what lies still there, or goes on a tile at a time. */
export function settle(d: Deep, area: Area) {
  const t = engineOf(d), { w } = area, at = (x: number, y: number) => Math.floor(y) * w + Math.floor(x), lay = (k: number) => { area.hurdle[k] = Hurdle.None; area.blocked[k] = 0 }
  // Where there are rails nobody goes over them, nor falls while what they stand on turns.
  for (const o of t.wells) for (const k of o.tiles) { area.hurdle[k] = o.rails ? Hurdle.None : Hurdle.Pit; area.blocked[k] = o.rails ? SOLID : 0 }
  for (const o of t.discs) {
    if (o.going !== null) continue
    for (let v = -o.r; v <= o.r; v++) for (let u = -o.r; u <= o.r; u++) if (onDisc(o, o.x + u, o.y + v)) lay(at(o.x + u, o.y + v))
    if (o.hub) area.blocked[at(o.hub.site.x, o.hub.site.y)] = SOLID
  }
  for (const o of t.tracks) {
    if (o.to !== null || o.up < 1) continue
    for (const c of o.cars) for (const i of o.stops ? [o.at + c] : [o.at + c, o.at + c + 1]) { const [x, y] = o.path[i % o.path.length]; for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) lay(at(x + u, y + v)) }
    if (o.lever) area.blocked[at(o.lever.x, o.lever.y)] = SOLID
  }
}

/** Sees that nobody overlaps what they can't stand in, having been set down or left behind beside it. */
function clearOf(area: Area, a: Actor) {
  const solid = (x: number, y: number) => area.blocked[tileAt(area, x, y)] === SOLID, r = 0.25
  if (solid(a.x, a.y)) return
  for (const s of [-1, 1]) { if (solid(a.x + s * r, a.y)) a.x = s > 0 ? Math.floor(a.x) + 1 - r - 0.01 : Math.floor(a.x) + r + 0.01; if (solid(a.x, a.y + s * r)) a.y = s > 0 ? Math.floor(a.y) + 1 - r - 0.01 : Math.floor(a.y) + r + 0.01 }
  for (const s of [-1, 1]) for (const q of [-1, 1]) if (solid(a.x + s * r, a.y + q * r)) a.x = s > 0 ? Math.floor(a.x) + 1 - r - 0.01 : Math.floor(a.x) + r + 0.01
}
const everyone = (sim: Sim): Actor[] => [sim.player, ...sim.actors]

/** Whoever stands on it goes along, and has nothing to do but hold on. */
function board(sim: Sim, on: (a: Actor) => boolean, x: number, y: number): Rider[] {
  const all = everyone(sim).filter(a => a.mood !== 'fallen' && on(a)).map(a => ({ a, u: a.x - x, v: a.y - y, facing: a.facing }))
  if (all.some(o => o.a === sim.player)) { stop(sim); sim.coast = null }
  return all
}
function hold(o: Rider, x: number, y: number, facing: number) {
  const { a } = o
  a.x = a.safeX = x; a.y = a.safeY = y; a.facing = facing
  a.vx = a.vy = a.kx = a.ky = 0
  if (a.traits) { a.hx = a.tx = x; a.hy = a.ty = y }
}

export function turnDisc(d: Deep, sim: Sim, o: Disc) {
  if (o.going !== null) return
  o.riders = board(sim, a => onDisc(o, a.x, a.y), o.x, o.y)
  o.going = 0
  o.rest = 0
  settle(d, sim.area)
  for (const a of everyone(sim)) if (!o.riders.some(q => q.a === a)) clearOf(sim.area, a)
  sim.happenAt(o.auto ? 'rolls' : 'grate', { x: o.x, y: o.y, region: Colorless })
}
/** Whoever has come somewhere is set down there, on something that lies still again. */
function setDown(d: Deep, sim: Sim, riders: Rider[]) { settle(d, sim.area); for (const { a } of riders) clearOf(sim.area, a) }

function stepDisc(d: Deep, sim: Sim, o: Disc, dt: number) {
  if (o.going === null) { if (!o.auto || !runs(engineOf(d), o.name)) return; if ((o.rest += dt) < REST) return; turnDisc(d, sim, o) }
  o.going = Math.min(1, o.going! + dt / (o.auto ? WHEEL : TURN))
  const a = (ease(o.going) * Math.PI) / 2, c = Math.cos(a), s = Math.sin(a)
  for (const q of o.riders) hold(q, o.x + q.u * c - q.v * s, o.y + q.u * s + q.v * c, q.facing + a)
  if (o.going < 1) return
  o.turn = (o.turn + 1) % 4
  o.going = null
  if (o.hub) placeHub(o)
  setDown(d, sim, o.riders)
  o.riders = []
  sim.happenAt('thunk', { x: o.x, y: o.y, region: Colorless })
}
function placeHub(o: Disc) { const h = o.hub!, [u, v] = turned(h.u, h.v, o.turn); h.site.x = o.x + u; h.site.y = o.y + v; h.site.ex = o.x; h.site.ey = o.y }
const placeLever = (o: Track) => { const [x, y] = carAt(o, 0); o.lever!.x = x + 1; o.lever!.y = y + 1; o.lever!.ex = x; o.lever!.ey = y }

/** Sends the car on to where it stops next. */
export function ride(d: Deep, sim: Sim, o: Track) {
  if (o.to !== null) return
  const all = o.path.length, here = o.stops!.indexOf(o.at % all), next = o.stops![(here + 1) % o.stops!.length], [x, y] = carAt(o, 0)
  o.riders = board(sim, a => Math.abs(a.x - x) < 1.5 && Math.abs(a.y - y) < 1.5, x, y)
  o.from = o.at
  o.to = o.at + ((next - o.at + all * 2) % all)
  settle(d, sim.area)
  for (const a of everyone(sim)) if (!o.riders.some(q => q.a === a)) clearOf(sim.area, a)
  sim.happenAt('trundle', { x, y, region: Colorless }, 4)
}
function stepTrack(d: Deep, sim: Sim, o: Track, dt: number) {
  const t = engineOf(d), all = o.path.length
  if (o.stops) {
    if (o.to === null) return
    const been = o.at + o.gone - o.from, left = o.to - o.at - o.gone
    o.gone += Math.min(left, PACE * dt * Math.min(1, 0.25 + been, 0.2 + left * 0.8))
    const there = o.to - o.at - o.gone < 0.02
    while (o.gone >= 1) { o.gone -= 1; o.at++; sim.happenAt('trundle', { ...where(o), region: Colorless }, 3) }
    if (there) { o.at = o.to % all; o.gone = 0; o.to = null }
    const { x, y } = where(o)
    placeLever(o)
    for (const q of o.riders) hold(q, x + q.u, y + q.v, q.facing)
    if (!there) return
    setDown(d, sim, o.riders)
    o.riders = []
    sim.happenAt('thunk', { x, y, region: Colorless })
    return
  }
  const on = runs(t, o.name), was = o.up
  o.up = Math.max(0, Math.min(1, o.up + (on ? dt : -dt) / 0.7))
  if ((was < 1) !== (o.up < 1)) settle(d, sim.area)
  if (o.up < 1) return
  // Whoever is on one is taken along as they walk about on it.
  const before = o.cars.map((_, n) => carAt(o, n)), aboard = everyone(sim).filter(a => a.mood !== 'fallen' && a.z < 0.02).map(a => ({ a, n: before.findIndex(([x, y]) => Math.abs(a.x - x) < 1.5 && Math.abs(a.y - y) < 1.5) })).filter(q => q.n >= 0)
  o.gone += dt / STRIDE
  if (o.gone < 1) carry()
  else {
    // What has been gone of a tile is gone in full before the next begins.
    o.gone = 1; carry(); o.gone = 0; o.at = (o.at + 1) % all
    settle(d, sim.area)
    if (squeaks(t, 'belt')) sim.happenAt('tick', { ...nearest(o, sim), region: Colorless })
  }
  function carry() { for (const { a, n } of aboard) { const [x, y] = carAt(o, n); a.x += x - before[n][0]; a.y += y - before[n][1] } }
}
const where = (o: Track) => { const [x, y] = carAt(o, 0); return { x, y } }
const nearest = (o: Track, sim: Sim) => o.cars.map((_, n) => carAt(o, n)).map(([x, y]) => ({ x, y })).sort((a, b) => Math.hypot(a.x - sim.player.x, a.y - sim.player.y) - Math.hypot(b.x - sim.player.x, b.y - sim.player.y))[0]

/** What a door that listens can hear just now, if anything. */
function hears(d: Deep, sim: Sim, e: Ear): Ear['heard'] {
  const t = engineOf(d), p = sim.player
  if (t.over) return null
  if (e.to === 'cuckoo' ? calling(sim.time) : e.to && squeaks(t, e.to)) return e.to
  if (Math.hypot(p.x - e.link.x, p.y - e.link.y) > EARSHOT) return null
  if (sim.sinceSwing < 0.3) return 'you'
  return grounded(sim, p) && p.mood !== 'fallen' && !t.felt[tileAt(sim.area, p.x, p.y)] && Math.hypot(p.vx, p.vy) > 1 ? 'you' : null
}
/** Whether somebody stands where a door would come down. */
const inTheWay = (sim: Sim, l: Link): boolean => everyone(sim).some(a => Math.abs(a.x - l.x) < (l.ns ? 1.5 : 0.5) + 0.35 && Math.abs(a.y - l.y) < (l.ns ? 0.5 : 1.5) + 0.35)

const RACKET: Record<Racket, string> = {
  belt: 'This door only opens when it is quiet, and all it can hear is the belt squeaking. Send the power another way, or oil the belt.',
  car: 'This door only opens when it is quiet, and all it can hear is the car squeaking. Oil its gears, and try again.',
  wheel: 'This door only opens when it is quiet, and all it can hear is the great wheel squeaking. Oil its gears, or bring it to a stop.',
  cuckoo: 'This door only opens when it is quiet. Wait until the clock beside it has finished, and go through before it starts again.',
}
const DEAD: Record<Shaft, string> = {
  west: 'The handle won\u2019t move: no power comes here. The clutch by the great spring has to send it west.',
  north: 'The handle won\u2019t move: no power comes here. The clutch by the great spring has to send it north.',
  side: 'The lever won\u2019t move: no power comes here. It crosses the turntable to the west of here only while the walkway lies the other way.',
  east: '', belt: '', shutter: '', choir: '',
}
const SENT = ['The power goes west now, to the turntable.', 'The power goes north now, to the crossing.', 'The power goes east now, to the belt over the pit.'], SENT2 = ['The power goes to the belt now.', 'The power goes to the shutter in the south wall now. The belt has stopped.']

function throwOver(d: Deep, sim: Sim, s: Site, big: boolean) {
  const t = engineOf(d)
  if (sim.time - t.thrown < 0.4) return
  t.thrown = sim.time
  if (big) t.main = ((t.main + 1) % 3) as 0 | 1 | 2; else t.second = t.second ? 0 : 1
  sim.happenAt('clack', s)
  say(sim, s, big ? SENT[t.main] : t.main !== 2 && !t.over ? 'Nothing happens: no power comes this way just now.' : SENT2[t.second])
}

export const engine: Kind = {
  name: 'engine', land: Colorless, title: 'the keep of the Quiet King, who was wound once', rumor: 'One great spring drives the house, one wing at a time: throw the clutch, and follow the shaft that turns. Some doors open only when it is quiet.',
  boss: lordly(Colorless, 'Rex Tacet, the Quiet King, a clockwork lizard with great big teeth, short arms, and a key in the middle of its back. Rex has never been able to reach it.'),
  drawing: DRAWING,
  build(d, area, r) {
    const { w } = area, disc = (name: Disc['name'], room: string, reach: number, arms: number[], turn: number, auto = false): Disc => { const [x, y] = spot(d, room); return { name, x, y, r: reach, arms, turn, going: null, rest: 0, auto, hub: null, riders: [] } }
    const round = (room: string): [number, number][] => { const all: [number, number][] = []; for (let n = 0; n < 16; n++) { const k = (n + 2) % 16, s = Math.floor(k / 4), i = (k % 4) - 2, [u, v] = [[-2, -i], [i, -2], [2, i], [-i, 2]][s]; all.push(spot(d, room, u, v)) } return all }
    const track = (name: Track['name'], room: string, cars: number[], stops: number[] | null): Track => ({ name, path: round(room), cars, at: 0, gone: 0, to: null, from: 0, stops, up: stops ? 1 : 0, lever: null, riders: [] })
    const door = (a: string, b: string, name: string, act: (sim: Sim, s: Site) => void): { link: Link; site: Site } => { const link = wayOf(d, a, b), from = named(d, a), back = from.x < link.x ? -1.4 : 1.4; return { link, site: put(area, name, link.x, link.y, { piece: 'listener', reach: 2.1, tall: 2, prompt: 'Look at the door', act, ...(link.ns ? { ex: link.x, ey: link.y + (from.y > link.y ? 1.4 : -1.4) } : { ex: link.x + back, ey: link.y }) }, false) } }
    const thing = (room: string, name: string, u: number, v: number, more: Partial<Site>): Site => put(area, name, ...spot(d, room, u, v), { reach: 1.6, tall: 1.6, ...more })
    const table = disc('table', 'table', 3, [0, 1], 3), crossing = disc('crossing', 'crossing', 3, [0, 2], 1), wheel = disc('wheel', 'choir', 4, [0, 1], 0, true)
    const belt = track('belt', 'ferry', [0, 8], null), car = track('car', 'rails', [0], [0, 4, 8])
    const ear = (a: string, b: string, to: Racket | null): Ear => {
      const e: Ear = { ...door(a, b, 'Listening Door', (sim, s) => { if (!e.link.open) say(sim, s, e.to && e.heard === e.to ? RACKET[e.to] : 'This door listens, and only opens when it is quiet. Stand still for a moment, or keep to the felt.') }), to, hush: 0, heard: null }
      return e
    }
    const t: Engine = {
      main: 0, second: 0, thrown: -9, discs: [table, crossing, wheel], tracks: [belt, car], shutter: wayOf(d, 'pinions', 'drums'),
      ears: [ear('vestibule', 'works', null), ear('ferry', 'stores', 'belt'), ear('rails', 'vault', 'car'), ear('choir', 'stillroom', 'wheel'), ear('regulator', 'clocks', 'cuckoo')],
      deaf: { ...door('clocks', 'nest', 'Deaf Door', (sim, s) => { if (!t.deaf.link.open) say(sim, s, 'This door is hard of hearing, and opens only when there is noise enough. Step back and strike about you, as loud as you can.') }), loud: 0 },
      oil: { has: false, can: null as unknown as Site, gears: [] }, clutch: null as unknown as Site, small: null as unknown as Site, clock: null as unknown as Site,
      wells: [], felt: new Uint8Array(area.blocked.length), shore: [area.start.x, area.start.y], aboard: null, back: null, over: false, blows: -1, air: false,
    }
    d.trick = t
    // Rooms with no floor but at their doors.
    for (const [room, { rails, floor }] of Object.entries(WELLS)) {
      const o = named(d, room), [cx, cy] = spot(d, room), tiles: number[] = []
      for (let y = o.y0; y <= o.y1; y++) for (let x = o.x0; x <= o.x1; x++) { const u = x - Math.floor(cx), v = y - Math.floor(cy); if (!floor.some(b => u >= b[0] && u <= b[2] && v >= b[1] && v <= b[3])) tiles.push(y * w + x) }
      for (const k of tiles) { d.rock[k] = 2; area.hurdle[k] = Hurdle.Pit }
      t.wells.push({ tiles, rails })
    }
    const lay = (x0: number, y0: number, x1: number, y1: number) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) if (d.rock[y * w + x] !== 1) t.felt[y * w + x] = 1 }
    for (const [room, all] of Object.entries(FELT)) for (const [x0, y0, x1, y1] of all) { const [x, y] = spot(d, room).map(Math.floor); lay(x + x0, y + y0, x + x1, y + y1) }
    for (const { link: l } of t.ears) lay(l.x0 - (l.ns ? 0 : 3), l.y0 - (l.ns ? 3 : 0), l.x1 + (l.ns ? 0 : 3), l.y1 + (l.ns ? 3 : 0))
    // The great spring and what is thrown over to send it somewhere.
    const [sx, sy] = spot(d, 'works')
    put(area, 'Great Spring', sx, sy, { piece: 'mainspring', reach: 2.5, tall: 2.6, ey: sy + 3, lines: ['It was wound once, and is still running down. You can hear it think.', 'There is a small brass plate on it: \u201cDo not wind. I mean it. It tickles. R.T.\u201d'] })
    for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) area.blocked[tileAt(area, sx + u, sy + v)] = SOLID
    t.clutch = thing('works', 'Great Clutch', 0, 2, { piece: 'clutch', prompt: 'Throw the clutch', act: (sim, s) => throwOver(d, sim, s, true) })
    t.small = thing('pinions', 'Small Clutch', -3, -2, { piece: 'clutch', prompt: 'Throw the clutch', act: (sim, s) => throwOver(d, sim, s, false) })
    // The handles of the tables, one by each edge and one that goes along.
    for (const [o, room, u, v] of [[table, 'table', -1, 1], [crossing, 'crossing', -1, 0]] as const) {
      const pull = { piece: 'handle', reach: 1.5, tall: 1.5, prompt: 'Turn the table', act: (sim: Sim, s: Site) => { if (o.going !== null) return; if (runs(t, o.name)) turnDisc(d, sim, o); else say(sim, s, DEAD[SHAFT[o.name]]) } } satisfies Partial<Site>
      for (const [x, y] of HANDLES) thing(room, 'Handle', x, y, pull)
      o.hub = { site: put(area, 'Handle', o.x, o.y, { ...pull, v: 1, reach: 2.2 }, false), u, v }
      placeHub(o)
    }
    const go = (sim: Sim, s: Site) => { if (car.to !== null) return; if (runs(t, 'car')) ride(d, sim, car); else say(sim, s, DEAD.side) }
    car.lever = put(area, 'Lever', 0, 0, { piece: 'lever', reach: 2.1, tall: 1.5, prompt: 'Ride to the next stop', act: go }, false)
    placeLever(car)
    for (const [u, v] of [HANDLES[0], HANDLES[1], HANDLES[3]]) thing('rails', 'Call Lever', u, v, { piece: 'lever', v: 0, prompt: 'Send the car to its next stop', act: go })
    // Gears that squeak, and what is to be had for that.
    for (const [name, room, u, v, what] of [['belt', 'ferry', -5, -4, 'belt'], ['car', 'rails', -2, -5, 'car'], ['wheel', 'choir', -2, 6, 'great wheel']] as const) {
      const o: Engine['oil']['gears'][number] = { name, done: false, site: thing(room, 'Gears', u, v, { piece: 'gears', ...(v > 0 && { ey: spot(d, room, u, v - 1)[1] }), prompt: () => (t.oil.has ? 'Oil the gears' : 'Look at the gears') }) }
      o.site.act = (sim, s) => {
        if (o.done) return
        if (!t.oil.has) { say(sim, s, `These gears drive the ${what}, and squeak. With an oil can you could put a stop to that.`); return }
        o.done = true; s.reach = 0
        sim.happenAt('plip', s)
        say(sim, s, `You oil the gears. The ${what} runs without a sound now, and no door will hear it.`)
      }
      t.oil.gears.push(o)
    }
    t.oil.can = thing('oilery', 'Oil Can', 0, 0, { piece: 'oilcan', prompt: 'Take the oil can', act: (sim, s) => { if (t.oil.has) return; t.oil.has = true; s.reach = 0; sim.happenAt('latch', s); say(sim, s, 'You take the oil can. Use it on gears that squeak, and doors that listen won\u2019t hear them any more.') } })
    t.clock = put(area, 'Cuckoo Clock', ...spot(d, 'regulator', 3, -4), { piece: 'cuckooclock', reach: 1.6, tall: 1.9, lines: ['It says one o\u2019clock. It said so this morning, too, and it will say so in a moment.'] })
    const sign = (room: string, u: number, v: number, name: string, lines: string[]) => thing(room, name, u, v, { piece: 'notice', tall: 1.5, verb: 'Read', lines })
    sign('porch', -2, -3, 'House Rules', ['\u201cHOUSE RULES. 1. Some doors listen, and open only when it is quiet. 2. Stand still for a moment, or walk on the felt.\u201d', '\u201c3. No running, no striking, no clapping. Nobody has ever clapped here, but it is as well to say so. R.T.\u201d'])
    sign('works', -3, 3, 'Directions', ['\u201cOne spring, three shafts. The clutch gives the power to ONE of them, and whatever hangs on the others stands still. Follow the shaft that turns.\u201d', '\u201cTo the spring: thank you. You are doing very well. R.T.\u201d'])
    sign('crossing', -2, 4, 'Warning', ['\u201cThis table carries people one way and power the other. If nothing moves where you are going, turn the table once you are across.\u201d'])
    sign('regulator', -2, -4, 'Scrawled Note', ['\u201cI took the stuffing out of my clock, so that people can hear where I LIVE. The door upstairs is hard of hearing. Don\u2019t knock politely! C.\u201d', 'Somebody has written below it: \u201cPlease stop. R.T.\u201d And below that: \u201cCUCKOO! C.\u201d'])
    for (const [room, all] of Object.entries(DRESSING)) for (const [what, u, v] of all) { const [x, y] = spot(d, room, u, v); stand(d, area, named(d, room), what, Math.floor(x), Math.floor(y), r, !FLAT.has(what)) }
  },
  entered(d, sim) {
    const t = engineOf(d), p = sim.player
    t.over = sim.beaten.has(d.end)
    if (t.over) for (const o of t.tracks) o.up = 1
    t.shore = [p.x, p.y]
    // Only a game taken up again goes on in the middle of the way: whoever walks in stands at the door.
    if (t.back && !sim.system<Deeps>('deep').under) { [p.x, p.y] = t.back; p.safeX = p.x; p.safeY = p.y } else t.aboard = null
    t.back = null
    t.blows = sim.blows
    settle(d, sim.area)
    clearOf(sim.area, p)
  },
  step(d, sim, dt) {
    const t = engineOf(d), p = sim.player, { area } = sim
    t.over = sim.beaten.has(d.end)
    for (const o of t.discs) stepDisc(d, sim, o, dt)
    for (const o of t.tracks) stepTrack(d, sim, o, dt)
    // Whoever falls is put back on sound floor, and not on what may have gone from there by then.
    const over = d.rock[tileAt(area, p.x, p.y)] === 2
    if (!over && p.mood !== 'fallen' && p.z === 0) t.shore = [p.x, p.y]
    if (over || p.mood === 'fallen') { p.safeX = t.shore[0]; p.safeY = t.shore[1] }
    for (const a of sim.actors) if (d.rock[tileAt(area, a.x, a.y)] === 2) { a.safeX = a.hx; a.safeY = a.hy }
    t.aboard = over && p.z === 0 && p.mood !== 'fallen' ? [p.x, p.y] : null
    for (const e of t.ears) {
      const n = hears(d, sim, e)
      if (n) { e.heard = n; e.hush = 0 } else e.hush = Math.min(QUIET, e.hush + dt)
      if (!e.link.open && (e.hush >= QUIET || t.over)) openLink(sim, e.link, 'settle')
      else if (e.link.open && n && !inTheWay(sim, e.link)) { shutLink(area, e.link); sim.happenAt('lid', { x: e.link.x, y: e.link.y, region: Colorless }) }
      e.site.reach = e.link.open ? 0 : 2.1
    }
    if (driven(t, 'shutter')) openLink(sim, t.shutter)
    else if (t.shutter.open && !inTheWay(sim, t.shutter)) { shutLink(area, t.shutter); sim.happenAt('thunk', { x: t.shutter.x, y: t.shutter.y, region: Colorless }) }
    // The one door that likes a noise: blows, and coming down hard.
    const { deaf } = t, air = !grounded(sim, p), near = Math.hypot(p.x - deaf.link.x, p.y - deaf.link.y) < 9 && roomAt(d, p.x, p.y)?.name === 'clocks'
    if (!deaf.link.open) {
      deaf.loud = Math.max(0, deaf.loud - dt * 0.12)
      if (near && sim.blows > t.blows) { deaf.loud += 0.3 * (sim.blows - t.blows); sim.happenAt('bonk', { x: deaf.link.x, y: deaf.link.y, region: Colorless }) }
      if (near && t.air && !air) deaf.loud += 0.12
      if (deaf.loud >= 1 || t.over) { openLink(sim, deaf.link); if (!t.over) say(sim, deaf.site, '\u201cThere is no need to shout,\u201d says the door, and opens.') }
      deaf.site.reach = deaf.link.open ? 0 : 1.7
    }
    t.blows = sim.blows
    t.air = air
    if (every(sim, dt, CALLS) && !t.over) {
      const c = t.clock, far = Math.hypot(p.x - c.x, p.y - c.y)
      if (far < 22) sim.happenAt('cuckoo', c)
      if (far < 6 && !sim.speech) say(sim, c, 'Cuckoo! It is ONE O\u2019CLOCK!')
    }
  },
  save(d) {
    const t = engineOf(d)
    // What is in the middle of a turn is kept as though it had come round, with whoever is on it.
    const me = [...t.discs, ...t.tracks].flatMap(o => o.riders).find(q => !q.a.traits), o = me && t.discs.find(q => q.riders.includes(me)), c = me && t.tracks.find(q => q.riders.includes(me))
    const aboard = o ? turned(me!.u, me!.v, 1).map((k, i) => k + (i ? o.y : o.x)) : c ? c.path[c.to! % c.path.length].map((k, i) => k + (i ? me!.v : me!.u)) : t.aboard
    return {
      main: t.main, second: t.second, turns: t.discs.map(q => (q.turn + (q.going === null ? 0 : 1)) % 4), rests: t.discs.map(q => q.rest),
      tracks: t.tracks.map(q => (q.to === null ? [q.at, q.gone] : [q.to % q.path.length, 0])), oil: t.oil.has, oiled: t.oil.gears.map(q => q.done), doors: t.ears.map(e => e.link.open), deaf: t.deaf.link.open, aboard,
    } satisfies Kept
  },
  load(d, area, saved) {
    const t = engineOf(d), s = saved as Kept
    t.main = s.main; t.second = s.second
    t.discs.forEach((o, i) => { o.turn = s.turns[i]; o.going = null; o.rest = s.rests[i]; if (o.hub) placeHub(o) })
    t.tracks.forEach((o, i) => { [o.at, o.gone] = s.tracks[i]; o.to = null; if (!o.stops) o.up = runs(t, o.name) ? 1 : 0 })
    placeLever(trackOf(t, 'car'))
    t.oil.has = s.oil; if (s.oil) t.oil.can.reach = 0
    t.oil.gears.forEach((o, i) => { if ((o.done = s.oiled[i])) o.site.reach = 0 })
    t.ears.forEach((e, i) => { if (s.doors[i]) { freeLink(area, e.link); e.hush = QUIET } })
    if (driven(t, 'shutter')) freeLink(area, t.shutter)
    if (s.deaf) freeLink(area, t.deaf.link)
    t.back = t.aboard = s.aboard ? [s.aboard[0], s.aboard[1]] : null
    settle(d, area)
  },
}
interface Kept { main: 0 | 1 | 2; second: 0 | 1; turns: number[]; rests: number[]; tracks: number[][]; oil: boolean; oiled: boolean[]; doors: boolean[]; deaf: boolean; aboard: number[] | null }
