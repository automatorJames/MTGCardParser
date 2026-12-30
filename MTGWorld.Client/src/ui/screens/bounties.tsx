import { Board } from '../bounties/Board.tsx'
import { PickOne } from '../bounties/PickOne.tsx'
import type { Screen } from './screen.ts'

/** A town's notice board, or, without a town, what the player holds. */
export const bounties: Screen = { name: 'bounties', component: Board }
/** One card out of three, of someone beaten for the first time. */
export const pick: Screen = { name: 'pick', component: PickOne, ownEscape: true }
