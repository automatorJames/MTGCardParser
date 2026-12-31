import { type Area, Ground, openPass, type Site, tileAt } from '../area.ts'
import { type Guardian, guardianOf, heldBy, holders, lodgerOf, lordOf, postOf } from '../guardians/index.ts'
import { criers } from '../guardians/crier.ts'
import type { Girth } from '../mobs.ts'
import type { Sim } from '../sim.ts'
import { drive } from '../sim/body.ts'
import { actor, spawn } from '../sim/people.ts'
import { say } from '../sim/places.ts'
import { type Actor, MEETING, SHIELD, turnTo } from '../sim/types.ts'
import { stop } from '../sim/walk.ts'
import { wordOn } from '../talk/guardians.ts'
import type { System } from './system.ts'

/** The moments of a fall, in seconds from the blow: the guardian says its piece, we look at the gate, it opens, the new set comes out, the guardian makes way, and it is over. In a keep there is no gate to wait for. */
export const FALL = { said: 0.35, look: 2.7, open: 3.5, out: 5.6, aside: 6.4, last: 7.6, over: 11.4 }
/** How far off the player must be for a guardian to go round to the other side of its gate. */
const UNSEEN = 26
/** How near the player is when one turns to them, and how fast one walks. */
const SIGHT = 6, PACE = 2.6
/** How much of a body they are, which is how near one need come to talk to them. */
const BROAD: Girth = [1, 1, 2.4]

export interface Fall { guardian: Guardian; who: Actor; site: Site | null; t: number }
/** One who lodges in a keep makes less of it: what they say, and then they are off, for good. */
export const DEPARTS = { said: 0.35, goes: 3.4, over: 5 }

export interface Guardians extends System {
  /** Who holds which pass. */
  holds: Map<Site, Guardian>
  /** The fall the player is watching just now, if any. */
  fall: Fall | null
  beaten(sim: Sim, key: string): boolean
  /** The player has agreed to the duel. */
  challenge(sim: Sim, key: string): void
  /** What whoever keeps the cards knows: these are beaten. Any the world hasn't heard of yet has made way without a word. */
  heed(sim: Sim, beaten: readonly string[]): void
}
export const guardiansOf = (sim: Sim): Guardians => sim.system<Guardians>('guardians')

