import { hardnessAt, spawn } from '../sim/people.ts'
import { remove } from '../sim/blow.ts'
import type { Actor, Look } from '../sim/types.ts'
import { type Hears, NOTHING, spotNear, wayTo } from '../wild/told.ts'

export interface Shiny extends Hears { who: Actor | null }

/** How near the player it turns up, how far off it is let be, and for how many seconds. */
const NEAR = 26, OFF = 44, LEFT = 75, FOR = 15

/** Once in a long while a creature is all the wrong colors, and glitters. When one is about is for the server to say; it roams the land the player is in, out of sight, until they come across it. */
export function shiny(): Shiny {
  let far = 0, wait = 0, chimes = 0
  const me: Shiny = {
    name: 'shiny', told: NOTHING, who: null,
    step(sim, dt) {
      if (sim.area !== sim.world || sim.banished || (wait -= dt) > 0) return
      const n = me.told.shiny, post = `shiny/${n}`, there = me.who && sim.mobs.includes(me.who)
      if (n === null || sim.beaten.has(post)) { if (there && me.who!.mood !== 'bolt') remove(sim, me.who!); me.who = null; return }
      if (there) {
        // It chimes, so softly that one looks round for it.
        const d = Math.hypot(me.who!.x - sim.player.x, me.who!.y - sim.player.y)
        if (d < 16 && sim.time > chimes) { chimes = sim.time + 2.5 + sim.random() * 2; sim.happen('glitter', me.who!) }
        far = d > LEFT ? far + dt : 0
        if (far < FOR) return
        remove(sim, me.who!)
      }
      far = 0
      wait = 1
      const at = spotNear(sim, sim.player, NEAR, OFF)
      if (!at) return
      const a = spawn(sim, 'roam', at.x, at.y, hardnessAt(sim, at.x, at.y))
      me.who = Object.assign(a, { look: `shiny/${a.look}` as Look, name: `Shiny ${a.name}`, post })
      sim.notice = `Something glitters, off to the ${wayTo(sim.player, at)}.`
    },
  }
  return me
}
