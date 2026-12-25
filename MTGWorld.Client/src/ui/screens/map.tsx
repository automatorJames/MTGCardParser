import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** The big map, also for a game without cards. M opens it as well. */
export const map: Screen = { name: 'map', button: { label: 'Map', order: 30 }, show: () => true, component: lazy(() => import('../map/MapScreen.tsx')), waiting: 'Unrolling the map…' }
