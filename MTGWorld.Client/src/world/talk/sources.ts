import { marvels } from '../marvels/told.ts'
import type { Sim } from '../sim.ts'
import type { Soul } from './who.ts'
import { hidden } from '../nooks/heard.ts'

/** Something that is there or was seen lately, for people to speak of among all they know. */
export interface Told {
  /** The same for the same thing, so that nobody tells it twice: 'nook/12', 'bird/3'. */
  key: string
  /** Ways to say it, two sentences at most each. Everybody of a town uses another, so give a few. In braces: {way} is filled with how far and which way at is, as in "a short walk north of here". */
  says: string[]
  /** Where it is, in the overworld. Nobody speaks of what lies in a land that can't be come to yet. */
  at?: { x: number; y: number }
  /** From 20, for what is always so, over 50 for an odd thing near by, to 90 for the talk of the town; 50 if it isn't given. */
  weight?: number
}
/** What there is to tell one of the townsfolk of (soul.town is where they live). It is asked as they are spoken to, so it is to be quick, and to change nothing. */
export type Source = (sim: Sim, soul: Soul) => Told[]
/** Whatever knows of something worth talking about, one to a line. */
export const SOURCES: Source[] = [
  marvels,
  hidden,
]
