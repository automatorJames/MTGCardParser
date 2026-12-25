import type { ComponentProps } from 'react'
import { ShopScreen } from '../../cards/ShopScreen.tsx'
import type { Screen } from './screen.ts'

/** Across the counter of a card shop. */
export const shop: Screen = { name: 'shop', component: ({ with: at, onClose }) => <ShopScreen with={at as ComponentProps<typeof ShopScreen>['with']} onClose={onClose} /> }
