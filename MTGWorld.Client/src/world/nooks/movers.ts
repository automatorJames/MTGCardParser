import { type Site, SOLID, tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import { turnTo } from '../sim/types.ts'
import { siteOf } from './lay.ts'

// Those who live in the nooks and move about there.

/** A gardener of stone, who only moves while nobody looks. */
export interface Statue { x: number; y: number; hx: number; hy: number; faces: number; /** How far it has come from where it belongs, for the pose it stands in: 0 as it was made, 1 on tiptoe, 2 reaching out. */ pose: 0 | 1 | 2 }

const HOMES = [[-2.7, -1.9], [2.7, -1.9], [-2.7, 1.3], [2.7, 1.3]] as const
/** How fast they come, how near, and within how much of the way one faces they are seen. */
const PACE = 1.15, CLOSE = 1.12, SEEN = 1.2

export const statues = (at: Site | undefined): Statue[] => (at ? HOMES.map(([u, v]) => ({ x: at.x + u, y: at.y + v, hx: at.x + u, hy: at.y + v, faces: Math.PI / 2, pose: 0 as const })) : [])

/** They come up behind whoever is in their garden. moved is whether any did just now, and caught whether all of them had got there when they were looked at. */
export function tiptoe(sim: Sim, at: Site, all: Statue[], dt: number): { moved: boolean; caught: boolean } {
  const p = sim.player, inIt = Math.abs(p.x - at.x) < 4 && p.y - at.y > -3.2 && p.y - at.y < 3.4, seen = (s: { x: number; y: number }) => Math.abs(turnTo(p.facing, Math.atan2(s.y - p.y, s.x - p.x))) < SEEN
  let moved = false, came = 0, looked = false
  for (const [i, s] of all.entries()) {
    const d = Math.hypot(s.x - p.x, s.y - p.y)
    // They are stone, and one doesn't walk through them.
    if (d < 0.5 && d > 0.01) { p.x = s.x + ((p.x - s.x) / d) * 0.5; p.y = s.y + ((p.y - s.y) / d) * 0.5 }
    if (d < CLOSE + 0.45 && s.pose) came++
    const watched = seen(s)
    if (watched) { if (s.pose) looked = true; continue }
    // One side of the back to each. Back home again once there is nobody in the garden.
    const behind = p.facing + Math.PI + (i - 1.5) * 0.62, to = inIt ? { x: p.x + Math.cos(behind) * CLOSE, y: p.y + Math.sin(behind) * CLOSE } : { x: s.hx, y: s.hy }
    const x = Math.max(at.x - 3.3, Math.min(at.x + 3.3, to.x)), y = Math.max(at.y - 2.7, Math.min(at.y + 3.2, to.y)), far = Math.hypot(x - s.x, y - s.y)
    if (far < 0.04) { if (!inIt) { s.pose = 0; s.faces = Math.PI / 2 } continue }
    const go = Math.min(far, PACE * dt), nx = s.x + ((x - s.x) / far) * go, ny = s.y + ((y - s.y) / far) * go
    if (inIt && d < CLOSE - 0.05 && Math.hypot(nx - p.x, ny - p.y) < d) continue
    if (sim.area.blocked[tileAt(sim.area, nx, ny)] !== SOLID) { s.x = nx; s.y = ny }
    s.faces = inIt ? Math.atan2(p.y - s.y, p.x - s.x) : Math.atan2(y - s.y, x - s.x)
    s.pose = inIt && d < 2.2 ? 2 : 1
    moved = true
  }
  return { moved, caught: all.length > 0 && came === all.length && looked && inIt }
}

/** A hermit crab, in whatever it has found to live in. */
export interface Crab { x: number; y: number; to: number; /** 1 is all the way in. */ hid: number; shy: number; waits: number; way: 1 | -1; walks: boolean }
const SAND = [[-3.6, -2.9], [0.9, 2.2], [2.3, 3.7]] as const, ROWS = [-0.45, 0.15, -0.7]
export const home = (at: Site | undefined): Crab[] => (at ? SAND.map(([from], i) => ({ x: at.x + from + 0.3, y: at.y + ROWS[i], to: at.x + from + 0.4, hid: 0, shy: 0, waits: i, way: 1 as const, walks: false })) : [])

/** They go sideways about the beach, and into their houses when anybody comes stamping up; whoever stands still is soon forgotten. */
export function crawl(sim: Sim, all: Crab[], dt: number, rung: number) {
  const p = sim.player, fast = Math.hypot(p.vx, p.vy) > 0.6
  for (const [i, c] of all.entries()) {
    const d = Math.hypot(c.x - p.x, c.y - p.y)
    if (d < 2 && fast && rung > 4) { if (c.shy <= 0) sim.happenAt('crabclack', { x: c.x, y: c.y, region: sim.regionHere }); c.shy = 1.6 + i * 0.35 }
    c.shy -= dt
    c.hid = Math.max(0, Math.min(1, c.hid + (c.shy > 0 ? 7 : -1.8) * dt))
    // At the bell they all come out and stand up straight.
    if (rung < 4) { c.shy = 0; c.walks = false; continue }
    c.walks = false
    if (c.hid > 0.1 || (c.waits -= dt) > 0) continue
    const off = c.to - c.x
    if (Math.abs(off) < 0.05) { const [from, to] = SAND[i], home = siteOf(sim.world, 'crabs')?.x ?? c.x; c.to = home + from + sim.random() * (to - from); c.waits = 0.5 + sim.random() * 2.5; continue }
    c.way = off > 0 ? 1 : -1
    c.x += c.way * Math.min(Math.abs(off), 0.55 * dt)
    c.walks = true
  }
}