/** Those who hold the passes and the keeps: they stand before their gates, are talked to and dueled, and make way. */
export function guardians(): Guardians {
  const holds = new Map<Site, Guardian>(), at = new Map<string, Actor>()
  /** The gates that stand open though nobody was beaten for it, as the player was beyond them already when gates were first shut. */
  let free: number[] = [], tick = 0

  const won = (sim: Sim, g: Guardian) => sim.beaten.has(postOf(g))
  const siteOf = (g: Guardian) => { for (const [s, o] of holds) if (o === g) return s; return null }

  /** Where one stands: before the bars, on the player's side of them, or beside the way through once it is open. */
  const spot = (sim: Sim, s: Site): { x: number; y: number } => {
    const north = joined(sim, s) ?? (sim.player.y < s.y ? 1 : 0), post = s.pass!.posts[north]
    return s.pass!.closed ? post : beside(sim.world, s, post, north ? -1 : 1)
  }

  /** Which of the lands a gate joins the player is in, if either: the southern (0) or the northern. */
  const joined = (sim: Sim, s: Site): 0 | 1 | null => {
    const out = sim.trail[0]?.by, here = sim.world.cell?.[tileAt(sim.world, out?.ex ?? sim.player.x, out?.ey ?? sim.player.y)], [south, north] = s.pass!.joins
    return here === south ? 0 : here === north ? 1 : null
  }

  const settle = (sim: Sim, a: Actor, s: Site) => { const to = spot(sim, s); a.x = a.tx = to.x; a.y = a.ty = to.y; a.z = 0; a.facing = to.y > s.y ? Math.PI / 2 : -Math.PI / 2 }

  /** From now on they are at peace, and have other things to say. */
  const yields = (sim: Sim, a: Actor, g: Guardian) => { sim.beaten.add(postOf(g)); a.lines = [...g.lines.after]; a.said = 0; a.traits!.strength = 0 }

  /** Someone who stands where they were put, turns to whoever comes near, and walks if they are sent. */
  const mind = (sim: Sim, me: Actor, dt: number) => {
    const p = sim.player, dx = me.tx - me.x, dy = me.ty - me.y, d = Math.hypot(dx, dy)
    if (d > 0.15) {
      me.vain += dt
      if (me.vain > 5) { me.x = me.tx; me.y = me.ty; me.vain = 0 }
      const v = Math.min(PACE, d * 4)
      drive(sim, me, (dx / d) * v, (dy / d) * v, dt, 10)
      return
    }
    me.vain = 0
    drive(sim, me, 0, 0, dt, 10)
    const watched = sim.scene && me === self.fall?.who && self.fall.t > FALL.look && self.fall.t < FALL.out && self.fall.site
    const to = watched || p
    if (watched || Math.hypot(p.x - me.x, p.y - me.y) < SIGHT) me.facing += turnTo(me.facing, Math.atan2(to.y - me.y, to.x - me.x)) * (1 - Math.exp(-6 * dt))
  }

  /** What they are like as someone to duel. What they really begin with is the server's to say. */
  const as = (g: Guardian) => ({ look: g.look, name: g.name, strength: 5, life: 20, size: 1, sight: SIGHT, set: null, deck: g.key, pace: 0, poise: 1, girth: BROAD })

  const self: Guardians = {
    name: 'guardians', holds, fall: null,
    beaten: (sim, key) => { const g = guardianOf(key); return !!g && won(sim, g) },

    begin(sim) {
      for (const [s, g] of holders(sim.world)) { holds.set(s, g); if (won(sim, g) || free.includes(s.id)) openPass(sim.world, s.id) }
      for (const s of beyond(sim)) { free.push(s.id); openPass(sim.world, s.id) }
      for (const [s, g] of holds) {
        const post = s.pass!.posts[0], a = spawn(sim, 'guard', post.x, post.y, 5, s.region, as(g))
        Object.assign(a, { post: postOf(g), mind })
        settle(sim, a, s)
        at.set(g.key, a)
        if (won(sim, g)) yields(sim, a, g)
      }
    },

    step(sim, dt) {
      if (self.fall) watch(sim, self.fall, dt)
      if ((tick += dt) < 0.5) return
      tick = 0
      if (sim.trail.length || self.fall) return
      for (const [s, g] of holds) {
        const a = at.get(g.key)!, to = spot(sim, s)
        // Nobody can see both sides of a shut gate.
        if ((s.pass!.closed || Math.hypot(a.x - sim.player.x, a.y - sim.player.y) > UNSEEN) && Math.hypot(to.x - a.tx, to.y - a.ty) > 1) settle(sim, a, s)
      }
    },

    entered(sim, area) { criers(sim, area) },

    met(sim, foe) {
      const g = heldBy(foe.post)
      if (!g) return false
      if (won(sim, g)) {
        // Every other time it is of one of the others.
        const n = foe.said++, of = n % 2 ? wordOn(sim, g, n >> 1) : null
        say(sim, foe, of ?? foe.lines[(n >> 1) % foe.lines.length])
      }
      else sim.wants.push({ kind: 'open', screen: 'guardian', with: { key: g.key } })
      return true
    },

    prompt(sim) {
      const g = !sim.calm && !sim.threatened && heldBy(sim.guard?.post)
      return g ? `Talk to ${g.name}` : null
    },

    challenge(sim, key) {
      const g = guardianOf(key), foe = g && sim.actors.find(a => a.post === postOf(g))
      if (!g || !foe || won(sim, g) || sim.encounter) return
      stop(sim)
      sim.player.vx = sim.player.vy = 0
      sim.encounter = { foe, how: 'challenge', left: MEETING }
      sim.wants.push({ kind: 'ante', foe: g.name, deck: g.key, strength: 5, life: 20, by: `/guardians/${g.key}/duel`, says: g.lines.begin[Math.floor(sim.random() * g.lines.begin.length)] })
    },

    fell(sim, foe) {
      const g = heldBy(foe.post)
      if (!g) return false
      if (won(sim, g)) return g.home !== 'lodging'
      yields(sim, foe, g)
      self.fall = { guardian: g, who: foe, site: siteOf(g), t: 0 }
      sim.scene = { x: (foe.x + sim.player.x) / 2, y: (foe.y + sim.player.y) / 2, up: 1.3, near: 0.86 }
      // Nobody comes near while one watches, and there is no blinking about it.
      sim.shield = 0
      sim.away = true
      sim.speech = null
      sim.player.facing = Math.atan2(foe.y - sim.player.y, foe.x - sim.player.x)
      if (foe.mind === mind) foe.vz = 4.2
      sim.happen('felled', foe)
      return true
    },

    parted(sim, foe, _, won_) {
      const g = heldBy(foe.post)
      if (g && !won_) say(sim, foe, g.lines.win[Math.floor(sim.random() * g.lines.win.length)])
    },

    heed(sim, beaten) {
      if (self.fall || sim.encounter || sim.against) return
      for (const key of beaten) {
        const g = guardianOf(key)
        if (!g || won(sim, g)) continue
        // A lodger who was beaten while the page was away is gone, as systems/deep.ts sees.
        if (g.home === 'lodging') { sim.beaten.add(postOf(g)); sim.actors = sim.actors.filter(o => o.post !== postOf(g)); continue }
        const s = siteOf(g), a = at.get(key) ?? sim.actors.find(o => o.post === postOf(g))
        sim.beaten.add(postOf(g))
        if (s) openPass(sim.world, s.id)
        if (a) { yields(sim, a, g); if (s) settle(sim, a, s) }
      }
    },

    talking: () => !!self.fall,
    // On to the next thing there is to see, or to the end of it.
    hear() { const f = self.fall; if (f?.guardian.home === 'lodging') f.t = Math.max(f.t, DEPARTS.goes - 0.001); else if (f) f.t = f.t < FALL.look ? FALL.look - 0.001 : f.t >= FALL.last ? FALL.over : f.t },
    save: () => ({ free }),
    load(_, saved) { free = [...((saved as { free?: number[] }).free ?? [])] },
  }

  /** One falls, and the player watches. */
  function watch(sim: Sim, f: Fall, dt: number) {
    const was = f.t, { guardian: g, who, site } = f, { lines } = g, at = (t: number) => was < t && f.t >= t
    f.t += dt
    if (g.home === 'lodging') {
      if (at(DEPARTS.said)) say(sim, who, lines.lose[0])
      if (at(DEPARTS.goes)) { sim.speech = null; sim.actors = sim.actors.filter(o => o !== who); sim.happenAt('triumph', { x: who.x, y: who.y, region: sim.area.region[0] }) }
      if (f.t < DEPARTS.over) return
      self.fall = sim.scene = null
      sim.shield = SHIELD + sim.kit.calm
      sim.notice = `${g.name} has packed up and gone. The door to the trove is open.`
      return
    }
    if (at(FALL.said)) say(sim, who, lines.lose[0])
    if (site) {
      if (at(FALL.look)) { sim.scene = { x: site.x, y: site.y, up: 1.6, near: 0.92 }; sim.happenAt('rumble', site) }
      if (at(FALL.open)) { const shut = site.pass!.closed; openPass(sim.world, site.id); if (shut) sim.happenAt('gate', site) }
      if (at(FALL.aside)) { const to = spot(sim, site); who.tx = to.x; who.ty = to.y }
    } else if (at(FALL.look)) { sim.scene = { x: who.x, y: who.y + 0.6, up: 1.5, near: 0.95 }; sim.happen('rumble', who) }
    if (at(FALL.out)) {
      sim.speech = null
      sim.happen('unveil', who)
      sim.wants.push({ kind: 'ask', ask: 'proclaim', with: { by: g.key } })
    }
    if (at(FALL.last)) say(sim, who, lines.lose[lines.lose.length - 1])
    if (f.t < FALL.over) return
    self.fall = sim.scene = null
    sim.shield = SHIELD + sim.kit.calm
    sim.wants.push({ kind: 'ask', ask: 'guardian-spoils', with: { key: g.key } })
  }

  return self
}

