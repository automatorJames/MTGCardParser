import type { HatKey } from '../../art/hats.ts'
import { HAT_WORDS, REMARKS } from '../hats/words.ts'
import { hash2 } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { say } from '../sim/places.ts'
import { type Actor, isActor } from '../sim/types.ts'
import type { System } from './system.ts'

/** How many days one can wear a hat before people begin to remark on that; how near they must be to call something out, and how many seconds there are between two who do. */
const LONG = 3, NEAR = 2.5, APART = 16

export interface Hats extends System {
  worn: HatKey | null
  /** Puts one on, or takes it off. That one has it is for others to see to. */
  wear(sim: Sim, hat: HatKey | null): void
}
export const hatsOn = (sim: Sim): Hats => sim.system<Hats>('hats')

/** What the player has on their head, and what the townsfolk think of it. */
export function hats(): Hats {
  /** The day it was put on, the one before it if people haven't seen it changed yet, and who has said their piece in this town. */
  let since = 0, was: HatKey | null = null, wait = 3
  const said = new Set<number>(), own = new WeakMap<Actor, string[]>()
  const from = (list: readonly string[], a: Actor, day: number) => list[Math.floor(hash2(a.variant, day, 41) * list.length)]
  /** What this one thinks: nearly everybody has something to say of a hat, and a few of there being none. */
  const opinion = (sim: Sim, a: Actor): string | null => {
    const luck = hash2(a.variant, sim.day, 43), words = HAT_WORDS.find(h => h.key === me.worn)
    if (!words) return luck < 0.2 ? from(REMARKS.none, a, sim.day) : null
    if (luck > 0.8) return null
    if (was && was !== me.worn && luck < 0.3) return from(REMARKS.changed, a, sim.day)
    if (sim.day - since >= LONG && luck < 0.35) return from(REMARKS.same, a, sim.day)
    return luck < 0.45 ? from(REMARKS.any, a, sim.day) : from(words.opinions, a, sim.day)
  }
  /** The first thing they say is of the hat, and after that they are as they were. */
  const tell = (sim: Sim) => {
    if (sim.area.kind !== 'town' && sim.area.kind !== 'room') return
    for (const a of sim.actors) {
      if (a.look !== 'villager' || !a.lines.length) continue
      const mine = own.get(a) ?? a.lines, of = opinion(sim, a)
      own.set(a, mine)
      // That there is no hat can wait until they have said what they had to say.
      a.lines = !of ? mine : me.worn ? [of, ...mine] : [...mine.slice(0, 2), of, ...mine.slice(2)]
      if (of) a.said = 0
    }
  }
  const me: Hats = {
    name: 'hats', worn: null,
    wear(sim, hat) {
      if (hat === me.worn) return
      if (me.worn) was = me.worn
      me.worn = hat
      since = sim.day
      said.clear()
      sim.happen(hat ? 'hat' : 'unhat', sim.player)
      tell(sim)
    },
    entered(sim, area) { if (area.kind === 'town') { said.clear(); wait = 3 } tell(sim) },
    step(sim, dt) {
      if (sim.area.kind !== 'town' || !me.worn || sim.speech || sim.errand || (wait -= dt) > 0) return
      const p = sim.player, a = sim.actors.find(o => own.has(o) && !said.has(o.id) && o.lines.length > own.get(o)!.length && Math.hypot(o.x - p.x, o.y - p.y) < NEAR)
      if (!a) return
      said.add(a.id)
      wait = APART
      a.waits = Math.max(a.waits, 2.5)
      say(sim, a, a.lines[0])
      a.said = 1
    },
    dawn(sim) { if (me.worn === 'rooster') sim.happen('crow', sim.player); if (sim.speech && isActor(sim.speech.of)) return; tell(sim) },
    save: () => (me.worn || was ? { worn: me.worn, since, was } : undefined),
    load(_, saved) { ({ worn: me.worn, since, was } = saved as { worn: HatKey | null; since: number; was: HatKey | null }) },
  }
  return me
}
