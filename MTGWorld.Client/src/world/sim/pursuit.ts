import { groundAt, GROWTH, Hurdle, SOLID, tileAt, WATER } from '../area.ts'
import { GAITS, HUNT, LOOT, nextGait, prowls, runningPace, strayedBy, SULK, TETHER } from '../mobs.ts'
import { findTiles } from '../path.ts'
import { roomAt } from '../dungeons/deep.ts'
import { type Actor, type Antic, GRAVITY, LEAP, STEP, TRIP, turnTo, WALK } from './types.ts'
import { remove } from './blow.ts'
import { barred, climbOut, drive, footing, grounded, hurdleAhead, lift, open, shut } from './body.ts'
import { meet } from './meeting.ts'
import type { Sim } from '../sim.ts'

// What everyone but the player does with themselves, and above all with the player.

const ANTICS: Record<Antic, number> = { glare: 0.7, hop: 1.1, stamp: 0.9, huff: 1.2, turn: 1 }
/** Seconds a mob goes on trying to get at a player who stands where it can't. */
const PATIENCE = 1.2
/** How far everyone keeps from a player who hasn't stirred since a meeting. */
const BERTH = 3
/** How near in height a mob must be to take hold of the player. */
const HOLD = 0.55
/**
 * How an ambusher springs. It breaks cover and gathers itself for a moment, then goes up so high and is so long in the air; and
 * having come down on the player it takes a moment to get hold of them. All that while, nearly a second, it can be parried.
 */
const SPRING = { gather: 0.25, high: 1.15, long: 0.7, grasp: 0.1 }
/**
 * How far from the player a mob may stumble, just as it has them; how likely it is to, at the start of a chase and once it has
 * run for so many seconds, which is for the good of whoever keeps their head; and for how many seconds after that it is sure of its feet.
 */
const STUMBLE = { near: 2.3, odds: 0.6, late: 0.95, after: 2, rest: 2 }
/** Having used up so much of its breath, a mob goes after no one who is further ahead than this. */
const HEART = { breath: 0.6, gap: 2.3 }
/** After so many seconds without a way to a player who is far off, one that hunts stays where it is until it sees them again. */
const LOST = 2.5
/** How much faster than the player a courier is once it bolts. */
const BOLT = 2.4
/** For how many seconds beyond its nerve a courier may go on being about, whatever holds it up, before it is gone. */
const LATEST = 14

