import type { Model } from '../models.ts'
import { bookstand } from './bookstand.ts'
import { DWELLINGS_ART } from '../stores/dwellings.ts'
import { COTTAGE } from './cottage.ts'
import { PACKRACK } from './packrack.ts'
import { HALL } from './hall.ts'
import { HOVEL } from './hovel.ts'
import { GALLERY } from './gallery.ts'
import { SMITHY } from './smithy.ts'
import { STORES } from './stores.ts'
import { KEPTSHELF } from './keptshelf.ts'
import { NOOKPIECES } from './nooks.ts'

// Furniture, by the names that plans know it by (world/rooms). A new piece, or a file of them, is a file beside this one,
// and its line here.

export interface PieceArt {
  piece: string
  /** The spot of the floor its model has as its middle: the origin, for whatever is made to be put anywhere. */
  at?: [number, number]
  /** seed is the room's (Area.seed): where rooms of one kind differ in color or in what lies about, they go by it. */
  model(region: number, seed: number): Model
}

const PIECES = (): PieceArt[] => [
  ...COTTAGE,
  ...DWELLINGS_ART,
  bookstand,
  ...SMITHY,
  ...STORES,
  PACKRACK,
  ...HALL,
  ...HOVEL,
  ...GALLERY,
  KEPTSHELF,
  ...NOOKPIECES,
]

let known: Map<string, PieceArt> | null = null
export function pieceArt(piece: string): PieceArt {
  const art = (known ??= new Map(PIECES().map(p => [p.piece, p]))).get(piece)
  if (!art) throw new Error(`There are no looks for a ${piece} (art/pieces).`)
  return art
}
