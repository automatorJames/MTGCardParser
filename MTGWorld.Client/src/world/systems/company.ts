import { tileAt, wetAt } from '../area.ts'
import { calledFirst, COMFORT, FRIGHT, type Habit, HABITS, habitOf, JOY } from '../company/habits.ts'
import { pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import { type Actor, isActor, SURFACE } from '../sim/types.ts'
import type { System } from './system.ts'

/** How large it is beside one of its kind; how far behind the player it comes, and at how many tiles a second at most; how far off it gives up and is suddenly there. */
const SIZE = 0.5, BEHIND = 1.15, FAST = 8, LOST = 13
/** How near the player it must be to be petted, and for how many seconds they must have stood still; and how long before it has a mind to do something of its own. */
const REACH = 1.7, STILL = 0.6, BORED = 4

export interface Company extends System {
  /** The look of the creature it is a small one of, or null, and what it is called. */
  look: string | null
  called: string
  pet: Actor | null
  /** What it is doing just now, if it isn't walking. */
  doing: Habit | 'sit' | 'hide' | 'joy' | null
  /** Where it has something to do for the player that can't wait (systems/talents.ts): where to be, how high, how fast it gets there, and which way to look from there. */
  lead: { x: number; y: number; z?: number; fast?: number; face?: number } | null
  /** Has one come along, or none; it keeps the name it had if it has been along before. */
  choose(sim: Sim, look: string | null): void
  call(name: string): void
}
export const companyOn = (sim: Sim): Company => sim.system<Company>('company')

/** A small one of a kind the player has beaten often enough, trotting along behind. It goes exactly where they went, and so jumps where they jumped, a moment later. */
export function company(): Company {
  /** Where the player has been of late, and how far they had walked by then; how far along that it has come; and in whose midst it is, as it goes where the player does. */
  let crumbs: { x: number; y: number; z: number; d: number }[] = [], at = 0, among: Actor[] | null = null
  let still = 0, bored = BORED, left = 0, spot: { x: number; y: number } | null = null, spoke = 0, hops = 0, settled = false
  const names: Record<string, string> = {}

  const leave = () => { if (among && me.pet) { const i = among.indexOf(me.pet); if (i >= 0) among.splice(i, 1) } among = null }
  /** Puts it down beside the player, wherever they have come to. */
  const arrive = (sim: Sim) => {
    leave()
    const p = sim.player
    crumbs = [{ x: p.x, y: p.y, z: p.z, d: 0 }]
    at = -BEHIND
    me.doing = spot = me.lead = null
    if (!me.look) { me.pet = null; return }
    if (me.pet?.look !== me.look) me.pet = Object.assign(actor(sim, me.look, sim.color, me.called, null, p.x, p.y), { size: SIZE, mind: think })
    const { pet } = me
    Object.assign(pet, { name: me.called, x: p.x, y: p.y, z: 0, vx: 0, vy: 0, stun: 0, mood: 'idle' })
    for (const [x, y] of [[0.8, 0.2], [-0.8, 0.2], [0, 0.7], [0, -0.7]]) if (open(sim, p.x + x, p.y + y)) { pet.x += x; pet.y += y; break }
    among = sim.actors
    among.push(pet)
  }
  const open = (sim: Sim, x: number, y: number) => { const a = sim.area, k = tileAt(a, x, y), here = tileAt(a, sim.player.x, sim.player.y); return !a.blocked[k] && !a.hurdle[k] && a.level[k] === a.level[here] && !wetAt(a, x, y) && x > 0.5 && y > 0.5 && x < a.w - 0.5 && y < a.h - 0.5 }
  /** Where on the way it is to be, so far along. */
  const along = (d: number) => {
    while (crumbs.length > 2 && crumbs[1].d < d) crumbs.shift()
    const [a, b = a] = crumbs, t = b.d > a.d ? Math.max(0, Math.min(1, (d - a.d) / (b.d - a.d))) : 0
    return { x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t, z: a.z + (b.z - a.z) * t }
  }
  const speak = (sim: Sim, lines: readonly string[], sure = false) => {
    if (sim.speech || (!sure && sim.time - spoke < 24)) return
    spoke = sim.time
    say(sim, me.pet!, pick(sim.random, lines))
  }
  const chaser = (sim: Sim) => sim.actors.find(a => a.mood === 'chase' && a.traits && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < 7)

  function think(sim: Sim, a: Actor, dt: number) {
    const p = sim.player, last = crumbs[crumbs.length - 1], step = Math.hypot(p.x - last.x, p.y - last.y), was = { x: a.x, y: a.y }
    if (step > 0.08) crumbs.push({ x: p.x, y: p.y, z: Math.max(0, p.z), d: last.d + step })
    const far = crumbs[crumbs.length - 1].d
    still = Math.hypot(p.vx, p.vy) > 0.4 || sim.path.length ? 0 : still + dt
    if (Math.hypot(p.x - a.x, p.y - a.y) > LOST) { arrive(sim); sim.happen('poof', a); return }
    const foe = chaser(sim), gap = far - BEHIND - at
    let goal: { x: number; y: number }, fast = FAST, hop = 0
    if (me.lead) {
      me.doing = spot = null
      goal = me.lead
      fast = me.lead.fast ?? FAST
      hop = me.lead.z ?? 0
      at = Math.max(at, far - BEHIND)
      along(at)
      bored = BORED
    } else if (still && foe) {
      // Whoever comes, the player is between them.
      if (me.doing !== 'hide') { me.doing = 'hide'; speak(sim, FRIGHT) }
      const d = Math.hypot(p.x - foe.x, p.y - foe.y) || 1
      goal = { x: p.x + ((p.x - foe.x) / d) * 0.75, y: p.y + ((p.y - foe.y) / d) * 0.75 }
      if (!open(sim, goal.x, goal.y)) goal = a
    } else if (gap > 0.05) {
      if (me.doing && me.doing !== 'joy') me.doing = null
      spot = null
      settled = true
      bored = BORED
      at += Math.min(gap, Math.max(gap * 5, 1.5) * dt)
      const c = along(at)
      goal = c
      hop = Math.hypot(c.x - a.x, c.y - a.y) < 0.5 ? c.z : 0
    } else {
      if (me.doing === 'hide') me.doing = null
      bored -= dt
      left -= dt
      if (bored <= 0 && !me.doing) { me.doing = sim.random() < 0.6 ? habitOf(me.look!) : 'sit'; left = me.doing === 'naps' ? 14 : 4 + sim.random() * 3; spot = null; sim.happen('habit', a); if (sim.random() < 0.45 && me.doing !== 'sit') speak(sim, HABITS[me.doing as Habit].does) }
      else if (me.doing && left <= 0) { me.doing = null; bored = BORED * (0.6 + sim.random()) }
      if (me.doing === 'circles') { const way = Math.atan2(a.y - p.y, a.x - p.x) + 0.7; goal = { x: p.x + Math.cos(way) * 1.1, y: p.y + Math.sin(way) * 1.1 }; fast = 4 }
      else {
        // It pokes about near the player while there is nothing to do, on the side where it can be seen.
        if (!me.doing && !spot && (settled || sim.random() < dt * 0.5)) { const way = sim.random() * 3.6 - 0.2; settled = false; spot = { x: p.x + Math.cos(way) * 1.2, y: p.y + Math.sin(way) * 1.2 } }
        goal = me.doing ? a : (spot ?? a)
        fast = 1.6
        if (spot && Math.hypot(spot.x - a.x, spot.y - a.y) < 0.15) spot = null
      }
      if (goal !== a && !open(sim, goal.x, goal.y)) { goal = a; spot = null }
      if (me.doing === 'hops') hop = Math.abs(Math.sin(sim.time * 5)) * 0.5
      if (me.doing === 'digs' && Math.floor(sim.time * 3) !== Math.floor((sim.time - dt) * 3)) sim.happen('scrabble', a)
    }
    if (me.doing === 'joy') { hop = Math.max(hop, Math.abs(Math.sin(sim.time * 7)) * 0.55); if ((hops -= dt) <= 0) me.doing = null }
    const dx = goal.x - a.x, dy = goal.y - a.y, d = Math.hypot(dx, dy), go = Math.min(d, fast * dt)
    if (d > 0.001) { a.x += (dx / d) * go; a.y += (dy / d) * go }
    a.vx = (a.x - was.x) / dt; a.vy = (a.y - was.y) / dt
    const v = Math.hypot(a.vx, a.vy)
    a.stride += v * dt * 1.7
    if (v > 0.4) a.facing = Math.atan2(a.vy, a.vx)
    else if (me.lead?.face !== undefined) a.facing = me.lead.face
    else if (me.doing === 'hide' && foe) a.facing = Math.atan2(foe.y - a.y, foe.x - a.x)
    else if (me.doing !== 'naps') a.facing = Math.atan2(p.y - a.y, p.x - a.x)
    a.z = wetAt(sim.area, a.x, a.y) ? Math.max(hop, SURFACE - 0.1 + Math.sin(sim.time * 3) * 0.04) : hop
  }
  /** Whether it can be petted: it is by the player, who is standing about with nothing else before them. */
  const near = (sim: Sim) => !!me.pet && still > STILL && !sim.encounter && !sim.speech && !sim.near && !sim.target && !sim.guard && !sim.threatened && me.doing !== 'hide' && Math.hypot(me.pet.x - sim.player.x, me.pet.y - sim.player.y) < REACH

  const me: Company = {
    name: 'company', look: null, called: '', pet: null, doing: null, lead: null,
    choose(sim, look) {
      if (look === me.look) return
      me.look = look
      me.called = look ? (names[look] ??= calledFirst(look)) : ''
      if (me.pet) sim.happen('poof', me.pet)
      arrive(sim)
      if (me.pet) sim.happen('poof', me.pet)
    },
    call(name) { if (!me.look) return; me.called = names[me.look] = name; if (me.pet) me.pet.name = name },
    begin(sim) { if (me.look) arrive(sim) },
    entered(sim) { if (me.look) arrive(sim) },
    // Those in the world may be sent away and called back, but it stays.
    step(sim) { if (me.pet && !sim.actors.includes(me.pet)) { among = sim.actors; among.push(me.pet) } },
    parted(sim, _, how, won) {
      if (!me.pet || how === 'loot') return
      if (won) { me.doing = 'joy'; hops = 2.6 }
      speak(sim, won ? JOY : COMFORT, true)
    },
    act(sim, toward, at) {
      // Pointing at somebody else is for them.
      if (!near(sim) || (at && isActor(at))) return false
      const { pet } = me, p = sim.player, way = Math.atan2(pet!.y - p.y, pet!.x - p.x)
      // Down a dungeon there are pots to break, so there it has to be pointed at.
      if (sim.area.kind === 'dungeon' && (toward === undefined || Math.abs(Math.atan2(Math.sin(way - toward), Math.cos(way - toward))) > 0.7)) return false
      sim.sinceReach = 0
      sim.reachedTo = p.facing = way
      me.doing = 'joy'; hops = 1
      sim.happen('pet', pet!)
      speak(sim, HABITS[habitOf(me.look!)].petted, true)
      return true
    },
    prompt: sim => (near(sim) && sim.area.kind !== 'dungeon' ? `Pet ${me.called}` : null),
    save: () => (me.look || Object.keys(names).length ? { look: me.look, names } : undefined),
    load(_, saved) { const s = saved as { look: string | null; names: Record<string, string> }; Object.assign(names, s.names); me.look = s.look; me.called = s.look ? names[s.look] ?? calledFirst(s.look) : '' },
  }
  return me
}
