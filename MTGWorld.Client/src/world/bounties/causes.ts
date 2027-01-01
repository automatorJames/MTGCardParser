import { Colorless, type Site, type Territory } from '../area.ts'
import { holder } from '../factions/board.ts'
import { fill, midway } from '../factions/words.ts'
import { guardianOf } from '../guardians/index.ts'
import { ROSTER, rivalsOut, SET_NAMES } from '../mobs.ts'
import { ROBBERS_CAST } from '../robbers/cast.ts'
import { deckOf, REGULARS, seatIn } from '../rooms/regulars.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { linksOf } from '../systems/links.ts'
import { inWords as few, realm } from '../systems/territories.ts'
import { other, type Soul, soulOf, soulsIn, type Tie, tiesOf } from '../talk/who.ts'
import { tileAt } from '../area.ts'
import { dayName as dayOf } from '../week.ts'
import { NAMES } from './making.ts'
import { type Asks, COLLECT_WORDS, FETCH_WORDS, HEARD, HUNT_WORDS, type HuntCause, OFFERS, SIGHT_WORDS, THANKS } from './reasons.ts'
import { THINGS, type Thing } from './things.ts'
import { reachable, seedOf } from './where.ts'
import { type Bounty, type Collection, COLLECTIONS, FETCHES, HUNTS, type Mark } from './written.ts'

// Why there is a bounty at all: what has come about in this world, and who of a town would want something done about it.
// The page drafts notices for a town here, the best first; the game's server hangs up one of each kind, says what it pays, and
// keeps it (MTGWorld.Server/Bounties). All that a notice says is so on the day it is drafted, and holds() tells whether it still is.

/** Something that happened to the player, for people to speak of: a duel lost or won, a robber met, a guardian beaten, a set come out. */
export interface Event { what: 'lost' | 'beat' | 'robber' | 'guardian' | 'set'; who: string; day: number; x: number; y: number }
/** A bounty that was paid: whose it was and what it was about, whether they have thanked the player for it, and who else has said that they heard. */
export interface Paid { key: string; kind: Bounty['kind']; name: string; creature?: string; thing?: string; soul: string; town: number; day: number; step: number; at?: string; thanked?: boolean; heard?: boolean; led?: boolean }
export interface Memory { events: readonly Event[]; paid: readonly Paid[]; /** Which words have hung on the boards lately (Draft.words): there are others to choose from. */ read?: readonly string[] }

/** A notice as the page would have it. The reward is the server's affair, and so is the card of a deck that is asked for ({card}). */
export interface Draft {
  /** The same as long as it is the same matter, so that it isn't hung twice: kind/cause. Of the written ones, what they are called. */
  id: string
  /** Out of the news, and not just what there always is. */
  strong: boolean
  /** Whose deck the card that is sought is out of: a creature, or somebody at a table. */
  deckOf?: string
  /** The words it is made of, by how they begin. */
  words: string
  bounty: Omit<Bounty, 'id' | 'from' | 'reward'> & { id?: string }
}

/** For how many days something is news. */
const NEWS = 5, FRESH = 6
/** The most there are of them in a chain, the first counted. */
export const MOST_STEPS = 3
/** Creatures there is but one of: they have no cousins, and nobody meets "a" one on the road. */
const ONLY = /,|^(Nicol Bolas|Dakkon Blackblade|Jedit Ojanen|Sol'kanar the Swamp King|Uncle Istvan|Baron Sengir|Autumn Willow|Phelddagrif|Lord of Tresserhorn|Spirit of the Night|Gallowbraid|Maraxus of Keld|Crovax the Cursed|Volrath the Fallen|Blind Seer|Tsabo Tavoc|Draco|Lieutenant Kirtar|Wonder|Anger|Genesis|Balthor the Defiled|Visara the Dreadful|Phage the Untouchable|Bladewing the Risen|Ali from Cairo|Lord of Atlantis|Goblin King|Force of Nature|Lord of the Pit|Personal Incarnation|Spiritmonger|Forgotten Ancient|Glissa Sunseeker|Memnarch|Raksha Golden Cub|Meloku the Clouded Mirror|Heartless Hidetsugu|Iwamori of the Open Fist|Borborygmos|Rakdos the Defiler|Grand Arbiter Augustin IV|Isperia the Inscrutable|Arcum Dagsson|Norin the Wary|Mangara of Corondor|Mirri the Cursed|Ashling the Pilgrim|Vendilion Clique|Maralen of the Mornsong|Reaper King|Mayael the Anima|Progenitus|Malfegor|Thraximundar|Urabrask the Hidden|Geist of Saint Traft|Olivia Voldaren|Griselbrand|Prime Speaker Zegana|Zurgo Helmsmasher|Dragonlord Ojutai|Dragonlord Atarka|Dragonlord Silumgar|The Gitrog Monster|Hazoret the Fervent|The Scarab God|The Locust God|The Scorpion God|Captain Lannery Storm|Lyra Dawnbringer|God-Eternal Oketra|God-Eternal Kefnet|God-Eternal Bontu|Questing Beast|Lurrus of the Dream-Den|Galazeth Prismari|Tiamat|Drizzt Do'Urden|The Tarrasque|Bruenor Battlehammer|Old Stickfingers|Satoru Umezawa|Kodama of the West Tree|Thalia and The Gitrog Monster|Zimone and Dina|Ghalta and Mavren|The Goose Mother|Agatha of the Vile Cauldron|The Mycotyrant|Amalia Benavides Aguirre|The Wandering Rescuer|The Speed Demon|Liliana the Faultless|Gideon the Oathless)$/
export const unique = (creature: string): boolean => ONLY.test(creature)
const SINGLE: Record<string, string> = { 'Savannah Lions': 'Savannah Lion', 'Llanowar Elves': 'Llanowar Elf', 'Grizzly Bears': 'Grizzly Bear', 'Killer Bees': 'Killer Bee', 'Woolly Mammoths': 'Woolly Mammoth', 'Elves of Deep Shadow': 'Elf of Deep Shadow', 'Bouncing Beebles': 'Bouncing Beeble', 'Nomads en-Kor': 'Nomad en-Kor' }
/** One of a creature: Grizzly Bear, and with an article. */
export const kindOf = (creature: string) => (SINGLE[creature] ?? creature).replaceAll('\'', '\u2019')
export const oneOf = (creature: string) => unique(creature) ? kindOf(creature) : `${/^[AEIOU]/.test(creature) ? 'an' : 'a'} ${kindOf(creature)}`

