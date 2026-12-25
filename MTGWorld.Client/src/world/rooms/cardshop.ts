import { type Area, type Site, SOLID } from '../area.ts'
import { townsfolk } from '../people.ts'
import { rng, type Rng } from '../rng.ts'
import { type Grade, shopName } from '../shop.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { packRack } from '../systems/drafting.ts'
import type { Stall } from '../shops/uses.ts'
import { when } from '../shops/uses.ts'
import { type Furniture, furnished } from './plan.ts'

// The card shop behind a town's first door.

const FURNITURE: Furniture[] = [
  { piece: 'boxes', at: [5.5, 1.3], on: [3, 1, 7, 1] },
  { piece: 'counter', at: [5.5, 3.5], on: [3, 2, 7, 3], use: { name: 'Counter', from: [5.5, 4.4], reach: 1.9, tall: 2.35, lines: [], act: trade, prompt: (_, s) => `Trade with ${s.name}` } },
  { piece: 'landbox', at: [1.6, 2.2], on: [1, 1, 1, 2], use: { name: 'Land Box', from: [2.5, 2.6], reach: 1.5, tall: 1.2, lines: [
    '\u201cBASIC LANDS. Take what you need.\u201d Somebody has added: \u201cNot you, Fennel.\u201d', 'Every one of them is a little bit bent. They\u2019re free, though.'] } },
  { piece: 'cabinet', at: [9.35, 2.2], on: [9, 1, 9, 3], use: { name: 'Glass Cabinet', verb: 'Look into', from: [8.4, 2.9], reach: 1.6, tall: 2.3, lines: [], act: cabinet } },
  { piece: 'bookstand', at: [1.55, 7.45], on: [1, 7, 1, 7], use: { name: 'Your Book', verb: 'Open', from: [2.6, 7.5], reach: 1.4, tall: 1.5, lines: [], act: sim => { sim.wants.push({ kind: 'open', screen: 'book' }) } } },
  { piece: 'duel1', at: [3, 5.5], on: [1, 5, 4, 5] },
  { piece: 'duel2', at: [8, 6.5], on: [6, 6, 9, 6] },
  { piece: 'packrack', at: [1.55, 3.75], on: [1, 3, 1, 3], use: { name: 'Pack Rack', from: [2.5, 3.9], reach: 1.35, tall: 2.1, lines: [], act: packRack, prompt: 'Look through the packs' } },
]

/** Where people are in the shop, and which way they face: behind the counter, at the tables, and looking about. */
const PLACES = {
  keeper: { x: 5.5, y: 2.35, facing: Math.PI / 2 },
  seats: [
    { x: 1.62, y: 5.5, facing: 0 }, { x: 4.38, y: 5.5, facing: Math.PI },
    { x: 6.62, y: 6.5, facing: 0 }, { x: 9.38, y: 6.5, facing: Math.PI },
  ],
  about: { x: 7.9, y: 4.6 },
}

