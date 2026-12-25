import { lazy } from 'react'
import { draftsPart } from '../../draft/api.ts'
import type { Screen } from './screen.ts'

/** A draft, from the poster to the prizes. Opened with { town, id, day } it shows what that town drafts today; otherwise it is the draft one is in. */
export const draft: Screen = { name: 'draft', component: lazy(() => import('../draft/Draft.tsx')), waiting: 'Pulling up a chair\u2026', ownEscape: true }

const going = () => { const p = draftsPart(); return !!p && (p.choosing || !!p.phase && p.phase !== 'over') }

/** The way back to the table for someone who has got up from it, for as long as there is something to go back to. */
export const draftTable: Screen = {
  ...draft, name: 'drafttable', button: { label: 'Draft table', order: 40 },
  show: going, atOnce: going,
}
