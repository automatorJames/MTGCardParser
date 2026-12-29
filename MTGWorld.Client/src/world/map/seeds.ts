// The maps there are to begin a game on. Not every number makes a world that is whole: tests/worlds.ts says what is asked of one,
// and tools/seeds.ts goes through a run of them. These have been through it, and those left out (now none) failed it: once the map is made
// differently, they have to go through it again.

/** The map every game is begun on unless one asks for another. */
export const KNOWN = 7
const LAST = 290, SPOILT = new Set<number>()

/** Another map than the ones named: chance is from 0 up to 1. */
export function anotherMap(chance: number, not: readonly number[] = []): number {
  const all = Array.from({ length: LAST }, (_, i) => i + 1).filter(n => n !== KNOWN && !SPOILT.has(n) && !not.includes(n))
  return all[Math.floor(chance * all.length)] ?? all[0]
}
