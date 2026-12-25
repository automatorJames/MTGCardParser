import type { Area, Site } from '../area.ts'
import { rng } from '../rng.ts'
import { other, soulsIn, type Soul, type Tie, tiesOf } from '../talk/who.ts'
import type { Hide } from './hides.ts'

// Whose a hidden card was, and why they hid it. It is always somebody who really lives in the nearest town, and where they have to
// do with somebody over the hills (talk/who.ts), it is mostly about that.

export interface Story {
  who: Soul
  /** The note that lies with it. */
  note: string
  /** How the card came to the player, as its own page tells it: found, "the tin Alda the Baker of Thornwick hid, to tease Bram of Dale". A hundred letters at the most. */
  from: string
}

type Told = [note: string, from: string]
type Telling = (me: Soul, you: Soul, about: string, years: number) => Told
const town = (you: Soul) => `${you.first} of ${you.town.name}`
/** me is whoever hid it and you the one at the other end of the tie. Where it matters which of the two one is, the first list is for the elder, whoever is owed, who taught, who wrote. */
const TIES: Record<Tie['kind'], readonly Telling[] | readonly [readonly Telling[], readonly Telling[]]> = {
  kin: [
    (_, y, about) => [`${y.first} and I fell out over ${about}. This was to make peace with. I’m still thinking about it.`, `to make peace with ${town(y)}`],
    (_, y, about) => [`${y.first} would say this one is theirs. ${y.first} says that of everything. It began with ${about}.`, `which ${town(y)} says isn’t`],
    (_, y) => [`We were given one each. ${y.first} lost the other, and has been looking at mine ever since.`, `the twin of one that ${town(y)} lost`],
  ],
  grand: [[
    (_, y) => [`For ${y.first} in ${y.town.name}, when tall enough to find it.`, `meant for ${town(y)}, later`],
    (_, y) => [`I told ${y.first} there was treasure in these hills. Well, now there is.`, `so as not to have lied to ${town(y)}`],
  ], [
    (_, y, about) => [`${y.first} says treasure has to be hidden or it isn’t any. So I hid it. After ${about} it is what we do best.`, `hidden to please old ${town(y)}`],
    (_, y) => [`${y.first} forgets where things are. So I remember this one for both of us.`, `kept for old ${town(y)}`],
  ]],
  game: [
    (_, y, about, years) => [`${y.first} cheats at ${about}. So do I. This is the stake, ${years} years now, until one of us owns up.`, `the stake of a long game with ${town(y)}`],
    (_, y, about) => [`${y.first} won this off me at ${about}, and I stole it back on the way home. I would do it again.`, `stolen back from ${town(y)}`],
    (_, y, about, years) => [`Next year I’ll have had ${years + 1} years’ practice at ${about}. Then ${y.first} may play me for this.`, `to be played for with ${town(y)}`],
  ],
  recipe: [
    (_, y, about) => [`${y.first} asked what goes into my ${about}. I said it was hidden where nobody would look. So then I had to hide something.`, `and no recipe for ${about}`],
    (_, y, about) => [`First prize at the fair, for ${about}. ${y.first} came second, and only wanted to see it once more. No.`, `first prize for ${about}`],
    (_, y, about) => [`The secret of my ${about} is in this tin as well. No, it isn’t. Go home, ${y.first}.`, `to tease ${town(y)}`],
  ],
  partners: [
    (_, y, about) => [`From the days of ${about}. ${y.first} thinks there was nothing left to share. There was this.`, `half of it ${y.first}’s, of ${y.town.name}`],
    (_, y, about) => [`When we shut up shop with ${about}, there was one card left between two of us. ${y.first} has the sleeve.`, `whose sleeve ${town(y)} has`],
    (_, y, about) => [`One day ${y.first} and I will begin again with ${about}. This is for the paint.`, `for a new start with ${town(y)}`],
  ],
  debt: [[
    (_, y, about) => [`${y.first} owes me ${about}. This is what I took for it. We don’t speak of it.`, `taken from ${town(y)} for ${about}`],
    (_, y, about) => [`I lent ${y.first} ${about}, and was given this to look after instead. It has been no trouble at all.`, `left by ${town(y)} in place of ${about}`],
  ], [
    (_, y, about) => [`Put by for ${y.first} in ${y.town.name}, whom I owe ${about}. I keep meaning to go.`, `put by for ${town(y)}`],
    (_, y, about) => [`If ${y.first} comes about ${about}: I have gone to sea. If you aren’t ${y.first}: as you were.`, `kept quiet about to ${town(y)}`],
  ]],
  apprentice: [[
    (_, y, about) => [`${y.first} left over ${about}. This was the parting gift. The door had shut already.`, `a gift that ${town(y)} never got`],
    (_, y) => [`I taught ${y.first} everything I know but where this is.`, `which ${town(y)} was never told of`],
  ], [
    (_, y, about) => [`I left ${y.first} over ${about}, and I was right. One day I’ll go back and say so nicely, and take this.`, `for making up with ${town(y)}`],
    (_, y) => [`${y.first} said I never finish anything. Look how well this is hidden.`, `to show ${town(y)}`],
  ]],
  letter: [[
    (_, y, about) => [`I wrote to ${y.first} in ${y.town.name} about ${about}. No answer. This would have gone in the next letter.`, `that ${town(y)} would have had for an answer`],
    (_, y, about) => [`By now ${y.first} will have told everybody what I wrote about ${about}. So I have moved my good cards.`, `moved because of ${town(y)}`],
  ], [
    (_, y, about) => [`${y.first} wrote to me about ${about}, and I never answered, and now I can’t without a present.`, `for ${town(y)}, with an answer`],
    (_, y, about) => [`I burned the letter ${y.first} sent about ${about}. This had been put in with it. That isn’t stealing.`, `out of a letter from ${town(y)}`],
  ]],
}
/** For whoever has nobody over the hills, or doesn’t say. */
const ALONE: ((me: Soul) => Told)[] = [
  () => ['I have given up cards. I have. These are only here so that they aren’t in the house.', 'given up, but not all the way'],
  () => ['Hidden from the robbers. Then I hid the map from the robbers. Now I am looking for the map.', 'hidden from robbers, and then from everybody'],
  () => ['It beat me nine times. I won it, and put it where it can’t do that to anybody.', 'after losing to it nine times'],
  () => ['I said I sold it. If you’re reading this, I would be obliged if you went on saying so.', 'said to have been sold'],
  () => ['For a rainy day. It has rained since, but never enough.', 'for a rainy day'],
  () => ['This isn’t mine, and I’m nearly sure whose it is. I’ll take it back as soon as they stop being angry.', 'found, and very nearly given back'],
  () => ['Everybody at my table asked for it every week. So I went for a walk with it.', 'to keep it off the table'],
  () => ['To whoever finds this: finish the deck. I got as far as this one.', 'the start of a deck'],
]

