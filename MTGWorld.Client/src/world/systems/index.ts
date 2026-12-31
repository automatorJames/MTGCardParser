import { rematch } from '../../foe/rematch.ts'
import { across } from '../../foe/sitters.ts'
import { gone } from './away.ts'
import { bounties } from './bounties.ts'
import { cats } from './cats.ts'
import { chart } from './chart.ts'
import { comeback } from './comeback.ts'
import { collectors } from './collectors.ts'
import { company } from './company.ts'
import { deep } from './deep.ts'
import { den } from './den.ts'
import { kids } from './kids.ts'
import { links } from './links.ts'
import { drafting } from './drafting.ts'
import { guardians } from './guardians.ts'
import { guide } from './guide.ts'
import { fans } from './fans.ts'
import { night } from './night.ts'
import { maps } from './maps.ts'
import { seasons } from './seasons.ts'
import { shiny } from './shiny.ts'
import { stones } from './stones.ts'
import { first } from './first.ts'
import type { System } from './system.ts'
import { travels } from './travels.ts'
import { territories } from './territories.ts'
import { passers } from './passers.ts'
import { smash } from './smash.ts'
import { touches } from './touches.ts'
import { tidings } from './tidings.ts'
import { fishing } from './fishing.ts'
import { gear } from './gear.ts'
import { hill } from './hive.ts'
import { ownshop } from './ownshop.ts'
import { paintings } from './paintings.ts'
import { paper } from './paper.ts'
import { sights } from './sights.ts'
import { talents } from './talents.ts'
import { traders } from './traders.ts'
import { toys } from './toys.ts'
import { market } from './market.ts'
import { voices } from './voices.ts'
import { wish } from './wish.ts'
import { nooks } from './nooks.ts'

// Everything that goes on in the world, one to a line: a new one is a file beside this one that makes it, and its line here.

export const makeSystems = (): System[] => [
  across(),
  den(),
  chart(),
  comeback(),
  travels(),
  shiny(),
  gone(),
  maps(),
  stones(),
  cats(),
  bounties(),
  fans(),
  rematch(),
  territories(),
  links(),
  seasons(),
  guide(),
  drafting(),
  guardians(),
  night(),
  first(),
  fishing(),
  paintings(),
  sights(),
  toys(),
  gear(),
  company(),
  collectors(),
  traders(),
  kids(),
  talents(),
  hill(),
  paper(),
  deep(),
  ownshop(),
  market(),
  wish(),
  voices(),
  touches(),
  smash(),
  passers(),
  nooks(),
  // Last, when all the others have had their say at dawn.
  tidings(),
]
