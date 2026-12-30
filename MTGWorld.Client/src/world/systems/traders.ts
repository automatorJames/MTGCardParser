import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
import { soulOf, type Spot } from '../talk/who.ts'
import { TRADING, tradersIn } from '../trade/traders.ts'
import type { System } from './system.ts'

/** What the screen is told that they are traded with on: who is the id everybody in the towns has (talk/who.ts). */
export interface Trading { who: string; name: string; look: string; region: number; variant: number; day: number }
export interface Traders extends System {
  /** Those in the house the player is in who want to trade, and haven't yet today. */
  here: Actor[]
  /** The day on which each last traded or had enough of it, by their ids. */
  done: Map<string, number>
  /** They have, for today. */
  finish(sim: Sim, who: string): void
  /** The one of them with this id, if they want to trade now. */
  wants(who: string): Actor | undefined
}
export const tradersOf = (sim: Sim): Traders => sim.system<Traders>('traders')
export const tradingWith = (sim: Sim, a: Actor): Trading => ({ who: a.soul!, name: a.name, look: a.look, region: a.region, variant: a.variant, day: sim.day })

/** Some of those in the card shops and the Duelists' Halls want to trade. In a shop one goes up to them; in a hall they also play, and are asked at their table (rooms/regulars.ts). */
export function traders(): Traders {
  let day = -1, room: Area | null = null
  /** Those who have something to say of their own while they want to trade, and what they had before. */
  const had = new Map<Actor, string[]>()
  const settle = (sim: Sim) => {
    for (const [a, lines] of had) { a.lines = lines; a.said = 0 }
    had.clear()
    ;[day, room, me.here] = [sim.day, sim.area, []]
    const spot = sim.actors.map(a => soulOf(sim.world, a.soul)?.spot).find(Boolean) as Spot | undefined
    if (!sim.town || !spot || !TRADING.includes(spot)) return
    const ids = new Set(tradersIn(sim.world, sim.town.id, spot, day).map(s => s.id))
    me.here = sim.actors.filter(a => a.soul && ids.has(a.soul) && me.done.get(a.soul) !== day)
    for (const a of me.here) if (!a.serves) { had.set(a, a.lines); a.lines = ['Do you want to trade cards?']; a.said = 0 }
  }
  const me: Traders = {
    name: 'traders', here: [], done: new Map(),
    entered: settle,
    step(sim) {
      if (sim.area !== room || sim.day !== day) settle(sim)
      for (const a of me.here) {
        if (a.serves || !a.said) continue
        a.said = 0
        // They have been spoken to, and didn't only call something out themselves.
        if (sim.sinceReach > 0.1) continue
        sim.speech = null
        sim.wants.push({ kind: 'open', screen: 'trader', with: tradingWith(sim, a) })
      }
    },
    prompt(sim) {
      const a = me.here.find(a => sim.target === a || (a.serves && sim.target === a.serves))
      return a ? (a.serves ? `Ask ${a.name} for a duel or a trade` : `Trade cards with ${a.name}`) : null
    },
    finish(sim, who) { me.done.set(who, sim.day); settle(sim) },
    wants: who => me.here.find(a => a.soul === who),
    save: () => (me.done.size ? { done: [...me.done].filter(([, on]) => on === day) } : undefined),
    load(_, saved) { me.done = new Map((saved as { done: [string, number][] }).done) },
  }
  return me
}
