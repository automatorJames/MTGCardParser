import { KNEE, STAR } from '../../art/legs.ts'
import { Ground, groundAt, GROWTH, Hurdle, SOLID, tileAt, wetAt } from '../area.ts'
import { rankOf, type Talent, TALENTS, talentOf } from '../company/talents.ts'
import { prowls } from '../mobs.ts'
import { pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { drive, grounded, lift, shut } from '../sim/body.ts'
import { say } from '../sim/places.ts'
import { wayOut } from '../sim/pursuit.ts'
import { type Actor, GRAVITY, LEAP, NO_KNACK, SINK, STEP, WALK } from '../sim/types.ts'
import { companyOn } from './company.ts'
import type { System } from './system.ts'

// What the small one that comes along is good at (company/talents.ts), which it lends the player for as long as it is the one along.
// It does so of itself, out in the land and nowhere else: in towns it is a guest, and below ground every place has rules of its own.
// Whatever it does, nothing that is SOLID gives way, so that no gate is got round by it.

/** How fast a rise is gone up, in tiles a second. */
const CLIMB = 1.9
/** How much longer a jump lasts with somebody holding on to one's collar. */
const AIRY = 2.2
/** For how long a bush lies flat, and how long it takes to get up. */
export const FLAT = 40, RISES = 0.5
/** From how far one who lies in wait is smelled, and a courier. */
const SMELLS = 10, PURSE = 60
/** From how near the weaker run, for how long, and how fast. */
const DREAD = 6, SCURRY = 1.7
/** How far a poke goes, how long whoever gets it sees stars, and how long until the next. */
const POKE = 5.5, STARS = 0.9, REST = 7
/** On a road, and unnoticed: how much of the usual. */
const TROT = 1.25, FOG = 0.5
const TREES = new Set(['oak', 'pine', 'dead', 'palm', 'birch']), LOW = new Set(['bush', 'stump', 'stone', 'nut'])

export interface Print { x: number; y: number; way: number; left: boolean; age: number }
export interface Talents extends System {
  /** What is being lent just now, if anything is. */
  of: Talent | null
  /** Whether it is at it at this moment, as when the player is in the air, in the water or on a road, for whoever draws it; and which way they are going. */
  busy: boolean
  way: number
  /** The rise being gone up: where its top is, and how far up the player has come. */
  climbing: { x: number; y: number; top: number; t: number } | null
  /** What lies flat, by its tile, and for how long it has. */
  flat: Map<number, { x: number; y: number; age: number }>
  /** Who has been smelled, and the gold footprints of whoever has a purse. */
  scent: Actor | null
  prints: Print[]
  /** The last poke: from where to whom, and how long ago. */
  poke: { from: { x: number; y: number; z: number }; to: Actor; age: number } | null
  /** Those who are running from a shadow, and until when; and how long ago it last rose. */
  cowed: Map<Actor, number>
  shadow: number
}
export const talentsOn = (sim: Sim): Talents => sim.system<Talents>('talents')

export function talents(): Talents {
  let trees: Uint8Array | null = null, low: Uint8Array | null = null, long = 0, falls = false, step = 0, near = 0, rest = 0, tired = 0, spoke = -99, posed = false, looks = 0
  /** Which tiles of the world have a tree on them that could make way, and which have something low that isn't somebody's. */
  const survey = (sim: Sim) => {
    const a = sim.world
    trees = new Uint8Array(a.w * a.h); low = new Uint8Array(a.w * a.h)
    for (const p of a.props) { const k = tileAt(a, p.x, p.y); if (a.blocked[k] === GROWTH && TREES.has(p.type)) trees[k] = 1; if (a.hurdle[k] === Hurdle.Low && LOW.has(p.type)) low[k] = 1 }
  }
  /** How high the feet are of whoever stands there, which in water is on its bed. */
  const footAt = (sim: Sim, x: number, y: number) => groundAt(sim.area, x, y) * STEP - (wetAt(sim.area, x, y) ? SINK : 0)
  /** The first time it is of use, and once in a while after that, it says so. */
  const speak = (sim: Sim) => { const { pet } = companyOn(sim); if (!pet || !me.of || sim.speech || sim.encounter || sim.time - spoke < 75) return; spoke = sim.time; say(sim, pet, pick(sim.random, TALENTS[me.of].says)) }
  /** Which way the player means to go, or null. */
  const bound = (sim: Sim): { x: number; y: number } | null => {
    const p = sim.player, to = sim.path[0], x = to ? to.x - p.x : sim.course.x, y = to ? to.y - p.y : sim.course.y, d = Math.hypot(x, y)
    return d < 0.05 || (!to && sim.course.released) ? null : { x: x / d, y: y / d }
  }
  /** Whether there are trees all about the player, near enough: then they go on making way until there is a way out without them. */
  const among = (sim: Sim): boolean => {
    const a = sim.world, from = tileAt(a, sim.player.x, sim.player.y), seen = new Set([from]), todo = [from]
    if (a.blocked[from] === GROWTH) return true
    while (todo.length) {
      if (seen.size > 500) return false
      const k = todo.pop()!
      for (const n of [k - 1, k + 1, k - a.w, k + a.w]) if (n >= 0 && n < a.blocked.length && !seen.has(n) && a.blocked[n] !== SOLID && a.blocked[n] !== GROWTH) { seen.add(n); todo.push(n) }
    }
    return true
  }
  const scurry = (sim: Sim, a: Actor, dt: number) => {
    if ((me.cowed.get(a) ?? 0) < sim.time) { a.mind = undefined; a.numb = Math.max(a.numb, 4); a.mood = 'home'; a.timer = 4; me.cowed.delete(a); return }
    if (a.stun > 0) { a.stun -= dt; drive(sim, a, 0, 0, dt, 8); return }
    const [x, y] = wayOut(sim, a, sim.player)
    drive(sim, a, x * WALK * SCURRY, y * WALK * SCURRY, dt, 11)
  }
  const pose = (sim: Sim, n: number | undefined) => { if (n !== undefined || posed) sim.player.pose = n; posed = n !== undefined }

  /** What each does at every step. go is the way the player means to go. */
  const DO: Record<Talent, (sim: Sim, pet: Actor, dt: number, go: { x: number; y: number } | null) => void> = {
    climb(sim, _, dt, go) {
      const p = sim.player, a = sim.area, along = companyOn(sim)
      tired -= dt
      if (!me.climbing) {
        if (!go || tired > 0 || !grounded(sim, p) || sim.blown || sim.oof !== null) return
        const x = p.x + go.x * 0.5, y = p.y + go.y * 0.5, k = tileAt(a, x, y)
        if (footAt(sim, x, y) <= footAt(sim, p.x, p.y) + 0.1 || shut(sim, p, k) || a.hurdle[k]) return
        me.climbing = { x, y, top: footAt(sim, x, y), t: 0 }
        sim.happen('climb', p)
        speak(sim)
      }
      const c = me.climbing
      c.t += dt
      me.busy = true
      along.lead = { x: p.x + (go?.x ?? 0) * 0.95, y: p.y + (go?.y ?? 0) * 0.95, fast: 14 }
      const over = footAt(sim, p.x, p.y) >= c.top
      if (!go || over || c.t > 0.9) { if (!over) tired = 0.4; else p.z = Math.max(0, Math.min(p.z, 0.05)); me.climbing = null; return }
      const up = lift(sim, p)
      p.vz = 0
      p.z += Math.min(CLIMB * dt, Math.max(0, c.top + 0.06 - up))
      if (up >= c.top) { p.vx = go.x * WALK; p.vy = go.y * WALK }
      p.facing = Math.atan2(go.y, go.x)
      pose(sim, KNEE[Math.floor(c.t * 9) % 2])
    },
    swim(sim) {
      const p = sim.player, v = Math.hypot(p.vx, p.vy)
      if (!wetAt(sim.area, p.x, p.y) || v < 1) return
      me.busy = true
      companyOn(sim).lead = { x: p.x + (p.vx / v) * 1.25, y: p.y + (p.vy / v) * 1.25, fast: 9 }
      speak(sim)
    },
    drift(sim, pet, dt, go) {
      const p = sim.player
      if (grounded(sim, p) || !long) { long = 0; return }
      // It is the coming down that takes its time, for as long as they are on their way somewhere: whoever lets go of the mouse comes down like anyone else.
      if (p.vz < 0) {
        if (!falls && go) { falls = true; const fall = Math.max(0.12, long - sim.aloft); sim.heft = (2 * (p.z + p.vz * fall)) / (fall * (fall + dt)); speak(sim) }
        else if (!go && sim.heft < GRAVITY) { sim.heft = GRAVITY; long = sim.span = 0; return }
      }
      if (sim.aloft < 0.12) return
      me.busy = true
      pose(sim, STAR)
      companyOn(sim).lead = { x: p.x + 0.02, y: p.y + 0.06, z: lift(sim, p) + 1.5 - groundAt(sim.area, pet.x, pet.y) * STEP, fast: 22, face: p.facing }
    },
    trample(sim, _, dt, go) {
      const p = sim.player, a = sim.world, along = companyOn(sim)
      near = Math.max(0, near - dt)
      if (go && Math.hypot(p.vx, p.vy) > 1.5) for (const d of [0.6, 1, 1.4]) for (const side of [0, 0.25, -0.25]) {
        const x = p.x + go.x * d - go.y * side, y = p.y + go.y * d + go.x * side, k = tileAt(a, x, y)
        if (a.hurdle[k] !== Hurdle.Low || !low![k]) continue
        const at = { x: Math.floor(x) + 0.5, y: Math.floor(y) + 0.5 }
        a.hurdle[k] = Hurdle.None
        me.flat.set(k, { ...at, age: 0 })
        along.lead = { ...at, fast: 24 }
        near = 0.3
        sim.happenAt('bowl', { ...at, region: a.region[k] })
        speak(sim)
      }
      me.busy = near > 0
      if (!near) along.lead = null
    },
    scent(sim, pet) {
      const p = sim.player, along = companyOn(sim), was = me.scent
      me.scent = sim.actors.filter(a => a.mood === 'hidden' && !a.mind && Math.hypot(a.x - p.x, a.y - p.y) < SMELLS).sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[0] ?? null
      if (!me.scent) { along.lead = null; return }
      const way = Math.atan2(me.scent.y - p.y, me.scent.x - p.x)
      me.busy = true
      along.lead = { x: p.x + Math.cos(way) * 1.15, y: p.y + Math.sin(way) * 1.15, face: way }
      if (was !== me.scent) { sim.happen('sniff', pet); speak(sim) }
    },
    coins(sim, pet, dt) {
      const p = sim.player, a = sim.world
      for (const o of me.prints) o.age += dt
      me.prints = me.prints.filter(o => o.age < 2.4)
      if ((step -= dt) > 0) return
      step = 0.17
      const cell = a.cell?.[tileAt(a, p.x, p.y)], to = sim.actors.filter(o => o.traits?.behavior === 'flee' && !o.mind && a.cell?.[tileAt(a, o.x, o.y)] === cell).sort((q, r) => Math.hypot(q.x - p.x, q.y - p.y) - Math.hypot(r.x - p.x, r.y - p.y))[0]
      const far = to ? Math.hypot(to.x - p.x, to.y - p.y) : Infinity
      // Once they are in sight nobody needs telling.
      if (far > PURSE || far < 7) { near = 0; return }
      const way = Math.atan2(to!.y - p.y, to!.x - p.x), left = Math.round(near / 0.62) % 2 === 0, side = left ? 0.17 : -0.17
      near = near > 5.5 ? 1.1 : near + 0.62
      const x = p.x + Math.cos(way) * near - Math.sin(way) * side, y = p.y + Math.sin(way) * near + Math.cos(way) * side
      me.busy = true
      if (!wetAt(a, x, y)) me.prints.push({ x, y, way, left, age: 0 })
      if (sim.time - spoke > 75) { sim.happen('sniff', pet); speak(sim) }
    },
    light(sim) { me.busy = true; if (sim.hour > 20.2 || sim.hour < 4) speak(sim) },
    hush(sim) {
      const p = sim.player
      me.busy = true
      if (sim.actors.some(a => prowls(a.traits) && a.mood === 'idle' && Math.hypot(a.x - p.x, a.y - p.y) < a.traits!.sight)) speak(sim)
    },
    gallop(sim, _, __, go) {
      const p = sim.player, g = sim.area.ground[tileAt(sim.area, p.x, p.y)], along = companyOn(sim), v = Math.hypot(p.vx, p.vy)
      along.lead = null
      if (!go || v < WALK * 0.8 || !(g === Ground.Road || g === Ground.Bridge)) return
      me.busy = true
      // A nose in front, on the side nearer the viewer.
      const side = p.vx > 0 ? 1 : -1
      along.lead = { x: p.x + (p.vx / v) * 0.55 - (p.vy / v) * 0.6 * side, y: p.y + (p.vy / v) * 0.55 + (p.vx / v) * 0.6 * side, fast: 10 }
      speak(sim)
    },
    awe(sim, pet, dt) {
      const p = sim.player, rank = rankOf(pet.look)
      me.shadow += dt
      for (const a of sim.actors) {
        const t = a.traits
        if (t?.behavior !== 'roam' || a.mind || a.post || t.strength >= rank || Math.hypot(a.x - p.x, a.y - p.y) > DREAD) continue
        if (!me.cowed.size && me.shadow > 3) { me.shadow = 0; sim.happen('loom', pet); speak(sim) }
        if (!me.cowed.has(a)) sim.happen('eep', a)
        me.cowed.set(a, sim.time + 1.8)
        a.route = []
        a.mood = 'idle'
        a.mind = scurry
      }
      me.busy = me.shadow < 2.2 || me.cowed.size > 0
      if (me.cowed.size) me.shadow = Math.min(me.shadow, 1.4)
    },
    ping(sim, pet, dt) {
      const p = sim.player
      rest = Math.max(0, rest - dt)
      if (me.poke) me.poke.age += dt
      if (rest > 0 || sim.shield > 0 || Math.hypot(pet.x - p.x, pet.y - p.y) > 4) return
      const foe = sim.actors.filter(a => a.mood === 'chase' && prowls(a.traits) && !a.mind && a.stun <= 0 && Math.hypot(a.x - p.x, a.y - p.y) < POKE).sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[0]
      if (!foe) return
      rest = REST
      me.busy = true
      me.poke = { from: { x: pet.x, y: pet.y, z: pet.z }, to: foe, age: 0 }
      foe.stun = Math.max(foe.stun, STARS)
      sim.happen('zap', foe)
      speak(sim)
    },
    woods(sim, _, dt) {
      const p = sim.player, k = tileAt(sim.area, p.x, p.y)
      if (sim.area.blocked[k] !== GROWTH) return
      me.busy = true
      if ((step -= dt) <= 0 && Math.hypot(p.vx, p.vy) > 0.5) { step = 0.28; sim.happen('wriggle', p) }
      speak(sim)
    },
  }

  const me: Talents = {
    name: 'talents', of: null, busy: false, way: 0, climbing: null, flat: new Map(), scent: null, prints: [], poke: null, cowed: new Map(), shadow: 9,
    happened(sim, h) {
      // The drifting jump goes up as fast and as high as any, and is as long in all as brings it down with the music.
      if (h.kind !== 'jump' || h.actor !== sim.player || me.of !== 'drift') return
      const usual = (2 * LEAP) / GRAVITY
      long = sim.airs ? sim.airs(usual * AIRY, false, false) : usual * AIRY
      falls = false
      // A long jump drifts for as long as it lasts anyway.
      if (sim.span) { long = sim.span; falls = true; speak(sim); return }
      sim.player.vz = LEAP
      sim.heft = GRAVITY
    },
    step(sim, dt) {
      const along = companyOn(sim), out = sim.area === sim.world && !!along.pet && !sim.scene && !sim.blown, of = out ? talentOf(along.look!) : null, go = of ? bound(sim) : null, p = sim.player
      // What has been trodden flat gets up again, once nobody is standing on it.
      for (const [k, o] of me.flat) {
        o.age += dt
        if (o.age < FLAT || sim.area !== sim.world) continue
        if ([p, ...sim.actors].some(a => Math.abs(a.x - o.x) < 1.6 && Math.abs(a.y - o.y) < 1.6)) { o.age = FLAT - 2; continue }
        if (!sim.world.hurdle[k]) { sim.world.hurdle[k] = Hurdle.Low; sim.happenAt('wriggle', { ...o, region: sim.world.region[k] }) }
        if (o.age > FLAT + RISES) me.flat.delete(k)
      }
      if (of !== me.of) {
        for (const a of me.cowed.keys()) a.mind = undefined
        me.cowed.clear()
        Object.assign(me, { of, climbing: null, scent: null, prints: [], poke: null, shadow: 9 })
        along.lead = null
        long = near = rest = step = 0
        spoke = -99
        if (of) survey(sim)
      }
      me.busy = false
      if (go) me.way = Math.atan2(go.y, go.x)
      if (of === 'climb' || of === 'swim' || of === 'drift') along.lead = null
      if (!me.climbing && of !== 'drift') pose(sim, undefined)
      if (of === 'drift' && grounded(sim, p)) pose(sim, undefined)
      if (of) DO[of](sim, along.pet!, dt, go)
      const stands = sim.area === sim.world && sim.world.blocked[tileAt(sim.world, p.x, p.y)] === GROWTH
      let inTrees = of === 'woods' || stands
      if (!inTrees && sim.area === sim.world && sim.knack.woods) inTrees = (looks -= dt) > 0 || among(sim)
      if (looks <= 0) looks = 0.4
      if (inTrees && !trees) survey(sim)
      sim.knack = !of && !inTrees ? NO_KNACK : { wade: of === 'swim' ? 1 : NO_KNACK.wade, road: of === 'gallop' ? TROT : 1, woods: inTrees ? trees : null, climbs: of === 'climb', seen: of === 'hush' ? FOG : 1 }
    },
    entered(sim, area) { if (area !== sim.world) { for (const k of me.flat.keys()) sim.world.hurdle[k] = Hurdle.Low; me.flat.clear(); sim.knack = NO_KNACK; pose(sim, undefined); me.busy = false; me.of = null } },
  }
  return me
}
