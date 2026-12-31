import { type Area, groundAt, type Site } from '../area.ts'
import { placeOf } from '../places/index.ts'
import { leadsTo } from '../rooms/index.ts'
import { slipAway } from './pursuit.ts'
import type { Sim } from '../sim.ts'
import { meet } from './meeting.ts'
import { recalled } from './snapshot.ts'
import { type Actor, type Interest, isActor, REACH_TIME, turnTo } from './types.ts'
import { voicesOf } from '../systems/voices.ts'
import { matterOf } from '../talk/matters.ts'
import { soulOf, soulsIn, type Spot, spotsBehind } from '../talk/who.ts'
import { setFree, stop } from './walk.ts'

// Going into places and coming out of them, and doing things with what is there.

/** Whether somebody has anything to say. */
export const talks = (a: Actor): boolean => a.lines.length > 0 || (!!a.soul && !a.serves)
/** How near one must be to talk to someone. */
const TALK = 1.3

/** Holds out a hand, and does what there is to do with whatever is in front of the player. */
export function reachOut(sim: Sim, toward?: number, to: Interest | null = sim.target) {
  const p = sim.player
  if (sim.sinceReach < REACH_TIME) return
  sim.sinceReach = 0
  sim.reachedTo = to ? Math.atan2(to.y - p.y, to.x - p.x) : (toward ?? p.facing)
  if (!to) return
  if (isActor(to)) {
    to.waits = 0
    const soul = soulOf(sim.world, to.soul), matter = soul && matterOf(sim, soul, to)
    if (matter) { say(sim, to, matter.says); matter.then?.(sim) }
    // Those who live in a town say what they know; everybody else, what they always say.
    else if (soul && to.said >= to.lines.length) say(sim, to, voicesOf(sim).speak(sim, soul))
    else say(sim, to, to.lines[to.said++ % to.lines.length])
  } else placeOf(to).enter(sim, to)
}

/** Reads the next of a thing's lines. */
export function lookAt(sim: Sim, to: Site) {
  if (!to.lines?.length) return
  const n = sim.told.get(to) ?? 0
  sim.told.set(to, n + 1)
  say(sim, to, to.lines[n % to.lines.length])
}

/** How long a card takes to rise out of a chest and fly to the player, in seconds: what it was is told as it gets there. */
export const FLIGHT = 1.7

/** Opens a chest, which stays open from then on. If its area has a prize, it goes to the player; or else the chest's line says what little is in it. One that is empty says so. */
export function openChest(sim: Sim, chest: Site) {
  const { where, area } = sim, open = sim.chestOpen, holds = area.prize !== undefined
  if (open || !holds) say(sim, chest, holds ? EMPTIED : chest.lines?.[0] ?? 'This chest is empty.')
  if (open) return
  sim.opened.add(where)
  sim.emptied.add(where)
  sim.happenAt('chest', chest)
  if (!holds) return
  say(sim, chest, 'There is a card in the chest!')
  sim.wants.push({ kind: 'found', rarity: area.prize!, place: area.prizeId ?? where, chest: where })
}
export const EMPTIED = 'This chest is empty. You have already taken what was in it.'

/** What was in a chest never got to the player, as the game's server didn't answer: it is shut again, with everything still in it. */
export function unopen(sim: Sim, where: string) { sim.opened.delete(where); sim.emptied.delete(where) }

/** Says something more over a chest the player has opened, if they are still at it, and not at another one by now. */
export function sayOfChest(sim: Sim, text: string, chest: Site | undefined) { if (chest && sim.speech?.of === chest) say(sim, chest, text) }

/** Nothing said is no speech, and no empty balloon either: whoever is spoken to and says nothing has an answer of their own coming (Fennel). */
export function say(sim: Sim, of: Interest, text: string) { sim.speech = text ? { of, text, left: 1.8 + text.length * 0.055 } : null }

/** Takes the player into an area by a site of the one they are in, before whose entrance they will stand when they leave it. actors is who is there. */
export function go(sim: Sim, by: Site, into: Area, actors: Actor[] = []) {
  slipAway(sim)
  sim.trail.push({ area: sim.area, actors: sim.actors, by })
  arrive(sim, into, actors)
}

/** Takes the player into what lies behind a door or down a hole, which is as they left it if they have been there. */
export function goInside(sim: Sim, by: Site) {
  const key = within(sim.where, by)
  let inside = sim.insides.get(key)
  if (!inside) {
    const plan = leadsTo(sim, by), area = plan.make(sim, by)
    area.plan = plan.name
    sim.insides.set(key, (inside = { plan, area, actors: null }))
  }
  const { plan, area } = inside, fresh = !inside.actors, actors = inside.actors ?? plan.people?.(sim, area, by) ?? []
  if (plan.lasting) inside.actors = actors
  if (fresh && sim.past[key] !== undefined) { recalled(key, () => plan.load?.(sim, area, actors, sim.past[key])); delete sim.past[key] }
  go(sim, by, area, actors)
}

/** What a place within another is called in what is remembered: the way to it, by the kinds and numbers of its doors. */
export const within = (where: string, by: Site): string => `${where && `${where}/`}${by.kind}/${by.id}`

