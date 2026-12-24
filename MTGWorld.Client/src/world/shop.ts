import { type Area, type Site, SOLID } from './area.ts'
import type { Rng } from './rng.ts'
import { enclose, type Furniture } from './room.ts'

// Card shops: which town has how good a one, and what stands and who hangs about in it. What it has to sell is the
// server's business (MTGWorld.Server/Market.cs), which knows the shop by its town and its grade.

/** 0 is the shop on the corner that any town has, 1 a better one further off, and 2 one of the few worth a journey. */
export type Grade = 0 | 1 | 2

const CORNER = ['Tapped Out', 'Upkeep & Sons', 'The Mulligan', 'Second Main', 'Untap & Upkeep', 'The Sideboard', 'Summoning Sick', 'First Pick', 'The Long Game', 'Mana & Muffins', 'The Lucky Draw', 'The Kicker', 'Nine Pockets', 'The Fizzle', 'Pass the Turn', 'The Bent Corner']
const BETTER = ['Top Deck', 'The Stack', 'Card Advantage', 'The Full Grip', 'Good Trade', 'The Long Box', 'Priority', 'The Sleeved Hand', 'In Response', 'The Seventh Card', 'Double Sleeved', 'The Curve']
const FINEST = ['The Reserve', 'Mint Condition', 'The Velvet Binder', 'One of One', 'The Gilded Sleeve', 'The Locked Case']

/**
 * The grade of every town's shop, by the town, for a player who starts at one. The best are the hardest to reach: in
 * each home region but the player's own, the town furthest from where they begin. Past a third of the way across the
 * map, and anywhere in the land with no color, shops are better than at home.
 */
export function shopGrades(world: Area, home: { x: number; y: number; region: number }): Map<number, Grade> {
  const towns = world.sites.filter(s => s.kind === 'town'), far = (s: Site) => Math.hypot(s.x - home.x, s.y - home.y)
  const grades = new Map<number, Grade>(towns.map(s => [s.id, s.region === 8 || far(s) > world.w * 0.36 ? 1 : 0]))
  for (const region of [0, 1, 2, 3, 4, 8]) {
    if (region === home.region) continue
    const last = towns.filter(s => s.region === region).sort((a, b) => far(b) - far(a))[0]
    if (last) grades.set(last.id, 2)
  }
  return grades
}

/** What a shop is called: the best have a name each, and of the others neighbors seldom share one. */
export function shopName(world: Area, town: Site, grades: Map<number, Grade>): string {
  const grade = grades.get(town.id) ?? 0, names = [CORNER, BETTER, FINEST][grade]
  const nth = world.sites.filter(s => s.kind === 'town' && grades.get(s.id) === grade).findIndex(s => s.id === town.id)
  return names[Math.max(0, nth) % names.length]
}

const FURNITURE: Furniture[] = [
  { piece: 'boxes', at: [5.5, 1.3], on: [3, 1, 7, 1] },
  { piece: 'counter', at: [5.5, 3.5], on: [3, 2, 7, 3], use: { name: 'Counter', from: [5.5, 4.4], reach: 1.9, tall: 2.35, lines: [] } },
  { piece: 'landbox', at: [1.6, 2.2], on: [1, 1, 1, 2], use: { name: 'Land Box', from: [2.5, 2.6], reach: 1.5, tall: 1.2, lines: [
    '\u201cBASIC LANDS. Take what you need.\u201d Somebody has added: \u201cNot you, Fennel.\u201d', 'Every one of them is a little bit bent. They\u2019re free, though.'] } },
  { piece: 'cabinet', at: [9.35, 2.2], on: [9, 1, 9, 3], use: { name: 'Glass Cabinet', from: [8.4, 2.9], reach: 1.6, tall: 2.3, lines: [
    'One card, on a velvet cushion, under a lamp. \u201cNot for sale. Don\u2019t ask.\u201d', 'Your breath fogs the glass. Somebody coughs.', 'You ask. It\u2019s not for sale.'] } },
  { piece: 'duel1', at: [3, 5.5], on: [1, 5, 4, 5] },
  { piece: 'duel2', at: [8, 6.5], on: [6, 6, 9, 6] },
  { piece: 'fern', at: [1.5, 7.5], on: [1, 7, 1, 7] },
]

/** Where people are in the shop, and which way they face: behind the counter, at the tables, and looking about. */
export const PLACES = {
  keeper: { x: 5.5, y: 2.35, facing: Math.PI / 2 },
  seats: [
    { x: 1.62, y: 5.5, facing: 0 }, { x: 4.38, y: 5.5, facing: Math.PI },
    { x: 6.62, y: 6.5, facing: 0 }, { x: 9.38, y: 6.5, facing: Math.PI },
  ],
  about: { x: 7.9, y: 4.6 },
}

/** What those at the tables have to say, whoever they are. */
const TABLE_TALK = [
  'Shh. I\u2019m thinking. I\u2019ve been thinking for ten minutes.', 'It\u2019s my turn. No, it\u2019s your turn. Whose turn is it?', 'I had it. One more land and I had it.',
  'Don\u2019t tell them, but I\u2019m holding four lands.', 'Best of three? Best of five. Best of seven?', 'You can watch. Just don\u2019t gasp when I draw.',
  'I\u2019ve won twice today. Well, once. Well, they had to go home.', 'Never attack into two open islands. I keep telling myself that.', 'Is that your deck? It has a nice weight to it.',
  'I traded my good hat for this card. It isn\u2019t a good card.', 'The shuffling is the best part. Listen to it.', 'If they had blocked, we\u2019d still be playing.',
  'My grandmother built this deck. It\u2019s all goblins. She\u2019s a complicated woman.', 'They say there\u2019s a shop far off that keeps its best case locked.', 'Everybody needs more lands than they think.', 'You only lose if you write it down.',
]
const KEEPER_SAYS = [
  ['Come in, come in. Mind the step, and the opinions.', 'New stock every couple of days. Old jokes every day.', 'If it\u2019s in the case, it\u2019s for sale. If it\u2019s asleep on the case, that\u2019s the cat.'],
  ['You\u2019ve come a way. Let\u2019s make it worth your while.', 'I keep the better ones on the left. Now you know.', 'Hold them by the edges, there\u2019s a dear.'],
  ['So you found the place. Most people don\u2019t.', 'There isn\u2019t another case like this one. I\u2019ve looked.', 'We don\u2019t haggle here. We sigh, and then we pay.'],
]
export const keeperSays = (r: Rng, grade: Grade): string => KEEPER_SAYS[grade][Math.floor(r() * 3)]
/** Two things for someone at a table to say; no two of them say the same. */
export function tableTalk(r: Rng, seats: number): string[][] {
  const left = [...TABLE_TALK]
  return Array.from({ length: seats }, () => [0, 1].map(() => left.splice(Math.floor(r() * left.length), 1)[0]))
}

/** The shop behind a town's first door. */
export function makeShop(door: Site, name: string): Area {
  const shop = enclose(door, name, FURNITURE)
  // Nobody walks behind the counter by going round it.
  for (const x of [2, 8]) shop.blocked[1 * shop.w + x] = SOLID
  return shop
}
