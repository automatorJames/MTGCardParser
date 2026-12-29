// How the sets come and go on the roads. A new one brings its creatures, a few at first and more from day to day, until about half of all that roam are of it.
// Those of the set before get fewer meanwhile, and in time are as rare as those of any old set; but none ever go for good, so that the longer a game goes on the more
// kinds there are to meet. And of a set whose cards the player has four of each, there is less to be seen than of others.

/** How things stand with the sets just now. The page tells the world what the player has (ui/widgets/season.tsx). */
export interface Season {
  /** The day the latest came out. */
  since: number
  /** How near the player is to four of each card of each set, from 0 to 1, by the set's place in the order. */
  fours: readonly number[]
  /** How near the next set is, from 0 to 1, and what it is called, if there is one to come. */
  near: number
  next: string | null
}

/** So many days after it came out, a set has all the creatures on the roads it will ever have. */
export const FULL = 6
/** How much of all that roams is of the latest set as it comes out, and in the end; and of the set before it. */
const LATEST = [0.2, 0.5] as const, BEFORE = [0.5, 0.12] as const
/** What a set whose cards the player has four of each has left of its share. */
const DONE = 0.25

export const begun = (): Season => ({ since: -FULL, fours: [], near: 0, next: null })

/** Which share of those who roam each set has, by its place in the order, so many days after the latest came out. */
export function shares(released: number, days: number, fours: readonly number[] = []): number[] {
  const t = Math.max(0, Math.min(1, days / FULL)), old = Math.max(0, released - 1)
  const all = Array.from({ length: released + 1 }, (_, i) => {
    const age = released - i, share = age === 0 ? LATEST[0] + (LATEST[1] - LATEST[0]) * t
      // The very first has all the rest to itself, as there is none older yet.
      : released === 1 ? 1 - LATEST[0] - (LATEST[1] - LATEST[0]) * t
      : age === 1 ? BEFORE[0] + (BEFORE[1] - BEFORE[0]) * t
      // All the older ones have the rest between them, however many they are.
      : (1 - LATEST[0] - BEFORE[0] + (LATEST[0] + BEFORE[0] - LATEST[1] - BEFORE[1]) * t) / old
    return share * (1 - (1 - DONE) * Math.max(0, Math.min(1, fours[i] ?? 0)))
  }), sum = all.reduce((a, b) => a + b)
  return all.map(s => s / sum)
}
