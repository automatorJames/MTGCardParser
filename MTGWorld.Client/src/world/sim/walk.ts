import { tileAt, WATER } from '../area.ts'
import { placeOf } from '../places/index.ts'
import { findPath } from '../path.ts'
import { AGAIN, GRAVITY, type Interest, isActor, LEAP, OOF, ROW, type Steer, WALK } from './types.ts'
import { climbOut, drive, floor, footing, free, grounded, hurdleAhead, ledgeAhead, open, place, shut } from './body.ts'
import { TOO_BIG } from '../props.ts'
import { comeDown, crossing, takeOff } from './flight.ts'
import { round, unstall } from './round.ts'
import type { Sim } from '../sim.ts'

// The player on foot: walking, jumping and coming to grief.

/** How fast a jump over something carries, beside a walk: a little further than it might, so that what looks as if it can be cleared is. */
const HOP = 1.18

/** Sends the player walking to a point; to a place's entrance, and in, if the point is on that place. */
export function walkTo(sim: Sim, x: number, y: number) {
  const site = sim.area.sites.find(s => Math.hypot(s.x - x, s.y - y) < (placeOf(s).click ?? 1.3))
  send(sim, site?.ex ?? x, site?.ey ?? y, site ?? null)
}

/** Sends the player to someone or something, to do there whatever is to be done. One of the townsfolk stands still for it. */
export function visit(sim: Sim, to: Interest) {
  if (isActor(to)) {
    if (to.lines.length || to.soul) to.waits = 15
    send(sim, to.x, to.y, to)
  } else send(sim, to.ex, to.ey, to)
}

export function send(sim: Sim, x: number, y: number, errand: Interest | null) {
  if (sim.encounter) return
  // Guards can't be walked through, so the way leads round them, but for the one it leads to.
  const { blocked } = sim.area
  const posts = sim.actors.filter(a => a.traits?.behavior === 'guard' && a !== errand).map(a => tileAt(sim.area, a.x, a.y)).filter(k => !blocked[k])
  for (const k of posts) blocked[k] = 1
  release(sim, errand)
  sim.coast = null
  // In a shop everybody has their place, and there is not much room between them.
  const inWay = sim.area.shop ? sim.actors.filter(a => a !== errand && !(a.kid !== undefined && sim.area.shop!.kids[a.kid]?.runs)) : []
  sim.path = findPath(sim.area, sim.player.x, sim.player.y, x, y, inWay)
  for (const k of posts) blocked[k] = 0
  sim.errand = errand
  sim.stuck = 0
}

export function stop(sim: Sim) { sim.path = []; release(sim, null); sim.errand = null }

/** Whoever was standing still for the player needn't any longer, unless they are where the player is going now. */
export function release(sim: Sim, next: Interest | null) { if (sim.errand && sim.errand !== next && isActor(sim.errand)) sim.errand.waits = 0 }

/** Jumps, as the player asks. That calls off a walk they were sent on: they come down where the jump takes them, and stay. */
export function jump(sim: Sim) {
  const p = sim.player
  if (sim.path.length && !sim.encounter && p.mood !== 'fallen') {
    const v = Math.hypot(p.vx, p.vy)
    stop(sim)
    sim.coast = v > 0.5 ? { x: p.vx / v, y: p.vy / v } : null
  }
  if (airborne(sim)) ask(sim)
  else sim.bold = leap(sim)
}

/** Whether the player is in a jump, and not falling down a hole or being thrown about. */
export function airborne(sim: Sim): boolean { return !sim.encounter && !sim.blown && sim.oof === null && sim.player.mood !== 'fallen' && !grounded(sim, sim.player) }

/** Whether the player is in the middle of so long a row of jumps, each in time after the last, that it sounds as high as it goes. It is over once they stay down for too long. */
export function inRow(sim: Sim): boolean { return sim.chain >= ROW && !sim.encounter }

/**
 * Asks in mid-air for another jump. It has to be done just before coming down, and there is one try to a jump, or hammering away at the key would do as well as good timing.
 * In the middle of a long jump, where a short one would be over, whoever keeps time may jump as well: it does nothing, and costs nothing. Nor can one be too soon while only stepping down off an edge.
 */
export function ask(sim: Sim) {
  if (!sim.leapt) { sim.again = true; return }
  if (sim.aloft < Math.max(AGAIN.bounce, sim.span && sim.span / 2 + AGAIN.late)) return
  const p = sim.player, fall = p.z - floor(sim, p), left = sim.span ? sim.span - sim.aloft : (p.vz + Math.sqrt(p.vz ** 2 + 2 * sim.heft * Math.max(0, fall))) / sim.heft
  if (!sim.tried && p.vz < 0 && left <= AGAIN.early) sim.again = true
  sim.tried = true
}