export function stepActor(sim: Sim, a: Actor, dt: number) {
  const t = a.traits, p = sim.player
  if (a.mood === 'fallen') { climbOut(sim, a, dt); return }
  if (a.mind) { a.mind(sim, a, dt); return }
  a.timer -= dt
  a.numb -= dt
  if (sim.area.region[tileAt(sim.area, a.x, a.y)] === a.region) { a.bx = a.x; a.by = a.y }
  if (!t) {
    a.waits -= dt
    const idle = a.waits <= 0 && sim.speech?.of !== a
    if (idle && a.stays === undefined) { stroll(sim, a, dt, 1.5); return }
    // Spoken to, or about to be, they stop and turn to the player.
    drive(sim, a, 0, 0, dt, 10)
    a.facing += turnTo(a.facing, idle ? a.stays! : Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-10 * dt))
    return
  }
  const toPlayer = Math.hypot(p.x - a.x, p.y - a.y)
  if (t.behavior === 'guard') {
    if (toPlayer < t.sight) a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-6 * dt))
    return
  }
  if (a.stun > 0) { a.stun -= dt; a.best = Infinity; a.vain = 0; drive(sim, a, 0, 0, dt, 8); if (t.behavior === 'flee') { a.nerve -= dt; touch(sim, a, toPlayer) } return }
  if (a.fedUp) { a.fedUp = false; quit(sim, a, SULK) }
  if (['flee', 'peek', 'trip', 'squeeze', 'bolt'].includes(a.mood)) a.nerve -= dt
  if (a.fled && a.nerve < -LATEST) { flown(sim, a); return }
  // Couriers run from the player whatever the player has just been through.
  const sight = t.sight * sim.knack.seen * sim.kit.seen, flees = t.behavior === 'flee', spared = !flees && (sim.shield > 0 || sim.away)
  const wary = sim.grace <= 0 && p.mood !== 'fallen' && !spared
  const hunts = t.behavior === 'hunt'
  if (spared && (a.mood === 'chase' || a.mood === 'notice' || a.mood === 'fume')) { if (hunts) settleHere(a); else { a.mood = 'home'; a.timer = 2 } }
  if (sim.away && !flees && a.mood !== 'hidden' && a.mood !== 'bolt' && a.mood !== 'squeeze' && keepOff(sim, a, toPlayer, dt)) return
  if (!['chase', 'flee', 'peek', 'trip', 'bolt', 'squeeze'].includes(a.mood)) a.running = Math.max(0, a.running - dt * 1.5)

  switch (a.mood) {
    case 'hidden':
      // A slight stir in the leaves, from close by, is all the warning there is.
      if (toPlayer < 4.4 && a.timer < 0) { a.timer = 1.6 + sim.random() * 2.2; sim.happen('rustle', a) }
      if (wary && a.numb <= 0 && toPlayer < sight) {
        a.mood = 'chase'
        a.gather = SPRING.gather
        a.grasp = SPRING.grasp
        a.facing = Math.atan2(p.y - a.y, p.x - a.x)
        sim.happen('ambush', a)
      }
      return
    case 'notice':
      // A short pause of surprise gives the player a moment to see it coming.
      a.facing = Math.atan2(p.y - a.y, p.x - a.x)
      drive(sim, a, 0, 0, dt, 10)
      if (a.timer < 0) { a.mood = t.behavior === 'flee' ? 'flee' : 'chase'; a.timer = 1.2 + sim.random() * 1.2; a.sure = 0; a.gait = 'press'; a.gaitPace = a.gaitGoal = 1; a.gaitLeft = 0.5 }
      return
    case 'chase': {
      if (!hunts && toPlayer > (t.behavior === 'ambush' ? 14 : 10)) { a.mood = 'home'; a.timer = 5; return }
      // So far from home, or over the border, it thinks better of it, even hard on their heels.
      if (!hunts && (fromHome(a) > TETHER.far || abroad(a) > TETHER.abroad)) { quit(sim, a, 4); return }
      // One that hunts is only shaken off where there is no way to go after them.
      if (hunts) { a.lost = toPlayer > 10 && !a.route.length && !wayClear(sim, a, p.x, p.y) ? (a.lost ?? 0) + dt : 0; if (a.lost > LOST) { settleHere(a); return } }
      if (a.gather) {
        drive(sim, a, 0, 0, dt, 14)
        a.facing = Math.atan2(p.y - a.y, p.x - a.x)
        if ((a.gather = Math.max(0, a.gather - dt)) === 0) { a.vz = (4 * SPRING.high) / SPRING.long; a.heft = (8 * SPRING.high) / SPRING.long ** 2 }
        return
      }
      if (a.heft && grounded(sim, a)) a.heft = undefined
      if (touch(sim, a, toPlayer, dt)) return
      // Its breath gone and the player well ahead, a mob loses heart.
      if (t.behavior === 'roam' && a.running > t.wind * HEART.breath && toPlayer > HEART.gap) { quit(sim, a, 8); return }
      // Coming no nearer to someone who isn't even moving, it gives up trying, though not gladly.
      // How near is by the way it means to go, as going round something leads away at first.
      const left = wayLeft(sim, a), round = a.route.length > 0, turned = round && !a.round
      a.round = round
      if (astir(sim) || left < a.best - 0.15 || turned) { a.best = left; a.vain = 0 }
      else a.vain += dt
      // A big one paces up and down looking for a way round, and gets nowhere by it either.
      if (astir(sim) || !a.pin || Math.hypot(a.x - a.pin.x, a.y - a.pin.y) > 2) a.pin = { x: a.x, y: a.y, long: 0 }
      else a.pin.long += dt
      if ((a.vain > PATIENCE || a.pin.long > PATIENCE * 2.5) && grounded(sim, a)) { a.pin = undefined; a.mood = 'fume'; a.antic = 'glare'; a.timer = ANTICS.glare; sim.happen('fume', a); return }
      if (t.behavior === 'ambush' && !grounded(sim, a)) spring(sim, a, dt)
      else {
        if (prowls(t)) vary(sim, a, toPlayer, dt)
        const [x, y] = pursue(sim, a, dt)
        run(sim, a, x, y, dt)
      }
      return
    }
    case 'fume':
      if (astir(sim) || toPlayer > 14) { a.mood = 'chase'; a.best = Infinity; a.vain = 0; return }
      if (touch(sim, a, toPlayer)) return
      fume(sim, a, dt)
      return
    case 'flee': {
      if (touch(sim, a, toPlayer)) return
      if (a.nerve < 0) { a.mood = 'bolt'; a.timer = 6; sim.happen('bolt', a); return }
      if (cornered(sim, a, toPlayer) && squeeze(sim, a)) return
      // Once out of reach it makes sure of it. It never settles down again: it is caught, or it is gone.
      if (toPlayer > 13) { a.mood = 'bolt'; a.timer = 6; sim.happen('bolt', a); return }
      if (a.timer < 0) {
        a.timer = 1.7 + sim.random() * 1.7
        if (sim.random() < LOOT[t.loot].trips) { a.mood = 'trip'; a.timer = TRIP; sim.happen('trip', a); return }
        // It dares to look back only with some ground between them.
        if (toPlayer > 3.2) { a.mood = 'peek'; a.timer = 0.35 + sim.random() * 0.3; return }
      }
      const [x, y] = wayOut(sim, a, p)
      run(sim, a, x, y, dt)
      return
    }
    case 'bolt': {
      if (touch(sim, a, toPlayer)) return
      if (toPlayer > sim.horizon || a.timer < 0) {
        flown(sim, a)
        return
      }
      if (cornered(sim, a, toPlayer) && squeeze(sim, a)) return
      const [x, y] = wayOut(sim, a, p)
      run(sim, a, x, y, dt)
      return
    }
    case 'squeeze':
      if (touch(sim, a, toPlayer)) return
      wriggle(sim, a, dt)
      return
    case 'peek':
      if (touch(sim, a, toPlayer)) return
      drive(sim, a, 0, 0, dt, 14)
      a.facing = Math.atan2(p.y - a.y, p.x - a.x)
      if (a.timer < 0 || toPlayer < 2.4) { a.mood = 'flee'; a.timer = 1.7 + sim.random() * 1.7 }
      return
    case 'trip':
      // It slides on its face, lies there, and scrambles up.
      if (touch(sim, a, toPlayer)) return
      drive(sim, a, 0, 0, dt, 4)
      if (a.timer < 0) { a.mood = 'flee'; a.timer = 2 + sim.random() * 1.5 }
      return
    case 'home': {
      const far = Math.hypot(a.hx - a.x, a.hy - a.y)
      if (far < 0.6) {
        if (t.behavior === 'ambush') { a.mood = 'hidden'; a.numb = 30; a.x = a.hx; a.y = a.hy; a.vx = a.vy = 0; a.timer = 3; return }
        a.mood = 'idle'
        a.timer = 1
      } else if (t.behavior === 'ambush' && toPlayer > 14) { a.x = a.hx; a.y = a.hy; return }
      a.tx = a.hx
      a.ty = a.hy
      break
    }
  }
  if (wary && (hunts ? hasSeen(sim, a, toPlayer) : toPlayer < sight) && (a.mood === 'idle' || a.timer < 0) && t.behavior !== 'ambush' && (flees || hunts || (a.numb <= 0 && fromHome(a) < TETHER.near && abroad(a) < 1))) {
    a.mood = 'notice'
    if (flees) a.fled = true
    a.timer = flees ? 0.25 : hunts ? 0.35 : 0.5
    sim.happen('notice', a)
    return
  }
  if (t.still && a.mood === 'idle') drive(sim, a, 0, 0, dt, 10)
  else stroll(sim, a, dt, 1.6)
}

