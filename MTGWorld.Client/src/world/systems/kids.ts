import type { Area } from '../area.ts'
import { roomAt } from '../shops/house.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
import type { System } from './system.ts'

/** What a child has just called out, for whoever draws it (render/shows/kids.ts). */
export interface Shout { who: Actor; says: string; n: number }
export interface Kids extends System { shout: Shout | null }

/** How long they are quiet between two rows, how long each has for what they say, and from how far off they are heard. */
const QUIET = [2.5, 6], EACH = 1.7, HEARD = 9

/** The children in the card shops shout at each other over their games, one after another. They do it to nobody who isn't in the room, and hold their tongues while anybody is speaking to the player. */
export function kids(): Kids {
  let talk: [number, string][] = [], left = 1.5, room: Area | null = null, last = -1
  const me: Kids = {
    name: 'kids', shout: null,
    entered(_, area) { talk = []; left = 1.5; room = area; last = -1; me.shout = null },
    step(sim: Sim, dt) {
      const shop = sim.area === room ? sim.area.shop : undefined
      if (!shop?.banter.length || (left -= dt) > 0) return
      if (sim.speech || sim.encounter) { left = 1; return }
      const p = sim.player, here = roomAt(shop, p.x, p.y), child = (n: number) => sim.actors.find(a => a.kid === n)
      if (!talk.length) {
        const near = shop.banter.map((b, i) => ({ b, i })).filter(({ b }) => { const a = child(b[0][0]); return a && roomAt(shop, a.x, a.y) === here && Math.hypot(a.x - p.x, a.y - p.y) < HEARD }), fresh = near.filter(o => o.i !== last), one = (fresh.length ? fresh : near)[Math.floor(sim.random() * (fresh.length || near.length))]
        left = QUIET[0] + sim.random() * (QUIET[1] - QUIET[0])
        if (!one) return
        last = one.i
        talk = [...one.b]
      }
      const [n, says] = talk.shift()!, who = child(n)
      if (who) me.shout = { who, says, n: (me.shout?.n ?? 0) + 1 }
      left = talk.length ? EACH : QUIET[0] + sim.random() * (QUIET[1] - QUIET[0])
    },
  }
  return me
}