/** The lord of a keep, on the dais of the hall. */
export function lord(sim: Sim, hall: Area, seat: Site): Actor {
  const g = lordOf(hall.region[0]), beaten = sim.beaten.has(postOf(g)), a = actor(sim, g.look, hall.region[0], g.name, null, seat.x, seat.y)
  const traits = { behavior: 'guard' as const, look: g.look, name: g.name, strength: beaten ? 0 : 5, life: 20, size: 1, pace: 0, poise: 1, sight: 9, wind: 0, loot: 0, jumps: false, set: null, deck: g.key, girth: BROAD, grip: 1, still: false }
  return Object.assign(a, {
    traits, post: postOf(g), serves: seat, facing: Math.PI / 2, lines: beaten ? [...g.lines.after] : [],
    // They keep to the dais, whose top is so high, and only turn to whoever comes up.
    mind(sim: Sim, me: Actor, dt: number) {
      const p = sim.player, hop = me.vz !== 0 || me.z > DAIS
      if (hop) { me.vz -= 21.7 * dt; me.z = Math.max(DAIS, me.z + me.vz * dt); if (me.z === DAIS) me.vz = 0 } else me.z = DAIS
      const off = Math.hypot(p.x - me.x, p.y - me.y) < 7 ? Math.atan2(p.y - me.y, p.x - me.x) : Math.PI / 2
      me.facing += turnTo(me.facing, off) * (1 - Math.exp(-6 * dt))
    },
    z: DAIS,
  })
}
/** Whoever lodges in a keep, in a room of their own, on the floor like everybody else. */
export function lodger(sim: Sim, area: Area): Actor {
  const { land, keep } = area.deep!, g = lodgerOf(land), { x, y } = keep!.lodger, a = actor(sim, g.look, land, g.name, null, x, y)
  const traits = { behavior: 'guard' as const, look: g.look, name: g.name, strength: 5, life: 20, size: 1, pace: 0, poise: 1, sight: 9, wind: 0, loot: 0, jumps: false, set: null, deck: g.key, girth: BROAD, grip: 1, still: false }
  return Object.assign(a, {
    traits, post: postOf(g), facing: Math.PI / 2, lines: [],
    mind(sim: Sim, me: Actor, dt: number) {
      const p = sim.player
      // Beaten they look it; and until then they can't quite keep still. The Temper never comes down.
      if (sim.beaten.has(me.post!)) me.pose = 4
      else if (me.look !== 'temper') me.pose = [0, 0, 0, 1, 0, 0, 2, 0, 0, 3][Math.floor(sim.time * 2.2) % 10]
      if (me.vz !== 0 || me.z > 0) { me.vz -= 21.7 * dt; me.z = Math.max(0, me.z + me.vz * dt); if (me.z === 0) me.vz = 0 }
      me.facing += turnTo(me.facing, Math.hypot(p.x - me.x, p.y - me.y) < 8 ? Math.atan2(p.y - me.y, p.x - me.x) : Math.PI / 2) * (1 - Math.exp(-6 * dt))
    },
  })
}
/** How high the dais stands over the floor. */
export const DAIS = 0.36

