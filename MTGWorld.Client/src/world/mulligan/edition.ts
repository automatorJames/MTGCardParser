import { KEEPS } from '../guardians/keeps.ts'
import { LODGERS } from '../guardians/lodgers.ts'
import { PASSES } from '../guardians/passes.ts'
import { ROBBERS_CAST } from '../robbers/cast.ts'
import { pick, rng, type Rng } from '../rng.ts'
import { ADS, type Ad, BLANKS, type Blank, CHESS, CORRECTIONS, type Happening, HOROSCOPES, LETTERS, type Letter, type Puzzle, STORIES, WEATHER } from './pages.ts'

// Puts an issue of the Daily Mulligan together out of what the player has done since the last. Which words are used is a
// matter of the issue's number, so that one issue is the same whoever opens it, however often.

/** One of the player's doings as the game's server tells it, the newest first in a list of them. */
export interface News { kind: string; subject: string; count: number; at: string; detail: Record<string, unknown> | null; card: string | null; price: number; set: string | null }

export interface Facts {
  player: string
  town: string
  /** The land the town is in, and the player's own color. */
  land: number
  color: number
  /** Everything the server knows of; what is after the last issue is news. since is when that came out, or nothing. */
  news: readonly News[]
  since: string | null
  /** What only the page knows: how often they fell in, and whether it is their first time in this town. */
  falls: number
  newTown: boolean
  /** The card they are looking for, if there is one. */
  wish?: string | null
  /** What a place is called that a deed names by its kind and number, as in den/12, with its article. */
  where(place: string): string | null
  /** The stories told of late, which are not told again. */
  told: readonly number[]
}

export interface Piece { headline: string; body: string; when: Happening; story: number; /** Whom it is about, for the picture. */ foe?: string }
export interface Edition {
  number: number
  day: number
  town: string
  stories: Piece[]
  weather: string
  ads: Ad[]
  letter: Letter
  correction: string
  chess: Puzzle
  horoscope: string
  /** When the latest news in it is from, and the stories told in this issue and the last few. */
  upto: string | null
  told: number[]
}

/** The player's own small ad, which the paper has made of what it overheard. */
const SOUGHT = ['One {card}. Good home waiting, with a pocket of its own. Ask for {player}.', '{card}, for {player}, who has looked everywhere, twice. Any condition but eaten.', 'Would whoever has a {card} to spare kindly stand still. {player}.']
const sought = (card: string, player: string, n: number): Ad => ({ title: 'Wanted', body: SOUGHT[n % SOUGHT.length].replace('{card}', card).replace('{player}', player).replace(/\b([Aa]) (?=[AEIOU])/g, '$1n ') })

/** How much room there is, and how many of the stories told are remembered. */
const ROOM = 5, REMEMBERED = 40
/** The paper is older than the player. */
export const FIRST = 4117

interface Event { when: Happening; weight: number; says: Partial<Record<Blank, string | number>>; subject: string }

const robberOf = (key: unknown) => ROBBERS_CAST.find(r => r.key === key)
const guardianOf = (key: string) => [...KEEPS, ...PASSES, ...LODGERS].find(g => g.key === key)
const text = (x: unknown): string | undefined => (typeof x === 'string' && x ? x : undefined)
const number = (x: unknown): number | undefined => (typeof x === 'number' ? x : undefined)

/** What there is to tell, and how much of a stir it made. */
function events({ news, since, falls, newTown, where }: Facts): Event[] {
  const fresh = news.filter(n => !since || n.at > since), found: Event[] = []
  const add = (when: Happening, weight: number, says: Event['says'], subject = when as string) => found.push({ when, weight, says, subject })
  const duels = news.filter(n => n.kind === 'duel' && typeof n.detail?.won === 'boolean'), won = duels[0]?.detail!.won
  const run = duels.findIndex(d => d.detail!.won !== won), row = run < 0 ? duels.length : run
  if (row >= 3 && fresh.includes(duels[0])) add(won ? 'streak' : 'slump', 7, { foe: text(duels[0].detail!.foe) ?? duels[0].subject, count: row })
  fresh.forEach((n, i) => {
    const d = n.detail ?? {}, late = i * 0.01, price = n.price || undefined, coins = number(d.coins)
    if (n.kind === 'duel') {
      if (typeof d.won !== 'boolean') return
      const foe = text(d.foe) ?? n.subject, card = n.card ?? undefined, by = guardianOf(n.subject)
      if (by && d.won) add(by.home === 'lodging' ? 'lodger' : 'guardian', 10 - late, { foe: by.name, title: by.title, place: (text(d.place) && where(d.place as string)) || undefined }, `guardian/${n.subject}`)
      else add(d.won ? 'duelWon' : 'duelLost', 5 - late, { foe, card, turns: number(d.turns) || undefined, life: number(d.life) }, `duel/${n.at}`)
      if (card) add(d.won ? 'cardWon' : 'cardLost', 3.5 - late + (n.price > 200 ? 3 : 0), { foe, card, price }, `card/${n.at}`)
    } else if (n.kind === 'release') add('newSet', 8 - late, { set: n.set ?? undefined }, `set/${n.subject}`)
    else if (n.kind === 'found') add('chest', 4 - late + (n.price > 200 ? 2 : 0), { card: n.card ?? undefined, place: where(text(d.place) ?? '') ?? undefined }, `chest/${n.at}`)
    else if (n.kind === 'draft') add((number(d.won) ?? 0) > (number(d.lost) ?? 0) && !number(d.lost) ? 'draftWon' : 'draftLost', 8 - late, { set: n.set ?? undefined, foe: text(d.foe), card: text(d.card) }, `draft/${n.at}`)
    else if (n.kind === 'cup') add(d.place === 1 ? 'cupWon' : 'cupLost', 8 - late, { foe: text(d.foe), deck: text(d.deck) }, `cup/${n.at}`)
    else if (n.kind === 'bought') add('bought', 2 - late + (n.price > 200 ? 3 : 0), { card: n.card ?? undefined, price: coins }, `bought/${n.at}`)
    else if (n.kind === 'sold') add('sold', 2.2 - late + (n.price > 200 ? 3 : 0), { card: n.card ?? undefined, price: coins, worth: price }, `sold/${n.at}`)
    // This says in so many words what the paper asks for.
    else if (n.kind === 'patch') {
      const says: Event['says'] = {}
      for (const b of BLANKS.patch) says[b] = d[b] as string | undefined
      add('patch', 6 - late, says, `patch/${n.at}`)
    } else if (n.kind === 'bounty') add('bounty', 6 - late, { bounty: text(d.name), price: coins }, `bounty/${n.at}`)
    // The night says who by a robber's key, and what by the card, or else the coins.
    else if (n.kind === 'robbed') add('robbery', 6 - late, { foe: robberOf(d.robber)?.name, loss: n.card ?? (coins ? `${coins} ${coins === 1 ? 'coin' : 'coins'}` : undefined) }, `robbery/${n.at}`)
    else if (n.kind === 'robber') add('robberCaught', 5.5 - late, { foe: robberOf(n.subject)?.name }, `caught/${n.at}`)
  })
  if (falls >= 2) add('falls', 3, { count: falls })
  if (newTown) add('newTown', 3.2, {})
  return found.sort((a, b) => b.weight - a.weight)
}

