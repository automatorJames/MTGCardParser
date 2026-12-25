import { DEEPS } from '../beasts/deeps.ts'
import { HIVE } from '../beasts/hive.ts'
import type { LookArt } from './index.ts'

/** Those at the end of the dungeons (world/dungeons). */
export const deeps: LookArt[] = Object.entries({ ...DEEPS, ...HIVE }).map(([look, beast]) => ({ look, beast }))
