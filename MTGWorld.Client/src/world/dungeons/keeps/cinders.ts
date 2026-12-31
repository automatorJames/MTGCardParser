import { Hurdle, Red, type Site, tileAt } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { grounded } from '../../sim/body.ts'
import { say } from '../../sim/places.ts'
import type { Point } from '../../path.ts'
import { type Actor, type Interest, WALK } from '../../sim/types.ts'
import { stop, visit, walkTo } from '../../sim/walk.ts'
import { type Deep, freeLink, type Kind, type Link, middle, openLink, put, type Room, roomAt, shutLink, stand, within } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, spot, wayOf } from './drawing.ts'

// The Cinder Hold, where everybody is perfectly calm. The Grand Duchess has been told to count to ten, and so the whole house
// counts: while it does, the lava has a crust on it that will bear one, and at ten it hasn't. Wheels send the lava down one channel
// or another. Where it comes to it melts a door of slag, or lifts a gate by steam; and where it has gone from, one can walk. The nearer
// one gets to the Temper, which the Duchess lost and won't speak of, the faster the counting goes, and the more is left out.

/** Where the lava comes from or is sent to: what is always there, the three ways the great wheel has, the two of the gallery's, those of the tea room's, and the Temper's own. */
export type Stream = 'S' | 'W' | 'N' | 'E' | 'P' | 'Q' | 'Qn' | 'Qe' | 'T'
/** One kind of lava: whose stream it is, and in what count it hardens. Without a count it never does, for as long as it runs. river is what the trays go round on. */
export interface Melt { stream: Stream; /** Counts to a round, seconds to a count, and for how many of them it holds. */ round?: number; beat?: number; hold?: number; river?: boolean; /** By how many counts a tile of it is later than the first, by where it is from the middle of its room. */ late?(u: number, v: number): number }
export interface Lava { k: number; x: number; y: number; melt: string; late: number; room: number }
export interface Wheel { site: Site; which: 'a' | 'b' | 'c'; turned: number }
/** A door of slag melts for good once lava has come to it; one that steam lifts stands open for as long as there is any. */
export interface Hot { link: Link; stream: Stream; steam: boolean; lit: number; site: Site }
export interface Bellows { site: Site; room: number; pulled: number }
export interface Hold {
  lava: Lava[]; at: Map<number, Lava>
  /** Which way each wheel points, by its number in WAYS, and whether the damper in the mangle room is open. */
  a: number; b: number; c: number; damper: boolean
  wheels: Wheel[]; lever: Site; doors: Hot[]; bellows: Bellows[]
  /** How far the lava of each stream has come, from 0 to 1. */
  level: Record<Stream, number>
  /** Until when each room holds its breath. */
  breath: number[]
  safe: { x: number; y: number }
  /** Whether the lord has been beaten, and everybody is calm indeed. */
  calm: boolean
}
export const holdOf = (d: Deep) => d.trick as Hold

const DRAWING: Drawing = {
  rooms: {
    step: { role: 'entry', at: [0, 0], size: [11, 7] },
    morning: { role: 'trick', at: [0, 1], size: [15, 11], walks: true },
    cloak: { role: 'side', at: [-1, 1], size: [11, 9], foes: 1 },
    scullery: { role: 'trick', at: [1, 1], size: [13, 11], key: 0, stand: [1, -4] },
    larder: { role: 'side', at: [2, 1], size: [11, 9], foes: 1 },
    caldera: { role: 'trick', at: [0, 2], size: [15, 13] },
    airing: { role: 'trick', at: [-1, 2], size: [13, 9], walks: true },
    mangle: { role: 'side', at: [-2, 2], size: [11, 9], foes: 1 },
    saucers: { role: 'trick', at: [1, 2], size: [15, 11], chest: [0, 0] },
    kitchen: { role: 'side', at: [2, 2], size: [11, 9], key: 1 },
    gallery: { role: 'hall', at: [0, 3], size: [13, 9], foes: 2, walks: true },
    laundry: { role: 'trick', at: [-1, 3], size: [13, 9], foes: 1 },
    nursery: { role: 'trick', at: [-2, 3], size: [13, 13] },
    lodging: { role: 'lodger', at: [-2, 4], size: [13, 11] },
    trove: { role: 'trove', at: [-2, 5], size: [11, 7] },
    tearoom: { role: 'trick', at: [1, 3], size: [13, 11] },
    china: { role: 'side', at: [2, 3], size: [9, 9], chest: true },
    ballroom: { role: 'trick', at: [0, 4], size: [15, 13] },
    fuming: { role: 'trick', at: [-1, 4], size: [13, 9], foes: 1, chest: [-5, -3] },
    smoking: { role: 'side', at: [1, 4], size: [11, 9], key: 2 },
    basin: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['step', 'morning'],
    ['morning', 'cloak', undefined, 3], ['morning', 'scullery', undefined, 3],
    ['morning', 'caldera', 'gate0'],
    ['caldera', 'airing', 'trick'], ['airing', 'mangle'],
    ['caldera', 'saucers', 'trick'], ['saucers', 'kitchen', 'trick'], ['kitchen', 'larder'], ['scullery', 'larder', 'bolt', 3],
    ['caldera', 'gallery', 'gate1'],
    ['gallery', 'laundry'], ['laundry', 'nursery', 'trick', 3], ['airing', 'laundry', 'bolt', 4],
    ['nursery', 'lodging'], ['lodging', 'trove', 'trove'],
    ['gallery', 'tearoom'], ['tearoom', 'china', 'trick'],
    ['gallery', 'ballroom'], ['ballroom', 'fuming'], ['ballroom', 'smoking', 'trick'], ['tearoom', 'smoking', 'bolt', 3],
    ['ballroom', 'basin', 'gate2'], ['basin', 'throne'],
  ],
  secret: ['cloak', -1],
}

