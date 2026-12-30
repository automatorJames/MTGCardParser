import type { Girth } from './mobs.ts'

// Those met by the way who are no card's creature, one to a land in its order: whoever guards a door or a ring of stones there, and
// whatever lies in wait. And the couriers, from the commonest to the best. Their pictures are in art/beasts/waylayers.ts, what they say in
// foe/words.ts, and their decks, by the same names, on the server (MTGWorld.Server/Waylayers.cs).

/** life is for a guard whose deck is better or worse than the others' (tools/world/scales --waylayers 0); the rest have GUARD_LIFE. Under 27 one would be drawn smaller than the player. strength is the least such a guard has, 4 for the rest. */
export interface Waylayer { look: string; name: string; girth: Girth; life?: [number, number]; strength?: number }

export const GUARD_LIFE: [number, number] = [30, 40]

export const GUARDS: Waylayer[] = [
  { look: 'honkingWarden', name: 'Honking Warden', girth: [0.66, 0.63, 2.8] },
  { look: 'lampkeeper', name: 'Lampkeeper', girth: [1, 0.9, 3.3], life: [27, 30], strength: 5 },
  { look: 'nightPorter', name: 'Night Porter', girth: [0.4, 0.36, 2.37] },
  { look: 'furnaceBouncer', name: 'Furnace Bouncer', girth: [0.74, 0.55, 2.6] },
  { look: 'hedgeSergeant', name: 'Hedge Sergeant', girth: [0.78, 0.52, 2.81], life: [48, 56] },
  { look: 'tollCow', name: 'Toll Cow', girth: [0.75, 1.33, 2.58] },
  { look: 'saltSphinx', name: 'Salt Sphinx', girth: [0.8, 0.99, 2.72], life: [27, 30], strength: 5 },
  { look: 'turnstile', name: 'Turnstile', girth: [0.68, 0.53, 2.6] },
  { look: 'standingDoor', name: 'Standing Door', girth: [0.66, 0.36, 3.01], life: [52, 60] },
]

export const AMBUSHERS: Waylayer[] = [
  { look: 'perfectPicnic', name: 'Perfect Picnic', girth: [0.95, 0.8, 1.9] },
  { look: 'deeperPuddle', name: 'Deeper Puddle', girth: [1.1, 1.1, 2.1] },
  { look: 'kindStranger', name: 'Kind Stranger', girth: [0.58, 0.42, 2.66] },
  { look: 'looseBoulder', name: 'Loose Boulder', girth: [0.95, 0.95, 2.2] },
  { look: 'innocentBush', name: 'Innocent Bush', girth: [1.05, 0.95, 2.1] },
  { look: 'wrongSheep', name: 'Wrong Sheep', girth: [0.74, 1.3, 2.2] },
  { look: 'convenientWell', name: 'Convenient Well', girth: [0.85, 0.7, 2.99] },
  { look: 'unattendedCrate', name: 'Unattended Crate', girth: [1.1, 1, 2] },
  { look: 'helpfulSignpost', name: 'Helpful Signpost', girth: [0.6, 0.36, 2.72] },
]

export const COURIERS: Waylayer[] = [
  { look: 'scurryingCourier', name: 'Scurrying Courier', girth: [0.5, 0.6, 2.1] },
  { look: 'nimbleCourier', name: 'Nimble Courier', girth: [0.4, 0.4, 2.43] },
  { look: 'gildedCourier', name: 'Gilded Courier', girth: [0.65, 0.95, 2] },
  { look: 'fabledCourier', name: 'Fabled Courier', girth: [0.7, 0.6, 2.2] },
]

/** Out of how many couriers caught one asks for a game, to have back what it was carrying. */
export const SORE = 16
