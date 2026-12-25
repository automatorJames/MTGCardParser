import { company } from './company.ts'
import { fishing } from './fishing.ts'
import { paintings } from './paintings.ts'
import type { Show } from './show.ts'

// Everything to be seen beside the land and who is in it, one to a line: a new one is a file beside this one that makes it,
// and its line here.

export const makeShows = (): Show[] => [
  company(),
  fishing(),
  paintings(),
]
