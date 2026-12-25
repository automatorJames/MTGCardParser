import type { Site } from '../area.ts'
import { isHung, PAINTINGS } from '../paintings/canvas.ts'
import { aloft, moat, stepMoat } from '../paintings/moat.ts'
import { orb, stepOrb } from '../paintings/orb.ts'
import { stasis, stepStasis } from '../paintings/stasis.ts'
import { goInside, say } from '../sim/places.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'

const rules = (): Record<string, (sim: Sim, dt: number) => void> => ({ [moat.name]: stepMoat, [stasis.name]: stepStasis, [orb.name]: stepOrb })

/** Takes a run at a painting, and is in it. A covered one is only bumped against. */
export function dive(sim: Sim, s: Site) {
  if (sim.blown) return
  if (!isHung(sim, PAINTINGS[s.which!])) { say(sim, s, 'You bump your nose. This painting isn\u2019t dry yet, so you can\u2019t jump in.'); return }
  const p = sim.player
  sim.path = []
  sim.system<System & { into: Site | null }>('paintings').into = s
  sim.blown = { x: p.x, y: p.y, t: 0, to: { x: s.x, y: 1.15 } }
  sim.happen('dive', p)
}

/** The paintings: getting into them, and the rule that each is under. */
export function paintings(): System & { into: Site | null } {
  const all = rules()
  return {
    name: 'paintings',
    into: null,
    entered() { this.into = null },
    happened(sim, h) {
      if (h.kind !== 'jump' || sim.area.plan !== 'gallery') return
      // A jump up against one goes in, and that is what the sign is about.
      const p = sim.player, s = sim.area.sites.find(o => o.piece === 'painting' && Math.abs(o.x - p.x) < 1.35 && p.y < 3.2)
      if (s && Math.sin(p.facing) < -0.3) dive(sim, s)
    },
    step(sim, dt) {
      if (this.into && !sim.blown) { const s = this.into; this.into = null; sim.happen('splosh', sim.player); goInside(sim, s); return }
      const rule = sim.area.plan && all[sim.area.plan]
      if (rule) rule(sim, dt)
    },
    // There is nothing to be done with one's hands while they hold on to a balloon.
    act: sim => aloft(sim),
  }
}
