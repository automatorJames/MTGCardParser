import type { ComponentProps } from 'react'
import { ShopScreen } from '../../cards/ShopScreen.tsx'
import { StallScreen } from '../shop/StallScreen.tsx'
import { type AtStore, StoreScreen } from '../shop/StoreScreen.tsx'
import type { Screen } from './screen.ts'

/** Across the counter of a card shop, or of one of the lands' stores. */
export const shop: Screen = { name: 'shop', component: ({ with: at, onClose, game }) => ((at as AtStore).land !== undefined ? <StoreScreen with={at as AtStore} onClose={onClose} sim={game.sim} noise={n => game.noise(n)} /> : <ShopScreen with={at as ComponentProps<typeof ShopScreen>['with']} onClose={onClose} sim={game.sim} noise={n => game.noise(n)} />) }
/** What else there is to do in the lands' stores: the auction, the doubtful tray, the dice, the booth and the slot. */
export const stall: Screen = { name: 'stall', component: ({ with: at, onClose }) => <StallScreen with={at as ComponentProps<typeof StallScreen>['with']} onClose={onClose} /> }