/** Shows that there is someone at the mouse. */
export function stir(sim: Sim) {
  if (!sim.away) return
  sim.away = false
  // One who comes back to a quiet screen gets a moment before the hunt is on again.
  if (sim.shield <= 0) sim.grace = Math.max(sim.grace, 0.8)
}

/** Which way the player means to go, and how hard, or null if they are only standing there. */
function bent(sim: Sim): { x: number; y: number; hard: number } | null {
  const p = sim.player, [t] = sim.path, x = t ? t.x - p.x : sim.course.x, y = t ? t.y - p.y : sim.course.y, d = Math.hypot(x, y), v = Math.hypot(p.vx, p.vy)
  if (d > 0.05) return { x: x / d, y: y / d, hard: t ? 1 : Math.min(1, d) }
  return v > 0.5 ? { x: p.vx / v, y: p.vy / v, hard: Math.min(1, v / WALK) } : null
}

export function leap(sim: Sim, atOnce = false): boolean {
  const p = sim.player
  if (sim.encounter || sim.blown || sim.oof !== null || p.mood === 'fallen' || !grounded(sim, p)) return false
  stir(sim)
  sim.bold = false
  sim.soaked = sim.wading
  sim.passed = false
  const to = bent(sim), dx = to?.x ?? Math.cos(p.facing), dy = to?.y ?? Math.sin(p.facing)
  sim.trick = [0.4, 0.7, 1, 1.3, 1.6, 1.9, 2.2].some(d => sim.area.hurdle[tileAt(sim.area, p.x + dx * d, p.y + dy * d)]) ? (sim.random() < 0.6 ? 1 : 2) : 0
  // It goes as high however long it is to last.
  const long = (2 * LEAP) / GRAVITY, far = to ? crossing(sim, to.x, to.y, to.hard * (sim.soaked ? footing(sim, p) : 1)) : 0
  sim.span = 0
  // Of the short ones only those over a hole in a dungeon have anything to clear.
  const clears = sim.trick > 0 && sim.area.kind === 'dungeon'
  sim.carry = clears ? HOP : 1.05
  if (far) {
    const twice = sim.airs ? sim.airs(long, false, atOnce, true) : long * 2, speed = WALK * to!.hard * footing(sim, p)
    // It carries as fast as a walk, or as much faster as it takes to get there.
    sim.carry = Math.max(1, Math.min(1.5, far / (0.9 * speed * twice)))
    takeOff(sim, to!.x * speed * sim.carry, to!.y * speed * sim.carry, twice)
  } else {
    const longer = sim.airs ? sim.airs(long, clears, atOnce) / long : 1
    p.vz = LEAP / longer
    sim.heft = GRAVITY / longer ** 2
  }
  sim.leapt = true
  // Whoever asked too soon has broken off the row, though they may of course jump.
  sim.chain = atOnce || (sim.down < AGAIN.late && !sim.tried) ? sim.chain + 1 : 0
  sim.again = sim.tried = false
  sim.aloft = 0
  sim.happen('jump', p, sim.chain)
  return true
}

/** For whoever is working on the game: puts the player down at a spot, or as near it as anyone can stand. */
export function teleport(sim: Sim, x: number, y: number): boolean {
  const { w, h, blocked, hurdle } = sim.area, p = sim.player
  if (sim.encounter) return false
  let best = Infinity, at = -1
  for (let far = 0; far < 40 && best === Infinity; far += 6)
    for (let j = Math.max(1, Math.floor(y) - far); j <= Math.min(h - 2, Math.floor(y) + far); j++)
      for (let i = Math.max(1, Math.floor(x) - far); i <= Math.min(w - 2, Math.floor(x) + far); i++) {
        const k = j * w + i, d = Math.hypot(i + 0.5 - x, j + 0.5 - y)
        if (d < best && !hurdle[k] && (!blocked[k] || blocked[k] === WATER)) { best = d; at = k }
      }
  if (at < 0) return false
  stop(sim)
  sim.blown = sim.oof = sim.speech = sim.coast = null
  sim.again = false
  p.mood = 'idle'
  p.x = p.safeX = (at % w) + 0.5
  p.y = p.safeY = Math.floor(at / w) + 0.5
  p.vx = p.vy = p.vz = p.kx = p.ky = p.z = 0
  // As after coming out of a town, there is a moment to look about.
  sim.grace = Math.max(sim.grace, 1.5)
  return true
}

/** Whether the player stands with any part of them in something solid, however they got there: out of it there is no walking. */
export function wedged(sim: Sim): boolean {
  const { w, h } = sim.area, p = sim.player
  for (const u of [-BODY, BODY]) for (const v of [-BODY, BODY]) {
    const i = Math.floor(p.x + u), j = Math.floor(p.y + v)
    if (i >= 0 && j >= 0 && i < w && j < h && shut(sim, p, j * w + i)) return true
  }
  return false
}
const BODY = 0.24