/** What those at the tables have to say, whoever they are. */
const TABLE_TALK = [
  'Shh. I\u2019m thinking. I\u2019ve been thinking for ten minutes.', 'We\u2019ve forgotten whose turn it is. We\u2019ve both been waiting politely for a while.', 'I\u2019d have won that one. I only needed one more land.',
  'Don\u2019t tell anyone, but my whole hand is lands.', 'Best of three? Best of five. Best of seven?', 'You can watch. Just don\u2019t gasp when I draw.',
  'I\u2019ve won once today. Well, the other player had to go home.', 'Never attack into two open islands. I keep telling myself that.', 'Is that your deck? It has a nice weight to it.',
  'I traded my good hat for this card. It isn\u2019t a good card.', 'The shuffling is the best part. Listen to it.', 'I won by attacking with everything. One block and I\u2019d have lost.',
  'My grandmother built this deck for me. It\u2019s all goblins. She\u2019s a fierce woman.', 'There are better shops far from here. They keep their best case locked until you own good cards yourself.', 'Seventeen lands in a deck of forty. Everybody thinks they can do with fewer. They can\u2019t.', 'When you lose a duel, you lose the card you staked. So keep a few good ones spare.',
]
const KEEPER_SAYS = [
  ['Come in, come in. I buy cards, and I sell them. Mind the step.', 'There\u2019s new stock every couple of days. The jokes stay the same.', 'If it\u2019s in the case, it\u2019s for sale. If it\u2019s asleep on the case, that\u2019s the cat.'],
  ['You\u2019ve come a way. Let\u2019s make it worth your while.', 'The rare ones cost more, but the common ones win duels too.', 'Hold them by the edges, there\u2019s a dear.'],
  ['So you found the place. Most people don\u2019t.', 'There isn\u2019t another case like this one. I\u2019ve been to all the other shops to check.', 'We don\u2019t haggle here. The price is the price. You may sigh at it.'],
]
const keeperSays = (r: Rng, grade: Grade): string => KEEPER_SAYS[grade][Math.floor(r() * 3)]
/** Two things for someone at a table to say; no two of them say the same. */
function tableTalk(r: Rng, seats: number): string[][] {
  const left = [...TABLE_TALK]
  return Array.from({ length: seats }, () => [0, 1].map(() => left.splice(Math.floor(r() * left.length), 1)[0]))
}

/** One card, on a velvet cushion, under a lamp, which the keeper may part with after all. */
function cabinet(sim: Sim) {
  const { id, region } = sim.town!, keeper = sim.area.sites.find(s => s.piece === 'counter')!.name
  sim.wants.push({ kind: 'open', screen: 'stall', with: { way: 'cabinet', shop: id, grade: sim.shops.get(id) ?? 0, land: region, name: sim.area.name, keeper, look: '', says: '', folk: [], ...when(sim) } satisfies Stall })
}

/** Across the counter, cards change hands, which is for the screens to see to. */
function trade(sim: Sim, counter: Site) {
  const { id } = sim.town!, grade = sim.shops.get(id) ?? 0
  sim.wants.push({ kind: 'trade', shop: id, grade, name: sim.area.name, keeper: counter.name, says: keeperSays(sim.random, grade) })
}

/** Who is in a shop: whoever keeps it, two at each table, and someone looking about. The same people each time. */
function patrons(sim: Sim, room: Area): Actor[] {
  // They come from all over, so that none is out in the street as well.
  const { id, region } = sim.town!, r = rng(7000 + id * 13), people = townsfolk(r, (region + 1 + (id % 8)) % 9, sim.town!.name, 'the next town', 14).filter(o => o.size > 0.85).slice(0, 6)
  const counter = room.sites.find(s => s.piece === 'counter')!, talk = tableTalk(r, PLACES.seats.length)
  return people.map((one, i) => {
    const keeper = i === 0, seat = i === 5 ? null : keeper ? PLACES.keeper : PLACES.seats[i - 1], at = seat ?? PLACES.about
    const who = Object.assign(actor(sim, 'villager', region, one.name, null, at.x, at.y), { variant: one.variant, lines: one.lines.filter((_, n) => n !== 1), size: one.size })
    if (seat) who.facing = who.stays = seat.facing
    if (!keeper && seat) who.lines = [...talk[i - 1], ...one.lines.slice(0, 1)]
    if (keeper) {
      // Whatever else they do, they sell cards; and they are dealt with over the counter.
      who.name = counter.name = `${one.name.split(' ')[0]} the Shopkeeper`
      who.lines = []
      who.serves = counter
    }
    return who
  })
}

export const cardShop = furnished({
  name: 'card shop', furniture: FURNITURE, people: patrons,
  title: sim => shopName(sim.world, sim.town!, sim.shops),
  // Nobody walks behind the counter by going round it.
  finish: (_, shop) => { for (const x of [2, 8]) shop.blocked[shop.w + x] = SOLID },
  lamps: [{ x: 4, y: 3.6, up: 1.7 }, { x: 7, y: 3.6, up: 1.7 }],
})
