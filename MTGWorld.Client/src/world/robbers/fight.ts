import { tileAt } from '../area.ts'
import type { Sim } from '../sim.ts'
import { kill, remove } from '../sim/blow.ts'
import { drive, lift } from '../sim/body.ts'
import { actor } from '../sim/people.ts'
import { pursue, run, wayClear, wayOut } from '../sim/pursuit.ts'
import { type Actor, GRAVITY, turnTo, WALK } from '../sim/types.ts'
import { sprawl } from '../sim/walk.ts'
import type { Night } from '../systems/night.ts'
import { type Robber, ROBBERS_CAST } from './cast.ts'
import { covers, type Move, MOVES, SET, type Shape } from './moves.ts'

// A robber: how it comes, winds up, strikes, reels, snatches and runs. One of them winds up at a time, and shows it. One
// blow that catches it unawares tells; then it has set its teeth, and until it has had its turn whatever else comes glances
// off, so that hammering away is a poor answer. One gets out of the way, or strikes just as the blow lands; then it is
// dizzy, and that is when to have at it.

/** What a robber has hold of, once the game's server has said what it got. With neither coins nor a card the pockets were empty. */
export interface Loot { id: number; coins: number; card: string | null }

/** lurk: only a signpost yet. spot: has seen the player, and says so. stalk: comes on. wind and strike: its move. rest: gets its breath. dizzy: has missed, or been answered. reel: has been struck. thief: off with it. leave: has had enough. */
export type Doing = 'lurk' | 'spot' | 'stalk' | 'wind' | 'strike' | 'rest' | 'dizzy' | 'reel' | 'thief' | 'leave'

export interface Robbing {
  a: Actor
  kind: Robber
  move: Move
  hearts: number
  doing: Doing
  /** Seconds since it began that. */
  t: number
  /** Which way its blow goes, how far off its mark is, and where it began. */
  way: number
  go: number
  from: { x: number; y: number }
  /** Whether the blow has touched the player. */
  got: boolean
  /** Seconds until it thinks of another. */
  cool: number
  /** How long it is dizzy this time, and how many blows it has taken meanwhile. */
  daze: number
  taken: number
  loot: Loot | null
  /** Whether it has snatched at something and it isn't known yet what it got. */
  asked: boolean
  /** Which side of the player it is going to stand on, or which way round them it goes. */
  side: 1 | -1
  /** For how much longer blows glance off it, unless it has its turn first. */
  guard: number
  /** Seconds the player has been out of its reach. */
  lost: number
  bored: boolean
}

/** For how long before a blow lands it can be answered with one. */
export const ANSWER = 0.3
/** How long a player who does nothing at all is still taken to be there. */
export const THERE = 4
/** How far off a thief has got away, and after how many seconds in any case. */
const AWAY = 15, LONG = 32
/** The most blows one can take while it is dizzy: the last of them sends it flying. */
const RUN_OF = 3

const pick = <T>(sim: Sim, of: readonly T[]): T => of[Math.floor(sim.random() * of.length)]
const says = (sim: Sim, night: Night, r: Robbing, when: keyof Robber['lines']) => night.say(r.a, pick(sim, r.kind.lines[when]))

/** Puts a robber into the world. */
export function appear(sim: Sim, night: Night, key: string, x: number, y: number): Robbing {
  const kind = ROBBERS_CAST.find(k => k.key === key)!, move = MOVES[key]
  const a = actor(sim, kind.look, sim.world.region[tileAt(sim.world, x, y)], kind.name, {
    behavior: 'roam', strength: 0, life: 0, size: move.size, pace: kind.pace, poise: 0.35, sight: 7, wind: Infinity, loot: 0, jumps: true, set: null, deck: null, girth: move.girth, grip: 10, still: false,
  }, x, y)
  const r: Robbing = { a, kind, move, hearts: kind.hearts, doing: 'stalk', t: 0, way: 0, go: 0, from: { x, y }, got: false, cool: 0.6, daze: 0, taken: 0, loot: null, asked: false, guard: 0, side: x < sim.player.x ? -1 : 1, lost: 0, bored: false }
  a.numb = Infinity
  if (key === 'dennis') { r.doing = 'lurk'; a.pose = 7; a.name = 'Signpost'; a.facing = Math.PI / 2 }
  a.mind = (s, _, dt) => think(s, night, r, dt)
  sim.mobs.push(a)
  night.robbers.push(r)
  return r
}

