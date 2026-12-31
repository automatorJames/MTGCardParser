import type { Build } from '../people/build.ts'
import { BLACK } from './black.ts'
import { BLUE } from './blue.ts'
import { GREEN } from './green.ts'
import type { Calling } from './kit.ts'
import { RED } from './red.ts'
import { WHITE } from './white.ts'

// The player's twenty looks: for each color a noble calling and a base one, and of each a man and a woman. Each color has
// a file of its own.

export type { Calling } from './kit.ts'
/** What a player looks like: a man or a woman of the color's noble calling, or of its base one. */
export type Figure = 0 | 1 | 2 | 3
/** By color: the noble calling, and the base one. */
export const HEROES: readonly (readonly [noble: Calling, base: Calling])[] = [WHITE, BLUE, BLACK, RED, GREEN]
export const FIGURES = [0, 1, 2, 3] as const
export const MAN = 0, WOMAN = 1
/** Whether a figure is a man or a woman, and which of the color's callings it is of. */
export const sexOfFigure = (figure: number): typeof MAN | typeof WOMAN => (figure & 1 ? WOMAN : MAN)
export const callingOf = (color: number, figure: number): Calling => HEROES[color][figure & 2 ? 1 : 0]
export const heroOf = (color: number, figure: number): Build => { const c = callingOf(color, figure); return figure & 1 ? c.woman : c.man }