const LAND: Record<number, string> = { 0: 'the white lands', 1: 'the blue lands', 2: 'the black lands', 3: 'the red lands', 4: 'the green lands', [Colorless]: 'the machines\u2019 plate' }
const COLOR = ['white', 'blue', 'black', 'red', 'green'], LETTER = ['W', 'U', 'B', 'R', 'G'] as const

const TEENS = ['eleven', 'twelve', 'thirteen', 'fourteen', 'fifteen', 'sixteen', 'seventeen', 'eighteen', 'nineteen', 'twenty']
const inWords = (n: number) => TEENS[n - 11] ?? few(n)
/** The sides as somebody speaks of them who needn't know that they are called by their color. */
const ARMY: Record<number, string> = { 0: 'the white army', 1: 'the blue army', 2: 'the black army', 3: 'the red army', 4: 'the green army', [Colorless]: 'the machine army' }
/** A day as one says it in passing: two of the eight have names that only make sense in a calendar. */
const dayName = (day: number) => ({ 'Also Tuesday': 'Tuesday', 'Nearly Sunday': 'Saturday' })[dayOf(day) as string] ?? dayOf(day)
/** The name of a set as it is written: the calendar has the plain mark. */
const called = (set: string) => set.replaceAll('\'', '\u2019')

/** Puts in who, where and when, and sees to the commas after. */
const words = (text: string, blanks: Record<string, string | number>) => fill(text, blanks.kin ? { friend: String(blanks.kin).split(' ').at(-1)!, ...blanks } : blanks).replace(/,([.,!?:])/g, '$1')

/** How somebody speaks of one they have a tie with. */
export function whose(t: Tie, me: Soul): string {
  const o = other(t, me), first = t.a.id === me.id
  if (t.kind === 'kin') return `my ${o.sex === 'f' ? 'sister' : o.sex === 'm' ? 'brother' : 'cousin'} ${o.first}`
  if (t.kind === 'grand') return `my grand${first ? (o.sex === 'f' ? 'daughter' : o.sex === 'm' ? 'son' : 'child') : o.sex === 'f' ? 'mother' : o.sex === 'm' ? 'father' : 'parent'} ${o.first}`
  return `my ${{ game: 'old rival', recipe: 'friend', partners: 'old partner', debt: 'old friend', apprentice: first ? 'old apprentice' : 'old teacher', letter: 'friend' }[t.kind]} ${o.first}`
}

/** How a notice is signed. */
export function signed(s: Soul): string {
  const as = s.child ? `${['twelve', 'thirteen', 'fourteen', 'fifteen'][s.variant % 4]} years old` : s.trade === 'Watch' ? 'of the watch' : s.spot === 'study' && !s.nth ? 'the elder' : s.trade === 'Marshal' ? 'marshal at the card shop' : s.trade.toLowerCase()
  return `${s.first}, ${as}${s.spot === 'inn' ? ', staying at the inn' : ''}`
}

/** Those of a town who can be spoken to, and so may hang something up: nobody behind a counter or at a table. */
export const asking = (sim: Sim, town: number): Soul[] => soulsIn(sim.world, town).filter(s => s.spot === 'street' || s.spot === 'study' || s.spot === 'chapel' || (s.spot === 'inn' && s.nth > 0) || (s.nth === 0 && (s.spot === 'hall' || s.spot === 'smithy')))