/** The ways each wheel can point, one after another, and the stream that runs then. */
export const WAYS = { a: [['west', 'W'], ['north', 'N'], ['east', 'E']], b: [['west', 'P'], ['east', 'Q']], c: [['north', 'Qn'], ['east', 'Qe']] } as const satisfies Record<string, readonly (readonly [string, Stream])[]>

export const MELTS: Record<string, Melt> = {
  a: { stream: 'S', round: 10, beat: 0.6, hold: 6.4 },
  // Two halves that take turns: one goes on to the first, and waits there for the second.
  b: { stream: 'S', round: 10, beat: 0.55, hold: 6 }, c: { stream: 'S', round: 10, beat: 0.55, hold: 6, late: () => 4.4 },
  s: { stream: 'S', round: 10, beat: 0.5, hold: 6 }, t: { stream: 'S', round: 10, beat: 0.5, hold: 6, late: () => 5 },
  F: { stream: 'S' }, W: { stream: 'W' }, P: { stream: 'P' }, Q: { stream: 'Q' }, R: { stream: 'E', river: true }, V: { stream: 'N' },
  l: { stream: 'E', round: 10, beat: 0.42, hold: 6 },
  p: { stream: 'P', round: 8, beat: 0.5, hold: 4.6 }, q: { stream: 'Q', round: 8, beat: 0.5, hold: 4.6 },
  // What is hot goes round the floor of the ballroom like a pair of dancers, half a turn apart, in three-four time.
  o: { stream: 'N', round: 6, beat: 0.46, hold: 3.6, late: (u, v) => ((Math.atan2(v, u) / 6.2832) * 12 + 12) % 6 },
  // This near to the Temper it leaves out most of the numbers.
  g: { stream: 'T', round: 6, beat: 0.42, hold: 3.7 }, d: { stream: 'T', round: 3, beat: 0.42, hold: 1.6 }, f: { stream: 'T', round: 3, beat: 0.42, hold: 1.6 }, G: { stream: 'T' },
}

const same = (row: string, n: number) => Array.from({ length: n }, () => row)
/** Where the lava is, a letter of MELTS to a tile, from the northwest corner of each room. */
const FLOORS: Record<string, string[]> = {
  morning: [...same('...............', 2), ...same('aaaaaaaaaaaaaaa', 4), ...same('...............', 5)],
  scullery: [...same('.............', 2), ...same('ccccccccccccc', 2), ...same('bbbbbbbbbbbbb', 2), ...same('.............', 5)],
  caldera: [...same('...............', 2), ...same('..FFFFsssFFFF..', 3), ...same('..tttt...tttt..', 3), ...same('..FFFFsssFFFF..', 3), ...same('...............', 2)],
  airing: same('..WWWW.......', 9),
  saucers: [...same('...RRRRRRRRR...', 4), ...same('...RR.....RR...', 3), ...same('...RRRRRRRRR...', 4)],
  laundry: same('...pppp......', 9),
  nursery: [...same('.............', 2), ...same('dddddGGGGGGGG', 5), ...same('.....gggg....', 6)],
  tearoom: same('...qqqq......', 11),
  ballroom: [...same('VVVV.......VVVV', 2), ...same('VVoooooooooooVV', 2), '..ooooooooooo..', ...same('..oooo...oooo..', 3), '..ooooooooooo..', ...same('VVoooooooooooVV', 2), ...same('VVVV.......VVVV', 2)],
  fuming: same('....fffffff..', 9),
}
/** Ways that are beds of lava from one end to the other. */
const BEDS: [string, string, string][] = [['gallery', 'laundry', 'P'], ['gallery', 'tearoom', 'Q'], ['kitchen', 'larder', 'l']]

