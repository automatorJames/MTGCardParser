import { type Area, Black, Blue, Green, Ground, groundAt, Heath, Red, tileAt } from '../area.ts'
import { gloom } from '../day.ts'
import { type PasserKey, PASSERS } from '../marvels/passing.ts'
import { findPath, type Point } from '../path.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { STEP, SURFACE } from '../sim/types.ts'
import { tiesOf } from '../talk/who.ts'
import { chartOf } from './chart.ts'
import type { System } from './system.ts'

/** The one who is passing by. What at means, and doing, is each one's own (PASS below). */
export interface Passer {
  key: PasserKey
  x: number
  y: number
  /** How high over the ground or the water; for what flies, over the lowest land there is. */
  z: number
  vx: number
  vy: number
  /** Seconds it has been about, and seconds it has been at what it does now. */
  age: number
  since: number
  doing: string
  /** Where it is going, or what it goes by. */
  to: Point
  way: Point[]
  /** For how long the player has had it before them. */
  watched: number
  v: number
  /** For the caravan: when each of them drew in last, or -9. */
  each: number[]
}
export interface Feather { x: number; y: number; z: number; color: number; age: number }
export interface Seen { day: number; times: number; x: number; y: number }
export interface Passers extends System {
  now: Passer | null
  feather: Feather | null
  /** What the book has: each that was seen, when first and where last, and how many feathers there are of each color. */
  seen: Partial<Record<PasserKey, Seen>>
  feathers: number[]
  /** The last that was new, and a letter that has been picked up, for the page to show. */
  fresh: { n: number; key: PasserKey } | null
  letter: { n: number; text: string } | null
  /** Sends one by there and then, if there is room for it. For looking at. */
  send(sim: Sim, key: PasserKey): boolean
  /** The day each was last seen. */
  last: Partial<Record<PasserKey, number>>
}
export const passersOn = (sim: Sim): Passers => sim.system<Passers>('passers')

/** How many minutes of walking where and when it might be it takes on the whole until one is there. */
const EVERY: Record<PasserKey, number> = { bird: 80, stag: 38, dragon: 45, snails: 34, plane: 42, whale: 26, wisp: 32, balloon: 60 }
/** Nobody comes in the first minutes of a game, nor soon after another, in seconds of playing. */
const FIRST = 420, REST = 420
const SOUTH = 13, NORTH = 17

/** The same way, with a point to every step of it. */
const paced = (way: Point[]): Point[] => way.flatMap((q, i) => { const o = way[i - 1]; if (!o) return [q]; const n = Math.max(1, Math.round(Math.hypot(q.x - o.x, q.y - o.y))); return Array.from({ length: n }, (_, k) => ({ x: o.x + ((q.x - o.x) * (k + 1)) / n, y: o.y + ((q.y - o.y) * (k + 1)) / n })) })

