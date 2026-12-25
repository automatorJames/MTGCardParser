import { chart } from './chart.ts'
import { comeback } from './comeback.ts'
import { company } from './company.ts'
import { den } from './den.ts'
import { fishing } from './fishing.ts'
import { hats } from './hats.ts'
import { paintings } from './paintings.ts'
import { paper } from './paper.ts'
import { sights } from './sights.ts'
import type { System } from './system.ts'
import { toys } from './toys.ts'

// Everything that goes on in the world, one to a line: a new one is a file beside this one that makes it, and its line here.

export const makeSystems = (): System[] => [
  den(),
  chart(),
  comeback(),
  fishing(),
  paintings(),
  sights(),
  toys(),
  hats(),
  company(),
  paper(),
]
