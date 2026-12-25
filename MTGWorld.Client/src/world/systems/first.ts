import { GROWTH, type Site, tileAt } from '../area.ts'
import { LIFE, SAYS, SMALL, YOUNG } from '../first/cast.ts'
import { besideTown, build, findPen, firstTown, open, type Pen, wayTo } from '../first/ground.ts'
import type { Point } from '../path.ts'
import type { Sim } from '../sim.ts'
import { drive, grounded, hurdleAhead } from '../sim/body.ts'
import { meet } from '../sim/meeting.ts'
import { actor, spawn } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import { type Actor, LEAP, turnTo, WALK } from '../sim/types.ts'
import type { System } from './system.ts'

// The first five minutes of a new game. A child of the first town, Fennel, is stuck in some brambles just outside it: cut free,
// she leads the player over a fence to a small creature that wants to play, and then to the card shop, where a card goes into
// the deck. Nobody has to: she can be waved away, or simply left behind, and in a game that isn't new none of it is there.

/** stuck: in the brambles. pen: on the way to the pen, and in it. shop: on the way to the shop, and in it. over: she has shown what she had to show, or was sent away. */
export type Step = 'stuck' | 'pen' | 'shop' | 'over'
export interface First extends System {
  readonly stage: Step | null
  readonly fennel: Actor | null
  /** The pen, from the start until the game is next opened; and the brambles she is stuck in, until they are cut. */
  readonly pen: Pen | null
  readonly brambles: Point | null
  /** Sends her away for good. */
  wave(sim: Sim): void
  /** What the deck the player carries is made of, whenever that may have changed. */
  deck(cards: string): void
}
export const firstOf = (sim: Sim): First => sim.system<First>('first')

export const CUB = 'first/cub'
/** From how far she calls, how far ahead she runs before she waits, and how near one must come before she goes on. */
const HEARD = 4.4, AHEAD = 6.2, NEAR = 4
/** How far the land is kept quiet about all this, and how far one has to go for it to be left behind. */
const QUIET = 26, GONE = 75

interface Saved { step: Step; waved?: boolean; decked?: boolean; been?: boolean; deck?: number }
const sumOf = (s: string) => [...s].reduce((n, c) => (Math.imul(n, 31) + c.charCodeAt(0)) | 0, 7)

