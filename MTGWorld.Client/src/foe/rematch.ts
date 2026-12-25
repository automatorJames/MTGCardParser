import { COURIERS, SORE } from '../world/waylayers.ts'
import type { System } from '../world/systems/system.ts'

// A courier that has been caught has given up what it carried, and that is the player's. Now and then one can't leave it at that.

/** What it says as it asks for a game, by its look. */
export const PLEAS: Record<string, string> = {
  scurryingCourier: 'That was my last parcel you took! Duel me! I have small paws and a great deal of nerve.',
  nimbleCourier: 'You caught me, and now I am late AND empty-handed. One duel! Quickly!',
  gildedCourier: 'You… took… my… parcel. We… shall… duel. Do… sit… down.',
  fabledCourier: '*stamps, twice, and points a toe at a tree stump with cards on it*',
}

export interface Rematch { foe: string; look: string; strength: number; life: number }

/** Asks, once the player has caught one, if it is that one's day to be sore about it. */
export const rematch = (): System => ({
  name: 'rematch',
  parted(sim, foe, how) {
    if (how !== 'loot' || !COURIERS.some(c => c.name === foe.name) || sim.random() * SORE >= 1) return
    sim.wants.push({ kind: 'open', screen: 'rematch', with: { foe: foe.name, look: foe.look, strength: foe.traits!.strength, life: foe.traits!.life } satisfies Rematch })
  },
})
