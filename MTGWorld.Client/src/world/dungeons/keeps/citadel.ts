import { type Area, type Site, White } from '../../area.ts'
import type { Sim } from '../../sim.ts'
import { type Deep, freeLink, type Kind, type Link, openLink, put, roomAt, type Room, stand } from '../deep.ts'
import { lordly } from './boss.ts'
import { type Drawing, named, spot, wayOf } from './drawing.ts'

// The Dawn Citadel, where the Marshal raises the sun. A great mirror in its court catches what comes down from above and sends it
// along the floor, west, north or east, and other mirrors send it on, from room to room. A sun door opens as soon as light falls on
// it, and stays open. So one carries the morning in, as far as one is able, and one can even carry it to somebody who doesn't want it.

export interface Mirror { site: Site; /** Which way it leans: 0 is /, from the southwest to the northeast, and 1 is \\. */ lean: 0 | 1; turned: number }
/** Where light comes from: the great mirror, which can be turned, or a slit in a wall. */
export interface Source { site: Site | null; x: number; y: number; dx: number; dy: number; turned: number }
export interface SunDoor { link: Link; /** For how long light has been on it. */ lit: number }
export interface Sun { mirrors: Mirror[]; great: Source; slit: Source; doors: SunDoor[]; /** Where the light goes, from corner to corner. */ rays: Ray[]; /** Whether that has to be looked at again. */ stale: boolean }
export interface Ray { x0: number; y0: number; x1: number; y1: number }
export const sunOf = (d: Deep) => d.trick as Sun

const DRAWING: Drawing = {
  rooms: {
    gate: { role: 'entry', at: [0, 0], size: [11, 7] },
    court: { role: 'trick', at: [0, 1], size: [15, 11], walks: true },
    lauds: { role: 'trick', at: [-1, 1], size: [13, 9] },
    matins: { role: 'side', at: [-1, 2], size: [11, 9], key: 0 },
    prime: { role: 'trick', at: [1, 1], size: [13, 9], foes: 1 },
    treasury: { role: 'side', at: [2, 1], size: [9, 7], chest: true },
    nave: { role: 'trick', at: [0, 2], size: [13, 11], foes: 2 },
    terce: { role: 'trick', at: [1, 2], size: [13, 9], foes: 1 },
    sext: { role: 'side', at: [1, 3], size: [11, 9], key: 1 },
    cloister: { role: 'hall', at: [0, 3], size: [13, 9], foes: 2, walks: true },
    belfry: { role: 'side', at: [-1, 3], size: [11, 9], foes: 1, chest: true },
    dusk: { role: 'hall', at: [-2, 3], size: [9, 9] },
    nightroom: { role: 'lodger', at: [-2, 4], size: [13, 11] },
    trove: { role: 'trove', at: [-2, 5], size: [11, 7] },
    choir: { role: 'trick', at: [0, 4], size: [15, 11], foes: 1, walks: true },
    vespers: { role: 'side', at: [-1, 4], size: [11, 9], key: 2 },
    loft: { role: 'side', at: [1, 4], size: [9, 7], chest: true },
    vigil: { role: 'fountain', at: [0, 5], size: [11, 9] },
    throne: { role: 'boss', at: [0, 6], size: [15, 13] },
  },
  ways: [
    ['gate', 'court'],
    ['court', 'lauds'], ['lauds', 'matins', 'trick'],
    ['court', 'prime'], ['prime', 'treasury', 'trick'],
    ['court', 'nave', 'gate0'], ['nave', 'terce', 'trick', 2], ['nave', 'cloister', 'trick'],
    ['terce', 'sext', 'trick'], ['cloister', 'sext', 'bolt'],
    ['cloister', 'belfry'], ['belfry', 'dusk', 'trick'], ['dusk', 'nightroom'], ['nightroom', 'trove', 'trove'],
    ['cloister', 'choir', 'gate1'], ['choir', 'vespers', 'trick'], ['choir', 'loft', 'trick'], ['belfry', 'vespers', 'bolt'],
    ['choir', 'vigil', 'gate2'], ['vigil', 'throne'],
  ],
  secret: ['matins', -1],
}

/** The mirrors of each room, in tiles from its middle, and how they lean to begin with. */
const MIRRORS: Record<string, [number, number, 0 | 1][]> = {
  lauds: [[-3, 0, 0], [-3, -3, 1], [0, -3, 1]],
  prime: [[-3, 0, 1], [-3, -3, 1], [3, -3, 0], [3, 0, 0], [-3, 3, 1], [1, 3, 1]],
  nave: [[0, 2, 0], [-4, 2, 0], [-4, -3, 1], [0, -3, 1]],
  terce: [[4, 2, 1], [4, -2, 0], [0, -2, 0], [-4, -2, 1]],
  cloister: [[0, 0, 0]],
  choir: [[3, -4, 1], [3, 3, 1], [-5, 3, 0], [-5, 0, 0]],
}
/** Where light doesn't get through: a saint on a pedestal. */
const SAINTS: Record<string, [number, number][]> = { prime: [[0, 0]], nave: [[0, -1], [4, -3]], terce: [[-1, 0]], choir: [[0, -2]], court: [[-5, -4], [5, -4], [-5, 4], [5, 4]] }