const cellAt = (sim: Sim, p: { x: number; y: number }) => sim.world.cell?.[tileAt(sim.world, p.x, p.y)]
const far = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y)

/** Where something came about, as one would say it: in a patch by its name, or by the nearest town. */
export function whereabouts(sim: Sim, x: number, y: number): string {
  const a = sim.world, k = tileAt(a, x, y), t = a.territories?.[(a.territory?.[k] ?? 0) - 1], cell = a.cell?.[k]
  if (t && !t.heart) return `in ${midway(t.name)}`
  const near = a.sites.filter(s => s.kind === 'town' && cellAt(sim, s) === cell).sort((p, q) => far(p, { x, y }) - far(q, { x, y }))[0]
  return near ? `${far(near, { x, y }) < 45 ? 'near' : 'out beyond'} ${near.name}` : 'out on the road'
}

/** Where a bounty has one go, as it stands under the notice. at is what Bounty.at says. */
export function placeWords(sim: Sim, at: string, courier = false): string {
  const [how, a, b] = at.split('/'), site = (id: string) => sim.world.sites.find(s => s.id === Number(id))
  if (how === 'way') return courier ? `A courier has it, and runs between ${site(a)!.name} and ${site(b)!.name}` : `By the road from ${site(a)!.name} to ${site(b)!.name}`
  if (how === 'patch') return `Somewhere in ${midway(sim.world.territories![Number(a) - 1].name)}`
  if (how === 'house') return `In a cottage in ${site(a)!.name}`
  return `${how === 'dungeon' ? 'Down in' : 'Close by'} ${midway(site(a)!.name)}`
}

/** Whether the cause of a bounty is as it was when it was written down. Once something has happened it has happened, but patches change hands and sieges end. */
export function holds(sim: Sim, cause: string | undefined): boolean {
  const [what, a, b] = (cause ?? '').split('/'), list = sim.world.territories, id = Number(a)
  if (!list || !(what in SINCE)) return true
  const { board } = realm(sim)
  switch (what) {
    case 'guests': return !!board.guests[id]
    case 'quiet': return !!board.quiet[id]
    case 'muster': return board.campaign?.at === id && board.campaign.by === Number(b)
    case 'taken': return holder(board, list[id - 1]) === Number(b)
    default: { const { threat } = linksOf(sim); return threat?.town === id && !sim.beaten.has(threat.key) }
  }
}
/** What there is to say of a bounty in hand once that is no longer so. It is as good as it was, and is paid all the same. */
const SINCE: Record<string, string> = {
  guests: 'The big creatures have left {patch} since. This is still wanted.',
  quiet: 'Creatures have come back to {patch} since. This is still wanted.',
  muster: 'No army is gathering in {patch} any more. This is still wanted.',
  taken: '{patch} has changed hands again since. This is still wanted.',
  threat: '{patch} is out of danger again. This is still wanted.',
}
export function sinceThen(sim: Sim, b: Bounty): string | null {
  if (holds(sim, b.cause)) return null
  const [what, a] = b.cause!.split('/'), id = Number(a)
  return fill(SINCE[what], { patch: what === 'threat' ? sim.world.sites.find(s => s.id === id)!.name : midway(sim.world.territories![id - 1].name) })
}

/** Those of the written ones that say plainly what is wanted, with the trade that could have hung them up, or nothing if anybody grown could. */
const FITS: Record<string, string> = {
  duchess: '', ignatius: 'Traveler', goats: 'Farmer', pawns: '', 'tall-boy': '', nephew: '', circles: '',
}
const fits = (id: string, s: Soul) => id in FITS && !s.child && (!FITS[id] || FITS[id].split(' ').some(t => t.replace('\u00a0', ' ') === s.trade))

