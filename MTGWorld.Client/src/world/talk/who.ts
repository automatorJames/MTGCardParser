import { bearded } from '../../art/characters.ts'
import type { Area, Site } from '../area.ts'
import { type Person, townsfolk, tradeOf } from '../people.ts'
import { type Rng, rng } from '../rng.ts'
import { KEEPERS, NAMES as STORES } from '../shops/keepers.ts'

// Everybody who lives in the towns of a world, and how some of them are to each other over the hills. It is worked out from the
// world alone, without going into any town, and is the same each time; the towns and houses are peopled from here.

/** Where in a town one of them is met. */
export type Spot = 'street' | 'inn' | 'study' | 'chapel' | 'hall' | 'smithy' | 'store'

/** By the numbers of a town's doors. */
export const SPOTS: readonly (Spot | undefined)[] = ['store', 'inn', undefined, 'study', 'smithy', 'chapel']
/** Who is behind one of them. In the card shop there are two sorts: those who came to look about, and at the tables those who play, with the marshal. They were in a house of their own once, and are still called after it (hall). */
export const spotsBehind = (door: number): Spot[] => (door === 0 ? ['store', 'hall'] : [SPOTS[door]].filter(s => s !== undefined))

export interface Soul {
  /** town/spot/number, as in 12/street/3. */
  id: string
  town: Site
  spot: Spot
  nth: number
  /** As it stands over their head, and the first name alone: Alda the Baker, Alda. */
  name: string
  first: string
  /** Baker, Smith and so on for the townsfolk (people.ts), and for those who keep something what they are there: Innkeeper, Shopkeeper, Marshal, Auctioneer. */
  trade: string
  look: string
  /** Settles the looks and the size of a villager. */
  variant: number
  size: number
  child: boolean
  /** How others speak of them: a sister, a brother, or, if it isn't said, neither. */
  sex: 'f' | 'm' | null
}

/** What two people are to each other. The first is always the one named first here: the elder, who is owed, who taught, who wrote. */
export type TieKind = 'kin' | 'grand' | 'game' | 'recipe' | 'partners' | 'debt' | 'apprentice' | 'letter'
export interface Tie {
  id: string
  kind: TieKind
  a: Soul
  b: Soul
  /** What it is about, the same from both ends: the game, the dish, what they did together, what is owed, what the letter asked. */
  about: string
  /** For how many years. */
  years: number
}

const MEN = new Set('Bram Dorin Garrick Hale Joss Marten Perrin Tobias Corin Finnian Kai Marlow Teague Wade Ansgar Drusk Ivo Lorn Osric Yorick Brannoc Farrow Hask Jarl Orrin Torvald Cedric Eamon Gwill Linden Nolan Rowan Oakley Arden Carrow Hob Innes Lachlan Ronan Abel Calder Esker Lorne Nadir Quill Sandor Zeph Axel Bolton Clement Ferris Gimble Knurl Lathe Otto Piston Rivet Cobb Emmet Flange Hollis Kelvin Lumen Pascal Sterling Nickel Oswin Pomfrey'.split(' '))

const soul = (town: Site, spot: Spot, nth: number, one: { name: string; variant?: number; size?: number }, trade?: string, look = 'villager'): Soul => {
  const variant = one.variant ?? 0, first = one.name.split(' ')[0], man = MEN.has(first), plain = look === 'villager', beard = plain && bearded(town.region, variant)
  const of = trade ?? tradeOf(variant).name
  return {
    id: `${town.id}/${spot}/${nth}`, town, spot, nth, name: one.name, first, trade: of, look, variant, size: one.size ?? 1, child: plain && of === 'Child',
    sex: look === 'hostess' ? 'f' : look === 'host' ? 'm' : /^Dame/.test(one.name) ? 'f' : /^Sir/.test(one.name) ? 'm' : !plain ? null : man ? 'm' : beard ? null : 'f',
  }
}
const grown = (r: Rng, region: number): Person[] => townsfolk(r, region % 9, 14).filter(o => o.size > 0.85)
const called = (one: Person, as: string) => ({ ...one, name: `${one.name.split(' ')[0]} the ${as}` })

const HOSTS = ['Oswin', 'Bettany', 'Garrick', 'Marrow', 'Pomfrey', 'Tilda', 'Hob', 'Agnes']
const SURNAMES = ['Featherbed', 'Ladle', 'Warmpan', 'Crust', 'Lullaby', 'Barley']

const street = (t: Site) => townsfolk(rng(9000 + t.id * 31), t.region, 12).map((o, i) => soul(t, 'street', i, o))
function inn(t: Site): Soul[] {
  const { id, region } = t, host = { name: `${HOSTS[id % HOSTS.length]} ${SURNAMES[(id * 5 + 2) % SURNAMES.length]}` }
  return [soul(t, 'inn', 0, host, 'Innkeeper', id % 2 ? 'hostess' : 'host'), ...grown(rng(5100 + id * 17), region + 2 + (id % 7)).slice(0, 4).map((o, i) => soul(t, 'inn', i + 1, o))]
}
/** The elder's study, the chapel and the tables where people duel: salt is what tells the dice of one from those of another, and as what the first of them is there as. */
const house = (t: Site, spot: Spot, salt: number, as: string, count: number) =>
  grown(rng(3300 + t.id * 19 + salt * 101), t.region + 3 + (t.id % 5)).slice(0, count).map((o, i) => (i ? soul(t, spot, i, o) : soul(t, spot, 0, called(o, as), as)))
