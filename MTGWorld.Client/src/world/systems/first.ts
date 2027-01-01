import { GROWTH, type Site, tileAt } from '../area.ts'
import { between, hourAt } from '../day.ts'
import { settings } from '../../settings.ts'
import { COUSIN, PROUD, SAYS } from '../first/cast.ts'
import { beside, firstTown, open, roomAt, roundAbout, wayTo } from '../first/ground.ts'
import type { Point } from '../path.ts'
import { HOME_SPOTS } from '../rooms/home.ts'
import type { Sim } from '../sim.ts'
import { pressed, swing } from '../sim/blow.ts'
import { drive, grounded, hurdleAhead } from '../sim/body.ts'
import { actor, spawn } from '../sim/people.ts'
import { goInside, say } from '../sim/places.ts'
import { type Actor, LEAP, MEETING, SLASH, turnTo, WALK } from '../sim/types.ts'
import { stop } from '../sim/walk.ts'
import { gearOn } from './gear.ts'
import type { System } from './system.ts'

// The first minutes of a new game. It begins of an evening in the house of the player's parents, who hand over a deck, a few loose cards and an
// heirloom (family.ts, and the screen `family`). In the morning somebody is calling from the brambles outside: Fennel, a child of the first
// town, who comes of a rich family and promises the player coins if they beat a pompous cousin. That duel can't be got out of: wherever the player
// goes, the cousin comes to them. It is for no ante, and once it is over the player is on their way. In a game that isn't new there is
// only the house, and Fennel in the card shop.

/** home: the evening in the house. stuck: Fennel is in the brambles. free: and out of them. way: on the way to the cousin. duel: the cousin and the player. after: what is said of it. over: everybody is gone. */
export type Step = 'home' | 'stuck' | 'free' | 'way' | 'duel' | 'after' | 'over'
/** How the duel went as the server has it, null if nobody won it. */
export interface Went { won: boolean | null }
export interface First extends System {
  readonly stage: Step | null
  readonly fennel: Actor | null
  readonly cousin: Actor | null
  /** The brambles, until they are cut. */
  readonly brambles: Point | null
  /** Tells how the duel went, as soon as that is known. */
  went(how: Went | null): void
  /** The parents have had their say: the player goes to bed, and it is morning. */
  heard(sim: Sim): void
  /** Ends it here and now, for whoever has no time for it: the tests. */
  end(sim: Sim): void
}
export const firstOf = (sim: Sim): First => sim.system<First>('first')

/** Whom the duel is with, as the world and the server know it (Actor.post). */
export const RIVAL = 'first/cousin'
/** From how far Fennel calls for help and is heard at all, how far ahead of the player they run before they wait, and how near one must come before they go on. */
const CALLS = 10, HEARD = 5, AHEAD = 6.2, NEAR = 4
/** How far the land is kept quiet about all this, and how far off one has to be for that to be over. */
const QUIET = 26, GONE = 60
/** From how near the cousin comes up to the player, and how near that is; and after how many seconds, or how far from Fennel, they come by themselves. */
const SEES = 5, CLOSE = 1.6, LATE = 40, STRAYED = 13
/** The evening: when the father comes in, when both begin to speak, and the hour. */
const COMES = 1.2, SPEAK = 4, HOUR = 19.3

interface Saved { tale: 2; step: Step }
interface Line { who: 'fennel' | 'cousin'; says: string }

