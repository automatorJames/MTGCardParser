import { merged } from '../../merged.ts'
import { fetched } from './bounties.ts'
import { latch, snip } from './first.ts'
import type { Happening } from '../../world/sim.ts'
import type { Synth } from '../synth.ts'
import { WILD } from './wild.ts'
import { living } from './living.ts'
import { PACKS } from './packs.ts'
import { GUARDIANS } from './guardians.ts'
import { NIGHT } from './night.ts'
import { ownshop } from './ownshop.ts'
import { SMALL } from './small.ts'
import { TALENTS } from './talents.ts'
import { HIVE } from './hive.ts'
import { deep } from './deep.ts'
import { MARKET } from './market.ts'
import { MARVELS } from './marvels.ts'
import { NOOKS } from './nooks.ts'
import { TRADE } from './trade.ts'

// What is heard of a happening, by its kind, past the first of them (effects.ts). A new one, or a file of them, is a file
// beside this one, and its line here. It fades with how far off it happened. One with the name of an effect would never be heard.

export type Noises = Record<string, (s: Synth, h: Happening) => void>

export const NOISES: Noises = merged<Noises[string]>('noises',
  WILD,
  { fetched },
  living,
  PACKS,
  GUARDIANS,
  NIGHT,
  { snip, latch },
  SMALL,
  TALENTS,
  HIVE,
  deep,
  ownshop,
  MARKET,
  MARVELS,
  NOOKS,
  TRADE,
)