function begin(r: Robbing, doing: Doing) {
  r.doing = doing
  r.t = 0
  r.a.pose = doing === 'wind' ? 4 : doing === 'strike' ? 5 : doing === 'dizzy' ? 6 : undefined
  if (doing === 'dizzy' || doing === 'thief' || doing === 'rest') r.guard = 0
  r.a.traits!.poise = (doing === 'wind' ? !r.move.frail : r.guard > 0 || doing === 'strike') ? 1 : 0.35
}

function daze(sim: Sim, r: Robbing, long: number) {
  begin(r, 'dizzy')
  r.daze = long
  r.taken = 0
  sim.happen('dizzy', r.a)
}

/** Whether the player can be struck at all: not while they are still getting over the last. */
export const open = (sim: Sim): boolean => sim.shield <= 0 && sim.grace <= 0 && !sim.away && !sim.blown && sim.oof === null && sim.player.mood !== 'fallen'

/** Where a blow strikes from: from where it began, unless the body goes with it. */
const origin = (r: Robbing) => (r.move.goes || r.move.leaps ? r.a : r.from)
/** Whether a shape of a robber's is over the player's feet, or as near to it as slack. */
const over = (sim: Sim, r: Robbing, s: Shape, at: { x: number; y: number }, slack: number) => covers(s, r.way, sim.player.x - at.x, sim.player.y - at.y, slack)
/** How much of the player counts, about the middle of their feet. */
const FEET = 0.16

/** Whether a robber's blow is about to land on the player, so that a blow of theirs would answer it. */
export function landing(sim: Sim, r: Robbing): boolean {
  if (r.got) return false
  if (r.doing === 'wind') return r.t > r.kind.move.windup - ANSWER && over(sim, r, r.move.ground(r.go), r.a, 0.55)
  if (r.doing !== 'strike') return false
  // The safe is answered as it comes, wherever it is by then.
  if (r.move.goes) { const d = Math.hypot(sim.player.x - r.a.x, sim.player.y - r.a.y); return d < 0.8 + (r.move.goes / r.move.lasts) * 0.24 }
  const now = r.t / r.move.lasts
  return [0, 0.08, 0.16, 0.24].some(later => { const t = now + later / r.move.lasts, s = t < 1 ? r.move.strikes(t, r.go) : null; return !!s && over(sim, r, s, origin(r), 0.4) }) || (!!r.move.leaps && over(sim, r, r.move.ground(r.go), r.from, 0.5))
}

/** The player has struck just as a blow was landing: it comes to nothing, and whoever dealt it is dizzy for good while. */
export function answered(sim: Sim, night: Night, r: Robbing) {
  sim.happen('parry', r.a)
  sim.freeze = 0.14
  r.a.vx = r.a.vy = 0
  daze(sim, r, r.move.dizzy + 0.7)
  // The same blow doesn't tell twice.
  sim.hitBy.set(r.a.id, sim.blows)
  hurt(sim, night, r)
}

function hurt(sim: Sim, night: Night, r: Robbing) {
  if (--r.hearts > 0) return
  give(sim, night, r)
  says(sim, night, r, 'beaten')
  night.beaten(sim, r)
  kill(sim, r.a)
}

/** The player's blow has touched it (Sim.happen, 'hit'), which has already thrown it back a good way. */
export function struck(sim: Sim, night: Night, r: Robbing) {
  const { a } = r, still = () => { a.kx = a.ky = 0 }
  a.stun = 0
  const was = r.doing, thief = was === 'thief'
  if (was === 'lurk') { still(); reveal(sim, night, r) }
  hurt(sim, night, r)
  if (r.hearts <= 0) return
  if (thief) { says(sim, night, r, 'caught'); give(sim, night, r); a.kx *= 0.4; a.ky *= 0.4; daze(sim, r, 1.7) }
  // Only the frail are touched while they wind up: from the others it glances off (the sweep of a blow looks at poise).
  else if (was === 'wind') { still(); daze(sim, r, 1.2) }
  else if (was === 'dizzy') {
    // It stays within reach of the next, until it has had as many as it can take at once.
    if (++r.taken < RUN_OF) { a.kx *= 0.28; a.ky *= 0.28; r.daze = Math.max(r.daze, r.t + 0.5) }
    else { a.kx *= 1.35; a.ky *= 1.35; sim.happen('flung', a); reel(r, 0.7) }
  } else if (was !== 'lurk') reel(r, 0.45)
}
function reel(r: Robbing, long: number) {
  // It comes back wanting its turn, with its teeth set.
  r.guard = long + 2.2
  begin(r, 'reel')
  r.a.stun = r.daze = long
  r.cool = 0
}

