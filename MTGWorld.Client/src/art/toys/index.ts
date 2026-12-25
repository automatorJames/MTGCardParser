import type { Site } from '../../world/area.ts'
import type { Model } from '../models.ts'
import { hatterModel } from './hatter.ts'
import { newsstandModel } from './newsstand.ts'

// How the small things look that stand about in towns and by the roads (world/toys), by their piece, one to a line.

export const TOYS: Record<string, (s: Site) => Model> = {
  hatter: s => hatterModel(s.region),
  newsstand: s => newsstandModel(s.region),
}