/** What each room is for, in tiles from its middle. It stands by the walls, out of the way of feet and of the light. */
const THINGS: Record<string, [what: string, u: number, v: number][]> = {
  gate: [['boots', 4, -3], ['boots', 5, -2]],
  court: [['sunflowers', -3, -5], ['sunflowers', 3, -5], ['sunflowers', -7, -4], ['sunflowers', 7, -4], ['sunflowers', -7, 4], ['sunflowers', 7, 4]],
  lauds: [['perch', 3, 3], ['perch', 5, 3], ['perch', 4, -3], ['song', 2, 2]],
  matins: [['perch', -3, 3], ['perch', -1, 3], ['perch', 1, 3], ['song', -4, -2], ['song', 4, 3]],
  prime: [['bunk', 5, -4], ['bunk', 5, 4], ['bunk', -1, 4], ['boots', 1, 4]],
  treasury: [['sunflowers', -3, -3], ['sunflowers', 3, -3]],
  nave: [['pew', 3, 1], ['pew', 5, 1], ['pew', 3, 3], ['pew', 5, 3], ['song', 5, -4]],
  terce: [['breakfast', -3, 3], ['breakfast', -1, 4], ['breakfast', 1, 3]],
  sext: [['sundial', 0, 1], ['breakfast', -4, 3], ['sunflowers', 4, 3]],
  cloister: [['sunflowers', -4, -2], ['sunflowers', 4, -2], ['sunflowers', -4, 2], ['sunflowers', 4, 2], ['sundial', 3, 3]],
  belfry: [['bell', -3, -3], ['bell', 3, -3], ['nest', 4, 3]],
  dusk: [['slippers', 3, -3], ['snuffed', -3, 3]],
  nightroom: [['bed', 4, -3], ['slippers', 2, -4], ['snuffed', -5, -1], ['snuffed', 5, 1], ['snuffers', -4, -4]],
  choir: [['song', -3, 4], ['song', -1, 4], ['song', 1, 4], ['perch', -6, -4], ['perch', 6, 4]],
  vespers: [['bunk', -4, -1], ['bunk', -4, 2], ['bunk', 4, 2], ['boots', -3, 3]],
  loft: [['nest', -3, 2], ['nest', 3, 2], ['nest', 3, -1], ['nest', -3, -1]],
  vigil: [['candles', -4, -1], ['candles', 4, -1], ['candles', -4, 2], ['candles', 4, 2]],
}

/** How long light has to fall on a door, in seconds. */
const TAKES = 0.7
/** Where the night watch lives, and nobody else goes. */
export const night = (o: Room | undefined) => !!o && ['dusk', 'nightroom', 'trove'].includes(o.name!)
/** The ways the great mirror turns, one after another. */
const TURNS = [[-1, 0], [0, -1], [1, 0]] as const

/** Follows the light from where it comes in to where it ends, and says which doors it falls on. */
export function shine(d: Deep, area: Area): Set<Link> {
  const t = sunOf(d), { w } = area, at = new Map(t.mirrors.map(m => [Math.floor(m.site.y) * w + Math.floor(m.site.x), m])), doors = new Set<Link>()
  t.rays = []
  for (const s of [t.great, t.slit]) {
    let x = Math.floor(s.x), y = Math.floor(s.y), { dx, dy } = s, from = { x: s.x, y: s.y }
    const ends = (u: number, v: number) => t.rays.push({ x0: from.x, y0: from.y, x1: u, y1: v })
    for (let n = 0; n < 300; n++) {
      x += dx; y += dy
      const k = y * w + x, m = at.get(k)
      if (m) { ends(x + 0.5, y + 0.5); from = { x: x + 0.5, y: y + 0.5 }; [dx, dy] = m.lean ? [dy, dx] : [-dy, -dx]; continue }
      if (!area.blocked[k]) continue
      ends(x + 0.5 - dx * 0.5, y + 0.5 - dy * 0.5)
      const door = t.doors.find(o => !o.link.open && o.link.tiles.includes(k))
      if (door) doors.add(door.link)
      break
    }
  }
  return doors
}

function turn(d: Deep, sim: Sim, m: { site: Site | null; turned: number }) {
  const t = sunOf(d)
  if (sim.time - m.turned < 0.35) return
  m.turned = sim.time
  t.stale = true
  sim.happenAt('clack', m.site!)
  if (m !== t.great) { (m as Mirror).lean = (m as Mirror).lean ? 0 : 1; return }
  const n = (TURNS.findIndex(o => o[0] === t.great.dx && o[1] === t.great.dy) + 1) % TURNS.length;
  [t.great.dx, t.great.dy] = TURNS[n]
}