/** One that hunts sees whoever is in the same room, and from elsewhere whoever is near with nothing between them. */
function hasSeen(sim: Sim, a: Actor, toPlayer: number): boolean {
  const p = sim.player, d = sim.area.deep, seen = sim.knack.seen * sim.kit.seen, room = d && roomAt(d, a.x, a.y)
  return (toPlayer < HUNT.sight * seen && !!room && room === roomAt(d, p.x, p.y)) || (toPlayer < a.traits!.sight * seen && wayClear(sim, a, p.x, p.y))
}

/** Wherever it has got to, there it is at home: the way back may be a long one, round many corners. */
function settleHere(a: Actor) { a.mood = 'idle'; a.timer = 1; a.hx = a.tx = a.x; a.hy = a.ty = a.y; a.route = []; a.lost = 0 }

/** One that ran is gone for good, out of sight or out of patience. */
export function flown(sim: Sim, a: Actor) {
  sim.happen('escape', a)
  if (a.traits!.behavior === 'flee') sim.notice = `The ${a.name} got away.`
  remove(sim, a)
}

/** Whichever couriers were running from the player have used the time in which the player was busy with something else, but for one who is part of it. */
export function slipAway(sim: Sim, but?: Actor) { for (const a of [...sim.actors]) if (a.fled && a !== but) flown(sim, a) }

