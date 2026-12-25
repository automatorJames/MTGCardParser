import { tileAt } from '../area.ts'
import { breathe, TIPTOE } from '../dungeon.ts'
import { grounded } from '../sim/body.ts'
import { say } from '../sim/places.ts'
import { SLASH, WALK } from '../sim/types.ts'
import { stop } from '../sim/walk.ts'
import type { System } from './system.ts'

/** What goes on in the den of the sleeping dragon (rooms/den.ts). */
export function den(): System {
  let jingled = 0
  return {
    name: 'den',
    /** Fires that a spark will light, and pots, which were asking for it. */
    struck(sim, touched) {
      const { den } = sim.area
      if (!den) return
      for (const f of den.fires) {
        if (f.lit || !touched(f.site.x, f.site.y)) continue
        f.lit = true
        f.site.name = 'Brazier'
        sim.happenAt('lit', f.site)
        if (den.open || den.fires.some(o => !o.lit)) continue
        den.open = true
        for (const k of den.gate) sim.area.blocked[k] = 0
        const k = den.gate[1]
        sim.happenAt('gate', { x: (k % sim.area.w) + 0.5, y: Math.floor(k / sim.area.w) + 0.5, region: f.site.region })
        sim.notice = 'That was the last brazier! To the north, a gate goes down.'
      }
      for (const q of den.pots) {
        if (!q.whole || !touched(q.x, q.y)) continue
        q.whole = false
        sim.area.blocked[q.k] = 0
        sim.happenAt('smash', { x: q.x, y: q.y, region: sim.regionHere })
      }
    },
    /** Lights the torches as the player comes by, and sees to the dragon and what she makes of them. */
    step(sim, dt) {
      const { den } = sim.area
      if (!den) return
      const p = sim.player, d = den.dragon, here = p.y < den.threshold && !sim.blown
      for (const t of den.torches) if (!t.lit && Math.hypot(t.x - p.x, t.y - p.y) < 6.5) { t.lit = true; sim.happenAt('kindle', { x: t.x, y: t.y, region: sim.regionHere }) }
      if (den.coins.has(tileAt(sim.area, p.x, p.y)) && grounded(sim, p) && Math.abs(p.stride - jingled) > 0.6) { jingled = p.stride; sim.happenAt('jingle', { x: p.x, y: p.y, region: sim.regionHere }) }
      const v = Math.hypot(p.vx, p.vy), noise = !here ? 0 : v > TIPTOE || !grounded(sim, p) ? Math.max(0.5, v / WALK) : sim.sinceSwing < SLASH.time ? 0.8 : 0
      const heard = breathe(d, dt, noise, sim.random)
      if (heard) sim.happenAt(heard, d.site)
      if (heard === 'sneeze') {
        stop(sim)
        sim.blown = { x: p.x, y: p.y, t: 0, to: den.mat }
        sim.soot = 9
      }
      if (d.speak > 0 && (d.speak -= dt) <= 0) { say(sim, d.site, 'Mm? Oh. You want the card in the chest? Take it, dear. I have two.'); sim.happenAt('tame', d.site) }
    },
  }
}
