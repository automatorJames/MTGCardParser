import { COURIERS, SORE } from '../world/waylayers.ts'
import type { System } from '../world/systems/system.ts'

// A courier that has been caught has given up what it carried, and that is the player's. Now and then one can't leave it at that.

/** What it says as it asks for a duel, by its look: words in quotation marks but for the one that can't speak. */
export const PLEAS: Record<string, string> = {
  scurryingCourier: '“That was my last parcel! Please, one duel, so I can win a card back from you. I have small paws and a lot of nerve.”',
  nimbleCourier: '“I am never late, and now I’m late with nothing to deliver. Give me one duel to win a card back! Quickly!”',
  gildedCourier: '“I… can’t… go… home… with… nothing. Duel… me… for… a… card. Please.”',
  fabledCourier: 'It can’t speak. It stamps twice, and points at a tree stump with a deck of cards on it: it wants a duel.',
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
