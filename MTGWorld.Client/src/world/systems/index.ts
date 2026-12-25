import { chart } from './chart.ts'
import { comeback } from './comeback.ts'
import { den } from './den.ts'
import { guardians } from './guardians.ts'
import type { System } from './system.ts'

// Everything that goes on in the world, one to a line: a new one is a file beside this one that makes it, and its line here.

export const makeSystems = (): System[] => [
  den(),
  chart(),
  comeback(),
  guardians(),
]