export function fromHome(a: Actor): number { return Math.hypot(a.hx - a.x, a.hy - a.y) }

/** How far it has come from the border of its own land, or 0 within it. */
export function abroad(a: Actor): number { return Math.hypot(a.bx - a.x, a.by - a.y) }

/** Gives up on the player, and turns for home. */
export function quit(sim: Sim, a: Actor, sulks: number) {
  a.mood = 'home'
  a.timer = 5
  a.numb = Math.max(a.numb, sulks)
  a.route = []
  sim.happen('quit', a)
}

/** Which way to go after the player: straight at them, or round whatever is between. */
export function pursue(sim: Sim, a: Actor, dt: number): [number, number] {
  const p = sim.player, { w } = sim.area
  if ((a.replan -= dt) < 0) {
    a.replan = 0.4 + sim.random() * 0.15
    a.route = []
    if (!wayClear(sim, a, p.x, p.y)) {
      a.route = findTiles(sim.area, tileAt(sim.area, a.x, a.y), tileAt(sim.area, p.x, p.y), {
        enter: (k, from) => (shut(sim, a, k) || (barred(sim, a, k) && !a.traits!.jumps) ? Infinity : sim.area.hurdle[k] ? 2 : groundAt(sim.area, k % w, (k / w) | 0) > groundAt(sim.area, from % w, (from / w) | 0) ? 1.4 : 1),
        diagonal: true, least: 1, limit: 1500,
      }).slice(1).map(k => ({ x: (k % w) + 0.5, y: ((k / w) | 0) + 0.5 }))
      // As far along it as can be gone to straight.
      let n = Math.min(a.route.length, 8) - 1
      while (n > 0 && !wayClear(sim, a, a.route[n].x, a.route[n].y)) n--
      if (n > 0) a.route.splice(0, n)
    }
  }
  while (a.route.length && Math.hypot(a.route[0].x - a.x, a.route[0].y - a.y) < 0.35) a.route.shift()
  const to = a.route[0] ?? p
  return [to.x - a.x, to.y - a.y]
}

/** How far a mob still has to go to the player: along the way it has found, and straight on from its end. */
export function wayLeft(sim: Sim, a: Actor): number {
  let { x, y } = a, d = 0
  for (const to of [...a.route, sim.player]) { d += Math.hypot(to.x - x, to.y - y); x = to.x; y = to.y }
  return d
}

/** Whether a mob could go straight to a point, its shoulders included. */
export function wayClear(sim: Sim, a: Actor, x: number, y: number): boolean {
  const dx = x - a.x, dy = y - a.y, d = Math.hypot(dx, dy) || 1, r = 0.3
  for (let s = 0.4; s < d; s += 0.4) for (const u of [-r, r]) {
    const k = tileAt(sim.area, a.x + (dx / d) * s - (dy / d) * u, a.y + (dy / d) * s + (dx / d) * u)
    if (shut(sim, a, k) || (barred(sim, a, k) && !a.traits!.jumps)) return false
  }
  return true
}

