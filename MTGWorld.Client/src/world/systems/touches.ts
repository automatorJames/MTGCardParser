import { type Area, Black, Blue, Green, Ground, groundAt, Heath, type Prop, Red, tileAt, wetAt, White } from '../area.ts'
import { gloom, isNight } from '../day.ts'
import { hash2, rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { STEP, SURFACE } from '../sim/types.ts'
import type { System } from './system.ts'

// Small answers the land gives to whoever goes through it: butterflies out of the flowers, frogs off the bank, crows out of a
// field, a snail that draws in its horns. None of them is in the way of anything, and nothing comes of any of them.

export type Small = 'butterfly' | 'firefly' | 'frog' | 'crow' | 'snail' | 'leaf' | 'bee' | 'cricket' | 'tenant'
export interface Critter {
  id: number
  look: Small
  x: number
  y: number
  /** How high over the ground. */
  z: number
  vx: number
  vy: number
  vz: number
  /** Seconds it has been about, and has left. */
  age: number
  left: number
  /** sit: where it was found. go: on its way. in: a snail that has drawn itself in. */
  doing: 'sit' | 'go' | 'in'
  /** Anything about it that isn't like the others, from 0 to 1. */
  v: number
  region: number
}
export interface Touches extends System {
  all: Critter[]
  /** Lets one go at a spot, that way. */
  loose(sim: Sim, look: Small, x: number, y: number, way: number): void
  /** A swarm of bees, with a grievance. */
  swarm(sim: Sim, x: number, y: number): void
}
export const touchesOn = (sim: Sim): Touches => sim.system<Touches>('touches')

interface Place { look: Small; x: number; y: number; z: number; flock: number; left: number }
/** From how far on one is there, and how far off it is let go of; how long a place is empty after somebody has been frightened off it. */
const THERE = 17, GONE = 20, EMPTY = 150, MOST = 70

/** Where they sit: frogs along the water, crows in the fields, snails on the stones. */
function places(a: Area, reached: Uint8Array): Place[] {
  const all: Place[] = [], { w, h, level, ground, blocked, hurdle, region } = a
  for (let y = 3; y < h - 3; y++) for (let x = 3; x < w - 3; x++) {
    const k = y * w + x
    if (!level[k] || !reached[k] || blocked[k] || hurdle[k] || ground[k] === Ground.Road || ground[k] === Ground.Bridge) continue
    // Two in a dozen of the tiles on a bank, and none by the salt or the lava.
    if (region[k] !== Red && level[k] === 1 && hash2(x, y, 301) < 0.07 && [1, -1, w, -w].some(d => !level[k + d] && ground[k + d] !== Ground.Bridge)) all.push({ look: 'frog', x: x + 0.5, y: y + 0.5, z: 0, flock: 0, left: 0 })
    if ((region[k] === White || region[k] === Black || region[k] === Heath) && hash2(x, y, 302) < 0.0011) for (let i = 0; i < 5; i++) {
      const u = x + 0.5 + (hash2(x, i, 303) - 0.5) * 3.4, v = y + 0.5 + (hash2(y, i, 304) - 0.5) * 3, o = tileAt(a, u, v)
      if (level[o] === level[k] && !blocked[o] && !hurdle[o]) all.push({ look: 'crow', x: u, y: v, z: 0, flock: k, left: 0 })
    }
  }
  for (const p of a.props) if ((p.type === 'stone' || p.type === 'stump') && p.region !== Red && hash2(Math.floor(p.x), Math.floor(p.y), 305) < 0.16) all.push({ look: 'snail', x: p.x - 0.06, y: p.y + 0.12, z: p.type === 'stump' ? 0.36 : 0.34, flock: 0, left: 0 })
  return all
}

export function touches(): Touches {
  const r = rng(77), rested = new Map<number, number>()
  let id = 0, wait = 0, spots: Place[] = [], near: Place[] = [], flowers = new Map<number, Prop>(), changes = -1, stung = 0
  const at = new Map<Critter, Place>()
  const add = (sim: Sim, look: Small, x: number, y: number, as: Partial<Critter> = {}): Critter | null => {
    if (me.all.length >= MOST) return null
    const c: Critter = { id: id++, look, x, y, z: 0, vx: 0, vy: 0, vz: 0, age: 0, left: 8, doing: 'go', v: r(), region: sim.area.region[tileAt(sim.area, x, y)], ...as }
    me.all.push(c)
    return c
  }
  const away = (sim: Sim, c: Critter, fast: number, spread = 0.9) => { const way = Math.atan2(c.y - sim.player.y, c.x - sim.player.x) + (r() - 0.5) * spread; c.vx = Math.cos(way) * fast; c.vy = Math.sin(way) * fast; return way }
  /** Gone from its place, which is empty for a while. */
  const leave = (c: Critter) => { const p = at.get(c); if (p) { p.left = EMPTY; at.delete(c) }; c.doing = 'go' }

  const live = (sim: Sim, c: Critter, dt: number, dark: number): boolean => {
    const p = sim.player, dx = p.x - c.x, dy = p.y - c.y, d = Math.hypot(dx, dy), t = sim.time
    c.age += dt
    if (d > GONE + 4) { const o = at.get(c); if (o) at.delete(c); return false }
    switch (c.look) {
      case 'butterfly': {
        c.vx += (Math.sin(t * 3.1 + c.v * 40) * 2.6 - c.vx * 0.9) * dt; c.vy += (Math.cos(t * 2.7 + c.v * 60) * 2.2 - c.vy * 0.9) * dt
        c.vz = Math.sin(t * 5 + c.v * 20) * 0.5 + (c.age < 1.2 ? 1.1 - c.age * 0.6 : c.left < 3 ? 0.55 : (1 + c.v * 0.6 - c.z) * 0.8)
        break
      }
      case 'firefly': {
        // They go round whoever comes through, and close again behind.
        const push = d < 1.9 && d > 0.05 ? (1.9 - d) * (2 + Math.hypot(p.vx, p.vy) * 1.4) : 0
        c.vx += (Math.sin(t * 0.8 + c.v * 50) * 0.5 - (dx / (d || 1)) * push * 3 - c.vx * 1.6) * dt; c.vy += (Math.cos(t * 0.7 + c.v * 70) * 0.45 - (dy / (d || 1)) * push * 3 - c.vy * 1.6) * dt
        c.vz = (0.55 + c.v * 0.8 + Math.sin(t * 1.1 + c.v * 30) * 0.25 + push * 0.2 - c.z) * 1.4
        if (dark < 0.4 || d > 13) c.left = Math.min(c.left, 1)
        else c.left = Math.max(c.left, 1)
        break
      }
      case 'frog': {
        if (c.doing === 'sit') {
          c.left = 8
          if (d < 2.4 || (d < 5 && sim.sinceSwing < 0.1)) { leave(c); c.age = 0; const w = sim.area.w, k = tileAt(sim.area, c.x, c.y), to = [[1, 0], [-1, 0], [0, 1], [0, -1]].filter(([u, v]) => !sim.area.level[k + v * w + u]).sort((m, n) => (n[0] * -dx + n[1] * -dy) - (m[0] * -dx + m[1] * -dy))[0]; const way = to ? Math.atan2(to[1], to[0]) + (r() - 0.5) * 0.5 : Math.atan2(-dy, -dx); c.vx = Math.cos(way) * 2.1; c.vy = Math.sin(way) * 2.1; c.vz = 4; sim.happenAt('croak', c, c.v) }
          return true
        }
        hop(sim, c, dt, 2.2, 3.4)
        if (wetAt(sim.area, c.x, c.y) && c.z <= SURFACE + 0.02) { sim.happenAt('plip', c); return false }
        break
      }
      case 'cricket': hop(sim, c, dt, 2.6, 3.9); break
      case 'tenant': {
        const way = Math.atan2(c.vy, c.vx) + Math.sin(c.age * 9) * 3 * dt
        c.vx = Math.cos(way) * 4; c.vy = Math.sin(way) * 4
        c.z = Math.abs(Math.sin(c.age * 13)) * 0.16; c.vz = 0
        break
      }
      case 'crow': {
        if (c.doing === 'sit') {
          c.left = 8
          const lot = at.get(c)?.flock, flown = me.all.some(o => o.look === 'crow' && o.doing === 'go' && o.age > 0.12 + c.v * 0.5 && o.age < 2 && at.get(o) === undefined && Math.hypot(o.x - c.x, o.y - c.y) < 6)
          if (d < 3.6 || (d < 7 && sim.sinceSwing < 0.1) || (flown && lot !== undefined)) { leave(c); c.age = 0; c.left = 5; away(sim, c, 1.6); c.vz = 2.4; sim.happenAt('caw', c, c.v) }
          return true
        }
        const v = Math.min(6.2, 1.8 + c.age * 3.4), way = Math.atan2(c.vy, c.vx) + Math.sin(t * 1.3 + c.v * 9) * 0.5 * dt
        c.vx = Math.cos(way) * v; c.vy = Math.sin(way) * v
        c.vz = 2.3 - c.age * 0.25
        break
      }
      case 'snail': {
        c.left = 8
        if (d < 1.9 || sim.sinceSwing < 0.1 && d < 4) { if (c.doing === 'sit') { c.doing = 'in'; c.age = 0; sim.happenAt('drawn-in', c) } else c.age = Math.min(c.age, 0.6) }
        else if (c.doing === 'in' && c.age > 3.2) { c.doing = 'sit'; c.age = 0 }
        return true
      }
      case 'leaf': {
        // Up after the one who jumped, and down in its own time.
        if (c.age < 0.42) { c.vx += (p.vx * 0.8 - c.vx) * 4 * dt; c.vy += (p.vy * 0.8 - c.vy) * 4 * dt; c.vz = 2.6 - c.age * 4.5 }
        else { c.vx = Math.sin(t * 3.4 + c.v * 30) * 0.7; c.vy = Math.cos(t * 2.3 + c.v * 20) * 0.25; c.vz = -0.62; if (c.z <= 0.03) { c.vx = c.vy = c.vz = 0; c.left = Math.min(c.left, 0.8) } }
        break
      }
      case 'bee': {
        // A shade slower than a run, and they can't abide water.
        const home = sim.wading || c.age > 8 || d > 9 || p.mood === 'fallen'
        if (home) { c.left = Math.min(c.left, 1.2); c.vz = 1.8; c.vx += Math.sin(t * 5 + c.v * 50) * 6 * dt; break }
        c.left = 3
        const a = t * (5 + c.v * 3) + c.v * 40, tx = p.x + Math.cos(a) * 0.45, ty = p.y + Math.sin(a) * 0.35, far = Math.hypot(tx - c.x, ty - c.y) || 1, v = Math.min(4.05, far * 6)
        c.vx += (((tx - c.x) / far) * v + Math.sin(t * 11 + c.v * 80) * 1.1 - c.vx) * 7 * dt; c.vy += (((ty - c.y) / far) * v + Math.cos(t * 13 + c.v * 80) * 1.1 - c.vy) * 7 * dt
        c.vz = (0.95 + Math.sin(a * 1.7) * 0.35 + p.z - c.z) * 5
        if (d < 0.5 && c.age > 1 && t > stung) { stung = t + 2.4; sim.happenAt('sting', c, Math.floor(r() * 4)) }
        break
      }
    }
    c.x += c.vx * dt; c.y += c.vy * dt; c.z = Math.max(0, c.z + c.vz * dt)
    return (c.left -= dt) > 0
  }
  /** On in jumps, with a moment's thought between each. */
  const hop = (sim: Sim, c: Critter, dt: number, fast: number, high: number) => {
    if (c.z > 0 || c.vz > 0) {
      c.vz -= 15 * dt
      if (c.z <= 0 && c.vz <= 0) { c.vz = c.z = 0; c.age = -(0.18 + r() * 0.3) }
    } else {
      c.vz = 0
      if (c.age < 0) { c.x -= c.vx * dt; c.y -= c.vy * dt; return }
      away(sim, c, fast, 1.3); c.vz = high
    }
  }

  const me: Touches = {
    name: 'touches', all: [],
    begin(sim) { spots = places(sim.world, sim.reached) },
    entered() { me.all = []; at.clear(); near = [] },
    loose(sim, look, x, y, way) { const fast = look === 'tenant' ? 4 : 2.2; add(sim, look, x, y, { vx: Math.cos(way) * fast, vy: Math.sin(way) * fast, vz: look === 'tenant' ? 0 : 3.6, z: 0.02, left: look === 'tenant' ? 3.4 : look === 'cricket' ? 2.6 : 6 }) },
    swarm(sim, x, y) { stung = sim.time + 0.8; for (let i = 0; i < 9; i++) { const a = r() * 6.28; add(sim, 'bee', x, y, { z: 0.5, vx: Math.cos(a) * 3, vy: Math.sin(a) * 3, vz: 1.5, left: 9 }) } sim.happenAt('bees', { x, y, region: Green }) },
    happened(sim, h) {
      if (h.kind !== 'jump' || h.actor !== sim.player || sim.area !== sim.world || sim.wading) return
      const land = sim.area.region[tileAt(sim.area, h.x, h.y)]
      if (![White, Green, Heath, Blue].includes(land) || sim.area.ground[tileAt(sim.area, h.x, h.y)] !== Ground.Natural) return
      for (let i = 0; i < 4; i++) add(sim, 'leaf', h.x + (r() - 0.5) * 0.7, h.y + (r() - 0.5) * 0.4, { z: 0.05, vz: 2, vx: (r() - 0.5) * 2, left: 3.4 })
    },
    step(sim, dt) {
      const a = sim.area, p = sim.player
      if (a !== sim.world) return
      const dark = gloom(sim.hour)
      if ((wait -= dt) < 0) {
        wait = 0.35
        if (changes !== (a.changes?.length ?? 0) || !flowers.size) { changes = a.changes?.length ?? 0; flowers = new Map(a.props.filter(o => o.type === 'flowers').map(o => [tileAt(a, o.x, o.y), o])) }
        for (const s of spots) if (s.left > 0 && Math.hypot(s.x - p.x, s.y - p.y) > THERE) s.left -= 0.35
        const taken = new Set(at.values())
        near = spots.filter(s => s.left <= 0 && !taken.has(s) && Math.hypot(s.x - p.x, s.y - p.y) < THERE)
        for (const s of near) if ((s.look !== 'crow' || !isNight(sim.hour)) && !(s.z && !a.hurdle[tileAt(a, s.x, s.y)])) { const c = add(sim, s.look, s.x, s.y, { z: s.z, doing: 'sit', v: hash2(Math.floor(s.x * 9), Math.floor(s.y * 9), 306) }); if (c) at.set(c, s) }
        // Out of the flowers, as somebody goes by.
        if (dark < 0.3 && Math.hypot(p.vx, p.vy) > 1) for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) {
          const k = tileAt(a, p.x + u, p.y + v), f = flowers.get(k)
          if (!f || sim.time < (rested.get(k) ?? 0) || Math.hypot(f.x - p.x, f.y - p.y) > 1.3) continue
          rested.set(k, sim.time + 60)
          if (hash2(k, 7, 307) < 0.45) for (let i = 0; i < 1 + Math.floor(r() * 3); i++) add(sim, 'butterfly', f.x, f.y, { z: 0.3, vx: (f.x - p.x) * 1.5 + (r() - 0.5), vy: (f.y - p.y) * 1.5 + (r() - 0.5), left: 7 + r() * 4 })
        }
        // And over the grass by night.
        const land = a.region[tileAt(a, p.x, p.y)]
        if (dark > 0.6 && [White, Green, Heath, Black].includes(land) && me.all.filter(c => c.look === 'firefly').length < 13) { const w = r() * 6.28, far = 3 + r() * 7, x = p.x + Math.cos(w) * far, y = p.y + Math.sin(w) * far; if (!wetAt(a, x, y)) add(sim, 'firefly', x, y, { z: 0.2 + r(), left: 1 }) }
      }
      me.all = me.all.filter(c => live(sim, c, dt, dark))
    },
  }
  return me
}
/** How high over nothing at all the ground is that one is over: what is drawn stands on it. */
export const landAt = (a: Area, x: number, y: number): number => Math.max(wetAt(a, x, y) ? SURFACE : 0, groundAt(a, x, y) * STEP)
