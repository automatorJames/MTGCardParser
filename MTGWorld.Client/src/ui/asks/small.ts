import { served, small } from '../../cards/small.ts'
import { current } from '../../cards/world.ts'
import { type HallGame, REGULARS, soulAt } from '../../world/rooms/regulars.ts'
import { say } from '../../world/sim/places.ts'
import { fishingOn } from '../../world/systems/fishing.ts'
import { tradersOf, tradingWith } from '../../world/systems/traders.ts'
import { voicesOf } from '../../world/systems/voices.ts'
import { soulOf } from '../../world/talk/who.ts'
import type { Ask } from './index.ts'

/** Who has said today that they've had their game: after that they talk, as others do. */
const told = new Set<string>()

/** What the small things have to ask of the game's server. */
export const SMALL_ASKS: Record<string, Ask> = {
  /** Somebody at the tables of a card shop is asked for a game, and has had it for today or hasn't. */
  hallgame(with_, { game: { sim }, open }) {
    const it = with_ as HallGame, played = current()?.parts?.hall as string[] | undefined
    if (!current()) return
    sim.speech = null
    // Whoever has had their game may still want to trade.
    const trades = tradersOf(sim).wants(soulAt(it))
    if (played?.includes(it.place) && trades) { open('trader', tradingWith(sim, trades)); return }
    if (played?.includes(it.place)) { const at = sim.area.sites.find(s => s.name === it.name); const soul = soulOf(sim.world, sim.actors.find(a => a.serves === at)?.soul); if (at) say(sim, at, soul && told.has(it.place) ? voicesOf(sim).speak(sim, soul) : REGULARS[it.regular].done); told.add(it.place) } else open('hallgame', it)
  },
  /** One of the eighteen sights has been walked to. */
  async sight(which, { say, found }) {
    if (!served()) return
    const c = await small.sight(which as number)
    if (!c.first) return
    say(c.card ? `You have seen all eighteen sights of the world! The Society of Eighteen Sights sends you ${c.coins} coins and a card.` : `${c.seen} of the world\u2019s eighteen sights seen. You find ${c.coins} coins behind this one.`)
    if (c.card) found(c.card, 0)
  },
  /** Something is on the hook: what? */
  async fish(_, { game, found }) {
    if (!served()) return fishingOn(game.sim).land(game.sim, { kind: 'fish', name: 'A Small Fish', says: 'It has the look of somebody who has left the stove on.', inches: 5, record: false, coins: 0, card: null })
    const c = await small.fish()
    fishingOn(game.sim).land(game.sim, c)
    if (c.card) found(c.card, 0)
  },
}