/** The channels under gratings, from wheel to door, by the tiles they turn at: in what stream, and by rooms and tiles from their middles. */
export const RUNS: [Stream, ...[string, number, number][]][] = [
  ['W', ['caldera', -6, 0], ['airing', 0, 0]], ['N', ['caldera', 0, -5], ['gallery', 0, 1]], ['E', ['caldera', 6, 0], ['saucers', -5, 0]],
  ['E', ['saucers', 5, 0], ['kitchen', 0, 0], ['kitchen', 0, 4]],
  ['P', ['gallery', -1, 0], ['gallery', -6, 0]], ['Q', ['gallery', 1, 0], ['gallery', 6, 0]],
  ['P', ['laundry', 6, 0], ['laundry', 1, 0]], ['P', ['laundry', -4, 0], ['laundry', -5, 0], ['laundry', -5, 3], ['laundry', -7, 3]],
  ['Q', ['tearoom', -6, 0], ['tearoom', -4, 0]], ['Q', ['tearoom', 1, 0], ['tearoom', 3, 0]],
  ['Qn', ['tearoom', 3, 0], ['smoking', 3, 0], ['smoking', -8, 0]], ['Qe', ['tearoom', 3, 0], ['tearoom', 8, 0]],
  ['N', ['gallery', 0, -1], ['ballroom', 0, 5]],
]
/** Where the count can be read: in which room, how far along its north wall, and of what. */
export const COUNTERS: [room: string, u: number, melt: string][] = [['morning', -4, 'a'], ['scullery', 4, 'b'], ['caldera', -4, 's'], ['laundry', -4, 'p'], ['nursery', -4, 'd'], ['tearoom', -3, 'q'], ['ballroom', -3, 'o'], ['fuming', 3, 'f']]

/** What stands about, by rooms and tiles from their middles. */
const FURNITURE: Record<string, [string, number, number][]> = {
  step: [['coats', -5, 0], ['fern', 5, -3], ['umbrellas', 5, 3], ['armchair', -5, 3], ['bust', 5, 0], ['teatable', -4, 4]],
  morning: [['armchair', -7, 1], ['teatable', -6, 5], ['armchair', -4, 5], ['lamp', 7, 5], ['fern', 5, 5], ['teatable', 3, 5], ['lamp', 7, -5], ['bust', -7, -5], ['fern', 5, -5]],
  cloak: [['coats', 2, -4], ['coats', 4, -4], ['trunk', 5, -2], ['coats', 5, 0], ['umbrellas', 1, 4], ['trunk', 5, 4]],
  scullery: [['dishes', -6, -5], ['tub', -4, -5], ['dishes', 4, -5], ['tub', 6, -4], ['dishes', -6, 5], ['dishes', -4, 5], ['urn', 6, 5], ['tub', 3, 5]],
  larder: [['jars', -5, -4], ['jars', -3, -4], ['sacks', 5, -4], ['hams', 3, -4], ['jars', 5, -2], ['sacks', 5, 4], ['hams', -3, 1], ['sacks', 3, 2], ['jars', 0, 4], ['sacks', -5, 4], ['hams', -5, 1]],
  caldera: [['bust', -7, -6], ['bust', 7, -6], ['bust', -7, 6], ['bust', 7, 6], ['lamp', -4, 6], ['lamp', 4, 6]],
  airing: [['basket', 1, -4], ['horse', 6, -4], ['basket', 1, 4], ['horse', 3, 4], ['horse', 6, 4], ['basket', -6, -4], ['basket', -6, 4]],
  mangle: [['rollers', -2, 2], ['pipes', 0, -4], ['basket', 3, -4], ['basket', -5, 4], ['tub', 5, 4], ['pipes', 5, -4], ['tub', -4, -4]],
  saucers: [['urn', -7, -5], ['teatable', -7, 5], ['urn', 7, -5], ['teatable', 7, 5], ['teatable', -7, 3], ['pot', -2, -1], ['pot', 2, -1]],
  kitchen: [['stove', 1, -4], ['stove', 3, -4], ['dishes', 5, -4], ['block', 4, 2], ['sacks', 5, 4], ['urn', -5, -4], ['cake', -4, 2], ['block', -4, 4], ['pies', 3, 4]],
  gallery: [['bust', -5, -4], ['bust', 5, -4], ['bench', -3, 3], ['bench', 3, 3], ['fern', -6, 4], ['fern', 6, 4], ['lamp', -3, -4], ['lamp', 3, -4]],
  laundry: [['basket', 2, -4], ['tub', 6, -4], ['horse', 1, 4], ['basket', -6, -4], ['tub', -6, -2], ['basket', 2, 2], ['horse', 6, 3]],
  nursery: [['toybox', 6, 6], ['pony', 5, 1], ['blocks', 4, 6], ['blocks', -3, 6], ['pony', -5, 1], ['toybox', -2, 4], ['blocks', 5, -6], ['toybox', -3, -6], ['pony', 6, -5]],
  lodging: [['wreck', -6, -5], ['wreck', 6, -5], ['wreck', -6, 5], ['wreck', 6, 5], ['blocks', -5, 0], ['pony', 5, 1], ['wreck', -4, 3], ['toybox', 5, -3], ['pony', -4, -4], ['toybox', -6, 2], ['blocks', 4, 5]],
  tearoom: [['teatable', 6, 5], ['armchair', 4, 5], ['teatable', 1, 4], ['urn', 6, -5], ['cabinet', 1, -5], ['armchair', 6, 3], ['teatable', -6, 4], ['fern', -6, -5]],
  china: [['cabinet', -3, -4], ['cabinet', 3, -4], ['cabinet', 4, -2], ['cabinet', 4, 2], ['shards', -3, 4], ['shards', 3, 4], ['cabinet', 0, 4]],
  ballroom: [['candelabrum', -3, 6], ['candelabrum', 3, 6], ['candelabrum', 3, -6], ['harp', 7, -2], ['bench', -7, -2], ['bench', -7, 2], ['harp', 7, 2]],
  fuming: [['desk', -6, 0], ['letters', -3, -4], ['letters', -4, 3], ['desk', 6, 3], ['letters', -5, 4], ['lamp', 6, -4]],
  smoking: [['armchair', -4, 3], ['globe', 5, -4], ['armchair', 5, 1], ['teatable', 5, 4], ['bust', -5, -4], ['desk', -2, 4], ['lamp', 1, -4]],
  basin: [['fern', -5, -4], ['fern', 5, -4], ['bench', -4, 3], ['bench', 4, 3], ['bust', -5, 0], ['bust', 5, 0]],
}

