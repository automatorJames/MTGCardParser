import { dig, sung } from '../../cards/wild.ts'
import type { Ask } from './index.ts'

export const WILD: Record<string, Ask> = {
  /** Has what a torn map led to. */
  async dig(scrap, { found }) { const { card, coins } = await dig(scrap as number); if (card) found(card, coins) },
  /** A ring of stones has been answered. */
  async stones(ring, { found, say }) { const { card, coins } = await sung(ring as number); if (card) found(card, coins); say(card ? 'It was under the flat one all along.' : 'The stones have nothing more to give but their company.') },
}
