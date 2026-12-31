import { away } from './away.ts'
import { cats } from './cats.ts'
import { chimneys } from './chimneys.ts'
import { collectors } from './collectors.ts'
import { maps } from './maps.ts'
import { shiny } from './shiny.ts'
import { bounties } from './bounties.ts'
import { draftPoster } from './draftposter.ts'
import { guardians } from './guardians.ts'
import { night } from './night.ts'
import { first } from './first.ts'
import { ownShopFront } from './ownshop.ts'
import type { Show } from './show.ts'
import { stones } from './stones.ts'
import { tempers } from './tempers.ts'
import { territories } from './territories.ts'
import { company } from './company.ts'
import { fishing } from './fishing.ts'
import { hive } from './hive.ts'
import { paintings } from './paintings.ts'
import { sights } from './sights.ts'
import { market } from './market.ts'
import { smash } from './smash.ts'
import { touches } from './touches.ts'
import { passers } from './passers.ts'
import { nooks } from './nooks.ts'
import { talents } from './talents.ts'
import { towns } from './towns.ts'
import { kids } from './kids.ts'
import { traders } from './traders.ts'
import { turnkeys } from './turnkeys.ts'

// Everything to be seen beside the land and who is in it, one to a line: a new one is a file beside this one that makes it,
// and its line here.

export const makeShows = (): Show[] => [
  tempers(),
  shiny(),
  away(),
  maps(),
  stones(),
  cats(),
  bounties(),
  territories(),
  chimneys(),
  draftPoster(),
  guardians(),
  night(),
  first(),
  company(),
  collectors(),
  traders(),
  kids(),
  talents(),
  hive(),
  fishing(),
  paintings(),
  sights(),
  ownShopFront(),
  market(),
  towns(),
  smash(),
  touches(),
  passers(),
  nooks(),
  turnkeys(),
]
