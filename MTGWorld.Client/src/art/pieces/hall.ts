import { brazierModel, columnModel, daisModel } from '../hall.ts'
import type { PieceArt } from './index.ts'

/** What stands in the great hall of a keep. */
export const HALL: PieceArt[] = [
  { piece: 'dais', model: daisModel },
  { piece: 'hall column', model: columnModel },
  { piece: 'brazier', model: brazierModel },
]
