import { ask, mine } from '../../cards/world.ts'
import type { Player } from '../../cards/world.ts'

// A duel skipped, for whoever is working on the game: nothing is won or lost, and whoever it was with is gone. The buttons for it lie deep
// in other screens, and it is the walk itself (Play.tsx) that ends duels, so it listens here.

let ends: ((player: Player | null) => void) | null = null
/** Who sees to a duel that was skipped. Returns what stops that. */
export const whenSkipped = (f: (player: Player | null) => void) => { ends = f; return () => { if (ends === f) ends = null } }
export async function skip(duel: number) { ends?.(await ask<Player>(mine(`/duels/${duel}/skip`), 'POST')) }