export function passers(): Passers {
  let r = rng(1), wait = 5, rest = FIRST, played = 0, n = 0, still = 0
  const chased = (sim: Sim) => sim.mobs.some(m => m.mood === 'chase')
  const land = (sim: Sim) => sim.world.region[tileAt(sim.world, sim.player.x, sim.player.y)]
  const high = (a: Area, x: number, y: number) => groundAt(a, x, y) * STEP
  const free = (a: Area, x: number, y: number) => { const k = tileAt(a, x, y); return !a.blocked[k] && !a.hurdle[k] && !!a.level[k] }
  const make = (key: PasserKey, x: number, y: number, z: number, as: Partial<Passer> = {}): Passer => ({ key, x, y, z, vx: 0, vy: 0, age: 0, since: 0, doing: '', to: { x, y }, way: [], watched: 0, v: r(), each: [], ...as })
  /** A straight way over open level ground, past the player at such a distance to the north of them. */
  const lane = (sim: Sim, long: number, near: number, far: number): [Point, Point] | null => {
    const a = sim.world, p = sim.player
    for (let tries = 0; tries < 160; tries++) {
      const y = Math.floor(p.y - near - r() * (far - near)) + 0.5, x = p.x + (r() - 0.5) * 6 - long / 2, tilt = (r() - 0.5) * 2, high0 = groundAt(a, x, y)
      let ok = y > 3
      for (let i = 0; ok && i <= long * 2; i++) { const u = x + i / 2, v = y + (tilt * i) / long / 2; ok = free(a, u, v) && groundAt(a, u, v) === high0 }
      if (ok) return r() < 0.5 ? [{ x, y }, { x: x + long, y: y + tilt }] : [{ x: x + long, y: y + tilt }, { x, y }]
    }
    return null
  }
  /** Whether nothing tall stands before a tile, so many tiles deep. */
  const seen = (a: Area, k: number, deep: number) => { for (let v = 0; v <= deep; v++) for (let u = -1; u <= 1; u++) if (a.blocked[k + v * a.w + u] && a.level[k + v * a.w + u]) return false; return true }
  /** Open ground of the land about, so far off. */
  const spot = (sim: Sim, least: number, most: number, so: (k: number, x: number, y: number) => boolean = () => true): Point | null => {
    const a = sim.world, p = sim.player
    for (let tries = 0; tries < 400; tries++) {
      const w = r() * 6.283, d = least + r() * (most - least), x = Math.floor(p.x + Math.cos(w) * d) + 0.5, y = Math.floor(p.y + Math.sin(w) * d) + 0.5, k = tileAt(a, x, y)
      if (x > 4 && y > 4 && x < a.w - 4 && y < a.h - 4 && so(k, x, y)) return { x, y }
    }
    return null
  }

  interface Pass { when(sim: Sim): boolean; come(sim: Sim): Passer | null; go(sim: Sim, o: Passer, dt: number, d: number): boolean }
  const day = (sim: Sim) => sim.hour > 6.8 && sim.hour < 18.8
  const PASS: Record<PasserKey, Pass> = {
    /** Up from the south, so that its shadow is there before it is; over the player's head; and down somewhere ahead, where it can be come to. */
    bird: {
      when: day,
      come(sim) {
        const p = sim.player, a = sim.world, to = spot(sim, 12, NORTH, (k, x, y) => y < p.y - 9 && free(a, x, y) && !!sim.reached[k] && seen(a, k, 2) && a.ground[k] !== Ground.Road && a.sites.every(s => Math.hypot(s.x - x, s.y - y) > 5))
        if (!to) return null
        const x = p.x + (p.x - to.x) * 0.7 + (r() - 0.5) * 3
        return make('bird', x, p.y + SOUTH, 5.2, { doing: 'fly', to, vy: -5 })
      },
      go(sim, o, dt, d) {
        const a = sim.world, p = sim.player
        if (o.doing === 'fly') {
          const u = o.to.x - o.x, v = o.to.y - o.y, far = Math.hypot(u, v), fast = Math.min(5.2, 1.3 + far * 0.9)
          // It comes down in a long curve, and never by the straightest way.
          const way = Math.atan2(v, u) + Math.sin(o.age * 0.9 + o.v * 6) * Math.min(0.5, far * 0.03)
          o.vx += (Math.cos(way) * fast - o.vx) * 2.4 * dt; o.vy += (Math.sin(way) * fast - o.vy) * 2.4 * dt
          const ground = high(a, o.to.x, o.to.y), want = ground + Math.min(5.2, far * 0.42)
          o.z += (want - o.z) * Math.min(1, 2.6 * dt)
          if (far < 7 && !me.feather && !o.each.length) { o.each = [1]; me.feather = { x: o.x, y: o.y, z: o.z - 0.2, color: next(), age: 0 } }
          if (o.since > 1.1) { o.since = 0; if (o.each[1] === undefined || o.each[1] < 5) { sim.happenAt('trill', { x: o.x, y: o.y, region: p.region }, o.each[1] ?? 0); o.each[1] = (o.each[1] ?? 0) + 1; o.each[0] ??= 0; if (o.each[0] === 0 && me.feather === null && far > 7) o.each = [] } }
          if (far < 0.12) { o.x = o.to.x; o.y = o.to.y; o.z = ground; o.vx = o.vy = 0; o.doing = 'sit'; o.since = 0; still = 0 }
          return true
        }
        if (o.doing === 'sit' || o.doing === 'fan') {
          const quick = Math.hypot(p.vx, p.vy) > 0.4
          still = quick ? 0 : still + dt
          if (d < 1.9 && quick || d < 1.1 || (d < 7 && sim.sinceSwing < 0.1) || chased(sim) || (o.doing === 'sit' && o.since > (d < 9 ? 34 : 12)) || (o.doing === 'fan' && o.since > 8.5)) {
            o.doing = 'off'; o.since = 0
            const way = d < 9 ? Math.atan2(o.y - p.y, o.x - p.x) : -Math.PI / 2
            o.vx = Math.cos(way) * 1.5; o.vy = Math.sin(way) * 1.5 - 1
            sim.happenAt('wingbeat', { x: o.x, y: o.y, region: p.region })
          } else if (o.doing === 'sit' && still > 2.2 && d < 7.5) { o.doing = 'fan'; o.since = 0; sim.happenAt('five-notes', { x: o.x, y: o.y, region: p.region }) }
          return true
        }
        o.vx *= 1 + 0.9 * dt; o.vy *= 1 + 0.9 * dt
        const v = Math.hypot(o.vx, o.vy)
        if (v > 6) { o.vx *= 6 / v; o.vy *= 6 / v }
        o.z += (1.4 + o.since) * dt
        return d < 22
      },
    },
    /** Between the trees by night, at a walk; it looks up at whoever stands still, and is gone from whoever doesn't. */
    stag: {
      when: sim => (sim.hour > 20.4 || sim.hour < 4.6) && [Green, Heath].includes(land(sim)),
      come(sim) { const way = lane(sim, 17, 3.2, 6.5); return way && make('stag', way[0].x, way[0].y, 0, { doing: 'walk', to: way[1] }) },
      go(sim, o, dt, d) {
        const p = sim.player, quick = Math.hypot(p.vx, p.vy) > 0.4
        if (o.doing !== 'bolt' && ((d < 2.4 && quick) || d < 1.6 || (d < 8 && sim.sinceSwing < 0.1))) { o.doing = 'bolt'; o.since = 0; sim.happenAt('hooves', { x: o.x, y: o.y, region: Green }) }
        const fast = o.doing === 'bolt' ? 6.4 : o.doing === 'look' ? 0 : 1.15, u = o.to.x - o.x, v = o.to.y - o.y, far = Math.hypot(u, v) || 1
        if (o.doing === 'walk' && !quick && d < 6 && o.since > 2.5) { o.doing = 'look'; o.since = 0; sim.happenAt('candle', { x: o.x, y: o.y, region: Green }) }
        else if (o.doing === 'look' && (o.since > 4.5 || (quick && o.since > 1))) { o.doing = 'walk'; o.since = -6 }
        o.vx += ((u / far) * fast - o.vx) * 5 * dt; o.vy += ((v / far) * fast - o.vy) * 5 * dt
        o.x += o.vx * dt; o.y += o.vy * dt
        return far > 0.3 && !(o.doing === 'bolt' && o.since > 2.2)
      },
    },
    /** On its hoard. It has to be come upon. */
    dragon: {
      when: sim => land(sim) === Red,
      come(sim) { const a = sim.world, at = spot(sim, 15, 19, (k, x, y) => free(a, x, y) && !!sim.reached[k] && a.ground[k] === Ground.Natural && a.region[k] === Red && seen(a, k, 3)); return at && make('dragon', at.x, at.y, high(a, at.x, at.y), { doing: 'sleep' }) },
      go(sim, o, dt, d) {
        const p = sim.player, fast = Math.hypot(p.vx, p.vy)
        if (o.doing === 'sleep') {
          if (o.since > 3.4) { o.since = 0; if (d < 9) sim.happenAt('small-snore', { x: o.x, y: o.y, region: Red }) }
          if ((d < 2.6 && (p.z > 0.05 || sim.sinceSwing < 0.1)) || d < 0.95 || (d < 1.7 && fast > 3)) { o.doing = 'wake'; o.since = 0; sim.happenAt('mine', { x: o.x, y: o.y, region: Red }) }
          return d < 34
        }
        // It looks at whoever it is, takes everything it has, and goes to live elsewhere.
        if (o.doing === 'wake') { if (o.since > 1.5) { o.doing = 'off'; o.since = 0; const way = Math.atan2(o.y - p.y, o.x - p.x); o.vx = Math.cos(way) * 2.6; o.vy = Math.sin(way) * 2 - 0.8 } return true }
        o.x += o.vx * dt; o.y += o.vy * dt; o.z += 1.5 * dt
        return d < 20
      },
    },
    /** Across the way in the morning, all six, and they draw in as they are come to, one after another. */
    snails: {
      when: sim => sim.hour > 6 && sim.hour < 11 && land(sim) !== Red,
      come(sim) { const way = lane(sim, 9, 3, 6); return way && make('snails', way[0].x + (way[1].x - way[0].x) * 0.3, way[0].y + (way[1].y - way[0].y) * 0.3, 0, { doing: 'go', to: way[1], each: Array(6).fill(-9) }) },
      go(sim, o, dt, d) {
        const p = sim.player, u = o.to.x - o.x, v = o.to.y - o.y, far = Math.hypot(u, v) || 1
        let held = false
        for (let i = 0; i < 6; i++) {
          const x = o.x - (u / far) * i * 0.62, y = o.y - (v / far) * i * 0.62, near = Math.hypot(x - p.x, y - p.y)
          if (near < 1.5 && o.age - o.each[i] > 2.4) { o.each[i] = o.age; sim.happenAt('drawn-in', { x, y, region: p.region }, i) }
          else if (near < 1.5) o.each[i] = Math.max(o.each[i], o.age - 0.7)
          held ||= o.age - o.each[i] < 2.4
        }
        // None of them goes on without the others.
        if (!held && far > 0.2) { o.vx = (u / far) * 0.24; o.vy = (v / far) * 0.24; o.x += o.vx * dt; o.y += o.vy * dt } else o.vx = o.vy = 0
        return d < 30
      },
    },
    /** With the wind from the west, round once for the look of it, and down in the player's way. */
    plane: {
      when: day,
      come(sim) { const a = sim.world, p = sim.player, to = spot(sim, 2.5, 5, (k, x, y) => free(a, x, y) && !!sim.reached[k] && y < p.y + 1); return to && make('plane', p.x - 15, p.y - 3 + r() * 3, 4.6, { doing: 'fly', to, vx: 4 }) },
      go(sim, o, dt, d) {
        const a = sim.world
        if (o.doing === 'fly') {
          const u = o.to.x - o.x, v = o.to.y - o.y, far = Math.hypot(u, v), ground = high(a, o.to.x, o.to.y)
          o.vx += ((u / (far || 1)) * Math.min(4, 0.9 + far) - o.vx) * 1.8 * dt; o.vy += ((v / (far || 1)) * Math.min(4, 0.9 + far) + Math.sin(o.age * 2.2) * 0.9 - o.vy) * 1.8 * dt
          o.x += o.vx * dt; o.y += o.vy * dt
          const loop = far < 8 && far > 3 ? Math.sin(((8 - far) / 5) * Math.PI) * 0.9 : 0
          o.z += (ground + 0.12 + Math.min(4.4, far * 0.4) + loop - o.z) * Math.min(1, 4 * dt)
          if (far < 0.25) { o.doing = 'lie'; o.since = 0; o.vx = o.vy = 0; o.z = ground; sim.happenAt('paper', { x: o.x, y: o.y, region: sim.player.region }) }
          return o.age < 30
        }
        if (d < 0.6 && sim.player.z < 0.4) { me.letter = { n: n++, text: letterFrom(sim) }; sim.happenAt('unfold', { x: o.x, y: o.y, region: sim.player.region }); return false }
        return o.since < 90 && d < 30
      },
    },
    /** Far out. It comes up, blows, looks at the coast for a while, and shows its tail. */
    whale: {
      when: sim => land(sim) === Blue && (sim.hour > 5 && sim.hour < 20.5),
      come(sim) {
        const a = sim.world, p = sim.player, wet = (x: number, y: number) => { const k = tileAt(a, x, y); return !a.level[k] && a.ground[k] !== Ground.Bridge }
        const at = spot(sim, 4, 8.5, (_, x, y) => { if (y > p.y + 1.5 || y < p.y - 6 || Math.abs(x + 1 - p.x) > 5) return false; for (let v = -2; v <= 2; v++) for (let u = -3; u <= 5; u++) if (!wet(x + u, y + v)) return false; return true })
        return at && make('whale', at.x, at.y, SURFACE, { doing: 'up' })
      },
      go(sim, o, dt) {
        const next = (to: string, after: number, noise?: string) => { if (o.since > after) { o.doing = to; o.since = 0; if (noise) sim.happenAt(noise, { x: o.x, y: o.y, region: Blue }) } }
        o.vx = o.doing === 'tail' ? 0.1 : 0.28
        o.x += o.vx * dt
        if (o.doing === 'up') next('blow', 1.6, 'blows')
        else if (o.doing === 'blow') next('lie', 2.4)
        else if (o.doing === 'lie') { if (o.age > 11) next('tail', 1, 'fluke'); else next('blow', 3.6, 'blows') }
        else return o.since < 3.4
        return true
      },
    },
    /** Over the bog by night: ahead of the player, never far, to something they haven't seen yet. */
    wisp: {
      when: sim => (sim.hour > 20.6 || sim.hour < 4.4) && [Black, Green].includes(land(sim)),
      come(sim) {
        const p = sim.player, a = sim.world, cell = a.cell?.[tileAt(a, p.x, p.y)], chart = chartOf(sim)
        const goal = a.sites.filter(s => ['shrine', 'dungeon', 'landmark', 'toy'].includes(s.kind) && !chart.has(s.x, s.y) && Math.hypot(s.x - p.x, s.y - p.y) < 75 && (!a.cell || a.cell[tileAt(a, s.x, s.y + 2)] === cell)).sort((s, t) => Math.hypot(s.x - p.x, s.y - p.y) - Math.hypot(t.x - p.x, t.y - p.y))[0]
        const way = goal && paced([{ x: p.x, y: p.y }, ...findPath(a, p.x, p.y, goal.x, goal.y + 2)])
        return way && way.length > 10 ? make('wisp', way[5].x, way[5].y, high(a, way[5].x, way[5].y) + 0.2, { doing: 'wait', way, to: goal, each: [5] }) : null
      },
      go(sim, o, dt, d) {
        const a = sim.world, i = o.each[0], at = o.way[i]
        if (o.doing === 'out') { o.z += 1.6 * dt; return o.since < 1.4 }
        if (d < 4.6 && i < o.way.length - 1) { o.each[0] = i + 1; if (i % 7 === 0) sim.happenAt('beckon', { x: o.x, y: o.y, region: sim.player.region }, (i / 7) % 5) }
        else if (d < 3.4 && i >= o.way.length - 1) { o.doing = 'out'; o.since = 0; sim.happenAt('here', { x: o.x, y: o.y, region: sim.player.region }) }
        const u = at.x + Math.sin(o.age * 1.3) * 0.35 - o.x, v = at.y + Math.cos(o.age * 1.7) * 0.25 - o.y
        o.vx += (u * 2.6 - o.vx) * 4 * dt; o.vy += (v * 2.6 - o.vy) * 4 * dt
        o.x += o.vx * dt; o.y += o.vy * dt
        o.z += (Math.max(SURFACE, high(a, o.x, o.y)) - o.z) * Math.min(1, 6 * dt)
        return d < 19 && gloom(sim.hour) > 0.3
      },
    },
    /** With the wind, high up, and somebody in it who waves to anybody. */
    balloon: {
      when: day,
      come(sim) { const p = sim.player; return make('balloon', p.x - 15, p.y - 1 - r() * 2.5, 4.4, { doing: 'by', vx: 0.95, vy: 0.04 }) },
      go(sim, o, dt, d) {
        o.x += o.vx * dt; o.y += o.vy * dt
        o.z = 4.4 + Math.sin(o.age * 0.5) * 0.16
        if (o.doing === 'by' && d < 9 && o.watched > 0.6) { o.doing = 'wave'; o.since = 0; sim.happenAt('hallo', { x: o.x, y: o.y, region: sim.player.region }) }
        // Whoever jumps for them is waved at with both arms.
        if (o.doing !== 'by' && sim.player.z > 0.4 && o.doing !== 'both') { o.doing = 'both'; o.since = 0; sim.happenAt('hallo', { x: o.x, y: o.y, region: sim.player.region }, 1) }
        if (o.doing === 'both' && o.since > 3) o.doing = 'wave'
        return d < 22
      },
    },
  }
  /** The first color there is no feather of yet, and then the one there are fewest of. */
  const next = () => me.feathers.indexOf(Math.min(...me.feathers))

  const me: Passers = {
    name: 'passers', now: null, feather: null, seen: {}, feathers: [0, 0, 0, 0, 0], fresh: null, letter: null,
    begin(sim) { r = rng(sim.world.seed * 31 + Math.floor(sim.time)) },
    entered() { me.now = null; me.feather = null },
    send(sim, key) { const o = PASS[key].come(sim); if (o) { me.now = o; me.feather = null } return !!o },
    step(sim, dt) {
      if (sim.area !== sim.world) return
      const p = sim.player, f = me.feather
      played += dt; rest -= dt
      if (f) {
        const down = high(sim.world, f.x, f.y) + 0.05
        f.age += dt
        if (f.z > down) { f.z = Math.max(down, f.z - 0.75 * dt); f.x += Math.sin(f.age * 2.1) * 0.55 * dt }
        const d = Math.hypot(f.x - p.x, f.y - p.y)
        if (d < 0.6 && f.z - down < 1.1) { me.feathers[f.color]++; me.feather = null; sim.happenAt('feather-found', { x: f.x, y: f.y, region: p.region }, f.color); sim.wants.push({ kind: 'ask', ask: 'feather', with: { color: f.color, all: me.feathers.reduce((a, b) => a + b, 0) } }) }
        else if (f.age > 150 || d > 40) me.feather = null
      }
      const o = me.now
      if (o) {
        o.age += dt; o.since += dt
        const was = { x: o.x, y: o.y }, d = Math.hypot(o.x - p.x, o.y - p.y), stays = PASS[o.key].go(sim, o, dt, d)
        if (o.key === 'bird' && o.doing !== 'sit' && o.doing !== 'fan') { if (o.x === was.x) o.x += o.vx * dt; if (o.y === was.y) o.y += o.vy * dt }
        // It has been seen when it has been there to be looked at for a moment, and not at the very edge.
        const upon = (o.y - p.y) - (o.z - p.z) * 1.2
        if (Math.abs(o.x - p.x) < 8 && upon > -6.5 && upon < 4.5) o.watched += dt
        if (o.watched > 1.2 && o.watched - dt <= 1.2) {
          const had = me.seen[o.key]
          me.seen[o.key] = { day: had?.day ?? sim.day, times: (had?.times ?? 0) + 1, x: o.x, y: o.y }
          me.last[o.key] = sim.day
          if (!had) { me.fresh = { n: n++, key: o.key }; sim.happenAt('first-seen', { x: p.x, y: p.y, region: p.region }) }
        } else if (o.watched > 1.2) { me.seen[o.key]!.x = o.x; me.seen[o.key]!.y = o.y }
        if (!stays) { me.now = null; rest = REST }
        return
      }
      if ((wait -= dt) > 0) return
      wait = 4
      if (rest > 0 || played < 60 || chased(sim) || sim.scene || sim.wading || p.mood === 'fallen' || Math.hypot(p.vx, p.vy) < 0.5 || sim.world.sites.some(s => (s.kind === 'castle' || s.kind === 'town') && Math.hypot(s.x - p.x, s.y - p.y) < 7)) return
      for (const key of PASSERS) {
        // Whoever has been met comes less often than those who haven't, but for the bird.
        const every = EVERY[key] * 60 * (me.seen[key] && key !== 'bird' ? 2 : 1)
        if (PASS[key].when(sim) && r() < wait / every && me.send(sim, key)) return
      }
    },
    last: {},
    save: () => ({ seen: me.seen, last: me.last, feathers: me.feathers, rest: Math.max(0, Math.round(rest)) }),
    load(_, saved) { const s = saved as { seen?: Passers['seen']; last?: Passers['last']; feathers?: number[]; rest?: number }; me.seen = s.seen ?? {}; me.last = s.last ?? {}; me.feathers = s.feathers ?? [0, 0, 0, 0, 0]; rest = Math.max(120, s.rest ?? 0) },
  }
  /** A line out of a letter from one end of a tie to the other: people who are there, and what is really between them. */
  const letterFrom = (sim: Sim): string => {
    const all = tiesOf(sim.world), tie = all[Math.floor(r() * all.length)]
    if (!tie) return '…and do shut the gate behind you.'
    const [a, b] = r() < 0.5 || ['grand', 'debt', 'apprentice', 'letter'].includes(tie.kind) ? [tie.a, tie.b] : [tie.b, tie.a], from = `${a.first}, ${a.town.name}`
    const said: Record<typeof tie.kind, string> = {
      kin: `…as to ${tie.about}, I still say I was right. Come to dinner anyway.`,
      grand: `…my knees say no more ${tie.about}. I say once more, when you come.`,
      game: `…so that is ${tie.about}, and it is your move. It has been your move since spring.`,
      recipe: `…you left something out of the ${tie.about}. I know you did. What is it?`,
      partners: `…${tie.about}! What were we thinking? I found the old plans. They have your sandwich on them.`,
      debt: `…about ${tie.about}. There is no hurry. But I did want you to know that I know.`,
      apprentice: `…your bench by the window is still free. And about ${tie.about}, that is forgiven.`,
      letter: `…you never answered me about ${tie.about}. So I am trying it by air.`,
    }
    return `“Dear ${b.first} of ${b.town.name}, ${said[tie.kind]}” ${from}`
  }
  return me
}
