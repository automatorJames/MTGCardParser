import type { Site } from '../../world/area.ts'
import type { Model } from '../models.ts'
import { boastModel } from '../towns/boasts.ts'
import { outfitterModel } from './outfitter.ts'
import { jettyModel } from './jetty.ts'
import { newsstandModel } from './newsstand.ts'
import { scarecrowModel } from './scarecrow.ts'
import { rackModel, tableModel } from './yard.ts'

// How the small things look that stand about in towns and by the roads (world/toys), by their piece, one to a line.

export const TOYS: Record<string, (s: Site) => Model> = {
  boast: s => boastModel(s.region, s.which!),
  outfitter: s => outfitterModel(s.region),
  jetty: s => jettyModel(s.which!),
  newsstand: s => newsstandModel(s.region),
  scarecrow: s => scarecrowModel(s.region),
  cardtable: s => tableModel(s.region),
  broomrack: s => rackModel(s.region),
}