/** Room beside a way through for its guardian, clear of the masonry and out of the road: the nearest there is to where they stood. */
function beside(a: Area, s: Site, from: { x: number; y: number }, way: 1 | -1): { x: number; y: number } {
  const clear = (x: number, y: number) => { const k = tileAt(a, x, y); return !a.blocked[k] && !a.hurdle[k] && a.level[k] === a.level[tileAt(a, from.x, from.y)] }
  // Not behind a rock either, as one sees it from the south.
  let best = from, least = Infinity
  for (let v = 0; v <= 6; v++) for (let u = -7; u <= 7; u++) {
    const x = from.x + u, y = from.y + v * way
    if (Math.abs(x - s.x) < s.pass!.half + 1.5 || !clear(x, y) || !clear(x - 1, y) || !clear(x + 1, y)) continue
    const far = Math.abs(u) + v * 1.2 + (a.ground[tileAt(a, x, y)] === Ground.Road ? 3 : 0) + (clear(x, y + 1) && clear(x, y + 2) ? 0 : 2.5)
    if (far < least) { least = far; best = { x, y } }
  }
  return best
}

/** The gates that must have been open for the player to be where they are, though they are shut: none, but for someone who had crossed the world before there were any. */
function beyond(sim: Sim): Site[] {
  const { cell } = sim.world
  if (!cell) return []
  const in_ = (p: { x: number; y: number }) => cell[tileAt(sim.world, p.x, p.y)], out = sim.trail[0]?.by, here = in_(out ? { x: out.ex, y: out.ey } : sim.player), home = in_(sim.home)
  // The way with the fewest shut gates on it.
  const cost = new Map([[home, 0]]), by = new Map<number, { from: number; gate: Site }>(), gates = sim.world.sites.filter(s => s.pass)
  for (let n = 0; n < 8; n++) for (const gate of gates) for (const [from, to] of [gate.pass!.joins, [gate.pass!.joins[1], gate.pass!.joins[0]]]) {
    const c = (cost.get(from) ?? Infinity) + (gate.pass!.closed ? 1 : 0)
    if (c < (cost.get(to) ?? Infinity)) { cost.set(to, c); by.set(to, { from, gate }) }
  }
  const shut: Site[] = []
  for (let c = here; c !== home && by.has(c); c = by.get(c)!.from) if (by.get(c)!.gate.pass!.closed) shut.push(by.get(c)!.gate)
  return shut
}