/** Goes out of the house, the town or the dungeon the player is in, from wherever in it they are, to where they came in from, which is just as it was. */
export function leave(sim: Sim) {
  if (sim.encounter) return
  const out = sim.trail.pop()
  if (out) arrive(sim, out.area, out.area === sim.world ? sim.mobs : out.actors, out.by.ex, out.by.ey + (out.area === sim.world ? 0.8 : 0.35), Math.PI / 2)
}

/** Knows everybody in a town or a house of one for who they are. */
function know(sim: Sim) {
  const by = sim.trail.at(-1)?.by, spots: Spot[] = by?.kind === 'town' ? ['street'] : by?.kind === 'door' && sim.trail.length === 2 ? spotsBehind(by.id) : [], { town } = sim
  if (!town) return
  const souls = spots.flatMap(s => soulsIn(sim.world, town.id, s))
  for (const a of sim.actors) a.soul ??= souls.find(s => s.name === a.name && s.look === a.look)?.id
}

function arrive(sim: Sim, area: Area, actors: Actor[], x?: number, y?: number, facing?: number) {
  move(sim, area, x, y, facing)
  sim.actors = actors
  know(sim)
  if (!sim.calm) sim.grace = 2
  for (const s of sim.systems) s.entered?.(sim, area)
  // What they have put there may stand where the player does.
  setFree(sim)
}

/** Challenges the guard, or enters the site, that the player stands before. */
export function enter(sim: Sim) {
  if (sim.calm) { reachOut(sim); return }
  const s = sim.near, place = s && placeOf(s), guard = sim.guard ?? (place?.held ? guardOf(sim, s!) : null)
  if (guard) meet(sim, guard, 'challenge')
  else if (s) place!.enter(sim, s)
}

/** Whoever stands guard over a site, unless they have been beaten. */
export const guardOf = (sim: Sim, site: Site): Actor | null => { const post = within('', site); return sim.actors.find(a => a.post === post) ?? null }

export function move(sim: Sim, area: Area, x = area.start.x, y = area.start.y, facing = area.kind === 'world' ? Math.PI / 2 : -Math.PI / 2) {
  sim.area = area
  const p = sim.player
  p.x = p.safeX = x
  p.y = p.safeY = y
  p.vx = p.vy = p.vz = p.kx = p.ky = p.z = 0
  sim.blown = sim.oof = null
  p.facing = facing
  sim.near = sim.guard = sim.target = sim.speech = sim.coast = null
  stop(sim)
  sim.course = { x: 0, y: 0 }
  // A moment to see where one has come out, as the cursor is still wherever it was.
  sim.freeze = 0.3
  sim.version++
}

/** What is within reach, doing what the player was sent to do there, and walking out of a town across its edge. */
export function look(sim: Sim, aim?: number) {
  const p = sim.player
  const about: Site[] = []
  // Nobody reaches from one story to the other.
  const { area } = sim, apart = (x: number, y: number) => !!area.stairs && Math.abs(groundAt(area, x, y) - groundAt(area, p.x, p.y)) > 2.5
  let near: Site | null = null, best = Infinity
  for (const s of sim.area.sites) {
    // A thing can be reached from all round it, and anywhere else only from in front.
    const { around, reach = 1 } = placeOf(s), d = Math.hypot((around ? s.x : s.ex) - p.x, (around ? s.y : s.ey) - p.y), far = s.reach ?? reach
    if (d >= far || apart(s.ex, s.ey)) continue
    about.push(s)
    if (d < best) { near = s; best = d }
  }
  sim.near = near
  sim.guard = sim.actors.find(a => a.traits?.behavior === 'guard' && Math.hypot(a.x - p.x, a.y - p.y) < 1.2 + Math.max(a.size * 0.3, a.traits.girth[0] * 0.7)) ?? null
  sim.target = null
  if (sim.calm) {
    // In front is where the player points, or failing that where they face.
    const before = (at: number | undefined): Interest | null => {
      if (at === undefined) return null
      let found: Interest | null = null, least = Infinity
      // Whoever serves at something is dealt with there, whatever they have to say.
      for (const o of [...sim.actors.filter(a => talks(a) && !a.serves && !apart(a.x, a.y)), ...about]) {
        const d = Math.hypot(o.x - p.x, o.y - p.y), off = Math.abs(turnTo(at, Math.atan2(o.y - p.y, o.x - p.x)))
        if ((isActor(o) && d > TALK) || off > 1.2) continue
        if (d + off < least) { found = o; least = d + off }
      }
      return found
    }
    sim.target = before(aim) ?? before(p.facing)
    const to = sim.errand
    if (to && (isActor(to) ? Math.hypot(to.x - p.x, to.y - p.y) < TALK && !apart(to.x, to.y) : !sim.path.length && about.includes(to))) {
      stop(sim)
      reachOut(sim, undefined, to)
      // They stay turned to it, so that it is what is in front from then on.
      p.facing = sim.reachedTo
      return
    }
  }
  if (near?.kind === 'exit' && p.y > (sim.area.square ? near.y - 0.5 : sim.area.h - 1)) leave(sim)
  else if (sim.errand && (sim.errand === sim.guard || (!sim.path.length && sim.errand === near))) { stop(sim); enter(sim) }
  else if (!sim.path.length) sim.errand = null
}