/** How long lava takes to run to where it is sent, how long it has to be at a door of slag to melt it, and how long a room holds its breath. */
const RUNS_IN = 0.9, MELTS_IN = 1.4
export const BREATH = 3.4

/** Which streams run, as the wheels stand. */
export function running(t: Hold): Record<Stream, boolean> {
  const N = t.a === 1, P = N && t.b === 0, Q = N && t.b === 1
  return { S: true, T: true, W: t.a === 0, N, E: t.a === 2 && t.damper, P, Q, Qn: Q && t.c === 0, Qe: Q && t.c === 1 }
}
/** Where in its round a tile is, in counts, and how many counts it still holds, which is less than 0 when it doesn't. */
export const countAt = (m: Melt, late: number, time: number): number => { const r = m.round!; return (((time / m.beat! - late) % r) + r) % r }
/** The number the house is at, as it would say it: however short the round is, ten is the last. */
export function numberOf(name: string, time: number): number { const m = MELTS[name], n = Math.floor(countAt(m, 0, time)) + 1; return name === 'o' ? ((n - 1) % 3) + 1 : n >= m.round! ? 10 : n }

export type Crust = 'cold' | 'hard' | 'going' | 'molten'
/** What a tile of lava is like at a time: cold where none runs, and else a crust that holds, one that is about to go, or none. */
export function crustOf(t: Hold, l: Lava, time: number): Crust {
  const m = MELTS[l.melt]
  if (t.calm || t.level[m.stream] < 0.5) return 'cold'
  if (!m.round) return 'molten'
  const left = t.breath[l.room] - time
  if (left > 0) return left > 0.7 ? 'hard' : 'going'
  const at = countAt(m, l.late, time)
  return at >= m.hold! ? 'molten' : (m.hold! - at) * m.beat! < 0.7 ? 'going' : 'hard'
}
/** Whether a tile can be crossed at some time or other, as the wheels stand: on a crust, on a tray, or because there is nothing there. */
export const crossable = (t: Hold, l: Lava): boolean => { const m = MELTS[l.melt]; return t.calm || !!m.round || !!m.river || !running(t)[m.stream] }

