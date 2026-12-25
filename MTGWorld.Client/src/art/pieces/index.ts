import type { Model } from '../models.ts'
import { bookstand } from './bookstand.ts'
import { COTTAGE } from './cottage.ts'
import { SHOP } from './shop.ts'
import { SMITHY } from './smithy.ts'

// Furniture, by the names that plans know it by (world/rooms). A new piece, or a file of them, is a file beside this one,
// and its line here.

export interface PieceArt {
  piece: string
  /** The spot of the floor its model has as its middle: the origin, for whatever is made to be put anywhere. */
  at?: [number, number]
  model(region: number): Model
}

const PIECES = (): PieceArt[] => [
  ...COTTAGE,
  ...SHOP,
  bookstand,
  ...SMITHY,
]

let known: Map<string, PieceArt> | null = null
export function pieceArt(piece: string): PieceArt {
  const art = (known ??= new Map(PIECES().map(p => [p.piece, p]))).get(piece)
  if (!art) throw new Error(`There are no looks for a ${piece} (art/pieces).`)
  return art
}
