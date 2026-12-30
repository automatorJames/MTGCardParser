import { castleModel } from '../../art/castles.ts'
import { hillModel } from '../../art/hill.ts'
import { hovelModel } from '../../art/hovel.ts'
import { barsModel, gateModel, signModel } from '../../art/gates.ts'
import { dungeonModel, keepModel, type Model, shrineModel, townModel } from '../../art/models.ts'
import { sightModel } from '../../art/sights.ts'
import { TOYS } from '../../art/toys/index.ts'
import type { Area, Site, SiteKind } from '../../world/area.ts'

// What each kind of place looks like from outside, where it stands in the land, one to a line. What it does is in world/places.

export interface Building {
  kind: SiteKind
  /** Its model, on the ground at the origin, with its way in to the south. */
  model(site: Site, area: Area): Model
  /** What sets one apart from others of its kind and its land: those that share this share a model. */
  key?(site: Site, area: Area): string
  /** For a pass, what bars it, which sinks into the ground when it is opened. */
  bars?(site: Site): Model
}

/** The land a castle holds. */
const holding = (s: Site, a: Area) => a.territories![s.territory! - 1]

const BUILDINGS: Building[] = [
  { kind: 'town', model: s => townModel(s.region, s.v), key: s => String(s.v > 0.5) },
  { kind: 'keep', model: s => keepModel(s.region) },
  { kind: 'dungeon', model: s => dungeonModel(s.region) },
  { kind: 'hive', model: () => hillModel() },
  { kind: 'home', model: s => hovelModel(s.region) },
  { kind: 'shrine', model: s => shrineModel(s.region) },
  { kind: 'castle', model: (s, a) => castleModel(holding(s, a).native, holding(s, a).owner), key: (s, a) => `${holding(s, a).native}/${holding(s, a).owner}` },
  { kind: 'pass', model: s => gateModel(s.which!, s.pass!.half), key: s => String(s.which), bars: s => barsModel(s.which!, s.pass!.half) },
  { kind: 'sign', model: s => signModel(s.ways!, s.region), key: s => s.ways!.map(o => o.way).join() },
  { kind: 'landmark', model: s => sightModel(s.which!), key: s => String(s.which) },
  { kind: 'toy', model: s => TOYS[s.piece!](s), key: s => `${s.piece}/${s.which ?? 0}` },
]

export const buildingOf = (site: Site): Building | undefined => BUILDINGS.find(b => b.kind === site.kind)