/** The trays go round the teapot, a tile to a count. They are two tiles each way, and this is where the northwest corner of one is. */
export const TRAYS = 3
const TRAY = { beat: 0.44, wide: 7, high: 5 }, LAP = 2 * (TRAY.wide + TRAY.high)
export function trayAt(d: Deep, n: number, time: number): { x: number; y: number } {
  const [cx, cy] = spot(d, 'saucers'), x0 = cx - 4.5, y0 = cy - 3.5, t = holdOf(d)
  const on = t.level.E >= 0.5 && !t.calm, c = on ? time / TRAY.beat : 0, part = c - Math.floor(c), slid = Math.min(1, part / 0.7), at = (((Math.floor(c) + slid * slid * (3 - 2 * slid) + (n * LAP) / TRAYS) % LAP) + LAP) % LAP
  const { wide: w, high: h } = TRAY
  return at < w ? { x: x0 + at, y: y0 } : at < w + h ? { x: x0 + w, y: y0 + at - w } : at < 2 * w + h ? { x: x0 + w - (at - w - h), y: y0 + h } : { x: x0, y: y0 + h - (at - 2 * w - h) }
}

function flows(sim: Sim, t: Hold, w: Wheel) {
  if (sim.time - w.turned < 0.4) return
  w.turned = sim.time
  const ways = WAYS[w.which], n = (t[w.which] = (t[w.which] + 1) % ways.length), way = ways[n][0], on = running(t)
  sim.happenAt('clack', w.site)
  if (t.calm) { say(sim, w.site, `The wheel points ${way}. The lava doesn\u2019t mind which way it is sent. It has calmed down.`); return }
  if (on[ways[n][1]]) { sim.happenAt('flood', w.site); say(sim, w.site, `The lava runs ${way} now. ${['It melts doors of slag, and where it has gone from you can walk.', 'Listen to it go.', 'Nobody is upset about it.'][Math.floor(sim.random() * 3)]}`); return }
  say(sim, w.site, w.which === 'a' ? 'The great wheel points east, but a damper holds the lava back there. Its lever is in the mangle room, to the west.' : w.which === 'b' ? `The wheel points ${way}, but no lava comes. The great wheel in the hall south of here has to point north first.` : `The wheel points ${way} now. For lava to come this way, the wheel in the gallery has to point east.`)
}

function pull(sim: Sim, t: Hold, b: Bellows) {
  if (sim.time - b.pulled < 0.8) return
  b.pulled = sim.time
  t.breath[b.room] = sim.time + BREATH
  sim.happenAt('yawn', b.site)
  say(sim, b.site, 'The room takes a deep breath, and all of its lava keeps still. It won\u2019t for long!')
}