/** Changes how it runs as the chase goes on. Just as it has the player, it may stumble; but one that hunts neither stumbles nor flags. */
export function vary(sim: Sim, a: Actor, gap: number, dt: number) {
  a.sure = (a.sure ?? 0) - dt
  const hunts = a.traits!.behavior === 'hunt'
  if (!hunts && gap < STUMBLE.near && a.sure < 0) {
    a.sure = STUMBLE.rest
    if (sim.random() < (a.running > STUMBLE.after ? STUMBLE.late : STUMBLE.odds)) { a.gait = 'flag'; a.gaitGoal = 0.35; a.gaitPace = Math.min(a.gaitPace, 0.8); a.gaitLeft = 0.45 + sim.random() * 0.3; sim.happen('stumble', a) }
  }
  if ((a.gaitLeft -= dt) < 0) {
    const was = a.gait
    a.gait = nextGait(was, gap, sim.random)
    if (hunts && a.gait === 'flag') a.gait = 'press'
    const { pace, time } = GAITS[a.gait]
    a.gaitGoal = pace[0] + sim.random() * (pace[1] - pace[0])
    if (hunts) a.gaitGoal = 1 + (a.gaitGoal - 1) * HUNT.surge
    a.gaitLeft = time[0] + sim.random() * (time[1] - time[0])
    if (a.gait === 'surge') sim.happen('surge', a)
  }
  a.gaitPace += (a.gaitGoal - a.gaitPace) * (1 - Math.exp(-7 * dt))
}

/** Whether the player is moving at all. */
export function astir(sim: Sim): boolean { const p = sim.player; return Math.hypot(p.vx, p.vy) > 0.3 || !grounded(sim, p) }

/** Vents on the spot, one antic after another and never the same twice running. */
export function fume(sim: Sim, a: Actor, dt: number) {
  const p = sim.player
  if (a.timer < 0 && grounded(sim, a)) {
    const next = (Object.keys(ANTICS) as Antic[]).filter(k => k !== a.antic && k !== a.anticWas)
    a.anticWas = a.antic
    a.antic = next[Math.floor(sim.random() * next.length)]
    a.timer = ANTICS[a.antic]
    if (a.antic === 'turn') sim.happen('fume', a)
  }
  if (a.antic === 'hop' && a.timer > 0.2 && grounded(sim, a)) a.vz = 3.1 + sim.random() * 1.4
  if (a.antic === 'stamp') {
    const beat = Math.floor(a.timer / 0.15)
    if (beat !== Math.floor((a.timer + dt) / 0.15)) sim.happen('stamp', a)
  }
  drive(sim, a, 0, 0, dt, 12)
  // In a huff it turns its back, but can't help looking round again.
  const at = Math.atan2(p.y - a.y, p.x - a.x) + (a.antic === 'turn' && a.timer > 0.25 ? Math.PI : 0)
  a.facing += turnTo(a.facing, at) * (1 - Math.exp(-14 * dt))
}

/** Gives a wide berth to a player who may not be there at all: backs off from close by, and turns aside from coming close. Says whether it had to back off. */
export function keepOff(sim: Sim, a: Actor, toPlayer: number, dt: number): boolean {
  if (toPlayer > BERTH + 1) return false
  const p = sim.player
  if (toPlayer < BERTH) {
    const [x, y] = wayOut(sim, a, p)
    drive(sim, a, x * 2.4, y * 2.4, dt, 9)
    return true
  }
  if (a.mood !== 'idle' || (a.tx - a.x) * (p.x - a.x) + (a.ty - a.y) * (p.y - a.y) > 0) {
    const out = Math.atan2(a.y - p.y, a.x - p.x) + (sim.random() - 0.5) * 1.6
    a.mood = 'idle'
    a.timer = 1.5 + sim.random() * 2.5
    a.tx = a.x + Math.cos(out) * 2
    a.ty = a.y + Math.sin(out) * 2
  }
  return false
}

/** In its leap an ambusher bears down so as to land on the player, and not to hang over them. */
export function spring(sim: Sim, a: Actor, dt: number) {
  const p = sim.player, dx = p.x - a.x, dy = p.y - a.y, d = Math.max(0.01, Math.hypot(dx, dy))
  const g = a.heft ?? GRAVITY, left = (a.vz + Math.sqrt(Math.max(0, a.vz * a.vz + 2 * g * (lift(sim, a) - groundAt(sim.area, p.x, p.y) * STEP - HOLD)))) / g
  const pace = Math.min(a.traits!.pace * WALK * 1.25, d / Math.max(0.06, left))
  drive(sim, a, (dx / d) * pace, (dy / d) * pace, dt, 14)
}

