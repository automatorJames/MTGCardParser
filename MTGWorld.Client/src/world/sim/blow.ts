import { GRIT, PERSON } from '../mobs.ts'
import { type Actor, type Interest, isActor, SLASH, slashFrame, sweptTo, turnTo } from './types.ts'
import { grounded, lift } from './body.ts'
import { enter, reachOut } from './places.ts'
import { stir, stop, visit } from './walk.ts'
import type { Sim } from '../sim.ts'

// The player's blow, and what it does to whoever it touches.

/** A blow may cut the last one short and start over, as fast as anyone can press, so that it can be played like an instrument. But no one is struck more often than this, however fast it goes. */
const SWING_EVERY = 0.06, STRUCK_EVERY = 0.3
/** How far behind or before its middle a mob is struck, for one of the player's size. How wide and tall it is to a blow is its girth: its body, without what it holds or wears on its head. */
const DEEP = 0.6

/** The ambusher now springing at the player, which can be parried, if there is one. */
export function ambusher(sim: Sim): Actor | null {
  const p = sim.player
  return sim.actors.find(a => a.traits?.behavior === 'ambush' && a.mood === 'chase' && Math.hypot(a.x - p.x, a.y - p.y) < 4.5) ?? null
}

/** Strikes at what is in front of the player, who may go on turning the blow about while it lasts. It wounds nothing: it throws back and stuns, and only for a while. But an ambusher is met in its leap, wherever it comes from, and that is the end of it. */
export function swing(sim: Sim, toward?: number) {
  const p = sim.player
  // No blades are drawn in town.
  if (sim.calm) { reachOut(sim, toward); return }
  if (sim.encounter || sim.blown || sim.oof !== null || p.mood === 'fallen' || sim.sinceSwing < SWING_EVERY) return
  stir(sim)
  // Only one that isn't cut out of another can parry, or hammering away would always do it.
  const fresh = sim.sinceSwing >= SLASH.time, foe = fresh ? ambusher(sim) : null
  const follows = sim.sinceSwing < sim.measure
  sim.streak = follows ? sim.streak + 1 : 0
  sim.sweepWay = follows && sim.sweepWay === 1 ? -1 : 1
  sim.blows++
  if (fresh) { sim.sinceFirst = 0; sim.struck.clear(); sim.hitBy.clear() }
  sim.sinceSwing = 0
  if (foe) toward = Math.atan2(foe.y - p.y, foe.x - p.x)
  if (toward !== undefined) p.facing = toward
  sim.swungAt = p.facing
  sim.happen('swing', p)
  sim.steady = !!foe
  if (foe) {
    sim.happen('parry', foe)
    kill(sim, foe)
    sim.freeze = 0.12
    sim.grace = Math.max(sim.grace, 0.8)
  }
}

/** Strikes whoever the slash is touching at this moment of its sweep, once each. */
export function sweep(sim: Sim) {
  const frame = slashFrame(sim.sinceSwing), to = sweptTo(frame), p = sim.player
  if (!frame) return
  const touched = (x: number, y: number) => {
    const off = turnTo(sim.swungAt, Math.atan2(y - p.y, x - p.x)) * sim.sweepWay
    return Math.hypot(x - p.x, y - p.y) < SLASH.reach + 0.3 && off > -SLASH.half - 0.25 && off < to + 0.25
  }
  for (const s of sim.systems) s.struck?.(sim, touched)
  for (const a of sim.actors) {
    if (!a.traits || a.mood === 'hidden' || a.mood === 'fallen' || sim.hitBy.get(a.id) === sim.blows || sim.time < (sim.struck.get(a.id) ?? 0) || !slashed(sim, a, to)) continue
    // Once to a blow; and by a run of them, no sooner again than so.
    sim.struck.set(a.id, sim.time + STRUCK_EVERY)
    sim.hitBy.set(a.id, sim.blows)
    if (a.traits.behavior === 'flee') { bounce(sim, a); continue }
    const give = 1 - a.traits.poise
    if (give <= 0) { sim.happen('block', a); continue }
    const dx = a.x - p.x, dy = a.y - p.y, away = Math.hypot(dx, dy) > 0.01 ? Math.atan2(dy, dx) : sim.swungAt
    a.kx = Math.cos(away) * (5 + give * 7)
    a.ky = Math.sin(away) * (5 + give * 7)
    a.stun = (0.5 + give * 1.3) * sim.kit.stun
    // Every blow counts, however soon after the last, and before long it has had enough.
    if (a.traits.behavior === 'roam' && !a.fedUp && a.numb <= 0) {
      a.grit ||= GRIT[Math.floor(sim.random() * GRIT.length)]
      a.fedUp = --a.grit === 0
    }
    sim.freeze = 0.05
    sim.happen('hit', a)
  }
}

