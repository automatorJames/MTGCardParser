import type { Land } from '../house.ts'
import { black } from './black.ts'
import { blue } from './blue.ts'
import { colorless } from './colorless.ts'
import { flats } from './flats.ts'
import { green } from './green.ts'
import { heath } from './heath.ts'
import { red } from './red.ts'
import { white } from './white.ts'
import { works } from './works.ts'

/** The shops of every land, by its number. */
export const LANDS: readonly Land[] = [white, blue, black, red, green, heath, flats, works, colorless]
