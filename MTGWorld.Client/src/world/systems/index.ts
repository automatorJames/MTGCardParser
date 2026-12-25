import { rematch } from '../../foe/rematch.ts'
import { across } from '../../foe/sitters.ts'
import { bounties } from './bounties.ts'
import { chart } from './chart.ts'
import { comeback } from './comeback.ts'
import { den } from './den.ts'
import type { System } from './system.ts'
import { travels } from './travels.ts'

// Everything that goes on in the world, one to a line: a new one is a file beside this one that makes it, and its line here.

export const makeSystems = (): System[] => [
  across(),
  den(),
  chart(),
  comeback(),
  travels(),
  bounties(),
  rematch(),
]
