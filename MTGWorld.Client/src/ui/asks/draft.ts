import { draftsPart } from '../../draft/api.ts'
import type { Ask } from './index.ts'

/** As a game is gone on with: if they were in a draft, they are back at the table. */
export const draftWaiting: Ask = (_, page) => {
  const part = draftsPart()
  if (part && (part.choosing || part.phase === 'picking' || part.phase === 'building' || part.phase === 'playing')) page.open('draft')
}
