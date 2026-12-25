import { layJetties, WAYS } from '../toys/jetties.ts'
import type { Sim } from '../sim.ts'
import { stop } from '../sim/walk.ts'
import type { System } from './system.ts'

/** What came up. A fish has a length in inches, and record says whether it is the longest yet. */
export interface Caught { kind: 'fish' | 'junk' | 'coins' | 'card'; name: string; says: string; inches: number; record: boolean; coins: number; card: string | null }

/** Seconds a cast is in the air, how long it is at the least and at the most until something takes it, and for how long it then has hold. */
const FLIGHT = 0.55, SOONEST = 2.2, LATEST = 7, HOLD = 0.75, HAUL = 0.5
/** How far out the bob lands. */
const REACH = 2.6
const EARLY = ['Too soon! Nothing had bitten yet. You startled a duck.', 'Too soon! Wait until the float goes under.', 'Too soon! You have caught some water.', 'Too soon! The fish was still looking at the worm.']
const LATE = ['Too late! The fish is gone, and so is the worm.', 'Too late! The fish has eaten the worm and left.', 'Too late! That felt like a big one, too.', 'Too late! Pull as soon as the float goes under.']

export interface Line { phase: 'cast' | 'wait' | 'bite' | 'haul'; t: number; /** Where the bob is, or will come down. */ x: number; y: number; /** Which way the water is. */ way: number; bites: number; nibbles: number[]; dip: number }
export interface Fishing extends System {
  line: Line | null
  /** The last thing caught, until the player has seen it. */
  caught: Caught | null
  land(sim: Sim, caught: Caught): void
}
export const fishingOn = (sim: Sim): Fishing => sim.system<Fishing>('fishing')

/** Fishing off a jetty: the button casts, the bob twitches a few times for nothing, then goes under, and the button strikes while it is down. What was on the hook is for the game's server to say. */
export function fishing(): Fishing {
  let quips = 0
  const quip = (sim: Sim, list: string[]) => { sim.notice = list[quips++ % list.length] }
  const cast = (sim: Sim) => {
    const site = sim.near, p = sim.player
    if (me.line || !site) return
    const [dx, dy] = WAYS[site.which!], wait = SOONEST + sim.random() * (LATEST - SOONEST), nibbles: number[] = []
    for (let t = 1 + sim.random(); t < wait - 0.7; t += 0.9 + sim.random() * 1.8) nibbles.push(t)
    stop(sim)
    p.vx = p.vy = 0
    p.facing = Math.atan2(dy, dx)
    sim.sinceReach = 0
    sim.reachedTo = p.facing
    me.caught = null
    me.line = { phase: 'cast', t: 0, x: site.x + dx * REACH + dy * (sim.random() - 0.5), y: site.y + dy * REACH + dx * (sim.random() - 0.5), way: p.facing, bites: wait, nibbles, dip: 0 }
    sim.happen('cast', p)
  }
  const me: Fishing = {
    name: 'fishing', line: null, caught: null,
    begin(sim) { layJetties(sim, cast, 'Cast a line') },
    entered() { me.line = null },
    step(sim, dt) {
      const l = me.line, p = sim.player
      if (!l) return
      // Whoever fishes is let be; and walking off, or jumping, leaves it.
      if (Math.hypot(p.vx, p.vy) > 0.6 || p.z > 0.1 || sim.path.length) { me.line = null; return }
      sim.grace = Math.max(sim.grace, 1.5)
      p.facing = l.way
      l.t += dt
      l.dip = Math.max(0, l.dip - dt)
      const here = { x: l.x, y: l.y, region: p.region }
      if (l.phase === 'cast' && l.t >= FLIGHT) { l.phase = 'wait'; l.t = 0; sim.happenAt('plop', here) }
      else if (l.phase === 'wait') {
        if (l.t >= l.bites) { l.phase = 'bite'; l.t = 0; sim.happenAt('bite', here) }
        else if (l.nibbles.length && l.t >= l.nibbles[0]) { l.nibbles.shift(); l.dip = 0.22; sim.happenAt('nibble', here) }
      } else if (l.phase === 'bite' && l.t >= HOLD) { me.line = null; quip(sim, LATE); sim.happenAt('nibble', here) }
      else if (l.phase === 'haul' && l.t >= HAUL) { me.line = null; sim.wants.push({ kind: 'ask', ask: 'fish' }) }
    },
    act(sim) {
      const l = me.line
      if (!l) return false
      if (l.phase === 'wait') { me.line = null; quip(sim, EARLY); sim.happenAt('nibble', { x: l.x, y: l.y, region: 0 }) }
      else if (l.phase === 'bite') { l.phase = 'haul'; l.t = 0; sim.happenAt('haul', { x: l.x, y: l.y, region: 0 }); sim.sinceReach = 0; sim.reachedTo = l.way }
      return true
    },
    prompt: () => (!me.line || me.line.phase === 'haul' ? null : 'Strike as it goes under'),
    land(sim, caught) { me.caught = caught; sim.happen(caught.kind === 'junk' ? 'junk' : 'landed', sim.player, caught.inches) },
  }
  return me
}
