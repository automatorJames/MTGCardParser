import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** The deck builder is large, and only fetched when it is opened. Escape has other uses in it. */
export const decks: Screen = { name: 'decks', button: { label: 'Decks', order: 20 }, component: lazy(() => import('../../cards/Decks.tsx')), waiting: 'Clearing the table\u2026', ownEscape: true }
