import { current } from '../../cards/world.ts'
import { soup } from '../market/api.ts'
import type { Ask } from './index.ts'

/** A bowl at the night market has been eaten: what it cost, if there was anything to pay with. */
export const marketAsk: Ask = async (night, { say }) => {
  if (!current()) return
  const { coins } = await soup(night as number)
  if (!coins) say('You have no coins left, so Old Ladle gives you the soup for nothing.')
}
