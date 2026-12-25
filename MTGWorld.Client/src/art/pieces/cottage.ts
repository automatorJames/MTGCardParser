import { armchairModel, pieceModel } from '../cottage.ts'
import type { PieceArt } from './index.ts'

/** What stands in a cottage. The cat is not among it, as she is never quite still (render/insides/cottage.ts), and nor is the lid of the chest (render/insides/chest.ts). */
export const COTTAGE: PieceArt[] = [
  { piece: 'hearth', at: [5.5, 1.5], model: r => pieceModel('hearth', r) },
  { piece: 'shelf', at: [2.95, 1.4], model: r => pieceModel('shelf', r) },
  { piece: 'bed', at: [9, 2.4], model: r => pieceModel('bed', r) },
  { piece: 'kitchen', at: [1.45, 4], model: r => pieceModel('kitchen', r) },
  { piece: 'table', at: [3, 6.5], model: r => pieceModel('table', r) },
  { piece: 'chest', at: [9, 5.5], model: r => pieceModel('chest', r) },
  { piece: 'plant', at: [1.5, 7.5], model: r => pieceModel('plant', r) },
  { piece: 'barrel', at: [9.4, 7.4], model: r => pieceModel('barrel', r) },
  { piece: 'armchair', model: () => armchairModel() },
]
