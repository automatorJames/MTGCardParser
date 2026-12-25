import { hall } from '../../draft/api.ts'
import type { Sim } from '../../world/sim.ts'
import { guideOf } from '../../world/systems/guide.ts'

/** The first time the player has the coins for a chair at the draft, whoever is behind the counter says so. Once is enough. */
export async function draftWord(sim: Sim, coins: number): Promise<string | null> {
  const guide = guideOf(sim)
  if (guide.has('draft')) return null
  const fee = Math.min(...(await hall.offers().catch(() => [])).map(o => o.lent.fee))
  if (!(coins >= fee) || !guide.first('draft')) return null
  return `Do I hear ${coins} coins jingling? A chair at today\u2019s draft is ${fee}. I lend the cards, you keep three of them, and nobody loses any. The poster is by my door.`
}
