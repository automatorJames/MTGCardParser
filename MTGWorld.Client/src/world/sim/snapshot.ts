import { tileAt } from '../area.ts'
import { placeOf } from '../places/index.ts'
import { leave } from './places.ts'
import type { Sim } from '../sim.ts'
import { setFree, teleport } from './walk.ts'

// What is remembered of a game between one visit and the next, as json. Who roams the world is not: they are others each time.

export interface Snapshot {
  time: number
  /** Where the player is (Sim.where), and at what spot of it. */
  where: string
  at: [number, number]
  /** What was behind the door they are in, by its plan (Area.plan). Games older than the card shops of several rooms don't say. */
  plan?: string
  /** The names of the beaten, and of the insides whose chests stand open and whose are empty. */
  beaten: string[]
  opened: string[]
  emptied: string[]
  /** Whoever is one of a kind whom the player is just now up against. */
  against?: string
  /** Where they last stood firmly, in a dungeon. */
  firm?: [number, number]
  /** What each inside and each system has to remember, by its name. */
  insides: Record<string, unknown>
  systems: Record<string, unknown>
}

export function snapshot(sim: Sim): Snapshot {
  const insides: Record<string, unknown> = { ...sim.past }, systems: Record<string, unknown> = {}, p = sim.player
  for (const [key, { plan, area, actors }] of sim.insides) { const kept = plan.save?.(area, actors ?? []); if (kept !== undefined) insides[key] = kept }
  for (const s of sim.systems) { const kept = s.save?.(sim); if (kept !== undefined) systems[s.name] = kept }
  // In the air over a hole is no place to be found in.
  const [x, y] = p.z !== 0 || p.mood === 'fallen' ? [p.safeX, p.safeY] : [p.x, p.y]
  return { time: round(sim.time), where: sim.where, at: [round(x), round(y)], plan: sim.area.plan, ...(sim.area.deep && { firm: [round(p.safeX), round(p.safeY)] as [number, number] }), beaten: [...sim.beaten], opened: [...sim.opened], emptied: [...sim.emptied], against: sim.encounter?.foe.post ?? sim.against ?? undefined, insides, systems }
}
const round = (n: number) => Math.round(n * 100) / 100

/**
 * What was kept, set right by what the server knows: whoever is one of a kind and was beaten is beaten, though the page was closed before
 * it had heard. With no duel to be gone on with nobody is up against anyone, but in a dungeon, which sees to that itself (systems/deep.ts).
 */
export function settled(from: Snapshot | undefined, once: readonly string[], dueling: boolean): Snapshot | undefined {
  if (!from) return undefined
  const deep = !!from.against && (/^(dungeon|castle|hold)\//.test(from.against) || (from.against.startsWith('guardian/') && /^keep\//.test(from.where ?? ''))) && !once.includes(from.against)
  return { ...from, beaten: [...new Set([...from.beaten ?? [], ...once])], against: dueling || deep ? from.against : undefined }
}

/** Puts back what one place or system remembers. If it can make nothing of it, as of what an older game wrote, it begins anew: better that than a game that can't be opened again. */
export function recalled(what: string, load: () => void) { try { load() } catch (e) { console.error(`What ${what} remembered is lost.`, e) } }

/** The first half of taking up a game again, before there is anyone in the world. */
export function recall(sim: Sim, from: Snapshot) {
  sim.time = from.time
  for (const [to, names] of [[sim.beaten, from.beaten], [sim.opened, from.opened], [sim.emptied, from.emptied]] as const) for (const n of names ?? []) to.add(n)
  sim.against = from.against ?? null
  sim.past = { ...from.insides }
}

/** The second: goes in by the same doors as before, for as far as they are still there, and stands where the player stood. */
export function resume(sim: Sim, from: Snapshot) {
  const p = sim.player, steps = from.where ? from.where.split('/') : []
  for (let i = 0; i < steps.length; i += 2) {
    const site = sim.area.sites.find(s => s.kind === steps[i] && String(s.id) === steps[i + 1]), deep = sim.trail.length
    if (!site) break
    placeOf(site).enter(sim, site)
    if (sim.trail.length === deep) break
  }
  // Behind the third door of a town was a hall once, and the card shops had one room: who was in either is before that door now, or just inside.
  const old = from.plan === undefined && sim.where === from.where && sim.town ? sim.trail.at(-1)?.by.id : undefined
  if (old === 2) leave(sim)
  // A place that has been built anew since may have a wall there: then they stand at its door.
  // Below ground a bridge may be gone by now: then it is where they last had firm floor under them, or the way in; unless
  // the place has put them somewhere by itself, as on a platform that moves.
  const holds = (at?: [number, number]) => at && !(sim.area.deep && sim.area.deep.rock[tileAt(sim.area, ...at)] !== 0), { start } = sim.area
  const at = holds(from.at) ? from.at : holds(from.firm) && Math.hypot(p.x - start.x, p.y - start.y) < 2 ? from.firm : undefined
  if (sim.where === from.where && at && !(old === 0 && sim.area.shop)) teleport(sim, ...at)
  else if (!sim.trail.length && steps.length) {
    const first = sim.world.sites.find(s => s.kind === steps[0] && String(s.id) === steps[1])
    if (first) teleport(sim, first.ex, first.ey + 0.8)
  }
  setFree(sim)
  // Nobody stands over them as they come back.
  sim.mobs = sim.mobs.filter(a => a.post || Math.hypot(a.x - p.x, a.y - p.y) > 9)
  if (!sim.trail.length) sim.actors = sim.mobs
  sim.wants = []; sim.happenings = []; sim.notice = null
  p.stride = 0
}
