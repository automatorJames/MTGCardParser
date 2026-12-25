import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** One card into the deck, and one out of it: what Fennel asks to see. */
export const swap: Screen = { name: 'swap', component: lazy(() => import('../first/Swap.tsx').then(m => ({ default: m.Swap }))), waiting: 'Fennel clears a space on the floor\u2026' }