export function first(): First {
  let at: Saved | null = null, town: Site | null = null, pen: Pen | null = null, brambles: Point | null = null, fennel: Actor | null = null, cub: Actor | null = null
  let way: Point[] = [], goal = '', waiting = false, still = 0, since = 9, turn = 0, leaving = 0, rest = 0, greeted = ''
  let quiet: Actor[] = [], news: 'won' | 'lost' | null = null

  const gap = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.y - b.y)
  const within = (p: Point) => !!pen && p.x > pen.x + 1 && p.y > pen.y + 1 && p.x < pen.x + pen.w - 1 && p.y < pen.y + pen.h - 1
  const inShop = (sim: Sim) => { const by = sim.trail.at(-1)?.by; return sim.area.kind === 'room' && by?.kind === 'door' && by.id === 0 && sim.town?.id === town?.id }

  /** Says a thing, if she is near enough to be heard and nobody is speaking. */
  function call(sim: Sim, text: string, over = false): boolean {
    if (!fennel || (sim.speech && !over) || gap(fennel, sim.player) > HEARD) return false
    say(sim, fennel, text)
    since = 0
    return true
  }
  const next = (lines: readonly string[]) => lines[turn++ % lines.length]

  function take(sim: Sim) {
    // What she said goes with her.
    if (fennel && sim.speech?.of === fennel) sim.speech = null
    for (const from of [sim.mobs, sim.actors, ...sim.trail.map(t => t.actors)]) { const i = fennel ? from.indexOf(fennel) : -1; if (i >= 0) from.splice(i, 1) }
  }
  function put(sim: Sim, x: number, y: number) {
    take(sim)
    fennel ??= Object.assign(actor(sim, 'fennel', town!.region, 'Fennel', null, x, y), { size: 0.78, lines: [], mind: child })
    Object.assign(fennel, { x, y, safeX: x, safeY: y, z: 0, vx: 0, vy: 0, vz: 0, said: 0, lines: sim.calm ? [''] : [] })
    way = []; goal = ''; waiting = false; still = 0
    sim.actors.push(fennel)
  }

  /** Where she turns up as the player comes into an area. */
  function appear(sim: Sim) {
    if (!town || !at || (at.step !== 'shop' && at.step !== 'over')) return
    take(sim)
    if (inShop(sim)) {
      const c = sim.area.sites.find(s => s.piece === 'counter') ?? sim.area.sites[0], spot = beside(sim, c)
      put(sim, spot.x, spot.y)
      greeted = ''
    } else if (at.step === 'over') return
    else if (sim.area === sim.world) put(sim, town.ex + 1.1, town.ey + 1.2)
    else if (sim.area.kind === 'town' && sim.town?.id === town.id) { const { x, y } = sim.player; put(sim, x - 0.8, y - 1.3) }
  }
  /** A free spot to one side of the counter's front. */
  function beside(sim: Sim, c: Site): Point {
    const { area } = sim, spots: (Point & { d: number })[] = []
    for (let y = 1; y < area.h - 1; y++) for (let x = 1; x < area.w - 1; x++) {
      const p = { x: x + 0.5, y: y + 0.5 }, d = Math.hypot(p.x - c.ex, p.y - c.ey)
      if (area.blocked[y * area.w + x] || Math.abs(p.x - c.ex) < 1.3 || d > 4 || sim.actors.some(a => gap(a, p) < 0.9)) continue
      spots.push({ ...p, d })
    }
    return spots.sort((p, q) => p.d - q.d)[0] ?? { x: area.start.x + 1.3, y: area.start.y }
  }

  /** Runs along the way; true once she is there. */
  function run(sim: Sim, a: Actor, dt: number, pace: number): boolean {
    while (way.length > 1 && gap(way[0], a) < 0.5) way.shift()
    const to = way[0], d = to ? gap(to, a) : 0
    if (!to || (way.length === 1 && d < 0.18)) { way = []; drive(sim, a, 0, 0, dt, 12); return true }
    const u = (to.x - a.x) / d, v = (to.y - a.y) / d, was = { x: a.x, y: a.y }
    if (grounded(sim, a) && hurdleAhead(sim, a, u, v)) { a.vz = LEAP; sim.happen('jump', a) }
    drive(sim, a, u * WALK * pace, v * WALK * pace, dt, 12)
    // Whatever holds her up, she is small, and finds a way through.
    still = gap(a, was) < 0.004 ? still + dt : 0
    if (still > 1.2) { a.x = to.x; a.y = to.y; a.z = 0; still = 0 }
    return false
  }
  function face(sim: Sim, a: Actor, dt: number, hops = false) {
    drive(sim, a, 0, 0, dt, 12)
    a.facing += turnTo(a.facing, Math.atan2(sim.player.y - a.y, sim.player.x - a.x)) * (1 - Math.exp(-10 * dt))
    if (hops && grounded(sim, a) && Math.floor(sim.time * 1.1) !== Math.floor((sim.time - dt) * 1.1)) a.vz = LEAP * 0.55
  }
  /** Leads the player to a spot, never far ahead; true once she is there. to names it, so that the way is only looked for once. */
  function lead(sim: Sim, a: Actor, dt: number, to: string, spot: Point): boolean {
    if (goal !== to) {
      goal = to; waiting = false
      // Something may stand just there: then as near to it as one gets.
      for (const [x, y] of [[0, 0], [0, 1], [1, 0], [1, 1], [-1, 1], [2, 0], [0, 2], [-2, 1]]) {
        const by = { x: spot.x + x, y: spot.y + y }
        way = wayTo(sim.area, a, by)
        if (way.length) { way.push(by); break }
      }
      if (!way.length) way = [spot]
    }
    if (!way.length) return true
    const d = gap(a, sim.player)
    if (d > AHEAD) waiting = true
    else if (d < NEAR) waiting = false
    if (waiting) { face(sim, a, dt, true); if (since > 5) call(sim, next(SAYS.come)); return false }
    return run(sim, a, dt, d < 2 ? 1.3 : 1.08)
  }

  function child(sim: Sim, a: Actor, dt: number) {
    const p = sim.player, d = gap(a, p)
    since += dt
    if (leaving > 0) {
      // Off home, by whatever way there is.
      if ((leaving -= dt) <= 0 || d > 13) { sim.happen('land', a); take(sim); return }
      if (goal !== 'off') { goal = 'off'; way = town && sim.area === sim.world ? wayTo(sim.area, a, { x: town.ex, y: town.ey + 0.9 }) : [] }
      if (run(sim, a, dt, 1.5)) { sim.happen('land', a); take(sim) }
      return
    }
    if (sim.calm) { indoors(sim, a, dt, d); return }
    // Whoever went for the little one first comes back to somebody who is still in the brambles.
    if (at!.step === 'stuck' || brambles) {
      a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-8 * dt))
      // She wriggles, which doesn't help.
      a.vx = a.vy = 0
      if (since > 4.2) call(sim, next(SAYS.stuck))
    } else if (at!.step === 'pen' && pen) {
      if (within(a)) {
        const corner = { x: pen.x + (pen.in.x > pen.x + pen.w / 2 ? pen.w - 1.6 : 1.6), y: pen.y + 1.6 }
        if (lead(sim, a, dt, 'corner', corner)) { face(sim, a, dt, !within(p) && since > 3); if (since > (within(p) ? 7 : 4)) call(sim, within(p) ? SAYS.near : next(SAYS.over)) }
      } else if (goal !== 'in' && lead(sim, a, dt, 'out', pen.out)) {
        face(sim, a, dt)
        if (d < 3.4 && (greeted === 'out' ? since > 0.9 : call(sim, SAYS.fence, true))) { if (greeted === 'out') goal = 'in'; else greeted = 'out'; way = [pen.in] }
      } else if (goal === 'in') run(sim, a, dt, 0.95)
    } else if (at!.step === 'shop' && town) {
      // First she comes over to say how it went.
      if (news) {
        if (d > 2.4) lead(sim, a, dt, `you ${Math.floor(sim.time * 2)}`, p)
        else { face(sim, a, dt, true); if (call(sim, SAYS[news], true)) { greeted = news; news = null } }
        return
      }
      if (since < 2.2 && (greeted === 'won' || greeted === 'lost')) { face(sim, a, dt, greeted === 'won'); return }
      if (lead(sim, a, dt, 'gate', { x: town.ex + 0.9, y: town.ey + 0.9 })) {
        face(sim, a, dt, d > 5)
        if (d < 3 && greeted !== 'gate' && call(sim, SAYS.gate, true)) greeted = 'gate'
        else if (greeted === 'gate' && since > 2.6) { sim.happen('land', a); take(sim) }
      } else if (greeted === 'won' && since > 3.5 && call(sim, SAYS.shop)) greeted = ''
    }
  }
  function indoors(sim: Sim, a: Actor, dt: number, d: number) {
    if (inShop(sim)) {
      face(sim, a, dt)
      if (at!.step === 'shop') {
        at!.been = true
        if (at!.decked) { if (since > 0.6 && call(sim, SAYS.done, true)) finish(sim, false) }
        else if (since > (greeted === 'shop' ? 9 : 0.7) && call(sim, greeted === 'shop' ? next(SAYS.deck) : SAYS.deck[0])) greeted = 'shop'
      }
      // Clicked on from across the room, she has been walked up to.
      if (a.said > 0) { a.said = 0; show(sim) }
      return
    }
    const door = sim.area.sites.find(s => s.kind === 'door' && s.id === 0)
    if (!door) return
    if (lead(sim, a, dt, 'door', { x: door.ex + 1.1, y: door.ey + 0.3 })) { face(sim, a, dt, d > 5); if (greeted !== 'door' && call(sim, SAYS.door, true)) greeted = 'door' }
    else if (greeted !== 'street' && since > 0.5 && call(sim, SAYS.street)) greeted = 'street'
    if (a.said > 0) { a.said = 0; call(sim, next(SAYS.come), true) }
  }
  function show(sim: Sim) {
    if (at!.step === 'over') call(sim, next(SAYS.again), true)
    sim.wants.push({ kind: 'open', screen: 'swap' })
  }

  /** The little one: it trots along its side of the fence after whoever is near, and up to whoever comes in. */
  function small(sim: Sim, a: Actor, dt: number) {
    if (!pen) return
    const p = sim.player, d = gap(a, p), low = { x: pen.x + 1.5, y: pen.y + 1.5 }, high = { x: pen.x + pen.w - 1.5, y: pen.y + pen.h - 1.5 }
    const keep = (q: Point) => ({ x: Math.max(low.x, Math.min(high.x, q.x)), y: Math.max(low.y, Math.min(high.y, q.y)) })
    a.timer -= dt
    rest -= dt
    const inside = within(p), free = rest <= 0 && sim.shield <= 0 && !sim.away && inside
    if (a.stun > 0) { a.stun -= dt; drive(sim, a, 0, 0, dt, 8) }
    else {
      if (free && a.mood !== 'notice' && a.mood !== 'chase') { a.mood = 'notice'; a.timer = 0.6; sim.happen('notice', a) }
      else if (free && a.mood === 'notice' && a.timer < 0) a.mood = 'chase'
      else if (!free && a.mood !== 'idle') { a.mood = 'idle'; a.timer = 0 }
      if (a.mood === 'idle' && a.timer < 0) { a.timer = 1 + sim.random() * 2.2; a.tx = low.x + sim.random() * (high.x - low.x); a.ty = low.y + sim.random() * (high.y - low.y) }
      const to = keep(a.mood === 'chase' || (a.mood === 'idle' && d < 7 && rest <= 0) ? p : { x: a.tx, y: a.ty }), far = gap(to, a)
      if (a.mood === 'notice' || far < 0.15) { drive(sim, a, 0, 0, dt, 10); if (d < 7) a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-10 * dt)) }
      else { const pace = (a.mood === 'chase' ? 0.85 : 0.5) * WALK; drive(sim, a, ((to.x - a.x) / far) * pace, ((to.y - a.y) / far) * pace, dt, 9) }
      if (grounded(sim, a) && sim.random() < dt * (d < 7 ? 1.1 : 0.4)) a.vz = LEAP * 0.5
    }
    Object.assign(a, keep(a))
    if (free && a.mood === 'chase' && a.stun <= 0 && d < 0.95 && grounded(sim, p)) meet(sim, a, 'challenge')
  }

  function cut(sim: Sim) {
    sim.world.blocked[tileAt(sim.world, brambles!.x, brambles!.y)] = 0
    sim.happenAt('snip', { ...brambles!, region: fennel!.region })
    brambles = null
    fennel!.vz = LEAP * 0.8
  }
  /** The end of it: done, waved away or left behind. The land about fills up again. */
  function finish(sim: Sim, waved: boolean) {
    at = { ...at!, step: 'over', waved }
    for (const a of quiet) if (sim.area !== sim.world || gap(a, sim.player) > 22) sim.mobs.push(a)
    quiet = []
  }
  /** Takes whoever is still in the pen away. The fence stands until the game is next opened, as the world has been drawn with it. */
  function strike(sim: Sim) {
    for (const from of [sim.mobs, sim.actors]) { const i = cub ? from.indexOf(cub) : -1; if (i >= 0) from.splice(i, 1) }
    cub = null
  }

  function begin(sim: Sim) {
    if (!at) return
    town = firstTown(sim)
    if (at.step === 'over') { appear(sim); return }
    const { world } = sim, beaten = sim.beaten.has(CUB)
    if (beaten && at.step !== 'shop') { at.step = 'shop'; news = 'won' }
    pen = beaten ? null : findPen(world, sim.home)
    if (!pen && !beaten) { at.step = 'over'; return }
    if (pen) {
      build(world, pen)
      const { look, name, girth } = YOUNG[sim.color], mid = { x: pen.x + pen.w / 2, y: pen.y + pen.h / 2 }
      cub = spawn(sim, 'roam', mid.x, mid.y, 1, town.region, { look, name, girth, deck: name, strength: 1, life: LIFE, size: SMALL, poise: 0.2, loot: 0, still: false, set: 'Alpha' })
      Object.assign(cub, { post: CUB, mind: small })
    }
    const near = (a: Actor) => gap(a, sim.home) < QUIET || (!!pen && gap(a, pen) < QUIET)
    quiet = sim.mobs.filter(a => a.traits && !a.post && !a.mind && near(a))
    for (const a of quiet) sim.mobs.splice(sim.mobs.indexOf(a), 1)
    if (at.step === 'stuck') {
      // Within call of the player, where there is room to walk about it.
      const room = (p: Point) => [-1, 0, 1].flatMap(v => [-1, 0, 1].map(u => world.blocked[tileAt(world, p.x + u, p.y + v)])).filter(b => !b).length > 6
      const spots = pen!.way.filter(p => gap(p, sim.home) > 3.1), spot = besideTown(world, sim.home, town, pen!.way) ?? spots.find(p => room(p) && gap(p, sim.home) < 4.6) ?? spots[0]
      open(world, sim.home)
      open(world, spot)
      brambles = spot
      world.blocked[tileAt(world, spot.x, spot.y)] = GROWTH
    }
    if (sim.area !== sim.world) { appear(sim); if (at.step === 'shop') return }
    const here = sim.actors
    // The world is where she is until she goes into town.
    if (at.step !== 'shop') {
      const spot = brambles ?? pen!.way.reduce((a, b) => (Math.abs(gap(b, sim.player) - 2) < Math.abs(gap(a, sim.player) - 2) ? b : a))
      sim.actors = sim.mobs
      put(sim, spot.x, spot.y)
      sim.actors = here
    } else appear(sim)
    since = 3.2
  }

  return {
    name: 'first', begin,
    get stage() { return at?.step ?? null },
    get fennel() { return fennel },
    get pen() { return pen },
    get brambles() { return brambles },
    save: () => at ?? undefined,
    load(_, saved) { at = { ...(saved as Saved) } },
    entered: appear,

    step(sim) {
      if (!at) return
      const here = sim.area === sim.world
      // A duel gone on with in another sitting is won with nobody by, but she has heard.
      if (at.step === 'pen' && sim.beaten.has(CUB)) { at.step = 'shop'; news = 'won' }
      if (at.step !== 'over' && here && town && gap(sim.player, town) > GONE) finish(sim, true)
      if (cub && (at.step === 'over' || sim.beaten.has(CUB)) && (!here || gap(sim.player, cub) > 20)) strike(sim)
    },

    struck(sim, touched) {
      if (sim.area !== sim.world || !fennel || !at) return
      if (!brambles) { if (at.step === 'pen' && since > 1.2 && touched(fennel.x, fennel.y)) call(sim, next(SAYS.hurt), true); return }
      if (!touched(brambles.x, brambles.y)) return
      cut(sim)
      if (at.step !== 'stuck') return
      at.step = 'pen'
      call(sim, SAYS.free, true)
    },

    parted(_sim, foe, _how, won) {
      if (foe !== cub || !at || at.step === 'over') return
      at.step = 'shop'
      news = won ? 'won' : 'lost'
      foe.mood = 'idle'
      foe.timer = 0
      rest = 9
    },
    // Fennel goes on as though it had been lost, and the little one stays.
    skipped(sim, foe) { if (foe !== cub || !at || at.step === 'over') return; this.parted!(sim, foe, 'challenge', false); return true },

    act(sim) {
      if (!fennel || !sim.calm || sim.target !== fennel || !inShop(sim)) return false
      show(sim)
      return true
    },
    prompt(sim) {
      if (brambles && gap(brambles, sim.player) < 2) return 'Cut the brambles'
      return fennel && sim.calm && sim.target === fennel && inShop(sim) ? 'Show Fennel your cards' : null
    },
    marks: sim => (at && at.step !== 'over' && fennel && sim.actors.includes(fennel) && gap(fennel, sim.player) > 5 ? [{ x: fennel.x, y: fennel.y, wide: 2.5, color: '#ffe08a', name: 'Fennel' }] : []),

    wave(sim) {
      if (!at || at.step === 'over') return
      if (brambles) cut(sim)
      call(sim, SAYS.wave, true)
      finish(sim, true)
      if (!inShop(sim)) leaving = 5
    },
    deck(cards) {
      if (!at) return
      const sum = sumOf(cards)
      if (at.deck === undefined) at.deck = sum
      else if (at.deck !== sum) at.decked = true
    },
  }
}
