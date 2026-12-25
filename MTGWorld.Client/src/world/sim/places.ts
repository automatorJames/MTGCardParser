import { type Area, type Site, tileAt } from '../area.ts'
import { townsfolk } from '../people.ts'
import { hash2, rng } from '../rng.ts'
import { makeRoom } from '../room.ts'
import { keeperSays, makeShop, PLACES, shopName, tableTalk } from '../shop.ts'
import { makeTown } from '../town.ts'
import { type Actor, type Interest, isActor, REACH_TIME, turnTo } from './types.ts'
import { swing } from './blow.ts'
import { enterDungeon, leaveDungeon } from './den.ts'
import { meet } from './meeting.ts'
import { actor } from './people.ts'
import { stop } from './walk.ts'
import type { Sim } from '../sim.ts'

// Going into places and coming out of them, and doing things with what is there.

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
    say(sim, to, to.lines[to.said++ % to.lines.length])
  } else use(sim, to)
}

/** Does with a thing or a door what one does with it. */
export function use(sim: Sim, to: Site) {
  const den = sim.area.den
  if (to.kind === 'exit') leave(sim)
  else if (to.kind === 'door') enterHouse(sim, to)
  else if (to.piece === 'chest') useChest(sim, to)
  else if (to.piece === 'counter') {
    const id = sim.town!.id
    sim.wants.push({ kind: 'trade', shop: id, grade: sim.shops.get(id) ?? 0, name: sim.area.name, keeper: to.name, says: keeperSays(sim.random, sim.shops.get(id) ?? 0) })
  }
  else if (den?.fires.some(f => f.site === to && !f.lit)) swing(sim, Math.atan2(to.y - sim.player.y, to.x - sim.player.x))
  else if (to.lines) {
    if (to.piece === 'cat' || (to.piece === 'dragon' && den?.dragon.tame)) sim.happenAt('purr', to)
    const n = sim.seen.get(to) ?? 0
    sim.seen.set(to, n + 1)
    say(sim, to, to.lines[n % to.lines.length])
  }
}

export function useChest(sim: Sim, chest: Site) {
  const open = !sim.chestOpen
  if (open) sim.opened.add(sim.area)
  else sim.opened.delete(sim.area)
  sim.happenAt(open ? 'chest' : 'shut', chest)
  say(sim, chest, chest.lines![open ? 0 : 1])
  if (open && !sim.emptied.has(sim.area)) {
    sim.emptied.add(sim.area)
    if (sim.area.den) sim.wants.push({ kind: 'found', rarity: 3, place: `den/${sim.delve!.id}` })
    else if (sim.area.prize !== undefined) sim.wants.push({ kind: 'found', rarity: sim.area.prize, place: `chest/${sim.town!.id}` })
  }
  const d = sim.area.den?.dragon
  if (!open || !d || d.tame) return
  d.tame = true
  d.tickle = d.voiced = 0
  d.speak = 3.2
  Object.assign(d.site, { name: 'Dragon', verb: 'Pet', lines: ['She leans into it. The floor hums.', 'Her scales are as warm as a stove.', 'One wing lifts, to let you at the good spot.'] })
}

export function say(sim: Sim, of: Interest, text: string) { sim.speech = { of, text, left: 1.8 + text.length * 0.055 } }

/** Goes out of the house, the town or the dungeon the player is in, from wherever in it they are. */
export function leave(sim: Sim) {
  if (sim.encounter) return
  if (sim.area.kind === 'dungeon') leaveDungeon(sim)
  else if (sim.area.kind === 'room') leaveHouse(sim)
  else if (sim.area.kind === 'town') leaveTown(sim)
}

export function enterHouse(sim: Sim, door: Site) {
  sim.street = { area: sim.area, actors: sim.actors, door }
  const key = `${sim.town!.id}/${door.id}`
  let room = sim.rooms.get(key)
  if (!room) sim.rooms.set(key, (room = door.id === 0 ? makeShop(door, shopName(sim.world, sim.town!, sim.shops)) : makeRoom(door, prizeBehind(sim, door))))
  move(sim, room)
  sim.actors = door.id === 0 ? patrons(sim, room) : []
}

/** One house in each town has a card in its chest: how rare a one, or undefined for the others. */
export function prizeBehind(sim: Sim, door: Site): number | undefined {
  const { id } = sim.town!, luck = hash2(id, 1, 77)
  return door.id === 1 + Math.floor(hash2(id, 2, 77) * 7) ? (luck < 0.45 ? 0 : luck < 0.85 ? 1 : 2) : undefined
}

