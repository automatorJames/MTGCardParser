import type { Site } from '../area.ts'
import { say } from '../sim/places.ts'
import { GRAVITY, LEAP } from '../sim/types.ts'
import type { Sim } from '../sim.ts'
import { type Doing, type Hop, landing, SIGHTS } from '../toys/sights.ts'
import { FORGETS } from '../toys/sundial.ts'
import type { System } from './system.ts'

export interface SightsSystem extends System {
  /** How often each was tried, and which of them the player has been to. */
  tries: number[]
  seen: boolean[]
  /** What was last done, and how long ago, for whatever moves then. */
  last: { which: number; n: number; age: number } | null
  /** Seconds left of light feet. */
  light: number
  /** How often the sundial has been pushed, less what it has forgotten of that. */
  hurry: number
}
export const sightsOn = (sim: Sim): SightsSystem => sim.system<SightsSystem>('sights')

/** How much less a jump weighs with an angel's feather up one's sleeve. */
const FEATHER = 0.4

/** The eighteen sights: what each does when it is tried, and the flights that some of them send the player on. */
export function sights(): SightsSystem {
  let hops: (Hop & { from: { x: number; y: number; z: number } })[] = [], t = 0, soon: { left: number; what: () => void }[] = []
  function fly(sim: Sim, all: Hop[]) {
    const p = sim.player
    let from = { x: p.x, y: p.y, z: 0 }
    hops = all.map(h => { const o = { ...h, from }; from = { x: h.x, y: h.y, z: h.end ?? 0 }; return o })
    t = 0
    sim.stop()
  }
  function tried(this: void, me: SightsSystem, sim: Sim, s: Site) {
    const which = s.which!, n = me.tries[which]++
    if (hops.length) return
    me.last = { which, n, age: 0 }
    const d: Doing = {
      sim, x: s.x, y: s.y, n,
      say: (...lines) => say(sim, s, lines[n % lines.length]),
      noise: (kind, force) => sim.happenAt(kind, s, force),
      fly: (...all) => fly(sim, all),
      land: (way, far) => landing(sim, s.x, s.y, way, far),
      later: (left, what) => { soon.push({ left, what }) },
      light: seconds => { me.light = seconds },
    }
    SIGHTS[which].act(d)
    if (me.seen[which]) return
    me.seen[which] = true
    sim.wants.push({ kind: 'ask', ask: 'sight', with: which })
  }
  return {
    name: 'sights', tries: SIGHTS.map(() => 0), seen: SIGHTS.map(() => false), last: null, light: 0, hurry: 0,
    begin(sim) {
      for (const s of sim.world.sites) {
        const sight = s.kind === 'landmark' && SIGHTS[s.which!]
        if (sight) Object.assign(s, { name: sight.name, tall: sight.tall, prompt: sight.prompt, reach: 3.1, act: () => tried(this, sim, s) })
      }
    },
    happened(sim, h) {
      // A jump with the feather goes up as fast as ever, and takes its time over the rest.
      if (h.kind === 'jump' && this.light > 0 && h.x === sim.player.x) {
        // That is longer than the long jump, which it takes the place of.
        if (sim.span) { sim.span = 0; sim.player.vz = LEAP; sim.heft = GRAVITY }
        sim.heft *= FEATHER
      }
    },
    step(sim, dt) {
      this.light = Math.max(0, this.light - dt)
      this.hurry = Math.max(0, this.hurry - dt / FORGETS)
      if (this.last) this.last.age += dt
      for (const o of soon) o.left -= dt
      const due = soon.filter(o => o.left <= 0)
      soon = soon.filter(o => o.left > 0)
      if (sim.area === sim.world) for (const o of due) o.what()
      const hop = hops[0], p = sim.player
      if (!hop) return
      t = Math.min(1, t + dt / hop.long)
      const { from } = hop, end = hop.end ?? 0
      p.x = p.safeX = from.x + (hop.x - from.x) * t
      p.y = p.safeY = from.y + (hop.y - from.y) * t
      p.z = from.z + (end - from.z) * t + 4 * hop.high * t * (1 - t)
      p.vx = p.vy = p.vz = 0
      sim.grace = Math.max(sim.grace, 2)
      if (t < 1) return
      hops.shift()
      t = 0
      if (!hops.length) { p.z = 0; sim.happen('land', p) }
    },
    act: () => hops.length > 0,
    entered(_, area) { if (area.kind !== 'world') { hops = []; soon = [] } },
    save() { return { tries: this.tries, seen: this.seen } },
    load(_, saved) { const o = saved as Partial<SightsSystem>; SIGHTS.forEach((_, i) => { this.tries[i] = o.tries?.[i] ?? 0; this.seen[i] = !!o.seen?.[i] }) },
  }
}
