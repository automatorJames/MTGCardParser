import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** What the player's parents have to say as a new game begins. There is no closing it but by going to bed. */
export const family: Screen = { name: 'family', show: () => true, ownEscape: true, component: lazy(() => import('../first/Family.tsx').then(m => ({ default: m.Family }))) }
