import { book } from './book.tsx'
import { collector } from './collector.tsx'
import { bounties, pick } from './bounties.tsx'
import { decks } from './decks.tsx'
import { rematch } from './rematch.tsx'
import { map } from './map.tsx'
import { letter } from './letter.tsx'
import { hallGame } from './hallgame.tsx'
import type { Player } from '../../cards/world.ts'
import { cupTable, precons, rules, tourney } from './cup.tsx'
import { draft, draftTable } from './draft.tsx'
import { packRack, packs } from './packs.tsx'
import { prize } from '../guardian/Prize.tsx'
import { guardian } from '../guardian/Talk.tsx'
import { morning } from './morning.tsx'
import { deepDoor } from './deep.tsx'
import { ownShopScreens } from './ownshop.tsx'
import type { Screen } from './screen.ts'
import { bench, rack, swag } from './things.tsx'
import { inn } from './inn.tsx'
import { gate } from './gate.tsx'
import { family } from './family.tsx'
import { ownBed } from './ownbed.tsx'
import { shop, stall } from './shop.tsx'
import { dare, maps } from './wild.tsx'
import { swap } from './swap.tsx'
import { trader } from './trader.tsx'
import { equipment, outfitter } from './gear.tsx'
import { mirror } from './mirror.tsx'
import { mulligan } from './mulligan.tsx'
import { scarecrow } from './scarecrow.tsx'
import { well } from './well.tsx'
import { keptshelf, nightmarket } from './market.tsx'
import { report } from './report.tsx'

// Every screen that opens over the world, one to a line: a new one is a file beside this one, and its line here.

const SCREENS: Screen[] = [
  book,
  decks,
  map,
  draft,
  draftTable,
  tourney,
  cupTable,
  precons,
  rules,
  packs,
  packRack,
  morning,
  shop,
  swag,
  bench,
  maps,
  dare,
  rack,
  bounties,
  pick,
  rematch,
  hallGame,
  letter,
  stall,
  collector,
  trader,
  inn,
  gate,
  family,
  ownBed,
  guardian,
  prize,
  swap,
  equipment,
  outfitter,
  mirror,
  mulligan,
  scarecrow,
  well,
  deepDoor,
  ...ownShopScreens,
  nightmarket,
  keptshelf,
  report,
]

/** Those one sits over for a while and thinks, which have the quiet music. Under any other, which is only looked at, the music goes on. */
const QUIET = new Set(['book', 'decks', 'draft', 'drafttable', 'tourney', 'cuptable', 'precons', 'packs', 'packrack', 'shop', 'stall', 'collector', 'trader', 'swag', 'bench', 'rack', 'equipment', 'outfitter', 'mulligan', 'owndeed', 'ownshop', 'nightmarket', 'keptshelf', 'pick', 'prize'])
export const isQuiet = (s: Screen): boolean => QUIET.has(s.name)

export const screenOf = (name: string): Screen | undefined => SCREENS.find(s => s.name === name)
/** The one that is open as this player's game is gone on with, if they were in the middle of one. */
export const openAtOnce = (player: Player | null): Screen | undefined => SCREENS.find(s => s.atOnce?.(player))
export const buttons = SCREENS.filter(s => s.button).sort((a, b) => a.button!.order - b.button!.order)