export const cinders: Kind = {
  name: 'cinders', land: Red, title: 'the keep of the Duchess who is perfectly calm', rumor: 'The lava has a crust while the house counts. Cross then. Wheels send lava elsewhere: it melts doors of slag, and where it has gone from you can walk.',
  boss: lordly(Red, 'Grand Duchess Simmer, who has been told to count to ten, and has the whole house do it with her.'),
  drawing: DRAWING,
  build(d, area, r) {
    const t: Hold = { lava: [], at: new Map(), a: 1, b: 1, c: 1, damper: false, wheels: [], lever: null as unknown as Site, doors: [], bellows: [], level: { S: 1, W: 0, N: 1, E: 0, P: 0, Q: 1, Qn: 0, Qe: 1, T: 1 }, breath: d.rooms.map(() => -9), safe: { ...area.start }, calm: false }
    d.trick = t
    const pour = (i: number, j: number, melt: string, room: Room) => {
      const k = j * area.w + i, l: Lava = { k, x: i + 0.5, y: j + 0.5, melt, room: room.id, late: MELTS[melt].late?.(i + 0.5 - room.x, j + 0.5 - room.y) ?? 0 }
      t.lava.push(l); t.at.set(k, l)
      // It is as good as a hole: nobody who goes about from room to room sets out over it (systems/deep.ts).
      d.rock[k] = 2; area.hurdle[k] = Hurdle.Pit
    }
    for (const [name, rows] of Object.entries(FLOORS)) { const o = named(d, name); rows.forEach((row, v) => [...row].forEach((c, u) => { if (c !== '.') pour(o.x0 + u, o.y0 + v, c, o) })) }
    for (const [a, b, melt] of BEDS) { const l = wayOf(d, a, b); for (let j = l.y0; j <= l.y1; j++) for (let i = l.x0; i <= l.x1; i++) pour(i, j, melt, named(d, b)) }
    const wheel = (which: Wheel['which'], name: string, room: string, u: number, v: number, big = false) => {
      const w: Wheel = { site: put(area, name, ...spot(d, room, u, v), { piece: 'wheel', reach: big ? 1.9 : 1.6, tall: big ? 2.4 : 2 }), which, turned: -9 }
      w.site.prompt = () => `Turn the ${name.toLowerCase()} ${WAYS[which][(t[which] + 1) % WAYS[which].length][0]}`
      w.site.act = sim => flows(sim, t, w)
      t.wheels.push(w)
    }
    wheel('a', 'Great Wheel', 'caldera', 0, 0, true); wheel('b', 'Wheel', 'gallery', 0, 0); wheel('c', 'Small Wheel', 'tearoom', -5, -3)
    t.lever = put(area, 'Damper Lever', ...spot(d, 'mangle', -3, -4), { piece: 'lever', reach: 1.6, tall: 1.8 })
    t.lever.prompt = () => (t.damper ? undefined : 'Open the damper')
    t.lever.act = (sim, s) => { if (t.damper) { say(sim, s, 'The damper is open. The great wheel can send lava east.'); return } t.damper = true; sim.happenAt('unbar', s); say(sim, s, 'The damper is open now. The great wheel can send lava east, to the tea trays.') }
    const door = (a: string, b: string, stream: Stream, steam = false) => {
      const link = wayOf(d, a, b), here = named(d, a), back = here.x < link.x ? -1.4 : 1.4
      t.doors.push({ link, stream, steam, lit: 0, site: put(area, steam ? 'Steam Gate' : 'Door of Slag', link.x, link.y, { piece: 'hotdoor', reach: 2.1, tall: 2, ex: link.x + back, ey: link.y, verb: 'Look at', lines: [steam ? 'Steam lifts this gate. It stays up for as long as lava runs to the boiler beside it.' : 'This door is solid slag. It melts when lava runs to it. Follow the grating in the floor back to a wheel.'], prompt: steam ? 'Look at the gate' : 'Look at the door' }, false) })
    }
    door('caldera', 'airing', 'W'); door('caldera', 'saucers', 'E'); door('saucers', 'kitchen', 'E', true); door('laundry', 'nursery', 'P'); door('tearoom', 'china', 'Qe', true); door('ballroom', 'smoking', 'Qn')
    for (const [room, u, v] of [['morning', 4, 2], ['morning', 4, -5], ['nursery', -5, 5], ['nursery', -5, -6], ['fuming', 6, 1], ['fuming', -6, 3]] as const) {
      const b: Bellows = { site: put(area, 'Bellows', ...spot(d, room, u, v), { piece: 'bellows', reach: 1.6, tall: 1.6, prompt: 'Work the bellows' }), room: named(d, room).id, pulled: -9 }
      b.site.act = sim => pull(sim, t, b)
      t.bellows.push(b)
    }
    const notice = (name: string, room: string, u: number, v: number, ...lines: string[]) => put(area, name, ...spot(d, room, u, v), { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines })
    notice('House Rules', 'step', -4, -3, '\u201cThe lava keeps still while the house counts from one to six. Cross it then. We are all PERFECTLY calm.\u201d', '\u201cIf you feel hot, count to ten. If the floor feels hot, do not count as far as ten.\u201d')
    notice('Note on the Bellows', 'morning', 6, 1, '\u201cBELLOWS. One pull, and the room takes a deep breath: no lava moves for a little while.\u201d', '\u201cHer Grace had them put in for bad days. There are six of them.\u201d')
    notice('Note on the Wheel', 'caldera', 3, -6, '\u201cLava melts a door of slag. But nobody can walk where lava runs, so please send it away again afterward.\u201d', '\u201cThis wheel was last turned in anger on NO DATE WHATSOEVER.\u201d')
    notice('Note on the Trays', 'saucers', -6, -5, '\u201cTea is served on the lava. Step onto a tray, and step off on the other side.\u201d', '\u201cPlease do not stamp on the trays. Her Grace never did. They came dented.\u201d')
    notice('Catalog', 'gallery', 2, -4, '\u201cHer Grace, Calm. Painted nineteen times. The first eighteen caught fire.\u201d', '\u201cThe wheel sends lava west or east. The other way out is then dry, and one can walk there.\u201d')
    notice('Laundry Notice', 'laundry', -5, -4, '\u201cThere is NOTHING behind the slag door to the west. Nobody is in there. Nobody has lost anything. Signed, Simmer.\u201d', '\u201cIf you hear shouting, it is the pipes.\u201d')
    notice('Scrawl', 'nursery', 3, 5, 'Somebody has burned this into the wall: \u201cONE! TWO! TEN!\u201d They never got as far as three. Work the bellows here, and run.', '\u201cSHE SAID SHE LOST ME! SHE DID NOT LOOK!\u201d')
    for (const [room, all] of Object.entries(FURNITURE)) { const o = named(d, room); for (const [what, u, v] of all) stand(d, area, o, what, Math.floor(o.x) + u, Math.floor(o.y) + v, r) }
  },
  step(d, sim, dt) {
    const t = holdOf(d), p = sim.player, { area } = sim, on = running(t), was = Array.from({ length: TRAYS }, (_, n) => trayAt(d, n, sim.time - dt))
    if (!t.calm && sim.beaten.has(d.end)) { t.calm = true; for (const o of t.doors) open(sim, o) }
    for (const s of Object.keys(on) as Stream[]) t.level[s] = Math.max(0, Math.min(1, t.level[s] + (on[s] ? dt : -dt) / RUNS_IN))
    for (const o of t.doors) {
      o.lit = t.level[o.stream] >= 1 ? o.lit + dt : 0
      if (t.calm) continue
      if (!o.steam) { if (!o.link.open && o.lit > MELTS_IN) { open(sim, o); if (Math.hypot(o.link.x - p.x, o.link.y - p.y) > 9) sim.notice = `A door of slag has melted ${bearing(p, o.link)} of here.` } continue }
      if (o.lit > 0.3 && !o.link.open) { openLink(sim, o.link); sim.happenAt('singe', { x: o.link.x, y: o.link.y, region: Red }) }
      // It never comes down on anybody.
      if (!on[o.stream] && o.link.open && ![p, ...sim.actors].some(a => within(o.link, a.x, a.y, 0.4))) { shutLink(area, o.link); sim.happenAt('stampdown', { x: o.link.x, y: o.link.y, region: Red }) }
    }
    // The trays, and whoever is on one.
    const trays = was.map((_, n) => trayAt(d, n, sim.time)), afloat = t.level.E >= 0.5 && !t.calm
    if (afloat && !sim.blown && p.mood !== 'fallen' && grounded(sim, p)) { const n = was.findIndex(q => p.x > q.x - 0.15 && p.x < q.x + 2.15 && p.y > q.y - 0.15 && p.y < q.y + 2.15), q = trays[n], l = t.at.get(tileAt(area, p.x, p.y)); if (q && l) { p.x += q.x - was[n].x; p.y += q.y - was[n].y } }
    for (const l of t.lava) {
      const holds = crustOf(t, l, sim.time) !== 'molten' || (afloat && !!MELTS[l.melt].river && trays.some(q => l.x > q.x - 0.45 && l.x < q.x + 2.45 && l.y > q.y - 0.45 && l.y < q.y + 2.45))
      area.hurdle[l.k] = holds ? Hurdle.None : Hurdle.Pit
    }
    counts(d, sim, t, dt)
    tread(sim, t)
    wait(sim, t)
  },
  struck(d, sim, touched) {
    const t = holdOf(d), here = roomAt(d, sim.player.x, sim.player.y)
    if (!here) return
    for (const w of t.wheels) if (touched(w.site.x, w.site.y)) flows(sim, t, w)
    for (const b of t.bellows) if (touched(b.site.x, b.site.y)) pull(sim, t, b)
    if (!t.damper && touched(t.lever.x, t.lever.y)) t.lever.act!(sim, t.lever)
  },
  entered(d, sim) { holdOf(d).safe = { x: sim.player.x, y: sim.player.y }; waits.delete(sim) },
  save: d => { const { a, b, c, damper, doors, breath, calm } = holdOf(d); return { a, b, c, damper, calm, open: doors.map(o => o.link.open), breath: breath.map(n => Math.round(n * 100) / 100) } },
  load(d, area, saved) {
    const t = holdOf(d), s = saved as Pick<Hold, 'a' | 'b' | 'c' | 'damper' | 'calm' | 'breath'> & { open: boolean[] }
    Object.assign(t, { a: s.a, b: s.b, c: s.c, damper: s.damper, calm: s.calm, breath: t.breath.map((n, i) => s.breath[i] ?? n) })
    const on = running(t)
    for (const k of Object.keys(on) as Stream[]) t.level[k] = on[k] ? 1 : 0
    t.doors.forEach((o, i) => { if (s.open[i]) { freeLink(area, o.link); if (!o.steam) area.sites = area.sites.filter(x => x !== o.site) } })
  },
}

