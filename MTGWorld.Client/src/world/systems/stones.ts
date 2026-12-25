import type { Site } from '../area.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { ambusher, swing, threatened } from '../sim/blow.ts'
import { guardOf, say } from '../sim/places.ts'
import { SLASH, turnTo } from '../sim/types.ts'
import { type Hears, NOTHING } from '../wild/told.ts'

/** The five of a ring's nine stones that sing, as they stand round its middle (shrineModel in art/models.ts), from the lowest. */
export const SINGING = [0, 1, 2, 3, 4].map(i => { const a = Math.PI * (0.72 + (i / 4) * 1.56); return { x: Math.cos(a) * 1.45, y: Math.sin(a) * 1.45 } })
/** How much of its tune a ring sings, each time it has been answered. */
const ROUNDS = [3, 4, 5]
/** Seconds from a note to the next, before the first, and until it sings again to someone who has forgotten it; and how far off one may wander. */
const NOTE = 0.46, BEFORE = 0.9, PATIENCE = 7, AWAY = 5.5, REACH = 3.7

/** A ring's own tune: it goes up and down by steps for the most part, never stays where it is, and is the same whenever it is sung. */
export function tuneOf(id: number): number[] {
  const r = rng(id * 7919 + 17), tune = [Math.floor(r() * 5)]
  while (tune.length < ROUNDS[ROUNDS.length - 1]) { const last = tune[tune.length - 1], next = last + (r() < 0.5 ? -1 : 1) * (r() < 0.7 ? 1 : 2); if (next >= 0 && next < 5) tune.push(next) }
  return tune
}

export interface Stones extends Hears {
  /** The ring that is being listened to, what it is about, how far its tune goes this time, how much of it has been given back, and how often that went wrong. */
  ring: Site | null
  doing: 'sing' | 'wait' | 'play'
  round: number
  got: number
  missed: number
  tune: readonly number[]
  /** When each stone last sounded, by the time of the world. */
  rung: number[]
  long(): number
  /** What a ring has to say to whoever stands before it. */
  enter(sim: Sim, ring: Site): void
  ask(sim: Sim, ring: Site): string
  /** Whether the music had better be quiet. */
  hush(): boolean
}
export const stonesOf = (sim: Sim): Stones => sim.system<Stones>('stones')

/** Rings of stones that sing a few notes, and would like to hear them back. Nobody has to; there is no hurry, and nothing is lost by a wrong one. */
export function stones(): Stones {
  let next = 0, sung = 0, since = 0, hum = 3
  const done = new Set<number>(), ringing = (sim: Sim, i: number, ring: Site) => { me.rung[i] = sim.time; const s = SINGING[i]; sim.happen('resound', { ...sim.player, x: ring.x + s.x, y: ring.y + s.y, region: ring.region }, i) }
  const awake = (sim: Sim, s: Site) => !guardOf(sim, s) && sim.beaten.has(`${s.kind}/${s.id}`)
  const over = (id: number) => done.has(id) || me.told.stones.includes(id)
  const sing = (wait = BEFORE) => { me.doing = 'sing'; me.got = 0; sung = 0; next = wait }
  const me: Stones = {
    name: 'stones', told: NOTHING, ring: null, doing: 'sing', round: 0, got: 0, missed: 0, tune: [], rung: [-9, -9, -9, -9, -9],
    long: () => ROUNDS[me.round],
    hush: () => !!me.ring,
    ask: (sim, s) => (!awake(sim, s) ? `Look at ${s.name}` : over(s.id) ? `Play ${s.name}` : `Listen to ${s.name}`),
    enter(sim, s) {
      if (!awake(sim, s)) { sim.notice = guardOf(sim, s) ? 'The stones are quiet while somebody guards them. Beat the guard first.' : 'The stones are quiet. A creature nearby has frightened them.'; return }
      me.ring = s
      me.round = me.missed = since = 0
      me.tune = tuneOf(s.id)
      if (over(s.id)) { me.doing = 'play'; say(sim, s, 'You have solved these stones already. Strike them for fun, if you like.') }
      else { sing(1.6); say(sim, s, 'Five of the stones hum a tune. Strike the same stones in the same order.') }
    },
    step(sim, dt) {
      const ring = me.ring
      if (!ring) {
        // A ring that is awake hums to itself, now and then, when someone goes by.
        const s = sim.area === sim.world && (hum -= dt) <= 0 ? sim.world.sites.find(s => s.kind === 'shrine' && Math.hypot(s.x - sim.player.x, s.y - sim.player.y) < 9) : null
        if (hum <= 0) hum = 1
        if (s && !over(s.id) && awake(sim, s)) { hum = 5; ringing(sim, tuneOf(s.id)[0], s) }
        return
      }
      if (sim.area !== sim.world || Math.hypot(ring.x - sim.player.x, ring.y - sim.player.y) > AWAY) { me.ring = null; hum = 6; return }
      // Nobody is set upon while they listen.
      sim.grace = Math.max(sim.grace, 0.5)
      since += dt
      if (me.doing === 'sing' && (next -= dt) <= 0) {
        if (sung === me.long()) { me.doing = 'wait'; since = 0; return }
        ringing(sim, me.tune[sung++], ring)
        next = NOTE * (sung === me.long() ? 1.2 : 1)
      } else if (me.doing === 'wait' && since > PATIENCE) sing(0)
    },
    prompt: sim => (me.ring && !threatened(sim) ? (me.doing === 'sing' ? 'Listen\u2026' : 'Strike a stone') : null),
    act(sim, toward) {
      const ring = me.ring, p = sim.player
      if (!ring || threatened(sim) || ambusher(sim)) return false
      // One points at a stone about halfway up it, and is taken to point as high up as the slash is.
      const off = (s: { x: number; y: number }) => { const dx = ring.x + s.x - p.x, dy = ring.y + s.y - p.y + (SLASH.up - 0.4) / sim.slope; return Math.abs(turnTo(toward ?? p.facing, Math.atan2(dy, dx))) + Math.hypot(dx, dy) * 0.02 }
      const near = SINGING.map((s, i) => ({ i, far: Math.hypot(ring.x + s.x - p.x, ring.y + s.y - p.y), off: off(s) })).filter(s => s.far < REACH).sort((a, b) => a.off - b.off)[0]
      if (!near || near.off > 1.5) return false
      const s = SINGING[near.i], blows = sim.blows
      swing(sim, Math.atan2(ring.y + s.y - p.y, ring.x + s.x - p.x))
      if (sim.blows === blows) return true
      // It is the stone that is heard, and not the blow.
      const blow = sim.happenings.findLast(h => h.kind === 'swing')
      if (blow) blow.kind = 'strum'
      since = 0
      ringing(sim, near.i, ring)
      if (me.doing !== 'wait') return true
      if (near.i === me.tune[me.got]) me.got++
      else {
        me.missed++
        sim.happenAt('bonk', { x: ring.x + s.x, y: ring.y + s.y, region: ring.region })
        // One may begin again from the front at any time.
        if (near.i === me.tune[0]) me.got = 1
        else sing(1.1)
        return true
      }
      if (me.got < me.long()) return true
      sim.happenAt('answered', ring)
      if (++me.round < ROUNDS.length) { sing(1.4); return true }
      me.round = ROUNDS.length - 1
      me.doing = 'play'
      done.add(ring.id)
      sim.happenAt('chorus', ring)
      sim.wants.push({ kind: 'ask', ask: 'stones', with: ring.id })
      return true
    },
  }
  return me
}
