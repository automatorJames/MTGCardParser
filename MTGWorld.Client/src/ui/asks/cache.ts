import { current, type Player, world } from '../../cards/world.ts'
import { nooksOn } from '../../world/systems/nooks.ts'
import type { Ask } from './index.ts'

interface Hoard { cards: { name: string; copy: number; foil: boolean }[]; coins: number; swag: string | null; player: Player }

/** Opens a hiding place (MTGWorld.Server/Caches), and shows what was in it. Whatever else there was besides cards shows itself. */
export const cache: Ask = async (with_, { game, found, say, opened }) => {
  if (!current()) return
  const it = with_ as { id: string; from: string }
  let got: Hoard
  try { got = await world.ask<Hoard>('/caches', it) } catch (e) { nooksOn(game.sim).taken.delete(it.id); throw e }
  world.has(got.player)
  if (!got.cards.length) say('Empty. Somebody has been here before you. You, by the look of the boots.')
  opened(it.id)
  got.cards.forEach((c, i) => found(c.name, i ? 0 : got.coins, undefined, it.id))
}