/** Whether a mob has hold of the player; if so, they meet. */
export function touch(sim: Sim, a: Actor, toPlayer: number, dt = 0): boolean {
  if (sim.grace > 0 || sim.away || (sim.shield > 0 && a.traits!.behavior !== 'flee') || toPlayer > 0.36 + a.size * 0.26 || Math.abs(lift(sim, a) - lift(sim, sim.player)) > HOLD) return false
  const b = a.traits!.behavior
  // It has just been met, and is on its way.
  if (b !== 'flee' && (a.mood === 'bolt' || a.mood === 'squeeze')) return false
  // Come down on the player, an ambusher has yet to get a grip.
  if (b === 'ambush' && (a.grasp = (a.grasp ?? 0) - dt) > 0) return false
  meet(sim, a, b === 'flee' ? 'loot' : b === 'ambush' ? 'ambush' : 'caught')
  return true
}

/** What one stops for on the way. */
const STOPS = new Set(['toy', 'landmark', 'shrine', 'sign', 'cat'])
/** Whoever only strolls stays off whatever one may come for, the larger the further, and has their home moved if it is on top of it. */
function giveRoom(sim: Sim, a: Actor) {
  if (sim.area !== sim.world) return
  const room = 1.6 + Math.max(a.traits!.girth[0], a.traits!.girth[1]) * a.size, s = sim.world.sites.find(s => STOPS.has(s.kind) && Math.hypot(s.x - a.tx, s.y - a.ty) < room)
  if (!s) return
  const from = Math.hypot(a.x - s.x, a.y - s.y) > 0.1 ? Math.atan2(a.y - s.y, a.x - s.x) : 0, out = room + 0.6
  a.tx = s.x + Math.cos(from) * out
  a.ty = s.y + Math.sin(from) * out
  if (Math.hypot(a.hx - s.x, a.hy - s.y) < room) { a.hx = a.tx; a.hy = a.ty }
}

export function stroll(sim: Sim, a: Actor, dt: number, pace: number) {
  if (a.mood === 'idle' && a.timer < 0) {
    a.timer = 1.5 + sim.random() * 3.5
    const turn = sim.random() * 6.28, rest = sim.random() < 0.35, far = 1 + sim.random() * 3
    a.tx = rest ? a.x : a.hx + Math.cos(turn) * far
    a.ty = rest ? a.y : a.hy + Math.sin(turn) * far
    giveRoom(sim, a)
  }
  const dx = a.tx - a.x, dy = a.ty - a.y, d = Math.hypot(dx, dy)
  if (d < 0.12) drive(sim, a, 0, 0, dt, 10)
  else drive(sim, a, (dx / d) * pace, (dy / d) * pace, dt, 9)
}

/** Runs towards a direction as fast as the mob now can, going round what stands in the way. */
export function run(sim: Sim, a: Actor, dx: number, dy: number, dt: number) {
  const t = a.traits!
  a.running += dt
  const pace = WALK * (a.mood === 'bolt' ? BOLT : 1) * runningPace(t, {
    gait: a.mood === 'chase' && prowls(t) ? a.gaitPace : 1, footing: footing(sim, a), running: a.running, onHomeGround: sim.area.region[tileAt(sim.area, a.x, a.y)] === a.region,
    strayed: a.mood === 'chase' && t.behavior === 'roam' ? strayedBy(fromHome(a), abroad(a)) : null,
  })
  const want = Math.atan2(dy, dx)
  let go = want
  for (const off of [0, 0.45, 0.9, 1.35, 1.8]) {
    const side = [a.side, -a.side].find(s => open(sim, a, want + off * s, 0.45) && open(sim, a, want + off * s, 0.9))
    if (side === undefined) continue
    go = want + off * side
    if (off) a.side = side
    break
  }
  const x = Math.cos(go), y = Math.sin(go)
  if (t.jumps && grounded(sim, a) && hurdleAhead(sim, a, x, y)) a.vz = LEAP
  drive(sim, a, x * pace, y * pace, dt, t.grip)
}

/** Whether the player is close and every way that leads away from them is shut within a step or two. */
export function cornered(sim: Sim, a: Actor, toPlayer: number): boolean {
  if (toPlayer > 4.5 || !grounded(sim, a)) return false
  const away = Math.atan2(a.y - sim.player.y, a.x - sim.player.x)
  return ![0, 0.4, -0.4, 0.8, -0.8].some(off => [0.5, 1, 1.5].every(d => open(sim, a, away + off, d)))
}