/** Whatever it has goes back where it belongs. */
function give(sim: Sim, night: Night, r: Robbing) {
  if (r.asked || r.loot) night.back(sim, r)
  r.loot = null
  r.asked = false
}

function reveal(sim: Sim, night: Night, r: Robbing) {
  r.a.name = r.kind.name
  begin(r, 'spot')
  sim.happen('pop', r.a)
  says(sim, night, r, 'spot')
}

function think(sim: Sim, night: Night, r: Robbing, dt: number) {
  const { a, kind, move } = r, p = sim.player, dx = p.x - a.x, dy = p.y - a.y, d = Math.hypot(dx, dy), t = a.traits!
  r.t += dt
  r.cool -= dt
  if (r.guard > 0 && (r.guard -= dt) <= 0 && r.doing === 'stalk') t.poise = 0.35
  if (a.stun > 0) a.stun -= dt
  const here = night.idle < THERE && !sim.away, stand = (grip = 12) => drive(sim, a, 0, 0, dt, grip)
  const face = (fast = 10) => { a.facing += turnTo(a.facing, Math.atan2(dy, dx)) * (1 - Math.exp(-fast * dt)) }
  /** Goes a way at so much of its pace. */
  const go = (x: number, y: number, pace: number) => { t.pace = pace; run(sim, a, x, y, dt) }
  switch (r.doing) {
    case 'lurk':
      stand()
      if (d < 2.5 && open(sim) && here) reveal(sim, night, r)
      return
    case 'spot':
      stand()
      face()
      if (r.t > 1.1) { begin(r, 'stalk'); r.cool = 0.5 }
      return
    case 'stalk': {
      if (night.faint !== null) { stand(); face(4); return }
      if (night.over || night.safe(sim, a.x, a.y)) { begin(r, 'leave'); return }
      r.lost = d > 11 ? r.lost + dt : 0
      // Nor does it stand for ever where it can't get at anybody.
      if (r.lost > 4 || (r.t > 22 && d > 5)) { begin(r, 'leave'); return }
      // Whoever may not be there at all is let be.
      if (!here) {
        if (!r.bored) { r.bored = true; night.say(a, pick(sim, NOBODY)) }
        if (d < 3.4) { const [x, y] = wayOut(sim, a, p); go(x, y, 0.4) } else { stand(); face(4) }
        return
      }
      r.bored = false
      const [least, most] = move.begins, busy = night.robbers.some(o => o !== r && (o.doing === 'wind' || o.doing === 'strike')) || !open(sim)
      if (d < most && d > least * 0.7 && !busy && r.cool <= 0 && Math.abs(lift(sim, a) - lift(sim, p) + p.z) < 0.3 && a.z < 0.05 && wayClear(sim, a, p.x, p.y) && (!move.beside || Math.abs(dy) < Math.abs(dx) * 0.9 || r.cool < -1.6)) {
        begin(r, 'wind')
        r.got = false
        r.way = Math.atan2(dy, dx)
        r.side = sim.random() < 0.5 ? 1 : -1
        sim.happen('windup', a)
        return
      }
      // Waiting its turn it keeps its distance, and goes round; else it comes on, or if it needs a little room, gives some.
      const wait = busy ? 3.1 : r.cool > 0 ? Math.max(1.9, (least + most) / 2) : (least + most) / 2
      if (d > (busy || r.cool > 0 ? wait + 0.7 : Math.min(wait + 0.7, most * 0.9))) {
        if (d > 4.5) { const [x, y] = pursue(sim, a, dt); go(x, y, kind.pace) }
        else go(move.beside ? p.x - Math.sign(dx || 1) * wait - a.x : dx, move.beside ? dy : dy, kind.pace)
      } else if (d < Math.min(wait, busy ? 2.6 : least)) { const [x, y] = wayOut(sim, a, p); go(x, y, Math.min(0.7, kind.pace)); face(20) }
      else if (move.beside && Math.abs(dy) > 0.5) { drive(sim, a, 0, Math.sign(dy) * WALK * Math.min(0.6, kind.pace), dt, 10); face(20) }
      else { drive(sim, a, (-dy / d) * r.side * 1.1, (dx / d) * r.side * 1.1, dt, 8); face(20) }
      return
    }
    case 'wind': {
      if (!here) { begin(r, 'stalk'); return }
      const at = r.t / kind.move.windup
      if (at < SET) { r.way += turnTo(r.way, Math.atan2(dy, dx)) * (1 - Math.exp(-12 * dt)); r.go = Math.max(1.2, Math.min(3.3, d + 0.25)) }
      a.facing = r.way
      if (move.circles && at < SET) {
        // Round the player, wherever they go, until it has made up its mind.
        const round = Math.atan2(-dy, -dx) + r.side * 0.55, x = p.x + Math.cos(round) * move.circles - a.x, y = p.y + Math.sin(round) * move.circles - a.y, far = Math.hypot(x, y) || 1, pace = Math.min(WALK * 1.35, far * 9)
        drive(sim, a, (x / far) * pace, (y / far) * pace, dt, 14)
      } else stand(16)
      if (r.t - dt < kind.move.windup - ANSWER && r.t >= kind.move.windup - ANSWER) sim.happen('glint', a)
      if (at < 1) return
      begin(r, 'strike')
      r.from = { x: a.x, y: a.y }
      if (move.leaps) a.vz = (GRAVITY * move.lasts * 0.86) / 2
      sim.happen('strike', a)
      return
    }
    case 'strike': {
      const at = r.t / move.lasts, pace = move.goes ? move.goes / move.lasts : move.leaps && a.z > 0.02 ? r.go / (move.lasts * 0.86) : 0
      if (pace) { a.vx = Math.cos(r.way) * pace; a.vy = Math.sin(r.way) * pace }
      drive(sim, a, Math.cos(r.way) * pace, Math.sin(r.way) * pace, dt, 30)
      a.facing = r.way
      const s = at < 1 && !r.got ? move.strikes(at, r.go) : null
      if (s && over(sim, r, s, origin(r), FEET) && open(sim) && !(move.clear && p.z > move.clear)) {
        r.got = true
        night.touched(sim, r)
      }
      if (at < 1) return
      if (!r.got) { daze(sim, r, move.dizzy); return }
      if (r.asked || r.loot) begin(r, 'thief')
      else { begin(r, 'rest'); r.daze = 0.9 }
      return
    }
    case 'rest':
    case 'reel':
    case 'dizzy':
      stand(r.doing === 'reel' ? 6 : 10)
      if (r.t > r.daze) { const rested = r.doing === 'dizzy'; begin(r, 'stalk'); if (rested) r.cool = 0.5 + sim.random() * 0.5 }
      return
    case 'thief': {
      // Empty pockets are no reason to run.
      if (!r.asked && !r.loot) { begin(r, 'rest'); r.daze = 0.6; return }
      // Laid hold of, it gives up what it has as well as struck.
      if (d < 0.35 + move.girth[0] * 0.5 && r.t > 0.9 && sim.oof === null) { says(sim, night, r, 'caught'); give(sim, night, r); sim.happen('caught', a); daze(sim, r, 1.5); return }
      if (d > AWAY || r.t > LONG) { night.gone(sim, r); remove(sim, a); return }
      const [x, y] = wayOut(sim, a, p)
      // It runs, and has to get its breath, over and over; the slowest of them doesn't bother.
      const pant = kind.pace > 0.6 && r.t % 3.9 > 2.9
      if (pant && (r.t - dt) % 3.9 <= 2.9) sim.happen('pant', a)
      go(x, y, pant ? 0.55 : Math.min(1.08, kind.pace * 1.06))
      return
    }
    case 'leave': {
      if (d > AWAY - 2 || r.t > 12) { remove(sim, a); return }
      const [x, y] = wayOut(sim, a, p)
      go(x, y, Math.max(0.5, kind.pace * 0.8))
    }
  }
}

const NOBODY = ['Hello? Anybody in?', 'It is no fun if they do not move.', 'I shall wait. Robbing a statue is bad luck.', 'Asleep on their feet. Sweet, really.']

/** What a blow does to the player, all but the loss of a heart and of what is in their pockets. */
export function knock(sim: Sim, r: Robbing) {
  const p = sim.player, from = origin(r), d = Math.hypot(p.x - from.x, p.y - from.y), way = d > 0.2 ? Math.atan2(p.y - from.y, p.x - from.x) : r.way, to = r.move.pulls ? way + Math.PI : way
  if (r.move.heavy) { sprawl(sim, Math.cos(to), Math.sin(to)); return }
  if (r.move.roots) return
  p.kx = Math.cos(to) * (r.move.pulls ? 13 : 8)
  p.ky = Math.sin(to) * (r.move.pulls ? 13 : 8)
  if (sim.grounded(p)) p.vz = 2.6
}
