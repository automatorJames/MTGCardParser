import { marvels } from '../../cards/marvels.ts'
import { served } from '../../cards/small.ts'
import type { SmashKind } from '../../world/marvels/things.ts'
import { type Spill, smashOn } from '../../world/systems/smash.ts'
import type { Ask } from './index.ts'

const NOTHING: Spill = { what: 'nothing', coins: 0, card: null, name: '', says: '' }

export const MARVEL_ASKS: Record<string, Ask> = {
  /** Something has been broken: was there anything in it? If nobody can say, there wasn't. */
  async smashed(with_, { game: { sim }, say, found }) {
    const { kind, x, y } = with_ as { kind: SmashKind; x: number; y: number }, it = served() ? await marvels.smashed(kind).catch(() => NOTHING) : NOTHING
    smashOn(sim).spill(sim, it, x, y)
    if (it.card) found(it.card, 0); else if (it.what === 'junk') say(`${it.name}. ${it.says}`)
  },
  /** One of the bird's feathers has been picked up. The first brings something with it. */
  async feather(_, { found }) {
    const c = served() ? await marvels.feather().catch(() => null) : null
    if (!c?.card) return
    found(c.card, 0)
  },
}