function open(sim: Sim, o: Hot) { openLink(sim, o.link, 'crumble'); if (!o.steam) sim.area.sites = sim.area.sites.filter(s => s !== o.site) }
const bearing = (from: { x: number; y: number }, to: { x: number; y: number }) => { const u = to.x - from.x, v = to.y - from.y; return `${Math.abs(v) > Math.abs(u) / 2 ? (v < 0 ? 'north' : 'south') : ''}${Math.abs(u) > Math.abs(v) / 2 ? (u < 0 ? 'west' : 'east') : ''}` }

/** The room the player is in counts aloud. */
function counts(d: Deep, sim: Sim, t: Hold, dt: number) {
  const here = roomAt(d, sim.player.x, sim.player.y), of = here && COUNTERS.find(c => c[0] === here.name)?.[2]
  if (!of || t.calm || t.level[MELTS[of].stream] < 0.5 || t.breath[here.id] > sim.time) return
  const now = numberOf(of, sim.time)
  if (now === numberOf(of, sim.time - dt)) return
  sim.happenAt(now === 10 || (of === 'o' && now === 1) ? 'stampdown' : 'tick', { x: sim.player.x + 4, y: here.y0, region: Red })
}

/** The last floor that somebody stood on that wasn't a crust: it is there that lava puts them. */
const firm = new WeakMap<Actor, { x: number; y: number }>()

