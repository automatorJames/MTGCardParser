import type { Site, SiteKind } from '../area.ts'
import type { Sim } from '../sim.ts'
import { castle } from './castle.ts'
import { cat } from './cat.ts'
import { door } from './door.ts'
import { dungeon } from './dungeon.ts'
import { exit } from './exit.ts'
import { hive } from './hive.ts'
import { home } from './home.ts'
import { keep } from './keep.ts'
import { landmark } from './landmark.ts'
import { pass } from './pass.ts'
import type { Place } from './place.ts'
import { shopfront } from './shopfront.ts'
import { shrine } from './shrine.ts'
import { sign } from './sign.ts'
import { thing } from './thing.ts'
import { town } from './town.ts'
import { toy } from './toy.ts'
import { stall } from './stall.ts'
import { nook } from './nook.ts'

// Every kind of place there is, one to a line. A new kind is a file beside this one, and its line here.

const PLACES = (): Place[] => [
  town,
  keep,
  dungeon,
  hive,
  home,
  shrine,
  pass,
  castle,
  landmark,
  sign,
  door,
  exit,
  thing,
  cat,
  toy,
  shopfront,
  stall,
  nook,
]

let known: Map<SiteKind, Place> | null = null
/** What to do with a site: one of a kind no one has seen to yet is shut. */
export function placeOf(site: Site): Place {
  known ??= new Map(PLACES().map(p => [p.kind, p]))
  return known.get(site.kind) ?? { kind: site.kind, enter: closed }
}
export function closed(sim: Sim, site: Site) { sim.notice = `${site.name}: closed for now.` }

/** What the right button would do at a site. */
export function promptOf(sim: Sim, site: Site): string {
  const own = typeof site.prompt === 'function' ? site.prompt(sim, site) : site.prompt
  return own ?? placeOf(site).prompt?.(sim, site) ?? `Enter ${site.name.replace(/^The /, 'the ')}`
}