export const fill = (s: string, says: Record<string, string | number | undefined>): string => s.replace(/\{(\w+)\}/g, (_, b: string) => { const x = says[b]; return typeof x === 'number' ? x.toLocaleString('en-US') : x ?? '' })
/** Whoever "the Shivan Hatchling" is, at the beginning of a sentence it is The. */
const tidy = (s: string) => s.replace(/^the |([^.][.!?] \u201c?)the /g, (_, a: string | undefined) => `${a ?? ''}The `)
const asks = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map(m => m[1])

/** The stories that could be told of an event: those with everything they ask for. */
function tellable(e: Event, player: string, town: string): number[] {
  const says: Record<string, unknown> = { ...e.says, player, town }
  return STORIES.flatMap((s, i) => {
    if (s.when !== e.when) return []
    if (s.home && guardianOf(e.subject.split('/')[1])?.home !== s.home) return []
    if (asks(s.headline + s.body).some(b => says[b] === undefined)) return []
    return Object.entries(s.needs ?? {}).some(([b, least]) => !(Number(says[b]) >= least)) ? [] : [i]
  })
}

export function printed(facts: Facts, issue: number, day: number): Edition {
  const r = rng(issue * 131 + facts.color * 7), { player, town, news, land } = facts, says = { player, town }, told: number[] = [], stories: Piece[] = [], kinds = new Map<Happening, number>()
  const tell = (e: Event, r: Rng) => {
    const all = tellable(e, player, town).filter(i => !told.includes(i)), unread = all.filter(i => !facts.told.includes(i))
    if (!all.length) return
    const story = pick(r, unread.length ? unread : all), s = STORIES[story], fills = { ...e.says, ...says }
    told.push(story)
    kinds.set(e.when, (kinds.get(e.when) ?? 0) + 1)
    stories.push({ headline: tidy(fill(s.headline, fills)), body: tidy(fill(s.body, fills)), when: e.when, story, foe: typeof e.says.foe === 'string' ? e.says.foe : undefined })
  }
  // Two of a kind are enough while there is something else, and nobody reads of one duel twice.
  for (const e of events(facts)) if (stories.length < ROOM && (kinds.get(e.when) ?? 0) < 2) tell(e, r)
  while (stories.length < 2) { const had = stories.length; tell({ when: 'idle', weight: 0, says: {}, subject: 'idle' }, r); if (stories.length === had) break }
  const own = WEATHER.filter(w => w.region === land), any = WEATHER.filter(w => w.region === undefined), up = news.find(n => n.kind === 'duel')?.detail?.won !== false
  const stars = HOROSCOPES.find(h => h.color === facts.color && h.mood === (up ? 'up' : 'down'))!
  return {
    number: FIRST + issue, day, town, stories,
    weather: fill(pick(r, own.length && r() < 0.55 ? own : any).text, says),
    ads: Array.from({ length: 5 }, (_, i) => (i === 1 && facts.wish ? sought(facts.wish, facts.player, issue) : ADS[(issue * 5 + i) % ADS.length])),
    letter: LETTERS[issue % LETTERS.length], correction: fill(CORRECTIONS[(issue * 7 + 3) % CORRECTIONS.length], says), chess: CHESS[issue % CHESS.length], horoscope: stars.text,
    upto: news[0]?.at ?? facts.since, told: [...told, ...facts.told].slice(0, REMEMBERED),
  }
}
