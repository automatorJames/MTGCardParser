import { Black, Blue, Colorless, Green, Red, type Site, tileAt, White } from '../area.ts'
import { isNight } from '../day.ts'
import { SIDES } from '../factions/words.ts'
import { GUARDIANS, holders, lodgerOf, lordOf, postOf } from '../guardians/index.ts'
import { CHAMPIONS, kindOf, wayInto } from '../dungeons/index.ts'
import { OPENS } from '../dungeons/hive.ts'
import { ROSETTE } from '../learned.ts'
import { SET_NAMES } from '../mobs.ts'
import { hash2 } from '../rng.ts'
import { innOf } from '../rooms/inn.ts'
import { nextGoal } from '../guardians/next.ts'
import { KEEPERS } from '../shops/keepers.ts'
import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
import type { Bounties } from '../systems/bounties.ts'
import { catsOf } from '../systems/cats.ts'
import { chartOf } from '../systems/chart.ts'
import { companyOn } from '../systems/company.ts'
import { gearOf } from '../gear/goods.ts'
import { gearOn } from '../systems/gear.ts'
import { landsOpen, linksOf } from '../systems/links.ts'
import { marketOf, OPENS as LAMPS } from '../systems/market.ts'
import { ownShopOf } from '../systems/ownshop.ts'
import type { Shiny } from '../systems/shiny.ts'
import { sightsOn } from '../systems/sights.ts'
import { stonesOf } from '../systems/stones.ts'
import { inWords, realm } from '../systems/territories.ts'
import { travelsOf } from '../systems/travels.ts'
import { wishingOf } from '../systems/wish.ts'
import { SIGHTS } from '../toys/sights.ts'
import { type Collector, collectorOf } from '../trade/collectors.ts'
import { tradersOf } from '../systems/traders.ts'
import { TRADING, tradersIn } from '../trade/traders.ts'
import { nameOf } from '../company/who.ts'
import { roadCat, townCats } from '../wild/cats.ts'
import { NOTHING, wayTo } from '../wild/told.ts'
import { aFoe, type Deed, oneOf, theFoe } from './deeds.ts'
import { type Line, LINES, SIGHT_LINES, type Topic } from './lines.ts'
import { VERDICTS } from './sets.ts'
import { SOURCES } from './sources.ts'
import { hasGallery, other, type Soul, soulOf, soulsIn, storeOf, type Tie, tiesOf } from './who.ts'

// What there is to talk about: everything one of the townsfolk could say just now that is so. Which of it they do say is
// settled in systems/voices.ts. It is all worked out from how things stand, so that nothing is ever said of what is over.

export interface Fact {
  /** The same for the same thing: by it one knows what has been said already. */
  key: string
  lines: readonly Line[]
  /** The greater the more pressing: 90 is somebody at the gate, 50 a thing worth seeing, 20 what is so on any day. */
  weight: number
  /** What goes into the blanks. A line with a blank that isn't known is not to be said. */
  b: Blanks
  /** Called once it has been said to the player. */
  then?: () => void
}
type Blanks = Record<string, string | number | undefined>

/** What people know that the world itself doesn't: the player's deeds; what they laid their cards out on; with whom they have talked; and how far word has got between two who know each other. */
export interface Known {
  deeds: readonly Deed[]
  run: { won: boolean; n: number }
  mat: string | null
  spoke: (soul: string) => boolean
  /** The night market there was last. */
  market: { night: number; town: string } | null
  word: Map<string, Word>
}
/** A word sent from one end of a tie to the other: it is with the player, has been brought, and what came of it has been heard. */
export interface Word { from: 'a' | 'b'; at: 'sent' | 'brought' | 'done' }