/** Looks for a way to force through trees and rocks to open ground beyond, where no one can follow, and starts on it. */
export function squeeze(sim: Sim, a: Actor): boolean {
  const p = sim.player, { blocked, hurdle, w, h } = sim.area, away = Math.atan2(a.y - p.y, a.x - p.x)
  let best = -Infinity
  for (let i = 0; i < 24; i++) {
    const go = (i / 24) * Math.PI * 2, c = Math.cos(go), s = Math.sin(go), lean = Math.cos(turnTo(away, go))
    if (lean < 0) continue
    let through = false, clear = 0
    for (let d = 0.3; d < 8; d += 0.2) {
      const under = [-0.28, 0, 0.28].map(u => ({ x: a.x + c * d - s * u, y: a.y + s * d + c * u }))
      if (under.some(q => q.x < 1 || q.y < 1 || q.x > w - 1 || q.y > h - 1)) break
      const ks = under.map(q => tileAt(sim.area, q.x, q.y))
      if (ks.some(k => blocked[k] === SOLID || blocked[k] === WATER || hurdle[k] === Hurdle.Pit)) break
      if (ks.some(k => blocked[k] === GROWTH || hurdle[k])) { through = true; clear = 0; continue }
      if (!through || (clear += 0.2) < 0.6) continue
      const score = lean * 2 - d * 0.22
      if (score > best) { best = score; a.tx = a.x + c * d; a.ty = a.y + s * d }
      break
    }
  }
  if (best === -Infinity) return false
  if (a.mood !== 'squeeze') { a.vain = 0; sim.happen('squeeze', a) }
  a.mood = 'squeeze'
  a.timer = 0.9
  return true
}

/** Works its way through in lurches, and thinks again if the player has gone round to meet it. */
export function wriggle(sim: Sim, a: Actor, dt: number) {
  const dx = a.tx - a.x, dy = a.ty - a.y, d = Math.hypot(dx, dy), in_ = sim.area.blocked[tileAt(sim.area, a.x, a.y)] === GROWTH
  const was = Math.floor(a.vain / 0.16)
  a.vain += dt
  if (in_ && Math.floor(a.vain / 0.16) !== was) sim.happen('wriggle', a)
  if (d < 0.2) {
    // Out of one tight spot and into another, it goes straight on.
    if (cornered(sim, a, Math.hypot(sim.player.x - a.x, sim.player.y - a.y)) && squeeze(sim, a)) return
    a.mood = a.nerve < 0 ? 'bolt' : 'flee'
    a.timer = a.nerve < 0 ? 6 : 1.6 + sim.random()
    sim.happen('phew', a)
    return
  }
  if (a.timer < 0) {
    a.timer = 0.9
    const p = sim.player
    if (dx * (p.x - a.x) + dy * (p.y - a.y) > 0 && Math.hypot(p.x - a.x, p.y - a.y) < d + 2) squeeze(sim, a)
  }
  if (hurdleAhead(sim, a, dx / d, dy / d) && grounded(sim, a)) a.vz = LEAP
  const pace = WALK * (in_ ? 0.3 + 0.5 * Math.abs(Math.sin(a.vain * 9)) : 1)
  drive(sim, a, (dx / d) * pace, (dy / d) * pace, dt, 14)
}

/** The best direction to flee in: away, but not into a corner, and not doubling back without need. */
export function wayOut(sim: Sim, a: Actor, from: Actor): [number, number] {
  const away = Math.atan2(a.y - from.y, a.x - from.x), v = Math.hypot(a.vx, a.vy)
  let best = -Infinity, go = away
  for (let i = 0; i < 16; i++) {
    const w = (i / 16) * Math.PI * 2
    let clear = 0
    while (clear < 5 && open(sim, a, w, 0.6 + clear * 0.8)) clear++
    const score = Math.cos(turnTo(away, w)) + clear * 0.3 + (v > 0.5 ? Math.cos(turnTo(Math.atan2(a.vy, a.vx), w)) * 0.35 : 0) - (clear === 0 ? 5 : 0)
    if (score > best) { best = score; go = w }
  }
  return [Math.cos(go), Math.sin(go)]
}