/** Sets a player who is wedged into something free, on the nearest ground from which there is somewhere to go. */
export function setFree(sim: Sim) {
  if (!wedged(sim)) return
  const { w, h, hurdle } = sim.area, p = sim.player, { x, y } = p
  /** Whether one can walk on from a tile, and it is no hole between walls. */
  const leads = (from: number) => {
    const seen = new Set([from])
    for (const k of seen) { if (seen.size > 60) return true; for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < w * h && !shut(sim, p, n)) seen.add(n) }
    // A small room may have no more than this.
    return sim.area.kind === 'room' && seen.size > 12
  }
  for (let far = 0.05; far < 30; far += far < 1.5 ? 0.05 : 0.25) for (let i = 0; i < 24; i++) {
    // Straight up, down and to the sides are tried first, so that one is moved no more than there is need.
    const a = ((i % 4) * Math.PI) / 2 + (Math.floor(i / 4) * Math.PI) / 12, u = x + Math.cos(a) * far, v = y + Math.sin(a) * far
    if (u < 1 || v < 1 || u > w - 1 || v > h - 1 || hurdle[tileAt(sim.area, u, v)]) continue
    p.x = u; p.y = v
    if (wedged(sim) || !leads(tileAt(sim.area, u, v))) continue
    p.safeX = u; p.safeY = v
    p.vx = p.vy = p.kx = p.ky = 0
    return
  }
  p.x = x; p.y = y
}

/** Sets free whoever has stood wedged in one spot for a while. What carries a player about (a car, a balloon) may take them through things. */
function pull(sim: Sim, dt: number) {
  const p = sim.player, w = sim.wedge
  if (!wedged(sim) || Math.hypot(p.x - w.x, p.y - w.y) > 0.15) { w.x = p.x; w.y = p.y; w.for = 0; return }
  if ((w.for += dt) < 0.8) return
  w.for = 0
  setFree(sim)
}

export function stepPlayer(sim: Sim, dt: number, steer: Steer) {
  const p = sim.player
  if (sim.blown) { fly(sim, dt); return }
  if (p.mood === 'fallen') { sim.oof = null; climbOut(sim, p, dt); return }
  if (sim.oof !== null) { recover(sim, dt); return }
  pull(sim, dt)
  let { x, y } = steer
  const push = Math.hypot(x, y)
  if (push > 1) { x /= push; y /= push }
  if (sim.coast && push > 0.05) sim.coast = null
  if (sim.coast && grounded(sim, p)) { sim.coast = null; p.vx = p.vy = 0 }
  if (sim.coast) ({ x, y } = sim.coast)
  if (push > 0.05) stop(sim)
  else if (sim.path.length) [x, y] = alongPath(sim, dt)
  const led = push > 0.05 && grounded(sim, p)
  if (led) [x, y] = round(sim, sim.stall, x, y, WALK * footing(sim, p), steer.to, dt)
  else unstall(sim.stall)
  // Following a cursor, one walks into things: where the straight way is shut and one a little to the side isn't, take that.
  if (led && !sim.stall.round) {
    const want = Math.atan2(y, x), hard = Math.min(1, push)
    for (const off of [0, 0.45, 0.9]) {
      const side = [p.side, -p.side].find(s => open(sim, p, want + off * s, 0.42, true) && open(sim, p, want + off * s, 0.75, true))
      if (side === undefined) continue
      if (off) { p.side = side; x = Math.cos(want + off * side) * hard; y = Math.sin(want + off * side) * hard }
      break
    }
  }
  // In the air it is the leap that carries, whatever lies below; but a leap out of water carries no faster than wading.
  if (grounded(sim, p)) sim.soaked = false
  const pace = WALK * (sim.area === sim.world ? sim.kit.pace : 1) * (grounded(sim, p) ? footing(sim, p) : sim.soaked ? Math.max(sim.knack.wade, sim.kit.wade) : Math.max(sim.carry, footing(sim, p)))
  if (sim.span && !grounded(sim, p)) comeDown(sim, dt)
  drive(sim, p, x * pace, y * pace, dt, grounded(sim, p) ? 24 : 7)
  if (sim.bold && !grounded(sim, p) && Math.hypot(x, y) > 0.3) bump(sim, x, y)
  const under = sim.area.hurdle[tileAt(sim.area, p.x, p.y)]
  if (!grounded(sim, p)) sim.passed ||= under > 0
  else {
    sim.trick = sim.span = p.vz = 0
    // Also for whoever was put down somewhere else in the middle of a jump, or they would drift off the next edge.
    sim.heft = GRAVITY
    sim.leapt = false
    sim.carry = 1.05
    // To come down on top and step off the far side will do as well.
    if (sim.passed && !under) { sim.passed = false; sim.happen('clear', p) }
  }
  for (const a of sim.actors) {
    if (a.traits?.behavior !== 'guard') continue
    const dx = p.x - a.x, dy = p.y - a.y, d = Math.hypot(dx, dy), room = 0.3 + a.size * 0.28
    if (d < room && d > 0.001) {
      const nx = a.x + (dx / d) * room, ny = a.y + (dy / d) * room
      if (free(sim, p, nx, ny)) place(sim, p, nx, ny)
    }
  }
}