/** Who is in a shop: whoever keeps it, two at each table, and someone looking about. The same people each time. */
export function patrons(sim: Sim, room: Area): Actor[] {
  // They come from all over, so that none is out in the street as well.
  const { id, region } = sim.town!, r = rng(7000 + id * 13), people = townsfolk(r, (region + 1 + (id % 8)) % 9, sim.town!.name, 'the next town', 14).filter(o => o.size > 0.85).slice(0, 6)
  const counter = room.sites.find(s => s.piece === 'counter')!, talk = tableTalk(r, PLACES.seats.length)
  return people.map((one, i) => {
    const keeper = i === 0, seat = i === 5 ? null : keeper ? PLACES.keeper : PLACES.seats[i - 1], at = seat ?? PLACES.about
    const who = Object.assign(actor(sim, 'villager', region, one.name, null, at.x, at.y), { variant: one.variant, lines: one.lines.filter((_, n) => n !== 1), size: one.size })
    if (seat) who.facing = who.stays = seat.facing
    if (!keeper && seat) who.lines = [...talk[i - 1], ...one.lines.slice(0, 1)]
    if (keeper) {
      // Whatever else they do, they sell cards; and they are dealt with over the counter.
      who.name = counter.name = `${one.name.split(' ')[0]} the Shopkeeper`
      who.lines = []
      who.serves = counter
    }
    return who
  })
}

/** Back to the street just as it was. */
export function leaveHouse(sim: Sim) {
  const { area, actors, door } = sim.street!
  sim.street = null
  move(sim, area, door.ex, door.ey + 0.35, Math.PI / 2)
  sim.actors = actors
}

/** Challenges the guard, or enters the site, that the player stands before. */
export function enter(sim: Sim) {
  if (sim.calm) { reachOut(sim); return }
  const s = sim.near
  if (sim.guard) { meet(sim, sim.guard, 'challenge'); return }
  if (!s) return
  if (sim.area.kind === 'dungeon') use(sim, s)
  else if (s.kind === 'town') enterTown(sim, s)
  else if (s.kind === 'dungeon') enterDungeon(sim, s)
  else sim.notice = `${s.name}: closed for now.`
}

export function enterTown(sim: Sim, site: Site) {
  sim.town = site
  move(sim, makeTown(site))
  const a = sim.area
  sim.actors = []
  // The same people live there each time.
  const r = rng(9000 + site.id * 31)
  const next = sim.world.sites.filter(s => s.kind === 'town' && s !== site).sort((u, v) => Math.hypot(u.x - site.x, u.y - site.y) - Math.hypot(v.x - site.x, v.y - site.y))[0]
  const folk = townsfolk(r, site.region, site.name, next?.name ?? 'the next town', 12)
  for (let i = 0; i < 400 && folk.length; i++) {
    const x = 8 + r() * 24, y = 10 + r() * 16
    if (a.blocked[tileAt(a, x, y)] || sim.actors.some(o => Math.hypot(o.x - x, o.y - y) < 2)) continue
    const one = folk.pop()!, who = actor(sim, 'villager', site.region, one.name, null, x, y)
    sim.actors.push(Object.assign(who, { variant: one.variant, lines: one.lines, size: one.size }))
  }
}

export function leaveTown(sim: Sim) {
  const site = sim.town!
  sim.town = null
  move(sim, sim.world, site.ex, site.ey + 0.8)
  sim.actors = sim.mobs
  sim.grace = 2
}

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
  const within: Site[] = []
  let near: Site | null = null, best = Infinity
  for (const s of sim.area.sites) {
    // A thing can be reached from all round it, and anywhere else only from in front.
    const thing = s.kind === 'thing', d = Math.hypot((thing ? s.x : s.ex) - p.x, (thing ? s.y : s.ey) - p.y)
    const reach = s.reach ?? (thing ? 1.35 : s.kind === 'keep' ? 1.5 : s.kind === 'exit' ? 0.9 : 1)
    if (d < reach) within.push(s)
    if (d < reach && d < best) { near = s; best = d }
  }
  sim.near = near
  sim.guard = sim.actors.find(a => a.traits?.behavior === 'guard' && Math.hypot(a.x - p.x, a.y - p.y) < 1.2 + a.size * 0.3) ?? null
  sim.target = null
  if (sim.calm) {
    // In front is where the player points, or failing that where they face.
    const before = (at: number | undefined): Interest | null => {
      if (at === undefined) return null
      let found: Interest | null = null, least = Infinity
      for (const o of [...sim.actors.filter(a => a.lines.length), ...within]) {
        const d = Math.hypot(o.x - p.x, o.y - p.y), off = Math.abs(turnTo(at, Math.atan2(o.y - p.y, o.x - p.x)))
        if ((isActor(o) && d > TALK) || off > 1.2) continue
        if (d + off < least) { found = o; least = d + off }
      }
      return found
    }
    sim.target = before(aim) ?? before(p.facing)
    const to = sim.errand
    if (to && (isActor(to) ? Math.hypot(to.x - p.x, to.y - p.y) < TALK : !sim.path.length && within.includes(to))) {
      stop(sim)
      reachOut(sim, undefined, to)
      // They stay turned to it, so that it is what is in front from then on.
      p.facing = sim.reachedTo
      return
    }
  }
  if (near?.kind === 'exit' && p.y > sim.area.h - 1) leave(sim)
  else if (sim.errand && (sim.errand === sim.guard || (!sim.path.length && sim.errand === near))) { stop(sim); enter(sim) }
  else if (!sim.path.length) sim.errand = null
}
