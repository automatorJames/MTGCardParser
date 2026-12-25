import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** What the player lays on the table for a duel: playmats, card backs, sleeves, boxes and dice. */
export const swag: Screen = { name: 'swag', button: { label: 'Table', order: 30 }, component: lazy(() => import('../swag/Swag.tsx')), waiting: 'Unrolling the mats\u2026' }
/** The smith's bench, where cards are pressed flat, and others made. */
export const bench: Screen = { name: 'bench', component: lazy(() => import('../swag/Bench.tsx')), waiting: 'The smith wipes the bench\u2026' }
/** The swag rack in one of the lands' stores. */
export const rack: Screen = { name: 'rack', component: lazy(() => import('../swag/Rack.tsx')) as Screen['component'], waiting: 'The rack squeaks round\u2026' }