export function first(): First {
  let at: Saved | null = null, town: Site | null = null, brambles: Point | null = null, fennel: Actor | null = null, cousin: Actor | null = null, father: Actor | null = null, stands: Point = { x: 0, y: 0 }
  let way: Point[] = [], goal = '', waiting = false, still = 0, since = 9, turn = 0, leaving = 0, t = 0, late = 0, look = 0, hunts = false, strayed = false, hail = false, explained = false, wait = 0, asked = false, wished = 0
  let quiet: Actor[] = [], how: Went | null = null, script: Line[] = [], scripted = false, chase: Point[] = []

  const gap = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.y - b.y)
  /** Whether a blow would get to the brambles from here. */
  const atBrambles = (sim: Sim) => !!brambles && sim.area === sim.world && gap(brambles, sim.player) < SLASH.reach + 0.25
  const inShop = (sim: Sim) => { const by = sim.trail.at(-1)?.by; return sim.area.kind === 'room' && by?.kind === 'door' && by.id === 0 && sim.town?.id === town?.id }
  const inHouse = (sim: Sim) => sim.trail.at(-1)?.by === sim.house && !!sim.house
  const next = (lines: readonly string[]) => lines[turn++ % lines.length]

  /** Says a thing, if whoever says it is near enough to be heard and nobody is speaking. */
  function call(sim: Sim, a: Actor | null, text: string, over = false, far = HEARD): boolean {
    if (!a || (sim.speech && !over) || gap(a, sim.player) > far) return false
    say(sim, a, text)
    since = 0
    return true
  }
  /** The next of what is to be said in a row, once the last has been read; true when there is no more. */
  function speak(sim: Sim, dt: number): boolean {
    if (sim.speech) { wait = 0.25; return false }
    if ((wait -= dt) > 0) return false
    const line = script.shift()
    if (!line) return true
    say(sim, line.who === 'fennel' ? fennel! : cousin!, line.says)
    since = 0
    return false
  }

  function take(sim: Sim, a: Actor | null) {
    if (!a) return
    // What they said goes with them.
    if (sim.speech?.of === a) sim.speech = null
    for (const from of [sim.mobs, sim.actors, ...sim.trail.map(o => o.actors)]) { const i = from.indexOf(a); if (i >= 0) from.splice(i, 1) }
  }
  const stand = (a: Actor, { x, y }: Point) => Object.assign(a, { x, y, safeX: x, safeY: y, z: 0, vx: 0, vy: 0, vz: 0 })
  /** Puts Fennel somewhere, out in the world or in the room the player is in. */
  function put(sim: Sim, spot: Point, among: Actor[]) {
    take(sim, fennel)
    fennel ??= Object.assign(actor(sim, 'fennel', town!.region, 'Fennel', null, spot.x, spot.y), { size: 0.78, lines: [], mind: child, post: 'first/fennel' })
    stand(fennel, spot)
    Object.assign(fennel, { said: 0, lines: sim.calm ? [''] : [] })
    way = []; goal = ''; waiting = false; still = 0
    among.push(fennel)
  }
  function putCousin(sim: Sim, spot: Point) {
    take(sim, cousin)
    if (cousin) { stand(cousin, spot); sim.mobs.push(cousin) }
    else cousin = Object.assign(spawn(sim, 'roam', spot.x, spot.y, COUSIN.strength, town!.region, { look: COUSIN.look, name: COUSIN.name, girth: [0.36, 0.36, 1.6], deck: COUSIN.name, strength: COUSIN.strength, life: COUSIN.life, size: 1.02, poise: 0.6, loot: 0, still: false, set: 'Alpha' }), { post: RIVAL, mind: proud, facing: Math.PI / 2 })
    chase = []
  }
  /** Both of them, wherever the player is now. */
  function putNear(sim: Sim) {
    const p = sim.player, spot = roundAbout(sim.world, p, 5) ?? { x: p.x, y: p.y + 1.5 }
    putCousin(sim, spot)
    put(sim, roundAbout(sim.world, p, 3.4, Math.atan2(spot.y - p.y, spot.x - p.x) + 0.5) ?? spot, sim.mobs)
  }

  /** Where Fennel turns up as the player comes into an area, once all is over. */
  function appear(sim: Sim) {
    if (!town || at?.step !== 'over' || !inShop(sim)) return
    const c = sim.area.sites.find(s => s.piece === 'counter') ?? sim.area.sites[0], { area } = sim, spots: (Point & { d: number })[] = []
    // A free spot to one side of the counter's front.
    for (let y = 1; y < area.h - 1; y++) for (let x = 1; x < area.w - 1; x++) {
      const p = { x: x + 0.5, y: y + 0.5 }, d = Math.hypot(p.x - c.ex, p.y - c.ey)
      if (area.blocked[y * area.w + x] || Math.abs(p.x - c.ex) < 1.3 || d > 4 || sim.actors.some(a => gap(a, p) < 0.9)) continue
      spots.push({ ...p, d })
    }
    leaving = 0
    put(sim, spots.sort((p, q) => p.d - q.d)[0] ?? { x: area.start.x + 1.3, y: area.start.y }, sim.actors)
  }

  /** Goes along a way; true once there. */
  function run(sim: Sim, a: Actor, along: Point[], dt: number, pace: number): boolean {
    while (along.length > 1 && gap(along[0], a) < 0.5) along.shift()
    const to = along[0], d = to ? gap(to, a) : 0
    if (!to || (along.length === 1 && d < 0.18)) { along.length = 0; drive(sim, a, 0, 0, dt, 12); return true }
    const u = (to.x - a.x) / d, v = (to.y - a.y) / d, was = { x: a.x, y: a.y }
    if (grounded(sim, a) && hurdleAhead(sim, a, u, v)) { a.vz = LEAP; sim.happen('jump', a) }
    drive(sim, a, u * WALK * pace, v * WALK * pace, dt, 12)
    // Whatever is in the way, there is a way round it.
    still = gap(a, was) < 0.004 ? still + dt : 0
    if (still > 1.2) { a.x = to.x; a.y = to.y; a.z = 0; still = 0 }
    return false
  }
  function face(sim: Sim, a: Actor, to: Point, dt: number, hops = false) {
    drive(sim, a, 0, 0, dt, 12)
    a.facing += turnTo(a.facing, Math.atan2(to.y - a.y, to.x - a.x)) * (1 - Math.exp(-10 * dt))
    if (hops && grounded(sim, a) && Math.floor(sim.time * 1.1) !== Math.floor((sim.time - dt) * 1.1)) a.vz = LEAP * 0.55
  }
  /** Leads the player to a spot, never far ahead; true once there. to names it, so that the way is only looked for once. */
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
    if (waiting) { face(sim, a, sim.player, dt, true); if (since > 5) call(sim, a, next(SAYS.come), false, 9); return false }
    return run(sim, a, way, dt, d < 2 ? 1.3 : 1.08)
  }
  /** Comes up to the player, whom they needn't look for; how near is enough. */
  function follow(sim: Sim, a: Actor, dt: number, near: number, pace: number): boolean {
    const p = sim.player
    if (gap(a, p) < near) { chase = []; return true }
    if ((look -= dt) < 0 || !chase.length) { look = 0.4; chase = wayTo(sim.area, a, p).slice(1); if (!chase.length) chase = [{ x: p.x, y: p.y }] }
    run(sim, a, chase, dt, pace)
    return false
  }
  /** Nobody outruns somebody who has the coins for a carriage: whoever is far behind is there again, out of the player's sight if there is room for that. (They aren't moved by themselves so far away, as nobody is.) */
  function catchUp(sim: Sim, a: Actor | null) {
    const p = sim.player
    if (!a || gap(a, p) < 15) return
    const spot = roundAbout(sim.world, p, 9, Math.atan2(p.vy, p.vx))
    if (spot) { stand(a, spot); chase = []; goal = ''; look = 0 }
  }
  /** Off home to the first town, by whatever way there is, and out of sight. */
  function off(sim: Sim, a: Actor, dt: number) {
    if (leaving <= 0 || gap(a, sim.player) > 13) { take(sim, a); return }
    const to = `off ${a.id}`
    if (a === fennel) { if (goal !== to) { goal = to; way = wayTo(sim.area, a, { x: town!.ex, y: town!.ey + 0.9 }) } if (run(sim, a, way, dt, 1.4)) take(sim, a) }
    else { if (!chase.length) chase = wayTo(sim.area, a, { x: town!.ex, y: town!.ey + 0.9 }); if (run(sim, a, chase, dt, 1.15)) take(sim, a) }
  }

  function child(sim: Sim, a: Actor, dt: number) {
    const p = sim.player, d = gap(a, p)
    if (sim.calm) {
      face(sim, a, p, dt)
      // Clicked on from across the room, they have been walked up to.
      if (a.said > 0) { a.said = 0; show(sim) }
      return
    }
    if (at!.step === 'over') { off(sim, a, dt); return }
    if (brambles) {
      a.facing += turnTo(a.facing, Math.atan2(p.y - a.y, p.x - a.x)) * (1 - Math.exp(-8 * dt))
      // Wriggling doesn't help.
      a.vx = a.vy = 0
      if (since > 4.2) call(sim, a, next(SAYS.stuck), false, CALLS)
    } else if (at!.step === 'way' && !hunts) {
      if (lead(sim, a, dt, 'cousin', { x: stands.x - 1.4, y: stands.y + 0.3 })) face(sim, a, cousin!, dt)
    } else if (at!.step === 'duel' && cousin) face(sim, a, cousin, dt)
    else if (at!.step === 'way' || d > 3) { if (follow(sim, a, dt, 2.4, 1.3)) face(sim, a, p, dt) }
    else face(sim, a, p, dt, at!.step === 'after' && how?.won === true && since < 2)
  }

  /** The cousin waits to be brought somebody, and goes and gets them if that takes too long. */
  function proud(sim: Sim, a: Actor, dt: number) {
    const p = sim.player, d = gap(a, p)
    if (a.stun > 0) { a.stun -= dt; drive(sim, a, 0, 0, dt, 8); return }
    a.mood = 'idle'
    if (at!.step === 'over') { off(sim, a, dt); return }
    if (at!.step === 'way' && (hunts || d < SEES)) {
      if (!hunts) { hunts = true; call(sim, fennel, SAYS.there, true, 9) }
      if (follow(sim, a, dt, CLOSE, 1.45) && grounded(sim, p) && !sim.encounter && !sim.blown) confront(sim, a)
      return
    }
    if (d < 6 || at!.step === 'after' || at!.step === 'duel') face(sim, a, p, dt); else drive(sim, a, 0, 0, dt, 12)
    if (at!.step === 'stuck' && d < 2.8 && since > 5) call(sim, a, next(PROUD.alone))
  }
  /** There is no getting out of it: the player stands and hears what the cousin has to say. */
  function confront(sim: Sim, a: Actor) {
    const p = sim.player
    at!.step = 'duel'
    hail = true
    stop(sim)
    p.vx = p.vy = 0
    p.facing = Math.atan2(a.y - p.y, a.x - p.x)
    sim.scene = { x: (a.x + p.x) / 2, y: (a.y + p.y) / 2, up: 1.1, near: 0.86 }
    // How the game is played is told once.
    say(sim, a, PROUD.hail)
    script = explained ? [] : PROUD.rules(settings.get().lands).map(says => ({ who: 'cousin', says }))
    explained = true
  }
  function challenge(sim: Sim) {
    sim.scene = null
    sim.encounter = { foe: cousin!, how: 'challenge', left: MEETING }
    sim.wants.push({ kind: 'ante', foe: COUSIN.name, deck: COUSIN.name, strength: COUSIN.strength, life: COUSIN.life, place: RIVAL, by: '/cousin/duel', says: PROUD.begin })
  }
  /** What is said once the cards are down. */
  function after(sim: Sim) {
    const { won } = how!, key = won === null ? 'drawn' : won ? 'won' : 'lost'
    at!.step = 'after'
    scripted = true
    if (!cousin || !sim.mobs.includes(cousin) || gap(cousin, sim.player) > 12) putNear(sim)
    const fennels = (...says: string[]): Line[] => says.map(s => ({ who: 'fennel', says: s }))
    script = [{ who: 'cousin', says: PROUD[won === null ? 'drawn' : won ? 'lost' : 'won'] }, ...fennels(...SAYS[key], SAYS.shop(town!.name), SAYS.what, SAYS.bye)]
    wait = 0.6
  }

  /** The end of it. The land about fills up again. */
  function finish(sim: Sim) {
    at = { tale: 2, step: 'over' }
    leaving = sim.area === sim.world ? 9 : 0
    goal = ''; chase = []; script = []
    if (hail) sim.scene = null
    hail = false
    release(sim)
    if (!leaving) { take(sim, fennel); take(sim, cousin) }
  }
  function release(sim: Sim) {
    for (const a of quiet) if (sim.area !== sim.world || gap(a, sim.player) > 22) sim.mobs.push(a)
    quiet = []
  }
  function cut(sim: Sim) {
    sim.world.blocked[tileAt(sim.world, brambles!.x, brambles!.y)] = 0
    sim.happenAt('snip', { ...brambles!, region: fennel!.region })
    brambles = null
    fennel!.vz = LEAP * 0.8
  }
  function show(sim: Sim) {
    call(sim, fennel, next(SAYS.again), true)
    sim.wants.push({ kind: 'open', screen: 'swap' })
  }

  /** The evening: the father comes in from work, and then both of them have something to say, on a screen of its own. */
  function evening(sim: Sim, dt: number) {
    t += dt
    const mother = sim.actors.find(a => a.look === 'mother')
    if (mother) mother.stays ??= mother.facing
    if (!father && t > COMES && inHouse(sim)) {
      const { start } = sim.area
      father = Object.assign(actor(sim, 'father', sim.color, 'Father', null, start.x, start.y + 0.5), { lines: [], facing: -Math.PI / 2, mind: (_: Sim, a: Actor, step: number) => {
        const to = HOME_SPOTS.father
        if (gap(a, to) > 0.15 && a.y > to.y) drive(sim, a, (to.x - a.x) * 1.5, -WALK * 0.42, step, 10)
        else face(sim, a, sim.player, step)
      } })
      sim.actors.push(father)
      sim.happenAt('latch', { ...start, region: sim.color })
      if (mother) say(sim, mother, 'There you are! You\u2019re late.')
    }
    if (mother && father) mother.stays = Math.atan2(father.y - mother.y, father.x - mother.x)
    // Asked again, if the screen went away before it was done with.
    if (t > SPEAK && (!asked || t > SPEAK + 2)) { asked = true; t = SPEAK; sim.speech = null; sim.wants.push({ kind: 'open', screen: 'family' }) }
  }

  function begin(sim: Sim) {
    if (!at) return
    town = firstTown(sim)
    if (at.step === 'over') { appear(sim); return }
    const { world, house } = sim, from = house ? { x: house.ex, y: house.ey + 0.8 } : sim.home, by = house ?? town, route = wayTo(world, from, { x: town.ex, y: town.ey + 0.9 })
    const spot = beside(world, from, by, route) ?? route[4] ?? { x: from.x + 1, y: from.y + 3 }
    const ahead = route.filter(p => gap(p, spot) > 9 && gap(p, spot) < 18 && gap(p, from) > 9)
    // Where the fewest trees stand about, as those would hide them both, and not by some building.
    const trees = (p: Point) => { let n = (roomAt(world, p) ? 0 : 12) + (world.sites.some(s => s.kind !== 'sign' && gap(s, p) < 7) ? 40 : 0); for (let v = -2; v <= 5; v++) for (let u = -4; u <= 4; u++) if (world.blocked[tileAt(world, p.x + u, p.y + v)] === GROWTH) n++; return n }
    stands = ahead.map(p => ({ p, n: trees(p) })).sort((a, b) => a.n - b.n)[0]?.p ?? route.at(-3) ?? { x: spot.x + 2, y: spot.y + 2 }
    for (const p of [from, spot, stands]) open(world, p)
    quiet = sim.mobs.filter(a => a.traits && !a.post && !a.mind && (gap(a, from) < QUIET || gap(a, stands) < QUIET))
    for (const a of quiet) sim.mobs.splice(sim.mobs.indexOf(a), 1)
    if (at.step === 'home' || at.step === 'stuck') {
      brambles = spot
      world.blocked[tileAt(world, spot.x, spot.y)] = GROWTH
      put(sim, spot, sim.mobs)
      putCousin(sim, stands)
    } else if (sim.area === sim.world) { putNear(sim); hunts = at.step !== 'free' } else strayed = true
    if (at.step === 'free') script = SAYS.free.map(says => ({ who: 'fennel', says }))
    since = 3.2
    if (at.step !== 'home') return
    // The mother says what the heirloom does, so nobody else has to.
    gearOn(sim).shownFirst = true
    const hour = hourAt(sim.time)
    if (hour > 7 && hour < HOUR) sim.time += between(hour, HOUR)
    if (house && !inHouse(sim)) { goInside(sim, house); stand(sim.player, HOME_SPOTS.player); sim.player.facing = Math.PI / 2 }
  }

  return {
    name: 'first', begin,
    get stage() { return at?.step ?? null },
    get fennel() { return fennel },
    get cousin() { return cousin },
    get brambles() { return brambles },
    save: () => at ?? undefined,
    // Before the house was there, the first minutes were others: whoever was in the middle of those is through with them.
    load(_, saved) { const { tale, step } = saved as Partial<Saved>; at = tale === 2 ? { tale, step: step! } : { tale: 2, step: 'over' } },
    entered: appear,

    step(sim, dt) {
      if (!at) return
      since += dt
      if (wished > 0 && (wished -= dt) <= 0 && inHouse(sim)) { const mother = sim.actors.find(a => a.look === 'mother'); if (mother) say(sim, mother, 'Good morning! Your father has gone to work. Off you go, and be careful out there.') }
      if (at.step === 'over') { leaving -= dt; return }
      if (at.step === 'home') { evening(sim, dt); return }
      const here = sim.area === sim.world, p = sim.player
      if (quiet.length && here && sim.house && gap(p, sim.house) > GONE) release(sim)
      if (at.step === 'duel') {
        if (hail) { if (speak(sim, dt)) { hail = false; challenge(sim) } return }
        if (sim.encounter || sim.against) { wait = 0; return }
        // One that came to nothing is played again.
        if (how) after(sim)
        else if ((wait += dt) > 2.5) { at.step = 'way'; hunts = true; late = 0 }
        return
      }
      if (at.step === 'after' && !scripted && how) after(sim)
      if (!here) { if (at.step === 'after') finish(sim); else if (at.step !== 'stuck') strayed = true; return }
      if (strayed) { strayed = false; putNear(sim); if (at.step === 'way') hunts = true }
      if (!brambles) catchUp(sim, fennel)
      if (hunts || at.step === 'after') catchUp(sim, cousin)
      if (at.step === 'free' && speak(sim, dt)) { at.step = 'way'; late = 0; goal = '' }
      else if (at.step === 'way') { late += dt; if (!hunts && (late > LATE || gap(p, fennel!) > STRAYED)) { hunts = true; chase = [] } }
      else if (at.step === 'after' && scripted && speak(sim, dt)) finish(sim)
    },

    struck(sim, touched) {
      if (sim.area !== sim.world || !fennel || !at || at.step === 'over') return
      if (brambles && touched(brambles.x, brambles.y)) {
        cut(sim)
        at.step = 'free'
        script = SAYS.free.map(says => ({ who: 'fennel', says }))
        sim.speech = null
        wait = 0.5
        since = 0
      } else if (!brambles && !script.length && since > 1.2 && touched(fennel.x, fennel.y)) call(sim, fennel, next(SAYS.hurt), true)
      else if (cousin && !script.length && since > 1.2 && touched(cousin.x, cousin.y)) call(sim, cousin, PROUD.hurt, true)
    },

    // Whoever is beaten here goes home with a red face, and isn't gone from the world.
    fell: (_, foe) => foe === cousin && !!cousin,
    parted(_, foe) { if (foe === cousin) { foe.mood = 'idle'; foe.timer = 0; wait = 0 } },
    // It is as though it had been lost, but for the coins.
    skipped(_, foe) { if (foe !== cousin || !at) return; how ??= { won: false }; return true },

    act(sim) {
      // Whatever else stands there, it is the brambles that the button is for.
      if (atBrambles(sim) && !pressed(sim)) { swing(sim, Math.atan2(brambles!.y - sim.player.y, brambles!.x - sim.player.x)); return true }
      if (!fennel || !sim.calm || sim.target !== fennel || !inShop(sim)) return false
      show(sim)
      return true
    },
    prompt(sim) {
      if (atBrambles(sim)) return 'Cut the brambles'
      return fennel && sim.calm && sim.target === fennel && inShop(sim) ? 'Show Fennel your cards' : null
    },
    marks: sim => (at && fennel && ['stuck', 'free', 'way'].includes(at.step) && gap(fennel, sim.player) > 5 ? [{ x: fennel.x, y: fennel.y, wide: 2.5, color: '#ffe08a', name: 'Fennel' }] : []),

    talking: sim => !!at && (at.step === 'home' ? !!father && !asked : (hail || at.step === 'free' || (at.step === 'after' && scripted)) && (sim.speech?.of === fennel || sim.speech?.of === cousin)),
    hear() { wait = 0; if (at?.step === 'home') t = Math.max(t, SPEAK) },

    went(now) { if (now) how = now },
    heard(sim) {
      if (at?.step !== 'home') return
      at.step = 'stuck'
      // The first day is still to come: that evening doesn't count, or there would be trouble in the lands before one has been out at all.
      sim.time = 0
      take(sim, father)
      father = null
      sim.speech = null
      if (inHouse(sim)) { stand(sim.player, { x: 2.8, y: 4.9 }); sim.player.facing = 0 }
      wished = 0.8
      since = 0
    },
    end(sim) {
      if (!at || at.step === 'over') return
      if (at.step === 'home') this.heard(sim)
      if (brambles) cut(sim)
      finish(sim)
    },
  }
}