function smithy(t: Site): Soul[] {
  const one = townsfolk(rng(9100 + t.id * 17), (t.region + 3) % 9, 14).find(o => Math.floor(o.variant / 1000) === 1)
  return one ? [soul(t, 'smithy', 0, called(one, 'Smith'), 'Smith')] : []
}
/** How many are at the tables of a store or look about in it, by its land and its way. Everybody has ties by their number (tie), so this stays as it is however the shops are built: a shop has room for so many at least. */
const PATRONS: readonly [number, number][] = [[7, 7], [6, 6], [2, 3], [6, 6], [5, 5], [5, 5], [5, 5], [5, 5], [4, 4]]
/** Whoever keeps the shop, whoever helps, and those at the tables and looking about: they come from all over, so that none is out in the street as well. */
function store(world: Area, t: Site): Soul[] {
  const { id, region } = t, people = grown(rng(7000 + id * 13), region + 1 + (id % 8)), ways = PATRONS[region]
  if (!ways) return people.slice(0, 6).map((o, i) => (i ? soul(t, 'store', i, o) : soul(t, 'store', 0, called(o, 'Shopkeeper'), 'Shopkeeper')))
  const { way, nth } = storeOf(world, t), hand = region === 1, k = KEEPERS[region][way], first = k.first[(nth >> 1) % k.first.length]
  // The machines are named the other way about.
  const name = k.family === 'Attendant' ? first : `${first} ${k.family}`, kept = { ...soul(t, 'store', 0, { name }, 'Shopkeeper', k.look), first }
  const helps = hand && soul(t, 'store', 1, { name: `${people.pop()?.name.split(' ')[0] ?? 'Gull'} the Auctioneer` }, 'Auctioneer', 'auctioneer')
  return [kept, ...(helps ? [helps] : []), ...people.slice(0, ways[way]).map((o, i) => soul(t, 'store', i + (helps ? 2 : 1), o))]
}

/** Which of its land's stores a town has: its number among the land's towns, which of the land's two families keeps it, its colors, and what it is called. */
export function storeOf(world: Area, town: Site): { nth: number; way: 0 | 1; tone: number; name: string } {
  const nth = Math.max(0, world.sites.filter(s => s.kind === 'town' && s.region === town.region).findIndex(s => s.id === town.id)), names = STORES[town.region] ?? ['The Card Shop']
  return { nth, way: (nth % 2) as 0 | 1, tone: nth, name: names[nth % names.length] }
}

/** One town of each land has a gallery, where others have a chapel, and nobody is in. */
export const hasGallery = (world: Area, t: Site): boolean => world.sites.find(s => s.kind === 'town' && s.region === t.region) === t

interface Everybody { souls: Map<string, Soul>; towns: Map<number, Soul[]>; ties: Tie[]; of: Map<string, Tie[]> }
const known = new WeakMap<Area, Everybody>()
function everybody(world: Area): Everybody {
  let all = known.get(world)
  if (!all) {
    const towns = new Map(world.sites.filter(s => s.kind === 'town').map(t => [t.id, [...street(t), ...inn(t), ...house(t, 'study', 5, 'Elder', 1), ...(hasGallery(world, t) ? [] : house(t, 'chapel', 6, 'Keeper of Candles', 2)), ...house(t, 'hall', 13, 'Marshal', 5), ...smithy(t), ...store(world, t)]]))
    const ties = tie(world, towns), of = new Map<string, Tie[]>()
    for (const t of ties) for (const s of [t.a, t.b]) of.set(s.id, [...(of.get(s.id) ?? []), t])
    known.set(world, (all = { souls: new Map([...towns.values()].flat().map(s => [s.id, s])), towns, ties, of }))
  }
  return all
}

/** Everybody in the towns of a world; those of one town, or of one place in it; one of them by their id; and what they have to do with others. */
export const soulsOf = (world: Area): Soul[] => [...everybody(world).souls.values()]
export const soulsIn = (world: Area, town: number, spot?: Spot): Soul[] => (everybody(world).towns.get(town) ?? []).filter(s => !spot || s.spot === spot)
export const soulOf = (world: Area, id: string | undefined): Soul | undefined => (id === undefined ? undefined : everybody(world).souls.get(id))
export const tiesOf = (world: Area, id?: string): Tie[] => (id === undefined ? everybody(world).ties : everybody(world).of.get(id) ?? [])
/** The one at the other end. */
export const other = (t: Tie, me: Soul): Soul => (t.a.id === me.id ? t.b : t.a)

