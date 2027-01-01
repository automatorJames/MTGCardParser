import { hash2 } from './rng.ts'

// Who somebody in a town is: their race, their sex and their age. It is settled here and nowhere else, each of the three without
// regard to the others, and everything else follows from it: skin, hair, beard and build (art/people/folk.ts), the name (people.ts),
// and how others speak of them (talk/who.ts). The crowd is meant to be that of a real local game store.

export type Race = 'white' | 'asian' | 'hispanic' | 'black'
export type Sex = 'm' | 'f'
/** 12 to 17, 18 to 30, 31 to 50, and 51 or more. Nobody is younger. */
export type Age = 'teen' | 'young' | 'middle' | 'old'
export interface Identity { race: Race; sex: Sex; age: Age }

export const RACES: readonly Race[] = ['white', 'asian', 'hispanic', 'black'], SEXES: readonly Sex[] = ['m', 'f'], AGES: readonly Age[] = ['teen', 'young', 'middle', 'old']
/** The shares of a crowd, in the orders above. */
export const SHARES = { race: [0.7, 0.1, 0.1, 0.1], sex: [0.95, 0.05], age: [0.15, 0.45, 0.35, 0.05] } as const

/** Whom a place takes: anybody; those who are grown, as for a post in the town; or only the young or the old. */
export type Stage = 'any' | 'grown' | 'teen' | 'old'
/** Posts are held by those who are grown, and every town has an elder; so among those who are merely about there are more of the young and fewer of the old than in the crowd as a whole, which comes out right (tests/crowd.test.ts counts them). */
const STAGES: Record<Stage, readonly number[]> = { any: [0.235, 0.425, 0.322, 0.018], grown: [0, 0.565, 0.415, 0.02], teen: [1, 0, 0, 0], old: [0, 0, 0, 1] }

const among = <T>(list: readonly T[], shares: readonly number[], die: number): T => { let n = die; for (let i = 0; i < list.length; i++) if ((n -= shares[i]) < 0) return list[i]; return list[shares.indexOf(Math.max(...shares))] }
/** Deals somebody, by three dice. */
export const deal = (sex: number, race: number, age: number, stage: Stage = 'any'): Identity => ({ race: among(RACES, SHARES.race, race), sex: among(SEXES, SHARES.sex, sex), age: among(AGES, STAGES[stage], age) })

// In the number a villager is painted by (Person.variant) the trade is in the thousands, and above it stands who they are: the
// sex in the hundred-thousands, the race in the millions and the age in the ten-millions, each counted from 1.
export const coded = ({ race, sex, age }: Identity): number => (SEXES.indexOf(sex) + 1) * 1e5 + (RACES.indexOf(race) + 1) * 1e6 + (AGES.indexOf(age) + 1) * 1e7
/** The trades that go with an age, by their numbers in TRADES (people.ts). */
export const ELDER = 7, YOUNGSTER = 8
const digit = (variant: number, of: number): number => Math.floor(variant / of) % 10
/** Who a number is. What it doesn't say is dealt by the number itself, and so is always the same. */
export function whoIs(variant: number): Identity {
  const own = variant % 1e5, trade = Math.floor(own / 1000), by = deal(hash2(own, 1, 611), hash2(own, 2, 612), hash2(own, 3, 613), trade === ELDER ? 'old' : trade === YOUNGSTER ? 'teen' : 'grown')
  return { sex: SEXES[digit(variant, 1e5) - 1] ?? by.sex, race: RACES[digit(variant, 1e6) - 1] ?? by.race, age: AGES[digit(variant, 1e7) - 1] ?? by.age }
}

/** The number of somebody dealt by hand: who they are, and then their trade in the thousands and a number of their own. */
export const known = (race: Race, sex: Sex, age: Age, own: number): number => coded({ race, sex, age }) + own
const one = (race: Race, sex: Sex, age: Age): Identity => ({ race, sex, age })
/** The people who keep the stores (world/shops/keepers.ts, by their look): dealt by hand together with those who draft (draft/cast.ts) and those who collect (trade/collectors.ts), so that the three casts as a whole come as near the shares as so many can. Who isn't here isn't human. */
export const KEPT_BY: Readonly<Record<string, Identity>> = {
  guildmaster: one('white', 'm', 'young'), steward: one('white', 'm', 'middle'), gondolier: one('hispanic', 'm', 'young'), pawnbroker: one('white', 'm', 'middle'), widower: one('white', 'm', 'middle'),
  smith: one('white', 'm', 'young'), treekeeper: one('white', 'f', 'middle'), forester: one('asian', 'm', 'middle'), mechanic: one('black', 'm', 'middle'), knitter: one('white', 'm', 'middle'), winder: one('white', 'm', 'young'),
  digger: one('hispanic', 'm', 'young'), waterman: one('white', 'm', 'middle'), postmaster: one('asian', 'm', 'young'), sorterman: one('black', 'm', 'middle'),
}