/** Whoever is on lava when there is no crust on it is thrown back to where they last had floor under them, a little singed. */
function tread(sim: Sim, t: Hold) {
  const p = sim.player, { area } = sim, l = t.at.get(tileAt(area, p.x, p.y))
  if (!sim.blown && p.mood !== 'fallen') {
    if (!l) { if (grounded(sim, p) && !area.hurdle[tileAt(area, p.x, p.y)]) t.safe = { x: p.x, y: p.y } }
    else {
      p.safeX = t.safe.x; p.safeY = t.safe.y
      if (area.hurdle[l.k] && p.vz <= 0 && p.z < 0.14) {
        stop(sim)
        sim.blown = { x: p.x, y: p.y, t: 0, to: { ...t.safe } }
        sim.soot = 2.5
        sim.happenAt('singe', { x: p.x, y: p.y, region: Red })
      }
    }
  }
  for (const a of sim.actors) {
    if (!t.at.has(tileAt(area, a.x, a.y))) { if (a.mood !== 'fallen') firm.set(a, { x: a.x, y: a.y }); continue }
    const f = firm.get(a) ?? { x: a.hx, y: a.hy }
    a.safeX = f.x; a.safeY = f.y
  }
}

/** Somebody who has been sent over lava by a click, and stands before it until it will bear them. */
const waits = new WeakMap<Sim, { errand: Interest | null; x: number; y: number; way: Point[] }>()
/** Whether somebody who sets out now has a crust under them all along the first lava on their way. Null if there is none close by, or if it never hardens. */
function bears(sim: Sim, t: Hold, way: readonly Point[]): boolean | null {
  const p = sim.player
  let from: Point = { x: p.x, y: p.y }, gone = 0, wet = false
  for (const to of way) {
    const far = Math.hypot(to.x - from.x, to.y - from.y)
    for (let s = 0; s < far; s += 0.25) {
      const l = t.at.get(tileAt(sim.area, from.x + ((to.x - from.x) * s) / far, from.y + ((to.y - from.y) * s) / far)), when = sim.time + (gone + s) / WALK
      if (!l) { if (wet) return true; if (gone + s > 0.85) return null; continue }
      wet = true
      if (crustOf(t, l, when) === 'molten' || crustOf(t, l, when + 0.2) === 'molten') return MELTS[l.melt].round ? false : null
    }
    gone += far; from = to
  }
  return wet || null
}
function wait(sim: Sim, t: Hold) {
  const p = sim.player, held = waits.get(sim)
  if (held) {
    const off = Math.hypot(p.vx, p.vy) > 1.5 || !grounded(sim, p) || !!sim.blown
    if (sim.path.length || off) waits.delete(sim)
    else if (!bears(sim, t, held.way)) return
    else { waits.delete(sim); if (held.errand) visit(sim, held.errand); else walkTo(sim, held.x, held.y); return }
  }
  const [next] = sim.path, end = sim.path.at(-1)
  // Close to the edge a walk takes off at once, before anybody could have said something.
  const off = !grounded(sim, p)
  if (!next || !end || sim.blown || (off && (sim.bold || p.vz <= 0 || p.z > 0.25)) || t.at.has(tileAt(sim.area, p.x, p.y))) return
  const far = Math.hypot(next.x - p.x, next.y - p.y) || 1, l = t.at.get(tileAt(sim.area, p.x + ((next.x - p.x) / far) * 0.85, p.y + ((next.y - p.y) / far) * 0.85))
  if (!l || far < 0.4 || bears(sim, t, sim.path)) return
  const { errand } = sim, way = [...sim.path]
  stop(sim)
  p.vx = p.vy = 0
  if (off) { p.z = p.vz = 0; sim.leapt = false }
  // What never hardens isn't waited for.
  if (crustOf(t, l, sim.time) !== 'molten' || MELTS[l.melt].round) waits.set(sim, { errand, x: end.x, y: end.y, way })
}

/** For whoever draws it: the middle of the lake, and the ends of a run in tiles. */
export const runTiles = (d: Deep, run: (typeof RUNS)[number]): [number, number][] => (run.slice(1) as [string, number, number][]).map(([room, u, v]) => spot(d, room, u, v))
export const heart = (d: Deep) => middle(named(d, 'caldera'))