type At = { x: number; y: number }
/** In the middle of a sentence. */
const mid = (name: string): string => name.replace(/^The /, 'the ')
const TEENS = ['eleven', 'twelve', 'thirteen', 'fourteen', 'fifteen', 'sixteen', 'seventeen', 'eighteen', 'nineteen', 'twenty']
const words = (n: number): string => TEENS[n - 11] ?? inWords(n)
/** A cat as it is spoken of: the second of a name is only another by that name on paper. */
const puss = (name: string): string => name.replace(/, (also|again|another one)$/, '')
/** What the store of a town is called. */
const shopOf = (sim: Sim, town: Site): string => storeOf(sim.world, town).name
/** How far, in tiles: a town is some fifty from the next. */
const FAR = [[18, 'just'], [48, 'a short walk'], [110, 'a good walk']] as const
/** As in "a short walk north of here". */
export const wayFrom = (from: At, to: At): string => { const d = Math.hypot(to.x - from.x, to.y - from.y); return `${FAR.find(([most]) => d < most)?.[1] ?? 'a long way'} ${wayTo(from, to)} of here` }
/** Who collects in each town, which stays the same for a game. */
const known = new WeakMap<Sim, Map<number, Collector | null>>()
function collectorIn(sim: Sim, town: Site): Collector | null {
  const of = known.get(sim) ?? new Map<number, Collector | null>()
  known.set(sim, of)
  if (!of.has(town.id)) of.set(town.id, collectorOf(sim.world, sim.home, town))
  return of.get(town.id)!
}
const SEEN_NEAR = 60, HEARD_OF = 130

const TRADES: Record<string, string> = { Watch: 'guard', 'Card Trader': 'card trader', 'Keeper of Candles': 'candle keeper' }
const tradeOf = (s: Soul): string => TRADES[s.trade] ?? s.trade.toLowerCase()
const them = (s: Soul) => (s.sex === 'f' ? 'her' : s.sex === 'm' ? 'him' : 'them')
const CRAFTS: Record<string, string> = { Smith: 'smithing', Baker: 'baking', Weaver: 'weaving', Healer: 'healing', Hunter: 'tracking', Minstrel: 'the lute' }
const by = (s: Soul, f: string, m: string, n: string) => (s.sex === 'f' ? f : s.sex === 'm' ? m : n)
/** What the other end of a tie is to this one, as in "my sister Alda". */
function relation(t: Tie, me: Soul): string {
  const o = other(t, me), elder = o === t.a
  const as = { kin: by(o, 'sister', 'brother', 'cousin'), grand: elder ? by(o, 'gran', 'grandad', 'old one') : 'grandchild', game: 'old rival', recipe: 'old rival', partners: 'old partner', debt: 'old friend', apprentice: elder ? 'old teacher' : 'old apprentice', letter: 'old friend' }[t.kind]
  return `my ${as} ${o.first}`
}
const KINDS: Partial<Record<number, Topic>> = { [White]: 'crypt', [Blue]: 'library', [Black]: 'catacomb', [Red]: 'foundry', [Green]: 'cellar', [Colorless]: 'archive' }

