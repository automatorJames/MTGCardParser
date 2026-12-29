import { pocketOf } from '../cards/lacks.ts'
import type { Player } from '../cards/world.ts'

// How much of each set the player has: what the server counts (Collecting/Collected.cs), and how it is said.

/** of and have are its different cards and those the player has, common, uncommon and rare; four is how near they are to four of each, in hundredths. */
export interface SetTally { key: string; name: string; code: string; of: readonly number[]; have: readonly number[]; four: number }

/** All sets that are out, in their order. */
export const tallies = (player: Player | null): readonly SetTally[] => (player?.parts?.books as { sets?: SetTally[] } | undefined)?.sets ?? []
/** Of the set that has this code. */
export const tallyOf = (player: Player | null, code: string): SetTally | undefined => tallies(player).find(t => t.code === pocketOf(code))
export const sum = (n: readonly number[]): number => n.reduce((a, b) => a + b, 0)

/** In whole hundredths, where all is only said of all and nothing only of nothing. */
export const percent = (have: number, of: number): number => (!of || have >= of ? 100 : have ? Math.max(1, Math.min(99, Math.floor((have / of) * 100))) : 0)

const PARTS = ['', 'A quarter', 'Half', 'Three quarters', 'All'] as const
/** What there is to cheer about a card that has just come and was missing: a quarter of its set, a half, all of it. */
export function milestone(t: SetTally, came = 1): string | null {
  const have = sum(t.have), of = sum(t.of), part = Math.floor((have / of) * 4)
  return part > Math.floor((Math.max(0, have - came) / of) * 4) ? `${PARTS[part]} of ${t.name} is yours!` : null
}
