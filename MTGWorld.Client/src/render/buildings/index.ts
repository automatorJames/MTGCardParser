import { dungeonModel, keepModel, type Model, shrineModel, townModel } from '../../art/models.ts'
import type { Site, SiteKind } from '../../world/area.ts'

// What each kind of place looks like from outside, where it stands in the land, one to a line. What it does is in world/places.

export interface Building {
  kind: SiteKind
  /** Its model, on the ground at the origin, with its way in to the south. */
  model(site: Site): Model
  /** What sets one apart from others of its kind and its land: those that share this share a model. */
  key?(site: Site): string
}

const BUILDINGS: Building[] = [
  { kind: 'town', model: s => townModel(s.region, s.v), key: s => String(s.v > 0.5) },
  { kind: 'keep', model: s => keepModel(s.region) },
  { kind: 'dungeon', model: s => dungeonModel(s.region) },
  { kind: 'shrine', model: s => shrineModel(s.region) },
]

export const buildingOf = (site: Site): Building | undefined => BUILDINGS.find(b => b.kind === site.kind)