/** What a town could have on its board today, for each kind the likeliest first. */
export function draftsFor(sim: Sim, memory: Memory, town: Site): Draft[] {
  const { world } = sim, day = sim.day, r = rng(seedOf(`${world.seed}/${town.id}/${day}`)), one = <T>(l: readonly T[]): T => l[Math.floor(r() * l.length)]
  const mixed = <T>(l: readonly T[]): T[] => l.map(x => [r(), x] as const).sort((a, b) => a[0] - b[0]).map(x => x[1])
  const cell = cellAt(sim, town), strong: Draft[] = [], common: Draft[] = []
  const near = (kind: Site['kind']) => world.sites.filter(s => s.kind === kind && s !== town && cellAt(sim, s) === cell && reachable(sim, s)).sort((a, b) => far(a, town) - far(b, town))
  const towns = near('town'), next = towns.length ? one(towns.slice(0, 3)) : null
  if (!next) return []
  const site = (id: number) => world.sites.find(s => s.id === id)!, home = { town: town.name, next: next.name }, way = `way/${town.id}/${next.id}`

  // Three sets of people, so that no two notices of a board are from the same hand: twice as many out in the street as indoors, and somebody grown-up in each.
  const all = asking(sim, town.id), dealt = (l: readonly Soul[]) => { const some = mixed(l); return [...some.filter(s => !s.child), ...some.filter(s => s.child)] }, out = dealt(all.filter(s => s.spot === 'street')), within = dealt(all.filter(s => s.spot !== 'street'))
  const hands = [0, 1, 2].map(i => [...out.filter((_, n) => n % 3 === i), ...within.filter((_, n) => n % 3 === i).slice(0, 2)])
  const grown = (n: number) => hands[n].filter(s => !s.child)
  /** Somebody of a set of people, with a tie to somebody elsewhere that fits, if that is wanted. */
  const tied = (n: number, fit: (t: Tie, me: Soul) => boolean = () => true) => mixed(grown(n).flatMap(s => tiesOf(world, s.id).filter(t => other(t, s).town !== town && !other(t, s).child && fit(t, s)).map(t => ({ who: s, tie: t, kin: whose(t, s), kintown: other(t, s).town.name, about: t.about, years: inWords(t.years), of: other(t, s) }))))[0]
  const person = (n: number) => one(grown(n))

  const add = (to: Draft[], id: string, cause: string, who: Soul, text: string, bounty: Partial<Bounty> & { kind: Bounty['kind'] }, more: Partial<Draft> = {}) => {
    const { at } = bounty, courier = bounty.kind === 'fetch' && (bounty as { where?: string }).where === 'courier'
    to.push({ id, strong: to === strong, words: text.slice(0, 40), bounty: { cause, soul: who.id, giver: signed(who), ...(at && { place: placeWords(sim, at, courier) }), step: 1, ...bounty } as Draft['bounty'], ...more })
  }
  /** Out of a list of words one that can be said: those with {kin} want somebody who has some. */
  const old = new Set(memory.read), unread = <T>(l: readonly T[], of: (x: T) => string): readonly T[] => { const good = l.filter(x => !old.has(of(x).slice(0, 40))); return good.length ? good : l }
  const said = (n: number, list: readonly string[]): { text: string; who: Soul; more: Record<string, string> } => {
    const t = tied(n), text = one(unread(list.filter(w => t || !w.includes('{kin}')), w => w)) ?? list[0]
    return text.includes('{kin}') && t ? { text, who: t.who, more: { kin: t.kin, kintown: t.kintown } } : { text, who: person(n), more: {} }
  }

  function hunt(to: Draft[], cause: string, as: HuntCause, creature: string | undefined, at: string, more: Record<string, string> = {}, mark: Mark = 'plain', by?: Soul, step = 1) {
    if (!creature || (unique(creature) && !['taken', 'guests', 'muster'].includes(as)) || !grown(0).length) return
    const w = HUNT_WORDS[as], s = by ? { text: one(w.notices), who: by, more: {} } : said(0, w.notices)
    const name = one(NAMES.filter(n => n !== 'Tuesday' && !n.includes(s.who.first))), b = { ...home, ...more, ...s.more, name, one: oneOf(creature), kind: kindOf(creature) }
    const [greet, beaten, thanks] = [w.greet, w.beaten, w.thanks].map(l => words(one(l), b))
    add(to, `hunt/${cause}`, cause, s.who, s.text, { kind: 'hunt', creature, name, title: one(w.titles).replace('{next}', next!.name), mark, strength: 1, greet, beaten, thanks, notice: words(s.text, b), at, step } as Partial<Bounty> & { kind: 'hunt' })
  }
  const things = mixed(hands[1].flatMap(who => THINGS.filter(t => t.trade === who.trade).map(thing => ({ who, thing }))))
  let nth = 0
  function fetch(to: Draft[], cause: string, list: readonly string[], at: string, more: Record<string, string> = {}, of?: { who: Soul; thing: Thing; kin?: string; kintown?: string }, where: string = at.startsWith('dungeon') ? 'dungeon' : at.startsWith('house') ? 'house' : 'open', step = 1) {
    // Whose notice says who else is in it is one who has somebody; otherwise whoever's turn it is.
    const has = of ?? things[nth++ % Math.max(1, things.length)]
    if (!has) return
    const { who, thing } = has, t = tiesOf(world, who.id).find(t => other(t, who).town !== town && !other(t, who).child), kin = of?.kin ? { kin: of.kin, kintown: of.kintown! } : t ? { kin: whose(t, who), kintown: other(t, who).town.name } : null
    const text = one(unread(list.filter(w => kin || !w.includes('{kin}')), w => w))
    if (!text) return
    const told = words(text, { ...home, ...more, ...kin, thing: thing.thing }), miss = ` ${thing.miss}`
    add(to, `fetch/${cause}`, cause, who, text, { kind: 'fetch', name: thing.name.replace('{who}', who.first), look: thing.look, joke: thing.joke, found: thing.found, thanks: thing.thanks, picture: thing.picture, notice: told.length + miss.length <= 300 ? told + miss : told, where, at, step } as Partial<Bounty> & { kind: 'fetch' })
  }
  function collect(to: Draft[], cause: string, list: readonly Asks[], wants: Record<string, unknown>, more: Record<string, string> = {}, by?: { who: Soul; kin?: string; kintown?: string }, deckOf?: string, step = 1) {
    const w = one(unread(list, w => w.notice)), t = by ?? (w.notice.includes('{kin}') ? tied(2) : { who: person(2) })
    if (!t?.who) return
    const b = { ...home, ...more, ...('kin' in t && t.kin ? { kin: t.kin, kintown: t.kintown! } : {}) }, count = inWords(Number(wants.count))
    add(to, `collect/${cause}`, cause, t.who, w.notice, { kind: 'collect', name: words(w.name, b), notice: words(w.notice, { ...b, count }), thanks: words(w.thanks, b), wants, step } as unknown as Partial<Bounty> & { kind: 'collect' }, deckOf ? { deckOf } : {})
  }

  // What came of the bounties that were paid lately: with whoever it was for, and three to a chain at the most.
  for (const p of memory.paid.filter(p => p.town === town.id && p.step < MOST_STEPS && !p.led && day - p.day <= FRESH)) {
    const who = soulOf(world, p.soul), step = p.step + 1, cause = `next/${p.key.slice(-24)}`
    if (!who) continue
    const mine = tiesOf(world, who.id).find(t => other(t, who).town !== town && reachable(sim, other(t, who).town) && cellAt(sim, other(t, who).town) === cell), kin = mine && { kin: whose(mine, who), kintown: other(mine, who).town.name }
    const thing = THINGS.find(t => t.trade === who.trade) ?? one(THINGS.filter(t => t.key !== 'duck' && t.key !== 'lantern')), cottage = mine && `house/${other(mine, who).town.id}/${r() < 0.5 ? 6 : 7}`
    if (p.kind === 'hunt') {
      if (r() < 0.6) fetch(strong, cause, FETCH_WORDS.after, way, { hunted: p.name }, { who, thing }, 'open', step)
      else if (p.creature) collect(strong, cause, COLLECT_WORDS.after, { count: 2 }, { hunted: p.name }, { who }, p.creature, step)
    } else if (p.kind === 'fetch') hunt(strong, cause, 'afterFetch', roamer()?.name, way, { thing: p.thing ?? 'it' }, 'plain', who, step)
    else if (mine && cottage && r() < 0.5) fetch(strong, cause, FETCH_WORDS.afterCollect, cottage, {}, { who, thing, ...kin }, 'house', step)
    else hunt(strong, cause, 'afterCollect', roamer()?.name, way, {}, 'plain', who, step)
  }

  /** A creature that is about near the town just now, one that the player will have seen rather than any. */
  function roamer(): (typeof ROSTER)[number] | undefined {
    // The first days are for the small ones, and later the road is as it is.
    const most = day < 2 ? 2 : day < 5 ? 3 : 5
    const known = new Set(memory.events.filter(e => e.what === 'lost' || e.what === 'beat').map(e => e.who))
    const about = sim.mobs.filter(a => a.traits?.behavior === 'roam' && !a.post && a.traits.deck && !unique(a.traits.deck) && far(a, town) < 62 && a.traits.strength <= most && cellAt(sim, a) === cell).map(a => a.traits!.deck!), seen = about.filter(k => known.has(k))
    const k = one(seen.length && r() < 0.6 ? seen : about), kind = ROSTER.find(x => x.name === k)
    if (kind) return kind
    // On ground of no one's any color's it is those of the land it is part of.
    const out = rivalsOut(sim.released), land = out[town.region]?.length ? out[town.region] : out[cell ?? 0] ?? []
    return one(land.filter(k => !unique(k.name) && k.strength <= 2)) ?? one(land.filter(k => !unique(k.name)))
  }

  // A set that has just come out: one of its creatures, if it brought any that live hereabouts.
  const set = memory.events.findLast(e => e.what === 'set' && day - e.day <= NEWS && e.who === SET_NAMES[sim.released])
  if (set) {
    const news = { set: called(set.who), day: dayName(set.day) }, its = ROSTER.filter(k => k.set === set.who && !unique(k.name)), here = its.filter(k => k.home.includes(town.region))
    const newcomer = one(here.length ? here : its.filter(k => k.strength <= 3))
    if (newcomer) hunt(strong, `set/${sim.released}/${newcomer.name}`, 'set', newcomer.name, way, news)
    collect(strong, `set/${sim.released}/${town.id % 4}`, COLLECT_WORDS.set, { count: 3, set: set.who }, news)
  }

  // The player's own doings, if they were in these parts.
  const lately = memory.events.filter(e => day - e.day <= NEWS && far(e, town) < 170 && cellAt(sim, e) === cell)
  const lost = lately.findLast(e => e.what === 'lost' && !unique(e.who)), beat = lately.findLast(e => e.what === 'beat' && !unique(e.who) && day - e.day <= 3)
  const told = (e: Event) => ({ day: dayName(e.day), place: whereabouts(sim, e.x, e.y), one: oneOf(e.who), kind: kindOf(e.who) })
  if (lost) {
    hunt(strong, `lost/${lost.who}/${lost.day}`, 'lost', lost.who, way, told(lost))
    fetch(strong, `lost/${lost.who}/${lost.day}`, FETCH_WORDS.lost, way, told(lost))
    collect(strong, `lost/${lost.who}/${lost.day}`, COLLECT_WORDS.lost, { count: 2 }, told(lost), undefined, lost.who)
  }
  if (beat && r() < 0.5) hunt(strong, `beat/${beat.who}/${beat.day}`, 'beat', beat.who, way, told(beat), 'ghost')
  const robber = lately.findLast(e => e.what === 'robber' && day - e.day <= 2)
  if (robber) {
    const k = ROBBERS_CAST.find(c => c.key === robber.who), own = k && FETCH_WORDS.robbers[k.key]
    if (k) fetch(strong, `robber/${k.key}/${robber.day}`, own ? [own] : FETCH_WORDS.robber, way, { robber: k.name, day: dayName(robber.day) })
  }
  const fell = memory.events.findLast(e => e.what === 'guardian' && day - e.day <= FRESH && far(e, town) < 190), gate = fell && world.sites.find(s => s.pass && !s.pass.closed && far(s, fell) < 24)
  if (fell && gate?.pass!.joins.includes(cell!)) {
    const over = gate.pass!.joins.find(j => j !== cell)!, k = one((rivalsOut(sim.released)[over] ?? []).filter(k => !unique(k.name) && !k.home.includes(cell!) && k.strength <= 4))
    hunt(strong, `gate/${gate.id}`, 'gate', k?.name, `near/${gate.id}`, { guardian: guardianOf(fell.who)?.name ?? 'The guardian', day: dayName(fell.day), land: LAND[over] ?? 'over there', gate: midway(gate.name) })
  }

  // How the land lies.
  if (world.territories) {
    const { board } = realm(sim), list = world.territories, { threat } = linksOf(sim), patches = list.filter(t => !t.heart && t.land === cell && far(t, town) < 170 && reachable(sim, site(t.seat))).sort((a, b) => far(a, town) - far(b, town))
    const of = (side: number, least: number) => { const all = (rivalsOut(sim.released)[side] ?? []).filter(k => !unique(k.name)), good = all.filter(k => k.strength >= least); return one(good.length ? good : all)?.name }
    const its = (t: Territory, side: number) => ({ patch: midway(t.name), by: ARMY[side] })
    for (const t of patches) {
      const { campaign, guests, quiet, since } = board, at = `patch/${t.id}`, now = holder(board, t)
      if (campaign?.at === t.id) {
        hunt(strong, `muster/${t.id}/${campaign.by}/${campaign.due}`, 'muster', of(campaign.by, 2), at, its(t, campaign.by))
        collect(strong, `muster/${t.id}/${campaign.by}/${campaign.due}`, COLLECT_WORDS.muster, { count: 4, subtype: 'Wall', different: true }, its(t, campaign.by))
      }
      if (guests[t.id]) {
        const { of: side, until } = guests[t.id]
        hunt(strong, `guests/${t.id}/${until}`, 'guests', of(side, 3), at, its(t, side), 'giant')
        fetch(strong, `guests/${t.id}/${until}`, FETCH_WORDS.guests, at, its(t, side))
      } else if (quiet[t.id]) fetch(strong, `quiet/${t.id}/${quiet[t.id]}`, FETCH_WORDS.quiet, at, its(t, now))
      if (since[t.id] > 0 && now !== t.native && day - since[t.id] <= NEWS) {
        const more = { ...its(t, now), from: ARMY[t.native], day: dayName(since[t.id]) }, cause = `taken/${t.id}/${now}/${since[t.id]}`
        hunt(strong, cause, 'taken', of(now, 2), at, more)
        fetch(strong, cause, FETCH_WORDS.taken, at, more)
        collect(strong, cause, COLLECT_WORDS.taken, now === Colorless ? { count: 4, type: 'Artifact', different: true } : { count: 4, color: LETTER[now], different: true }, { ...more, color: now === Colorless ? 'artifact' : COLOR[now] })
      }
    }
    if (threat && threat.town !== town.id && !sim.beaten.has(threat.key) && far(site(threat.town), town) < 200)
      collect(strong, `threat/${threat.town}/${threat.due}`, COLLECT_WORDS.threat, { count: 5, type: 'Creature' }, { besieged: site(threat.town).name, foe: threat.name })
  }

  // And what there always is: the road, those one has in other towns, and the odd places between.
  for (let i = 0; i < 2; i++) {
    const k = roamer(), as = r() < 0.24 ? one(['giant', 'tiny', 'gold'] as const) : 'about'
    if (k) hunt(common, `about/${k.name}/${town.id}/${day}`, as, k.name, way, {}, as === 'about' ? 'plain' : as)
  }
  const spots: (() => void)[] = [], dungeon = near('dungeon')[0], shrine = near('shrine')[0]
  for (const s of near('landmark').filter(s => far(s, town) < 130).slice(0, 2)) if (SIGHT_WORDS[s.which!]) for (let i = 0; i < 2; i++) spots.push(() => fetch(common, `sight/${s.id}/${town.id}/${day}/${i}`, [SIGHT_WORDS[s.which!]], `near/${s.id}`, { sight: midway(s.name) }))
  if (dungeon) spots.push(() => fetch(common, `dungeon/${dungeon.id}/${town.id}/${day}`, FETCH_WORDS.dungeon, `dungeon/${dungeon.id}`, { dungeon: midway(dungeon.name) }))
  if (shrine) spots.push(() => fetch(common, `shrine/${shrine.id}/${town.id}/${day}`, FETCH_WORDS.shrine, `near/${shrine.id}`, { shrine: midway(shrine.name) }))
  for (const x of things) {
    const t = tiesOf(world, x.who.id).find(t => { const o = other(t, x.who).town; return o !== town && cellAt(sim, o) === cell && reachable(sim, o) })
    if (!t) continue
    const o = other(t, x.who), kin = { kin: whose(t, x.who), kintown: o.town.name }
    if (!o.child) spots.push(() => fetch(common, `house/${o.id}/${x.who.id}/${day}`, FETCH_WORDS.house, `house/${o.town.id}/${r() < 0.5 ? 6 : 7}`, {}, { ...x, ...kin }))
    spots.push(() => fetch(common, `parcel/${x.who.id}/${day}`, FETCH_WORDS.courier, `way/${town.id}/${next.id}`, {}, { ...x, ...kin }, 'courier'))
  }
  spots.push(() => { const k = roamer(); if (k) fetch(common, `way/${town.id}/${next.id}/${day}`, FETCH_WORDS.way, way, { one: oneOf(k.name) }) })
  for (const make of mixed(spots).slice(0, 4)) make()

  const c = Math.floor(r() * 5), hue = { color: COLOR[c] }, asks: (() => void)[] = []
  for (const [kind, list, wants] of [
    ['game', COLLECT_WORDS.game, { count: 6, rarity: 'common' }], ['kin', COLLECT_WORDS.kin, { count: 4, color: LETTER[c], different: true }],
    ['debt', COLLECT_WORDS.owe, { count: 5, type: 'Creature' }], ['recipe', COLLECT_WORDS.recipe, { count: 3, type: 'Instant', different: true }],
  ] as const) {
    const t = tied(2, (t, me) => t.kind === kind && (kind !== 'debt' || t.b.id === me.id))
    if (t) asks.push(() => collect(common, `tie/${t.tie.id}/${day}`, list, { ...wants }, { ...hue, about: t.about, years: t.years, dish: t.about.replace(/(^| )[a-z]/g, x => x.toUpperCase()) }, t))
  }
  asks.push(() => { const k = roamer(); if (k) collect(common, `plays/${k.name}/${town.id}/${day}`, COLLECT_WORDS.about, { count: 2 }, { one: oneOf(k.name), kind: kindOf(k.name) }, undefined, k.name) })
  const chair = 1 + Math.floor(r() * 4), sits = soulsIn(world, next.id, 'hall')[chair]
  if (sits) asks.push(() => collect(common, `hall/${next.id}/${chair}/${day}`, COLLECT_WORDS.hall, { count: 2 }, { player: sits.name }, undefined, deckOf(REGULARS[seatIn(next.id, chair)])))
  asks.push(() => {
    const list = COLLECT_WORDS.visit[r() < 0.6 ? 0 : 1], k = roamer()
    if (k) collect(common, `visit/${town.id}/${next.id}/${day}`, [list], list === COLLECT_WORDS.visit[0] ? { count: 3, color: LETTER[c], different: true } : { count: 4, type: 'Artifact', different: true }, { ...hue, one: oneOf(k.name) })
  })
  for (const make of mixed(asks).slice(0, 4)) make()

  // One of the written ones, now and then, for a day on which nothing else goes on: from somebody who would say so, of a creature that is about, or in a place that is there.
  const rest = written(one(['hunt', 'fetch', 'collect'] as const))
  function written(kind: Bounty['kind']): Draft[] {
    const n = ['hunt', 'fetch', 'collect'].indexOf(kind), about = new Set(sim.mobs.filter(a => a.traits?.behavior === 'roam' && far(a, town) < 90).map(a => a.traits!.deck)), castle = near('castle')[0], cottage = `house/${next!.id}/${r() < 0.5 ? 6 : 7}`
    const list = ([...HUNTS, ...FETCHES, ...COLLECTIONS] as Bounty[]).filter(b => b.kind === kind && b.from <= sim.released && (b.kind !== 'hunt' || about.has(b.creature) || (b.from === sim.released && b.from > 0 && ROSTER.find(k => k.name === b.creature)!.home.includes(town.region))))
    return mixed(list).flatMap(b => {
      const who = one(hands[n].filter(s => fits(b.id, s)))
      if (!who) return []
      const at = b.kind === 'hunt' ? way : b.kind !== 'fetch' ? undefined : b.where === 'dungeon' ? dungeon && `dungeon/${dungeon.id}` : b.where === 'house' ? cottage : b.where === 'castle' ? castle && `near/${castle.id}` : b.where === 'courier' ? way : undefined
      if (b.kind === 'fetch' && !at) return []
      const { id: _, from: __, reward: ___, ...said } = b
      return [{ id: b.id, strong: false, words: b.id, bounty: { ...said, id: b.id, cause: `written/${b.id}`, soul: who.id, giver: signed(who), step: 1, ...(at && { at, place: placeWords(sim, at, b.kind === 'fetch' && b.where === 'courier') }) } as Draft['bounty'] }]
    }).slice(0, 2)
  }
  // Words that have been read lately come after those that haven't.
  const always = [...(r() < 0.35 ? rest : []), ...mixed(common)]
  return [...mixed(strong), ...always.filter(d => !old.has(d.words)), ...always.filter(d => old.has(d.words))]
}

