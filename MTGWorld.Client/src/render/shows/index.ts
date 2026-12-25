import { bounties } from './bounties.ts'
import { draftPoster } from './draftposter.ts'
import { guardians } from './guardians.ts'
import { night } from './night.ts'
import type { Show } from './show.ts'
import { tempers } from './tempers.ts'
import { territories } from './territories.ts'

// Everything to be seen beside the land and who is in it, one to a line: a new one is a file beside this one that makes it,
// and its line here.

export const makeShows = (): Show[] => [
  tempers(),
  bounties(),
  territories(),
  draftPoster(),
  guardians(),
  night(),
]