/** All that this one could say to the player just now. */
export function factsFor(sim: Sim, me: Soul, know: Known): Fact[] {
  const { world, day } = sim, home = me.town, here = { x: home.ex, y: home.ey }, open = landsOpen(sim), all: Fact[] = []
  const cellOf = (p: At): number => world.cell?.[tileAt(world, p.x, p.y)] ?? 0, there = (s: Site) => ({ x: s.ex, y: s.ey + 0.5 })
  /** Whether one can come to it, and whether the player has been so near that they will have seen it. */
  const canGo = (s: Site) => !world.cell || open.has(cellOf(there(s))), chart = chartOf(sim), seen = (p: At) => chart.has(p.x, p.y)
  const far = (p: At) => Math.hypot(p.x - here.x, p.y - here.y), near = (a: At, b: At) => far(a) - far(b), way = (p: At) => wayFrom(here, p)
  const luck = (salt: number) => hash2(me.town.id * 64 + me.nth, salt, me.spot.length + 11)
  const add = (key: string, topic: Topic, weight: number, b: Blanks = {}, then?: () => void) => { all.push({ key, lines: LINES[topic], weight, b, ...(then && { then }) }) }
  const sites = (kind: string): Site[] => world.sites.filter(s => s.kind === kind), townOf = (id: number) => world.sites.find(s => s.kind === 'town' && s.id === id)
  const own = (town: Site) => town.id === home.id

  // For the first days: how one gets on. Nobody tells what the player has plainly found out already.
  if (day < 4 && sim.released === 0 && !GUARDIANS.some(g => sim.beaten.has(postOf(g))) && (me.spot === 'street' || me.spot === 'inn')) {
    const did = (...kinds: Deed['kind'][]) => know.deeds.some(d => kinds.includes(d.kind)), goal = nextGoal(sim), tip = (topic: Topic, weight: number, b: Blanks = {}) => add(topic, topic, weight - 10, b)
    if (!did('courier')) tip('tipCourier', 74)
    if (!me.child) {
      if (!did('won')) tip('tipDuel', 89)
      if (!did('lost')) tip('tipLose', 80)
      tip('tipDeck', 86)
      tip('tipShop', 84)
      if (me.spot === 'street') tip('tipInn', 82, { inn: innOf(home) })
      tip('tipBoard', 82)
      if (goal) tip('tipGate', 80, { guardian: goal.guardian.name, place: mid(goal.site.name), way: way(goal.site) })
      tip('tipHall', 74)
      tip('tipSmith', 70)
    }
  }

  // What the player has done.
  const recent = [...know.deeds].reverse(), counts = new Map<string, number>()
  /** How much of a stir it still makes: less every day. What it isn't known when it was is old. */
  const stir = (d: Deed, first: number, loses = 11) => (d.day === null ? first * 0.5 : first - (day - d.day) * loses)
  for (const d of recent) {
    const n = (counts.get(d.kind) ?? 0) + 1, key = `deed/${d.id}`, add_ = (topic: Topic, weight: number, b: Blanks = d.b) => { if (weight > 18) add(key, topic, weight - n * 3, b.near === home.name ? { ...b, near: undefined } : b, () => tell(d, me)) }
    counts.set(d.kind, n)
    if (d.kind === 'won' || d.kind === 'lost') {
      if (n > (d.kind === 'won' ? 3 : 2)) continue
      const told = d.tellers ?? [], mine = told.findIndex(t => t.town === home.id), turn = mine < 0 ? told.length : mine, from = told[turn - 1], teller = from && soulOf(world, from.soul)
      if (d.kind === 'lost') add_(d.b.card ? 'lostCard' : 'lost', stir(d, 70))
      else if (teller) add_(turn === 1 ? 'wonGrown' : 'wonTall', stir(d, 80, 8), { ...d.b, teller: teller.first, from: teller.town.name })
      else add_(d.b.card && luck(day) < 0.6 ? 'wonCard' : 'won', stir(d, 78))
    } else if (n > 2) continue
    else if (d.kind === 'guardian') {
      const lord = GUARDIANS.find(g => g.name === d.b.guardian)?.home === 'keep'
      add_(lord ? 'lordFell' : 'guardianFell', d.day === null ? 48 : stir(d, 104, 7), { ...d.b, years: words(3 + Math.floor(luck(3) * 17)) })
    } else if (d.kind === 'lodger') add_('lodgerFell', stir(d, 90))
    else if (d.kind === 'set') { if (SET_NAMES.indexOf(d.b.set as never) === sim.released) add_('setOut', stir(d, 92, 7)) }
    else if (d.kind === 'dungeon') add_('dungeonDone', stir(d, 90))
    else if (d.kind === 'castle') add_('castleFell', stir(d, 86))
    else if (d.kind === 'saved') add_(d.town === home.id ? 'savedHere' : 'savedThere', stir(d, d.town === home.id ? 100 : 74))
    else if (d.kind === 'failed') { if (d.town !== home.id) add_('failed', stir(d, 66)) }
    else if (d.kind === 'courier') add_('courier', stir(d, 66))
    else if (d.kind === 'robber') add_('robberBeat', stir(d, 76))
    else if (d.kind === 'robbed') add_('robbed', stir(d, 72))
    else if (d.kind === 'carried') add_('carried', d.town === home.id ? 0 : stir(d, 70))
    else if (d.kind === 'fell') add_('fell', stir(d, 58))
    else if (d.kind === 'sneezed') add_('sneezed', stir(d, 72))
    else if (d.kind === 'sung') add_('sung', stir(d, 72))
    else if (d.kind === 'found') add_('found', stir(d, 62))
    else if (d.kind === 'draftWon' || d.kind === 'draftLost') { if (d.town !== home.id) add_(d.kind, stir(d, 72)) }
    else if (d.kind === 'cupWon' || d.kind === 'cupLost') { if (d.town !== home.id) add_(d.kind, stir(d, 74)) }
    else if (d.kind === 'sold' || d.kind === 'bought') { const s = d.town === undefined ? undefined : townOf(d.town), keeper = s && soulsIn(world, s.id, 'store')[0]?.name.split(',')[0]; if (s && !own(s)) add_(d.kind, stir(d, 58), { ...d.b, keeper }) }
    else if (d.kind === 'bounty') { if (d.b.town !== home.name) add_('bounty', stir(d, 60)) }
  }
  if (know.run.n >= 3) add(`run/${know.run.won}/${know.run.n}`, know.run.won ? 'streak' : 'slump', 64 + Math.min(12, know.run.n), { n: words(know.run.n) })

  // What goes on.
  const { threat, towns: friends } = linksOf(sim), list = world.territories ?? []
  if (threat && !sim.beaten.has(threat.key)) {
    const town = townOf(threat.town), left = threat.due - day
    if (town && left > 0) {
      const b = { foe: theFoe(threat.name), days: left === 1 ? 'one day' : `${words(left)} days`, town: town.name, way: own(town) ? undefined : way(town) }
      add(`threat/${threat.key}`, own(town) ? 'threatHere' : 'threatThere', own(town) ? 98 : far(town) < HEARD_OF * 1.5 ? 74 : 56, b)
    }
  }
  if (friends.has(home.id)) add('linked', 'linked', 46, { town: home.name })
  if (list.length) {
    const { board } = realm(sim), side = (of: number) => SIDES[of], patch = (id: number) => list[id - 1], castle = (id: number) => { const s = world.sites.find(o => o.id === patch(id).seat); return s && mid(s.name) }
    const place = (id: number) => mid(patch(id).name), mine = home.territory ? patch(home.territory) : undefined, about = (id: number) => (far(patch(id)) < HEARD_OF ? 1 : 0.7)
    for (const t of list) {
      const since = board.since[t.id] ?? 0, ago = day - since
      if (t.heart || since <= 0 || ago > 5) continue
      if (t === mine) add(`held/${t.id}/${since}`, 'oursNow', 84 - ago * 6, { by: side(t.owner), place: place(t.id), castle: castle(t.id) })
      else add(`held/${t.id}/${since}`, 'taken', (66 - ago * 7) * about(t.id), { by: side(t.owner), place: place(t.id), castle: castle(t.id) })
    }
    const c = board.campaign
    if (c && c.left > 0) add(`muster/${c.at}/${c.due}`, 'muster', 68 * about(c.at), { by: side(c.by), place: place(c.at), n: words(c.left) })
    for (const id of Object.keys(board.quiet).map(Number)) add(`quiet/${id}/${board.quiet[id]}`, 'quiet', 64 * about(id), { place: place(id) })
    for (const id of Object.keys(board.guests).map(Number)) add(`guests/${id}/${board.guests[id].until}`, 'guests', 70 * about(id), { place: place(id), by: side(board.guests[id].of) })
    for (const id of Object.keys(board.shaken).map(Number)) if (board.shaken[id]) add(`shaken/${id}/${day}`, 'shaken', 76, { place: place(id), castle: castle(id) })
  }
  const late = marketOf(sim).next
  if (late && late.night === day && sim.hour >= 6 && sim.hour < LAMPS && far(late) < HEARD_OF) add(`market/${late.night}`, 'marketSoon', 78, { way: way(late), town: late.town })
  if (know.market && know.market.night === day - 1) add(`was/${know.market.night}`, 'marketWas', 54, { town: know.market.town })
  if (sim.hour >= 18.3 && !isNight(sim.hour) && me.spot !== 'inn') add(`bed/${day}`, 'bedtime', 44, { inn: innOf(home) })

  // Those who are about, near by: one of each sort to a person, not the same one to all of them.
  const beasts = sim.banished ? [] : sim.mobs.filter(a => a.traits?.behavior === 'roam' && a.traits.deck && !a.post && far({ x: a.hx, y: a.hy }) < SEEN_NEAR && (!world.cell || cellOf({ x: a.hx, y: a.hy }) === cellOf(there(home))))
  const beast = (topic: Topic, weight: number, of: Actor[], salt: number, more: Blanks = {}) => { const a = of[Math.floor(luck(day * 7 + salt) * of.length)]; if (a) add(`beast/${a.traits!.deck}`, topic, weight, { creature: aFoe(a.traits!.deck!), way: way({ x: a.hx, y: a.hy }), ...more }) }
  const latest = SET_NAMES[sim.released], setDay = know.deeds.findLast(d => d.kind === 'set')?.day ?? null
  // The latest set is the talk of the town while it is new: some are all for it, and others can't see what there is to like. Who is which stays so for as long as it is the latest.
  const age = setDay === null ? (sim.released ? 99 : day) : day - setDay, fan = luck(sim.released + 40) < 0.55
  if (setDay !== null || !sim.released) all.push({ key: `set/${sim.released}/${fan ? 'for' : 'against'}`, lines: VERDICTS[latest][fan ? 'for' : 'against'], weight: Math.max(30, (setDay === null ? 66 : 95) - age * 5), b: {} })
  const { season } = sim
  if (season.next && season.near >= 0.6) add(`soon/${sim.released + 1}`, 'setSoon', 56 + season.near * 30, { set: season.next })
  if (setDay !== null && sim.released && age >= 2) add(`fades/${sim.released - 1}`, 'setFades', 70 - age * 4, { set: SET_NAMES[sim.released - 1], newer: latest })
  const whole = season.fours.findLastIndex(n => n >= 0.85)
  if (whole >= 0) add(`done/${whole}`, 'setDone', 50, { set: SET_NAMES[whole] })
  if (setDay !== null) beast('setRoams', 80 - (day - setDay) * 6, beasts.filter(a => a.traits!.set === latest).sort((a, b) => far(a) - far(b)).slice(0, 5), 1, { set: latest })
  beast('learned', 60, beasts.filter(a => a.look.endsWith(ROSETTE)).slice(0, 5), 2)
  beast('prowls', 52, [...beasts].sort((a, b) => b.traits!.strength - a.traits!.strength || far(a) - far(b)).slice(0, 6), 3)
  const glitter = sim.system<Shiny>('shiny').who
  if (glitter && sim.mobs.includes(glitter) && glitter.traits?.deck) add('shiny', 'shinyOut', 76, { creature: aFoe(glitter.traits.deck) })

  // Gates, keeps, and what lies under the ground.
  const gates = [...holders(world)]
  for (const [s, g] of gates.filter(([s]) => s.pass!.closed && s.pass!.joins.some(j => open.has(j))).sort(([a], [b]) => near(a, b)).slice(0, 2)) if (!sim.beaten.has(postOf(g))) add(`gate/${s.id}`, 'gateShut', far(s) < HEARD_OF ? 56 : 42, { place: mid(s.name), guardian: g.name, way: way(s) })
  for (const s of sites('keep').filter(canGo).sort(near).slice(0, 1)) { const g = lordOf(s.region); if (!sim.beaten.has(postOf(g))) add(`keep/${s.id}`, 'lordSits', 50, { place: mid(s.name), guardian: g.name, way: way(s) }) }
  for (const s of sites('keep').filter(canGo).sort(near).slice(0, 1)) { const o = lodgerOf(s.region); if (!sim.beaten.has(postOf(o))) add(`lodger/${s.id}`, 'lodgerThere', 47, { place: mid(s.name), guardian: lordOf(s.region).name, name: o.name, way: way(s) }) }
  for (const s of sites('dungeon').filter(s => canGo(s) && far(s) < HEARD_OF && !sim.beaten.has(`dungeon/${s.id}/boss`)).sort(near).slice(0, 3)) {
    const into = wayInto(sim, s), b = { place: mid(s.name), way: way(s) }
    if (into) add(`dungeon/${s.id}`, luck(s.id) < 0.65 ? KINDS[into.land]! : 'dungeonThere', far(s) < SEEN_NEAR ? 56 : 46, b)
    else if (!know.deeds.some(d => d.kind === 'sneezed')) add(`dungeon/${s.id}`, 'den', 58, b)
  }
  for (const s of sites('hive').filter(canGo)) if (!sim.beaten.has('dungeon/hive/boss')) add('hive', sim.released >= OPENS ? 'hiveOpen' : 'hiveShut', far(s) < HEARD_OF ? 58 : 44, { place: mid(s.name), way: way(s) })

  // Odd things that stand about.
  const sung = stonesOf(sim).told.stones
  for (const s of sites('shrine').filter(s => canGo(s) && far(s) < HEARD_OF).sort(near).slice(0, 2)) add(`ring/${s.id}`, sung.includes(s.id) ? 'ringSung' : sim.beaten.has(`shrine/${s.id}`) ? 'ringAwake' : 'ringGuarded', 52, { place: mid(s.name), way: way(s) })
  const been = sightsOn(sim).seen
  for (const s of sites('landmark').filter(s => canGo(s) && far(s) < HEARD_OF).sort(near).slice(0, 3)) {
    const n = SIGHTS.findIndex(o => o.name === s.name), of = SIGHT_LINES[n], saw = been[n] ? 'seen' : seen(s) ? 'passed' : 'tip'
    if (of) all.push({ key: `sight/${n}`, lines: of[saw], weight: far(s) < SEEN_NEAR ? 60 : 50, b: { way: way(s) } })
  }
  for (const s of world.sites.filter(s => s.piece === 'scarecrow' && canGo(s) && far(s) < HEARD_OF).sort(near).slice(0, 2)) add(`scarecrow/${s.id}`, 'scarecrow', 52, { name: s.name, way: way(s) })
  const met = catsOf(sim) as unknown as { told?: { cats: { key: string }[] } }, petted = new Set((met.told ?? NOTHING).cats.map(c => c.key))
  sites('cat').forEach((s, n) => { if (canGo(s) && far(s) < SEEN_NEAR * 1.4) { const c = roadCat(n, s); add(`cat/${s.id}`, petted.has(c.key) ? 'roadCatMet' : 'roadCat', 48, { cat: puss(c.name), way: way(s) }) } })
  const cat = townCats(home)[0]
  if (me.spot === 'street') add(`cat/${cat.key}`, 'townCat', 40, { cat: puss(cat.name) })
  for (const s of world.sites.filter(s => s.piece === 'jetty' && canGo(s) && far(s) < SEEN_NEAR).sort(near).slice(0, 1)) add(`jetty/${s.id}`, 'jetty', me.trade === 'Fisher' ? 62 : 40, { way: way(s) })
  if (hasGallery(world, home)) add('gallery', 'gallery', 48)
  else for (const s of sites('town').filter(s => canGo(s) && hasGallery(world, s) && far(s) < HEARD_OF).slice(0, 1)) add('gallery', 'galleryThere', 42, { town: s.name, way: way(s) })
  if (me.spot === 'street' || me.spot === 'inn') {
    add('well', 'well', 36)
    add('outfitter', 'outfitter', 38)
    if (!sim.emptied.has(`chest/${home.id}`)) add('chest', 'chest', 42)
  }
  for (const h of sim.system<Bounties>('bounties').held) {
    const at = h.bounty.kind === 'fetch' && !h.ready && sim.system<Bounties>('bounties').spotOf(h.id)
    if (at && !at.inside && far(at) < HEARD_OF) add(`lying/${h.id}`, 'lying', 72, { thing: mid(h.bounty.name).replace(/^(An?) /, (a: string) => a.toLowerCase()), way: way(at) })
  }

  // People, here and elsewhere.
  const others = sites('town').filter(s => s.id !== home.id && canGo(s)).sort(near), some = <T>(of: readonly T[], salt: number): T | undefined => of[Math.floor(luck(salt) * of.length)]
  const nearTowns = others.slice(0, 5)
  if (!me.child) for (const s of nearTowns.slice(0, 4)) for (const o of soulsIn(world, s.id, 'street')) if (o.trade === me.trade) add(`soul/${o.id}`, 'colleague', 44, { name: o.first, trade: tradeOf(o), them: them(o), town: s.name, way: way(s) })
  /** The keepers of other towns, one of each sort: those in the same line of work know each other best. */
  for (const [spot, topic, salt] of [['store', 'keeperThere', 21], ['inn', 'hostThere', 22], ['smithy', 'smithThere', 23], ['study', 'elderThere', 24], ['hall', 'marshalThere', 25]] as const) {
    const s = some(nearTowns, salt), o = s && soulsIn(world, s.id, spot)[0]
    if (s && o) add(`soul/${o.id}`, topic, me.spot === spot ? 48 : 40, { keeper: o.name.split(',')[0], town: s.name, way: way(s), shop: shopOf(sim, s), inn: innOf(s) })
  }
  const collects = others.slice(0, 8).flatMap(s => { const c = collectorIn(sim, s); return c ? [{ c, s }] : [] })[0]
  if (collects) add(`collector/${collects.c.key}`, 'collector', 46, { name: collects.c.name, what: collects.c.collects, town: collects.s.name })
  // Who wants to trade in this town today, for whoever isn't there themselves.
  if (!TRADING.includes(me.spot)) for (const spot of TRADING) {
    const trades = tradersIn(world, home.id, spot, day).filter(o => tradersOf(sim).done.get(o.id) !== day)[0]
    if (trades) add(`trades/${trades.id}/${day}`, spot === 'store' ? 'tradesShop' : 'tradesHall', 54, { name: trades.first, shop: shopOf(sim, home) })
  }
  const strayTown = some(nearTowns, 31)
  if (strayTown) add(`cat/${townCats(strayTown)[0].key}`, 'otherCat', 34, { cat: puss(townCats(strayTown)[0].name), town: strayTown.name })
  const rest = soulsIn(world, home.id, me.spot).filter(o => o.id !== me.id && !(me.spot === 'store' && o.nth === 0)), next = some(rest, 41)
  if (next) add(`soul/${next.id}`, me.spot === 'street' ? 'neighbor' : 'mate', 34, { name: next.first, trade: tradeOf(next) })
  for (const t of tiesOf(world, me.id)) ties(t)

  // The player themselves.
  const { shop } = ownShopOf(sim)
  if (shop) add('ownshop', shop.town === home.id ? 'ownShopHere' : 'ownShopThere', 52, { shop: mid(shop.name), town: shop.townName })
  const w = wishingOf(sim)
  if (w.card && w.town && w.town.id !== home.id) add(`wish/${w.card}`, 'wish', 58, { card: w.card, town: w.town.name })
  const pet = companyOn(sim)
  if (pet.look && pet.called) add(`pet/${pet.look}`, 'pet', luck(day + 51) < 0.4 ? 74 : 40, { foe: oneOf(nameOf(pet.look)), pet: pet.called })
  if (know.mat) add(`mat/${know.mat}`, 'mat', 44, { mat: know.mat })
  const count = travelsOf(sim).count.towns.length
  if (count >= 5) add(`towns/${Math.floor(count / 5)}`, 'seenTowns', 42, { n: words(count) })
  const worn = gearOn(sim).worn, piece = worn.length ? gearOf(worn[Math.floor(luck(day + 53) * worn.length)]) : undefined
  if (piece) add(`gear/${piece.key}`, piece.tier > 2 ? 'gearFine' : 'gearWorn', luck(day + 52) < 0.25 ? 72 : 38, { gear: piece.name })

  // What is always so where they are.
  if (me.nth === 0 && me.spot !== 'street' && me.spot !== 'store') add(`own/${me.spot}`, me.spot, 45)
  if (me.spot === 'store' && me.nth === 0) {
    // Whoever keeps a store has kin who keep others.
    const kept = sites('town').filter(s => s.id !== home.id && s.region === home.region && canGo(s)).sort(near), { way: mine } = storeOf(world, home), same = kept.find(s => storeOf(world, s).way === mine), cross = kept.find(s => storeOf(world, s).way !== mine)
    const name = (s: Site | undefined) => s && soulsIn(world, s.id, 'store')[0]?.first, hand = soulsIn(world, home.id, 'store')[1]
    const b = { same: name(same), sameTown: same?.name, cross: name(cross), crossTown: cross?.name, hand: hand?.trade === 'Auctioneer' ? hand.first : undefined }
    ;(KEEPERS[home.region]?.[mine].lines ?? []).forEach((l, i) => all.push({ key: `own/store/${i}`, lines: [l], weight: 40, b }))
  }
  if (me.spot === 'hall' && me.nth === 0) { const goal = nextGoal(sim); if (goal) add(`goal/${goal.guardian.key}`, 'nextGoal', 101, { guardian: goal.guardian.name, place: mid(goal.site.name), way: way(goal.site) }) }
  for (const source of SOURCES) for (const t of source(sim, me)) if (!t.at || !world.cell || open.has(cellOf(t.at))) all.push({ key: t.key, lines: t.says, weight: t.weight ?? 50, b: { way: t.at && way(t.at) } })
  return all

  /** What there is between two of them, of whom this is one. */
  function ties(t: Tie) {
    const o = other(t, me), mine = me === t.a ? 'a' : 'b', gate = world.cell && !canGo(o.town) ? gates.filter(([s]) => s.pass!.closed && s.pass!.joins.includes(cellOf(there(o.town))) && s.pass!.joins.some(j => open.has(j))).sort(([a], [b]) => near(a, b))[0] : undefined
    const kind = ['grand', 'debt', 'apprentice', 'letter'].includes(t.kind) ? `${t.kind}${mine.toUpperCase()}` : t.kind, word = know.word.get(t.id)
    const b: Blanks = {
      name: o.first, town: o.town.name, trade: tradeOf(o), them: them(o), about: t.about, years: words(t.years), rel: relation(t, me), way: way(o.town),
      kin: by(o, 'sister', 'brother', 'cousin'), gran: by(o, 'gran', 'grandad', 'grandparent'), craft: CRAFTS[t.a.trade], atrade: `a ${tradeOf(t.b)}`,
    }
    const say = (when: 'Ask' | 'Carried' | 'Back', weight: number, then: Word) => add(`tie/${t.id}/${when}`, `${kind}${when}` as Topic, weight, b, () => know.word.set(t.id, then))
    if (gate) { add(`tie/${t.id}/far`, 'far', 57, { ...b, gate: mid(gate[0].name), guardian: gate[1].name }); return }
    if (!canGo(o.town)) return
    // Straight through a gate that the player has had opened.
    const through = gates.find(([s, g]) => !s.pass!.closed && sim.beaten.has(postOf(g)) && s.pass!.joins.includes(cellOf(there(o.town))) && s.pass!.joins.includes(cellOf(there(home))))
    if (through && cellOf(there(o.town)) !== cellOf(there(home))) add(`tie/${t.id}/open`, 'reunited', 82, { ...b, gate: mid(through[0].name), guardian: through[1].name })
    if (!word) {
      if (know.spoke(o.id)) add(`tie/${t.id}/met`, 'metKin', 72, b)
      say('Ask', me.nth === 0 || me.spot === 'street' ? 66 : 58, { from: mine, at: 'sent' })
    } else if (word.from !== mine && word.at === 'sent') say('Carried', 110, { ...word, at: 'brought' })
    else if (word.from === mine && word.at === 'brought') say('Back', 108, { ...word, at: 'done' })
  }
}