export const citadel: Kind = {
  name: 'citadel', land: White, title: 'the keep of the Marshal who raises the sun', rumor: 'There are mirrors on the floor. Turn them so that the light falls on a sun door, and it opens.',
  boss: lordly(White, 'Marshal Reveille, who gets the sun up every morning and has never risked finding out what happens if he doesn\u2019t.'),
  drawing: DRAWING,
  build(d, area, r) {
    const [cx, cy] = spot(d, 'court'), choir = named(d, 'choir')
    const t: Sun = {
      mirrors: [], doors: [], rays: [], stale: true, great: { site: null, x: cx, y: cy, dx: 1, dy: 0, turned: -9 },
      slit: { site: null, x: choir.x1 + 1.5, y: spot(d, 'choir', 0, -4)[1], dx: -1, dy: 0, turned: -9 },
    }
    d.trick = t
    t.great.site = put(area, 'Great Mirror', cx, cy, { piece: 'greatmirror', reach: 1.8, tall: 2.6, prompt: 'Turn the great mirror', act: sim => turn(d, sim, t.great) })
    for (const [room, all] of Object.entries(MIRRORS)) for (const [u, v, lean] of all) {
      const [x, y] = spot(d, room, u, v), m: Mirror = { site: put(area, 'Mirror', x, y, { piece: 'mirror', reach: 1.6, tall: 1.8, prompt: 'Turn the mirror' }), lean, turned: -9 }
      m.site.act = sim => turn(d, sim, m)
      t.mirrors.push(m)
    }
    DRAWING.ways.forEach(([a, b, shut]) => { if (shut === 'trick') t.doors.push({ link: wayOf(d, a, b), lit: 0 }) })
    for (const [room, all] of Object.entries(SAINTS)) for (const [u, v] of all) { const [x, y] = spot(d, room, u, v); d.stands.push({ what: 'saint', x, y, v: r() }); area.blocked[Math.floor(y) * area.w + Math.floor(x)] = 1 }
    for (const [room, all] of Object.entries(THINGS)) for (const [what, u, v] of all) { const [x, y] = spot(d, room, u, v); stand(d, area, named(d, room), what, Math.floor(x), Math.floor(y), r) }
    // Candles in the corners.
    const corner = (o: Room) => [[o.x0, o.y0], [o.x1, o.y0], [o.x0, o.y1], [o.x1, o.y1]] as const
    for (const o of d.rooms) for (const [i, j] of corner(o)) if (r() < 0.7) stand(d, area, o, night(o) ? 'snuffed' : 'candles', i, j, r)
    put(area, 'Standing Orders', named(d, 'gate').x0 + 1.5, named(d, 'gate').y0 + 0.5, { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines: ['\u201cORDERS OF THE DAY. 1. There will be one. 2. I shall see to it personally. Signed, Reveille.\u201d', '\u201cDoors open at sunrise. If a door is shut, it has not had its sunrise yet. Bring it some.\u201d'] })
    put(area, 'Night Orders', named(d, 'dusk').x0 + 1.5, named(d, 'dusk').y0 + 0.5, { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines: ['\u201cWHOEVER keeps bringing light down this passage: some of us work NIGHTS. Signed, V.\u201d'] })
    shine(d, area)
  },
  step(d, sim, dt) {
    const t = sunOf(d)
    if (t.stale) { t.stale = false; const on = shine(d, sim.area); for (const o of t.doors) if (!on.has(o.link)) o.lit = 0; else if (!o.lit) o.lit = 1e-6 }
    for (const o of t.doors) if (!o.link.open && o.lit && (o.lit += dt) > TAKES) { openLink(sim, o.link); sim.happenAt('peal', { x: o.link.x, y: o.link.y, region: White }); t.stale = true }
    // A gate or a bolt that opens lets light through as well.
    const open = d.links.reduce((n, l) => n + (l.open ? 1 : 0), 0)
    if (open !== seen.get(d)) { seen.set(d, open); t.stale = true }
  },
  struck(d, sim, touched) { const t = sunOf(d), here = roomAt(d, sim.player.x, sim.player.y); if (here) for (const m of [t.great, ...t.mirrors]) if (touched(m.site!.x, m.site!.y)) turn(d, sim, m) },
  save: d => { const t = sunOf(d); return { leans: t.mirrors.map(m => m.lean), great: [t.great.dx, t.great.dy], open: t.doors.map(o => o.link.open) } },
  load(d, area, saved) {
    const t = sunOf(d), s = saved as { leans: (0 | 1)[]; great: [number, number]; open: boolean[] }
    t.mirrors.forEach((m, i) => { m.lean = s.leans[i] ?? m.lean });
    [t.great.dx, t.great.dy] = s.great
    t.doors.forEach((o, i) => { if (s.open[i]) freeLink(area, o.link) })
    t.stale = true
  },
}
/** How many ways stood open when the light was last looked at. */
const seen = new WeakMap<Deep, number>()
