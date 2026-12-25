import { lazy } from 'react'
import type { Screen } from './screen.ts'

// The player's own shop: buying it, seeing to it, hearing what became of it, and whoever is at the counter.

export const ownShopScreens: Screen[] = [
  { name: 'owndeed', component: lazy(() => import('../ownshop/Deed.tsx')), waiting: 'The key sticks\u2026' },
  { name: 'ownshop', component: lazy(() => import('../ownshop/Desk.tsx')), waiting: 'The lamps go on\u2026' },
  { name: 'ownnews', component: lazy(() => import('../ownshop/News.tsx')), waiting: 'Norbert clears his throat\u2026' },
  { name: 'owncaller', component: lazy(() => import('../ownshop/Counter.tsx')), waiting: 'One moment\u2026' },
]
