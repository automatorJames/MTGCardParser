import { gone } from './away.ts'
import { chart } from './chart.ts'
import { comeback } from './comeback.ts'
import { den } from './den.ts'
import { shiny } from './shiny.ts'
import { maps } from './maps.ts'
import { stones } from './stones.ts'
import type { System } from './system.ts'
import { travels } from './travels.ts'

// Everything that goes on in the world, one to a line: a new one is a file beside this one that makes it, and its line here.

export const makeSystems = (): System[] => [
  den(),
  chart(),
  comeback(),
  travels(),
  shiny(),
  gone(),
  maps(),
  stones(),
]