const seeded = (a: Area, h: Hide): (() => number) => { let n = a.seed * 31 + 7; for (const c of h.id) n = (n * 33 + c.charCodeAt(0)) | 0; return rng(n) }
/** The nearest town to each spot that was asked for: it stays the same, and is asked for whenever somebody in a town speaks. */
const nearest = new WeakMap<Area, Map<string, Site | null>>()
export const townBy = (a: Area, at: { x: number; y: number }): Site | null => {
  const known = nearest.get(a) ?? new Map<string, Site | null>(), key = `${at.x},${at.y}`
  nearest.set(a, known)
  if (!known.has(key)) known.set(key, findTown(a, at))
  return known.get(key)!
}
const findTown = (a: Area, at: { x: number; y: number }): Site | null => {
  const cell = a.cell?.[Math.floor(at.y) * a.w + Math.floor(at.x)], far = (s: Site) => Math.hypot(s.x - at.x, s.y - at.y) + (a.cell && a.cell[Math.floor(s.y) * a.w + Math.floor(s.x)] !== cell ? 1000 : 0)
  return a.sites.filter(s => s.kind === 'town').sort((p, q) => far(p) - far(q))[0] ?? null
}
const short = (s: string) => (s.length > 100 ? `${s.slice(0, 97)}…` : s)

const told = new WeakMap<Site[], Map<string, Story | null>>()
/** The story of one of all there are, which is the same each time; and no two of a sort tell it in the same words before the others have had their turn. */
export function storyOf(a: Area, h: Hide, all: readonly Hide[]): Story | null {
  let known = told.get(a.sites)
  if (!known) { told.set(a.sites, (known = new Map())); const turns = new Map<string, number>(); for (const one of all) known.set(one.id, tell(a, one, turns)) }
  return known.get(h.id) ?? null
}
function tell(a: Area, h: Hide, turns: Map<string, number>): Story | null {
  const at = townBy(a, h), r = seeded(a, h), grown = at ? soulsIn(a, at.id).filter(s => !s.child) : []
  if (!at || !grown.length) return null
  const turn = <T>(of: string, list: readonly T[]): T => { const n = turns.get(of) ?? 0; turns.set(of, n + 1); return list[n % list.length] }
  // Of the ties there are to choose from, one of those that have been told of least.
  const tied = grown.flatMap(s => tiesOf(a, s.id).map(t => ({ who: s, t, by: r() + 3 * (turns.get(`${t.kind}/all`) ?? 0) }))).sort((p, q) => p.by - q.by)[0], alone = !tied || r() < 0.2
  const who = alone ? grown[Math.floor(r() * grown.length)] : tied.who
  let one: Told
  if (alone) one = turn('alone', ALONE)(who)
  else {
    const { t } = tied, list = TIES[t.kind], first = t.a.id === who.id, sided = Array.isArray(list[0]), ways = (sided ? list[first ? 0 : 1] : list) as readonly Telling[]
    turn(`${t.kind}/all`, [0])
    one = turn(sided ? `${t.kind}/${first}` : t.kind, ways)(who, other(t, who), t.about, t.years)
  }
  return { who, note: `“${one[0]}” ${who.name}, ${at.name}.`, from: short(`the tin ${who.name} of ${at.name} hid, ${one[1]}`) }
}