/** Sees whether a jump has come up square against something too big for it, once it is far enough off the ground to have been a fair try. */
export function bump(sim: Sim, x: number, y: number) {
  const p = sim.player, d = Math.hypot(x, y), dx = x / d, dy = y / d, i = Math.floor(p.x + dx * 0.45), j = Math.floor(p.y + dy * 0.45), k = j * sim.area.w + i
  if (p.z - floor(sim, p) < 0.3 || p.mood === 'fallen' || !sim.area.blocked[k] || sim.area.blocked[k] === WATER) return
  const tx = i + 0.5 - p.x, ty = j + 0.5 - p.y
  if ((tx * dx + ty * dy) / (Math.hypot(tx, ty) || 1) < 0.75) return
  if (!sim.area.props.some(o => TOO_BIG.has(o.type) && Math.abs(o.x - i - 0.5) < 0.75 && Math.abs(o.y - j - 0.5) < 0.75)) return
  sprawl(sim, -dx, -dy)
}

/** Throws the player back that way, to sit down hard and get up again. */
export function sprawl(sim: Sim, x: number, y: number) {
  const p = sim.player
  stop(sim)
  sim.bold = sim.passed = false
  sim.coast = null
  sim.trick = sim.oof = sim.span = 0
  sim.bounced = { x, y }
  sim.heft = GRAVITY
  p.vz = 2.4
  p.vx = x * 2.6
  p.vy = y * 2.6
  sim.happen('oof', p)
}

/** Flies back from it, sits there, and gets up again. */
export function recover(sim: Sim, dt: number) {
  const p = sim.player, up = !grounded(sim, p), { x, y } = sim.bounced
  sim.oof! += dt
  drive(sim, p, up ? x * 2.6 : 0, up ? y * 2.6 : 0, dt, up ? 6 : 12)
  // Looking at what did it all the while.
  p.facing = Math.atan2(-y, -x)
  if (sim.oof! >= OOF && !up) sim.oof = null
}

/** Which way to push to keep to the path. Sent somewhere by a click, the player sees to the jumping. */
export function alongPath(sim: Sim, dt: number): [number, number] {
  const p = sim.player, last = sim.path.length === 1, t = sim.path[0]
  const dx = t.x - p.x, dy = t.y - p.y, d = Math.hypot(dx, dy)
  // By how far they really got: whoever is wedged between two stones pushes as hard as ever.
  if (dt) { sim.stuck = Math.hypot(p.x - sim.passing.x, p.y - sim.passing.y) < 0.4 * dt ? sim.stuck + dt : 0; sim.passing = { x: p.x, y: p.y } }
  // Not before whoever stands in something solid has been set free of it (pull).
  if (sim.stuck > 1.1) { stop(sim); return [0, 0] }
  if (d < (last ? 0.08 : 0.25)) { sim.path.shift(); return sim.path.length ? alongPath(sim, 0) : [0, 0] }
  // Caught by the shoulder on a corner, a jump is what helps too.
  if (hurdleAhead(sim, p, dx / d, dy / d) || (!sim.knack.climbs && ledgeAhead(sim, p, dx / d, dy / d)) || sim.stuck > 0.15) leap(sim)
  const pace = last && grounded(sim, p) ? Math.min(1, d * 3 + 0.2) : 1
  return [(dx / d) * pace, (dy / d) * pace]
}

/** Tumbles through the air to wherever it was blown. */
export function fly(sim: Sim, dt: number) {
  const p = sim.player, b = sim.blown!, { x, y } = b.to
  b.t = Math.min(1, b.t + dt / 0.85)
  p.x = p.safeX = b.x + (x - b.x) * b.t
  p.y = p.safeY = b.y + (y - b.y) * b.t
  p.z = Math.sin(b.t * Math.PI) * 2.4
  p.vx = p.vy = p.vz = p.kx = p.ky = 0
  p.facing = -Math.PI / 2
  if (b.t < 1) return
  p.z = 0
  sim.blown = null
  sim.happen('land', p)
}