/** One of them has told of a deed. */
function tell(d: Deed, me: Soul) {
  const told = (d.tellers ??= [])
  if (!told.some(t => t.town === me.town.id)) told.push({ town: me.town.id, soul: me.id })
}

/** The nearest place with a name to somewhere in the overworld, in the middle of a sentence, if there is one near by. */
export function placeBy(sim: Sim, p: At): string | undefined {
  const s = sim.world.sites.filter(s => ['town', 'keep', 'castle', 'dungeon', 'shrine', 'landmark', 'pass', 'hive'].includes(s.kind)).map(s => ({ s, d: Math.hypot(s.x - p.x, s.y - p.y) })).sort((a, b) => a.d - b.d)[0]
  return s && s.d < 34 ? mid(s.s.name) : undefined
}
/** Who sat at the end of a dungeon or a castle, by what they are remembered by (Actor.post), and what the place is called. */
export function endOf(sim: Sim, post: string): { kind: 'dungeon' | 'castle'; place: string; boss: string } | null {
  const [kind, id, land] = post.split('/')
  if (!post.endsWith('/boss') || (kind !== 'dungeon' && kind !== 'castle')) return null
  const s = sim.world.sites.find(o => (id === 'hive' ? o.kind === 'hive' : o.kind === kind && o.id === Number(id))), into = s && wayInto(sim, s)
  if (!s || !into) return null
  return { kind, place: mid(s.name), boss: kind === 'castle' ? CHAMPIONS[Number(land)].name : kindOf(into.kind).boss.name }
}
