import { fetched } from './bounties.ts'
import type { Happening } from '../../world/sim.ts'
import type { Synth } from '../synth.ts'
import { WILD } from './wild.ts'
import { living } from './living.ts'

// What is heard of a happening, by its kind, past the first of them (effects.ts). A new one, or a file of them, is a file
// beside this one, and its line here. It fades with how far off it happened.

export type Noises = Record<string, (s: Synth, h: Happening) => void>

export const NOISES: Noises = {
  ...WILD,
  fetched,
  ...living,
}