const ABOUT: Record<TieKind, readonly string[]> = {
  kin: ['the good kettle', 'who was the favorite', 'the family deck', 'a goat', 'the last slice of a pie', 'whose turn it is to visit'],
  grand: ['stories', 'duels', 'climbing on roofs', 'collecting beetles'],
  game: ['draughts', 'dice', 'horseshoes', 'nine men’s morris', 'arm wrestling', 'dominoes'],
  recipe: ['turnip pie', 'onion soup', 'honey cake', 'pickled eggs', 'plum dumplings', 'mushroom stew'],
  partners: ['a ferry', 'a pancake stall', 'a two-headed cow, for shows', 'a traveling puppet theater', 'a bridge toll', 'an umbrella shop'],
  debt: ['eleven coins', 'a good ladder', 'three hens', 'a pair of boots', 'a Mountain, slightly bent', 'a wheelbarrow'],
  apprentice: ['the hours', 'a singed eyebrow', 'an argument about soup', 'a wish to see the world', 'too much whistling'],
  letter: ['a recipe', 'an apology', 'the date of the wedding', 'a borrowed umbrella', 'whether to sell the boat', 'a riddle'],
}

/** Ties the towns together: each to those nearest in its own land, and here and there to one beyond the gates. Nobody has more than two. */
function tie(world: Area, towns: Map<number, Soul[]>): Tie[] {
  const r = rng(world.seed * 7 + 4241), made: Tie[] = [], count = new Map<string, number>(), pairs = new Set<string>()
  const cell = (s: Site) => world.cell?.[Math.floor(s.y) * world.w + Math.floor(s.x)] ?? s.region
  const places = [...towns.values()].filter(l => l.length).map(l => l[0].town)
  const free = (s: Soul, most = 1) => (count.get(s.id) ?? 0) < most
  const pick = <T>(l: T[]): T | undefined => l[Math.floor(r() * l.length)]
  const cooks = ['Baker', 'Innkeeper', 'Farmer', 'Healer', 'Fisher'], teaches = ['Smith', 'Baker', 'Weaver', 'Healer', 'Hunter', 'Minstrel']
  const join = (kind: TieKind, a: Soul | undefined, b: Soul | undefined) => {
    if (!a || !b || a.first === b.first || pairs.has(a.id + b.id) || pairs.has(b.id + a.id)) return
    pairs.add(a.id + b.id)
    for (const s of [a, b]) count.set(s.id, (count.get(s.id) ?? 0) + 1)
    made.push({ id: `tie/${made.length}`, kind, a, b, about: ABOUT[kind][Math.floor(r() * ABOUT[kind].length)], years: 2 + Math.floor(r() * 18) })
  }
  /** Finds a pair for a tie of a kind between two towns: mostly people who are out in the street, and those who have nobody yet. */
  const between = (kind: TieKind, s: Site, t: Site) => {
    const has = (at: Site, fits: (o: Soul) => boolean) => { const all = towns.get(at.id)!.filter(o => fits(o) && free(o, 2)), fresh = all.filter(o => free(o)), out = fresh.filter(o => o.spot === 'street'); return pick(out.length && r() < 0.8 ? out : fresh.length ? fresh : all) }
    const adult = (o: Soul) => !o.child, out = (o: Soul) => adult(o) && o.look === 'villager'
    if (kind === 'grand') return join(kind, has(s, o => o.trade === 'Elder'), has(t, o => o.child))
    if (kind === 'recipe') return join(kind, has(s, o => cooks.includes(o.trade)), has(t, o => cooks.includes(o.trade)))
    if (kind === 'apprentice') { const a = has(s, o => teaches.includes(o.trade)); return join(kind, a, has(t, o => out(o) && o.trade !== a?.trade && o.trade !== 'Elder')) }
    return join(kind, has(s, out), has(t, out))
  }
  const KINDS: TieKind[] = ['kin', 'game', 'debt', 'letter', 'recipe', 'partners', 'apprentice', 'grand', 'kin']
  places.forEach((s, n) => {
    const far = (t: Site) => Math.hypot(t.x - s.x, t.y - s.y), others = places.filter(t => t !== s).sort((a, b) => far(a) - far(b))
    const near = others.filter(t => cell(t) === cell(s)).slice(0, 3), beyond = others.find(t => cell(t) !== cell(s))
    const outside = () => towns.get(s.id)!.filter(o => o.spot === 'street' && !free(o)).length
    for (let i = 0; i < 30 && outside() < 7; i++) { const t = near[i % Math.max(1, near.length)] ?? beyond; if (t) between(KINDS[(n * 4 + i) % KINDS.length], ...(r() < 0.5 ? [s, t] as const : [t, s] as const)) }
    if (beyond) between((['kin', 'letter', 'partners', 'game'] as const)[n % 4], s, beyond)
    // Those who keep the inns know each other, and so do the smiths, and the marshals at the shops' tables.
    const next = near[n % Math.max(1, near.length)]
    if (next) for (const [spot, kind] of [['inn', 'recipe'], ['smithy', 'game'], ['hall', 'game'], ['study', 'letter'], ['store', 'debt']] as const) {
      const [a, b] = [s, next].map(t => towns.get(t.id)!.find(o => o.spot === spot && !o.nth))
      if (a && b && free(a) && free(b, 2)) join(kind, a, b)
    }
  })
  return made
}
