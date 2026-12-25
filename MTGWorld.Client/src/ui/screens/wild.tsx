import { wildOf } from '../../cards/wild.ts'
import { Dare } from '../wild/Dare.tsx'
import { Maps } from '../wild/Maps.tsx'
import type { Screen } from './screen.ts'

/** The torn maps, for as long as the player has any. */
export const maps: Screen = { name: 'maps', button: { label: 'Torn map', order: 35 }, show: player => wildOf(player).scraps.length > 0, component: Maps }
/** Double or nothing. */
export const dare: Screen = { name: 'dare', show: player => !!wildOf(player).dare, component: Dare }