/** How fast a courier is thrown by a blow, and how high it hops for it. */
const BOUNCE = { far: 17, up: 5 }
/** A blow does nothing to a courier but send it on its way: it bounces off like a ball, away from the slash, lands running, and is only the harder to catch. */
function bounce(sim: Sim, a: Actor) {
  const dx = a.x - sim.player.x, dy = a.y - sim.player.y, away = Math.hypot(dx, dy) > 0.01 ? Math.atan2(dy, dx) : sim.swungAt
  a.kx = Math.cos(away) * BOUNCE.far
  a.ky = Math.sin(away) * BOUNCE.far
  if (grounded(sim, a)) a.vz = BOUNCE.up
  a.facing = away
  // One that lay on its face or stood about is on its feet again at once.
  a.fled = true
  a.stun = 0
  if (a.mood !== 'bolt' && a.mood !== 'squeeze') { a.mood = 'flee'; a.timer = 1.7 + sim.random() * 1.7 }
  sim.happen('bounce', a)
}

/**
 * Whether the slash, so far round, is seen to touch a mob. Mobs are drawn as upright cards and the slash lies flat, so
 * this carries each point of the slash along the line of sight to the mob's card, and asks whether it falls on its body.
 */
export function slashed(sim: Sim, a: Actor, to: number): boolean {
  const p = sim.player, dx = a.x - p.x, dy = a.y - p.y, d = Math.hypot(dx, dy)
  if (d > 4) return false
  const [front, side, high] = a.traits?.girth ?? PERSON, half = (Math.abs(Math.cos(a.facing)) > Math.abs(Math.sin(a.facing)) * 0.9 ? side : front) * a.size, tall = high * a.size, deep = 0.2 + DEEP * a.size
  return crosses(sim, { x: a.x, y: a.y, up: lift(sim, a), half, tall, deep }, to)
}

/** What the slash may meet: where its middle stands, how high its foot is, how wide it is to each side, how tall, and how near its middle the blow has to be from north to south. low is how far below its foot it is still seen, for a thing that is as deep as it is wide. */
export interface Mark { x: number; y: number; up: number; half: number; tall: number; deep: number; low?: number }

/** Whether the slash, so far round, is seen to touch something that stands there. */
export function crosses(sim: Sim, a: Mark, to: number): boolean {
  const p = sim.player, dx = a.x - p.x, dy = a.y - p.y, d = Math.hypot(dx, dy), { half, tall, deep, low = 0 } = a
  // A tall mob standing well behind the player covers the slash on the screen, but isn't struck by it. One a little behind is, if an end of the slash reaches it.
  if (d > 0.3 && Math.abs(turnTo(sim.swungAt, Math.atan2(dy, dx))) > SLASH.half + 0.35 + Math.asin(Math.min(1, half / d))) return false
  const up = lift(sim, p) - a.up + SLASH.up
  for (let r = SLASH.inner; r <= SLASH.reach + 0.001; r += (SLASH.reach - SLASH.inner) / 6)
    for (let w = -SLASH.half; w <= to + 0.001; w += SLASH.half / 10) {
      // Towards its ends the slash is drawn only far out; there is nothing of it close to the player there.
      if (Math.abs(w) > 1 && r < 1) continue
      const x = Math.cos(sim.swungAt + w * sim.sweepWay) * r, y = Math.sin(sim.swungAt + w * sim.sweepWay) * r, at = up + (dy - y) * sim.slope
      // Heads far in front of the slash cross it on the screen too, but no one takes that for a touch.
      if (Math.abs(x - dx) < half && Math.abs(dy - y) < deep && at > -low && at < tall) return true
    }
  return false
}

/** Ends a mob for good, and if it had a post, it is remembered. */
export function kill(sim: Sim, a: Actor) {
  if (a.post) sim.beaten.add(a.post)
  sim.happen('die', a)
  remove(sim, a)
}

export function remove(sim: Sim, a: Actor) {
  for (const from of new Set([sim.mobs, sim.actors])) {
    const i = from.indexOf(a)
    if (i >= 0) from.splice(i, 1)
  }
  if (sim.guard === a) sim.guard = null
  if (sim.errand === a) stop(sim)
}

/** The one button for doing things: it strikes at a mob within reach, or else enters or challenges what is near, or else strikes. */
export function act(sim: Sim, toward?: number, at: Interest | null = null) {
  if (!sim.encounter) for (const s of sim.systems) if (s.act?.(sim, toward, at)) return
  // In town it walks up to whoever is pointed at, as a click on them does, if they are out of reach, or somebody else is within it.
  if (sim.calm && at && at !== sim.target && (!sim.target || isActor(at))) { visit(sim, at); return }
  if (sim.calm) { reachOut(sim, toward); return }
  if ((sim.guard || sim.near) && !pressed(sim) && !ambusher(sim)) enter(sim)
  else swing(sim, toward)
}

/** Whether there is a mob within reach of a blow. */
export const threatened = (sim: Sim): boolean => sim.actors.some(a => inReach(sim, a))
const inReach = (sim: Sim, a: Actor) => !!a.traits && a.traits.behavior !== 'guard' && a.mood !== 'hidden' && a.stun <= 0 && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < SLASH.reach + a.size * 0.3
/** Whether one of them has an eye on the player, which goes before anything else the button might do. One that only stands about is no reason not to talk to whoever it stands behind. */
export const pressed = (sim: Sim): boolean => sim.actors.some(a => inReach(sim, a) && a.mood !== 'idle' && a.mood !== 'home')
