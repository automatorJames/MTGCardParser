import { lazy } from 'react'
import { cupPart } from '../../cup/api.ts'
import type { Screen } from './screen.ts'

/** A shop's constructed tournament. Opened with { town, id, day } it is what the sign of that town says today; and for whoever is in one, wherever they left it. */
export const tourney: Screen = { name: 'tourney', component: lazy(() => import('../cup/Cup.tsx')), waiting: 'Reading the sign\u2026', ownEscape: true }

const going = () => { const p = cupPart(); return !!p && (p.choosing || p.phase !== 'over') }
/** The way back for someone who has stepped outside. */
export const cupTable: Screen = { ...tourney, name: 'cuptable', button: { label: 'Tournament', order: 41 }, show: going, atOnce: going }

/** The ready made decks of a shop, opened with { town, id, day } too. */
export const precons: Screen = { name: 'precons', component: lazy(() => import('../cup/Precons.tsx')), waiting: 'Looking along the shelf\u2026', ownEscape: true }

/** What has changed in the rules of the tournaments, with { since }: the set that was the latest when the player last knew them. */
export const rules: Screen = { name: 'rules', component: lazy(() => import('../cup/RuleChange.tsx')), waiting: 'Unrolling the notice\u2026' }
