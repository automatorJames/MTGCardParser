import { lazy } from 'react'
import { draftsPart } from '../../draft/api.ts'
import type { Screen } from './screen.ts'

const Packs = lazy(() => import('../packs/Packs.tsx'))

/** The packs one has, to be torn open. */
export const packs: Screen = { name: 'packs', component: Packs, waiting: 'Feeling for the tear\u2026', button: { label: 'Packs', order: 30 }, show: () => (draftsPart()?.sealed ?? 0) > 0 }
/** The same with a shop's packs to buy: with { shop } it says whose. */
export const packRack: Screen = { name: 'packrack', component: Packs, waiting: 'Turning the rack\u2026' }
