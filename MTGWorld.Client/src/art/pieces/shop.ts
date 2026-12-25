import { shopPiece } from '../shop.ts'
import type { PieceArt } from './index.ts'

/** What stands in a card shop. */
export const SHOP: PieceArt[] = [
  { piece: 'boxes', at: [5.5, 1.3], model: r => shopPiece('boxes', r) },
  { piece: 'counter', at: [5.5, 3.5], model: r => shopPiece('counter', r) },
  { piece: 'landbox', at: [1.6, 2.2], model: r => shopPiece('landbox', r) },
  { piece: 'cabinet', at: [9.35, 2.2], model: r => shopPiece('cabinet', r) },
  { piece: 'duel1', at: [3, 5.5], model: r => shopPiece('duel1', r) },
  { piece: 'duel2', at: [8, 6.5], model: r => shopPiece('duel2', r) },
  { piece: 'fern', at: [1.5, 7.5], model: r => shopPiece('fern', r) },
]
