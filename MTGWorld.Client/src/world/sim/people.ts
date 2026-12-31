import { Ground, tileAt } from '../area.ts'
import { type Behavior, rollMob, type Rolled, SET_NAMES, type Traits } from '../mobs.ts'
import { FULL } from '../season.ts'
import { placeOf } from '../places/index.ts'
import type { Actor, Look } from './types.ts'
import { within } from './places.ts'
import type { Sim } from '../sim.ts'

// Who there is in the world.

export function actor(sim: Sim, look: Look, region: number, name: string, traits: Traits | null, x: number, y: number): Actor {
  return {
    id: sim.nextId++, look, region, name, traits, size: traits?.size ?? 1, x, y, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0,
    facing: sim.random() * 6.28, stride: 0, mood: 'idle', timer: sim.random() * 3, stun: 0, numb: 0, grit: 0, fedUp: false, running: 0, gait: 'press', gaitPace: 1, gaitGoal: 1, gaitLeft: 0, route: [], replan: 0, nerve: 16 + sim.random() * 12, side: 1,
    hx: x, hy: y, tx: x, ty: y, bx: x, by: y, safeX: x, safeY: y, best: Infinity, round: false, vain: 0, antic: 'glare', anticWas: 'glare', variant: 0, lines: [], said: 0, waits: 0,
  }
}

/** Puts one mob into the overworld. as is what makes it unlike others of its sort. */
export function spawn(sim: Sim, behavior: Behavior, x: number, y: number, strength: number, region = sim.world.region[tileAt(sim.world, x, y)], as?: Partial<Rolled>): Actor {
  const t = { ...rollMob(behavior, region, strength, sim.random, 0, sim.released, { days: sim.day - sim.season.since, fours: sim.season.fours }), ...as }
  const a = actor(sim, t.look, region, t.name, t, x, y)
  if (behavior === 'ambush') { a.mood = 'hidden'; a.timer = 0 }
  if (behavior === 'guard') a.facing = Math.PI / 2
  sim.mobs.push(a)
  return a
}

/** How strong things are at a spot, from 1 to 5, give or take: the further from where the player began, the harder. */
export function hardnessAt(sim: Sim, x: number, y: number): number {
  const far = Math.hypot(x - sim.home.x, y - sim.home.y) / (sim.world.w * 0.6)
  return Math.max(1, Math.min(5, 1 + Math.floor(far * 3.2 + sim.random() * 1.6)))
}

/** Puts so many mobs of a behavior into the overworld by chance, so far apart from others and from where the player began, wherever fits says they may be, and as hard as it is there. */
export function scatter(sim: Sim, behavior: Behavior, count: number, apart: number, away: number, fits: (x: number, y: number) => boolean = () => true) {
  const { w, h, blocked, hurdle, sites } = sim.world
  for (let tries = 0, n = 0; tries < 30000 && n < count; tries++) {
    const x = Math.floor(sim.random() * w), y = Math.floor(sim.random() * h), k = y * w + x
    if (blocked[k] || hurdle[k] || !sim.reached[k] || !fits(x, y)) continue
    if (Math.hypot(x - sim.home.x, y - sim.home.y) < away) continue
    if (sites.some(s => Math.hypot(s.x - x, s.y - y) < 5)) continue
    if (sim.mobs.some(f => Math.hypot(f.x - x, f.y - y) < apart)) continue
    spawn(sim, behavior, x + 0.5, y + 0.5, hardnessAt(sim, x, y))
    n++
  }
}

/** Another set is out: from now on its creatures are met too. The first of them are there already, out of the player's sight, and more come from night to night. */
export function release(sim: Sim, released: number) {
  if (released <= sim.released) return
  sim.released = released
  sim.season = { ...sim.season, since: sim.day }
  turnOver(sim, 0.5)
}

/**
 * For whoever is trying things out: another set is the latest from now on, an earlier one too, and everybody who roams is what they would be with it out for a good while.
 * Those who are there for something stay, but are none of a set that isn't out.
 */
export function putAt(sim: Sim, released: number) {
  sim.released = released
  sim.season = { ...sim.season, since: sim.day - FULL }
  const late = (a: Actor) => !!a.traits?.set && SET_NAMES.indexOf(a.traits.set as never) > released
  const anew = () => {
    for (const a of [...sim.mobs]) {
      if (a.traits?.behavior !== 'roam' || a === sim.encounter?.foe) continue
      const shiny = a.post?.startsWith('shiny/')
      if (a.mind && !a.post && late(a)) { const t = rollMob('roam', a.region, a.traits.strength, sim.random, 0, released); Object.assign(a, { look: t.look, name: t.name, traits: t, size: t.size }) }
      if (a.mind || (shiny ? !late(a) : a.post)) continue
      sim.mobs.splice(sim.mobs.indexOf(a), 1)
      if (!shiny) spawn(sim, 'roam', a.hx, a.hy, hardnessAt(sim, a.hx, a.hy), a.region)
    }
  }
  anew()
  // As much for those who have been sent away for now.
  if (sim.banished) { const here = sim.mobs; sim.mobs = sim.banished; anew(); sim.banished = sim.mobs; sim.mobs = here }
}

/** Such a share of those who roam have gone, and others are in their places. Never where the player would see it, and none who are there for something. */
export function turnOver(sim: Sim, share: number) {
  for (const a of [...sim.mobs]) {
    if (a.traits?.behavior !== 'roam' || a.post || a.mind || sim.random() >= share || (sim.area === sim.world && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < 40)) continue
    sim.mobs.splice(sim.mobs.indexOf(a), 1)
    spawn(sim, 'roam', a.hx, a.hy, hardnessAt(sim, a.hx, a.hy), a.region)
  }
}

export function populate(sim: Sim) {
  const { w, h, sites, ground } = sim.world
  sim.reached = flood(sim)
  // Every place that matters has someone standing before it.
  for (const s of sites) {
    const g = placeOf(s).guard?.(sim, s, (x, y) => hardnessAt(sim, x, y))
    if (g) Object.assign(spawn(sim, 'guard', g.x, g.y, g.strength, s.region, g.as), { post: within('', s) })
  }
  // The beaten ones have been given their turn at the dice all the same, so that everyone else is where they would be.
  sim.mobs = sim.mobs.filter(a => !a.post || !sim.beaten.has(a.post))
  // Ambushers lie beside the roads, where people pass.
  const byRoad = (x: number, y: number) => {
    if (ground[y * w + x] !== Ground.Natural) return false
    for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (ground[(y + v) * w + x + u] === Ground.Road) return true
    return false
  }
  const many = (w * h) / 42000
  scatter(sim, 'ambush', Math.round(16 * many), 9, 14, byRoad)
  scatter(sim, 'flee', Math.round(5 * many), 12, 18)
  scatter(sim, 'roam', Math.round(85 * many), 6, 9)
}

export function flood(sim: Sim): Uint8Array {
  const { w, blocked } = sim.world
  const seen = new Uint8Array(blocked.length)
  // With the gates shut each land is a world of its own, and all of them are lived in.
  const todo = [sim.player, ...sim.world.sites.filter(s => s.kind === 'keep').map(s => ({ x: s.ex, y: s.ey }))].map(s => tileAt(sim.world, s.x, s.y))
  for (const k of todo) seen[k] = 1
  while (todo.length) {
    const k = todo.pop()!
    for (const n of [k - 1, k + 1, k - w, k + w]) if (n >= 0 && n < seen.length && !seen[n] && !blocked[n]) { seen[n] = 1; todo.push(n) }
  }
  return seen
}
