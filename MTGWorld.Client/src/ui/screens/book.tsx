import { lazy } from 'react'
import type { Screen } from './screen.ts'

/** The player's cards, the field guide and the records, in one book. with: { part?: 'cards' | 'creatures' | 'records', to?: a set's key or a creature's name }. */
export const book: Screen = { name: 'book', button: { label: 'Book', order: 10 }, component: lazy(() => import('../book/index.tsx')), waiting: 'Getting it down from the shelf\u2026', ownEscape: true }
