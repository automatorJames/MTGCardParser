import { wildOf } from '../../cards/wild.ts'
import { Maps } from '../wild/Maps.tsx'
import type { Screen } from './screen.ts'

/** The torn maps, for as long as the player has any. */
export const maps: Screen = { name: 'maps', button: { label: 'Torn map', order: 35 }, show: player => wildOf(player).scraps.length > 0, component: Maps }