/** What the player did for somebody, as they and others speak of it. */
const doneFor = (sim: Sim, p: Paid) => ({ what: p.kind === 'fetch' ? (p.thing ?? midway(p.name)) : p.kind === 'hunt' && p.creature && !unique(p.creature) ? `${p.name} the ${kindOf(p.creature)}` : p.name, day: dayName(p.day), town: sim.world.sites.find(s => s.id === p.town)?.name ?? 'town' })
const pickBy = <T>(key: string, l: readonly T[]): T => l[seedOf(key) % l.length]
/** The thing as others call it: my rolling pin is somebody else's in another's mouth. */
const theirs = (what: string) => what.replace(/^my /, 'the ')

export const thanksFor = (sim: Sim, p: Paid): string => words(pickBy(p.key, THANKS[p.kind]), doneFor(sim, p))
/** What one with a tie to a giver has heard of it, or null if they have none or live in the same town. */
export function heardOf(sim: Sim, p: Paid, me: Soul): string | null {
  const t = tiesOf(sim.world, me.id).find(t => other(t, me).id === p.soul)
  if (!t || me.town.id === p.town) return null
  const b = doneFor(sim, p)
  return words(pickBy(p.key + me.id, HEARD[p.kind]), { ...b, what: theirs(b.what), giver: whose(t, me) })
}
/** What cards somebody looks for, in a word or two, to be set after how many. */
export function cardsOf(wants: Collection['wants']): string {
  const w = wants as { card?: string | null; set?: string | null; subtype?: string | null; type?: string | null; rarity?: string | null; color?: string | null; nameHas?: string | null; artist?: string | null }
  if (w.card) return `cards called ${w.card.replaceAll('\'', '\u2019')}`
  if (w.set) return `cards from ${called(w.set)}`
  if (w.nameHas) return `cards with “${w.nameHas}” in the name`
  if (w.artist) return `cards painted by ${w.artist}`
  if (w.subtype) return `${w.subtype}s`
  const kind = w.type ? `${w.type.toLowerCase()}s` : w.rarity === 'common' ? 'commons' : 'cards', c = LETTER.indexOf(w.color as never)
  return `${c < 0 ? '' : `${COLOR[c]} `}${kind}`
}
export const offerOf = (b: Bounty): string => words(pickBy(b.notice, OFFERS[b.kind]), { what: b.kind === 'collect' ? `some ${cardsOf(b.wants)}` : b.kind === 'fetch' ? thingOf(b) ?? midway(b.name) : unique(b.creature) ? b.name : `${b.name}, ${oneOf(b.creature)}` })
/** Whoever hung it up, if it is one of the people of this world. */
export const giverOf = (sim: Sim, b: Bounty): Soul | undefined => soulOf(sim.world, b.soul)
export const thingOf = (b: Bounty): string | undefined => (b.kind === 'fetch' ? THINGS.find(t => t.look === b.look)?.thing : undefined)
