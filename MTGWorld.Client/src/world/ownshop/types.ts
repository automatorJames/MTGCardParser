// The shop of the player's own, as the server tells of it (MTGWorld.Server/OwnShop): the part of the player's view called ownshop.

export interface OwnWare { copy: number; name: string; color: number; price: number; label: number; days: number; known: boolean }
/** Something that happened while the player was out. Seed settles who it was, if it wasn't a creature; with is which robber. */
export interface OwnNews { kind: string; seed: number; creature: string | null; card: string | null; coins: number; with: string | null; count: number }
/** Whoever is at the counter: yours is the player's number and theirs their own. Restless is one who won't be refused again. */
export interface Caller {
  seed: number; creature: string | null; wants: 'buy' | 'sell' | 'talk'; copy: number; name: string | null; set: string | null; foil: boolean; wear: number; label: number; worth: number
  yours: number; theirs: number; taste: boolean; restless: boolean
}
export type Guard = 'lock' | 'dog' | 'dragon'
export interface OwnShop {
  town: number; townName: string; land: number; name: string; emblem: number; paint: number; paper: number; mat: string | null; trophies: string[]
  cases: number; spots: number; guards: Guard[]; till: number; standing: number; charm: number; shelf: OwnWare[]
  rush: { set: string; minutes: number } | null; news: OwnNews[]; caller: Caller | null; sales: number; earned: number
}
/** price is what a shop costs, shelving the next shelf, or null if there is no more room; resale how much of a hundred is given for what everybody has seen in a store; won the trophies there are to put up. */
export interface OwnPart { shop: OwnShop | null; price: number; resale: number; shelving: number | null; guarding: Record<Guard, number>; won: string[] }

/** What a copy goes for in the shop's town, how that is of a hundred of what it is worth elsewhere, and why. */
export interface OwnRate { rate: number; percent: number; why: 'plenty' | 'scarce' | 'sought' | 'stale' | 'season' | null }

export const SPOTS = 12, CASES = 3
/** What of a card's worth is left in each condition, the best first (Condition.Grades on the server). */
export const LABELS = ['Mint', 'Near Mint', 'Lightly Played', 'Moderately Played', 'Heavily Played', 'Damaged'] as const
export const SHARES = [1, 0.86, 0.66, 0.46, 0.29, 0.16]
/** What a card would go for if the label were true. */
export const rateAt = (worth: number, grade: number, label: number): number => Math.max(1, Math.round((worth * SHARES[label]) / SHARES[grade]))
