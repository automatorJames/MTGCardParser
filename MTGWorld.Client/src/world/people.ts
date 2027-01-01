import { type Age, coded, deal, ELDER, type Sex, type Stage, YOUNGSTER } from './crowd.ts'
import { pick, type Rng, rng } from './rng.ts'

// Who lives in the towns, as data: what they do, and how that dresses them. What they have to say is in talk/.

export type Hat = 'cap' | 'brim' | 'scarf' | 'feather' | 'hood' | 'helm'

export interface Trade {
  name: string
  /** What one of the trade may wear on the head; null is nothing. */
  hats: (Hat | null)[]
  apron?: string
  robe?: boolean
  cape?: boolean
  pack?: boolean
  hold?: 'cane' | 'basket' | 'staff'
  /** Broad in the shoulders. */
  wide?: boolean
}

export const TRADES: Trade[] = [
  { name: 'Baker', hats: ['cap', 'scarf', null], apron: '#f3ead0', hold: 'basket' },
  { name: 'Smith', hats: [null, null, 'cap'], apron: '#5a4030', wide: true },
  { name: 'Farmer', hats: ['brim', 'brim', null] },
  { name: 'Fisher', hats: ['brim', 'cap', null], hold: 'basket' },
  { name: 'Innkeeper', hats: [null, 'cap'], apron: '#c9b98a', wide: true },
  { name: 'Weaver', hats: ['scarf', null], robe: true },
  { name: 'Healer', hats: ['hood'], robe: true, hold: 'staff' },
  { name: 'Elder', hats: [null, null, 'hood'], robe: true, hold: 'cane' },
  { name: 'Youngster', hats: [null, null, 'cap'] },
  { name: 'Hunter', hats: ['hood', 'feather'], cape: true },
  { name: 'Card Trader', hats: ['feather', 'brim'], cape: true },
  { name: 'Watch', hats: ['helm'], hold: 'staff' },
  { name: 'Minstrel', hats: ['feather'] },
  { name: 'Traveler', hats: ['brim', 'hood', null], pack: true, cape: true },
]

/** What people are called in each land, in the order of the lands: the men, and the women. */
export const NAMES: readonly Readonly<Record<Sex, readonly string[]>>[] = [
  { m: 'Bram Dorin Garrick Hale Joss Marten Perrin Tobias Alden Berric Conrad Edric Florian Gerald Hugo Jasper Lambert Milo Nevin Percy Roland Simon Tristan Walter', f: 'Alda Celia Elsbeth Isolde Linnet Orla Rosalind Wenna' },
  { m: 'Corin Finnian Kai Marlow Teague Wade Pell Caspian Dover Fisk Gannet Irving Jonah Keel Lorcan Nereus Oran Perry Rafe Skerry Tarn Ulric Vaughn Brine', f: 'Amaris Delphi Isla Lirren Nerys Ondine Sabine' },
  { m: 'Ansgar Drusk Ivo Lorn Osric Yorick Ambrose Bardo Crispin Dorian Egon Falk Gideon Igor Klaus Lazlo Mordecai Otho Piers Silas Thorn Valen Wolfram Zoltan', f: 'Corvina Edda Grisel Hesper Morwen Ravenna Thessaly' },
  { m: 'Brannoc Farrow Hask Jarl Orrin Torvald Axton Bruno Dirk Emeric Flint Gunnar Harald Ingvar Kolt Magnus Njal Olaf Ragnar Rurik Soren Tycho Ulrich Viggo', f: 'Asha Dagna Emberly Kessa Magda Ruska Vesna' },
  { m: 'Cedric Eamon Gwill Linden Nolan Rowan Oakley Alder Ashton Birch Colm Dell Everett Forrest Glenn Heath Jared Keegan Leif Moss Reed Tormod Warren Yarrow', f: 'Aspen Briony Hazel Ivy Maren Sylvie Tamsin' },
  { m: 'Arden Carrow Hob Innes Lachlan Ronan Alasdair Blair Callum Duncan Ewan Finlay Gregor Hector Iain Kenneth Lennox Malcolm Neil Graham Ranald Struan Tavish Bryn', f: 'Dilys Effie Merrin Nessa Peigi Skye Tansy' },
  { m: 'Abel Calder Esker Lorne Nadir Quill Sandor Zeph Amos Basil Cyrus Darius Elias Felix Gale Hiram Isaac Jericho Karim Lucan Matteo Omar Rafael Tariq', f: 'Blanche Dune Flora Halite Juniper Mica Opal' },
  { m: 'Axel Bolton Clement Ferris Gimble Knurl Lathe Otto Piston Rivet Archie Barrett Chester Desmond Ernest Franklin Gilbert Harvey Jerome Mortimer Nigel Reginald Stanley Hinge', f: 'Dottie Etta Hettie Ida Mabel Nora Winnie' },
  { m: 'Cobb Emmet Flange Hollis Kelvin Lumen Pascal Sterling Nickel Gauge Ampere Bolt Cooper Dexter Edison Faraday Hertz Ivan Joule Linus Newton Ohm Ramsay Theo', f: 'Ada Beryl Dara Iris Livia Tess Vera' },
].map(o => ({ m: o.m.split(' '), f: o.f.split(' ') }))

export interface Person {
  name: string
  /** Settles how they look: a number of their own, the trade in the thousands, and above that who they are (crowd.ts). */
  variant: number
  size: number
}

export const tradeOf = (variant: number): Trade => TRADES[Math.floor(variant / 1000) % 100] ?? TRADES[0]
/** The same one in another trade. */
export const inTrade = (variant: number, trade: number): number => variant - (variant % 1e5) + trade * 1000 + (variant % 1000)
export const SMITH = 1, INNKEEPER = 4
/** How tall each age is, and by how much they differ. */
const TALL: Record<Age, readonly [number, number]> = { teen: [0.9, 0.08], young: [0.94, 0.14], middle: [0.94, 0.14], old: [0.88, 0.06] }

/** So many people of one land: no two of a name, and trades only repeated once every trade is there. Those under eighteen have none yet, and most of those past fifty are its elders. */
export function townsfolk(r: Rng, region: number, count: number, stage: Stage = 'any'): Person[] {
  const names = { m: [...NAMES[region].m], f: [...NAMES[region].f] }, people: Person[] = []
  let trades: number[] = []
  while (people.length < count && names.m.length) {
    // Every one of them takes as many dice, whoever they turn out to be.
    const [work, call, own, tall, sex, race, age, still] = Array.from({ length: 8 }, () => r()), who = deal(names.f.length ? sex : 0, race, age, stage)
    if (!trades.length) trades = TRADES.map((_, i) => i).filter(i => i !== ELDER && i !== YOUNGSTER)
    const t = who.age === 'teen' ? YOUNGSTER : who.age === 'old' && still < 0.7 ? ELDER : trades.splice(Math.floor(work * trades.length), 1)[0], trade = TRADES[t]
    const list = names[who.sex], name = list.splice(Math.floor(call * list.length), 1)[0], [least, more] = TALL[who.age]
    people.push({
      name: t === YOUNGSTER ? name : `${name} the ${trade.name === 'Watch' ? 'Watchful' : trade.name}`,
      variant: t * 1000 + Math.floor(own * 1000) + coded(who),
      size: (least + tall * more) * (who.sex === 'f' ? 0.96 : 1),
    })
  }
  return people
}

/** Whoever has a post in a town, such as its inn or its gate: dealt by the town and a number of the post's own, with a first name out of its list. */
export function posted(town: number, post: number, names: Readonly<Record<Sex, readonly string[]>>): { first: string; variant: number } {
  const r = rng(town * 131 + post * 7919), who = deal(r(), r(), r(), 'grown')
  return { first: pick(r, names[who.sex]), variant: Math.floor(r() * 1000) + coded(who) }
}

/** What there is to see at the things that stand in a town. */
export const THINGS = {
  well: { name: 'Well', lines: ['Cold, clear water, a long way down.', 'A few coins glint at the bottom. Somebody\u2019s wishes.', 'You call down. Something calls back. Probably an echo.'] },
  board: { name: 'Notice Board', lines: ['\u201cWANTED: one golden courier. Alive, and preferably out of breath.\u201d', '\u201cLOST: goat. Answers to Duke. Bites.\u201d', '\u201cDUELS every evening. No spectators in the front row.\u201d'] },
  stall: { name: 'Market Stall', lines: ['Fruit, buttons, and a jar of something green.'] },
} as const

/** What lies on the two stalls of a town, by its land. */
export const WARES: readonly (readonly [string[], string[]])[] = [
  [['Loaves, in the order of their size.', 'The apples look good. The price does not.', '\u201cHONEY. FROM BEES WE KNOW.\u201d'], ['Ribbons, medals, and medals for tying ribbons.', 'A tray of small shields. For pets, it says.', 'A sign says \u201cBack soon.\u201d It has been dusted.']],
  [['Something with eight arms is holding up its own price tag.', 'Oysters. One of them is a clock.', '\u201cFRESH TODAY.\u201d Today has been crossed out and written in again.'], ['Rope, by the yard, the fathom, and the anecdote.', 'Maps of places that have since moved.', 'A jar of sea. \u201cREFILL: FREE.\u201d']],
  [['Mushrooms. The chatty ones cost more.', 'Seven sorts of black thread, and a needle that points north.', 'A jar of something green looks at you, and then away.'], ['Secondhand hats. Firsthand worms.', 'Candles that burn from the other end.', '\u201cBACK SOON.\u201d The cobwebs have cobwebs on them.']],
  [['Peppers. The seller is wearing gloves, and goggles.', 'Coal, sorted by temper.', '\u201cTHEY\u2019RE NOT BURNT. THEY\u2019RE DONE.\u201d'], ['Fireworks, unlabeled, next to a candle.', 'Horseshoes, bent into other shapes by somebody bored.', 'A goblin offers you a brick. It\u2019s a good brick.']],
  [['Acorns, change given in acorns.', 'Honey, with the bear\u2019s own signature.', 'Turnips. They were asked first.'], ['Socks, knitted for legs you haven\u2019t got.', 'Seeds. \u201cSURPRISE\u201d is a kind of seed, apparently.', 'A wasp is minding the jam.']],
  [['Heather honey, heather tea, heather soap. Don\u2019t mix them up.', 'A whole cheese with a bite out of it, and somebody whistling.', 'Wool. It\u2019s still attached to the seller.'], ['Weather, in bottles. The windy ones rattle.', 'Scarecrow parts. The hats are extra.', 'Lost gloves, paired up by a hopeful person.']],
  [['Salt: fine, coarse, and conversational.', 'Water. \u201cWORTH IT.\u201d', 'One melon. People come to look at it.'], ['Shade, by the hour. It\u2019s an umbrella.', 'Teeth of something. \u201cBELIEVED FINISHED WITH THEM.\u201d', 'A pile of flat stones. \u201cFLATTER INSIDE.\u201d']],
  [['Screws, sorted by somebody who gave up at \u201cmisc.\u201d', 'A clock that\u2019s right, and won\u2019t let it drop.', 'Springs. You reach for one. Now they\u2019re all awake.'], ['Oil: for hinges, for engines, for salads. Read the label.', 'Left-hand gloves, for people with the machine.', 'A tin that ticks. \u201cNOT RETURNABLE.\u201d']],
  [['\u201cITEMS.\u201d That\u2019s all the sign says.', 'Batteries, in a flavor called \u201cplain.\u201d', 'A cube. A larger cube. The smaller cube costs more.'], ['Spare thumbs, for those who came without.', 'It scans you. It offers you a hat. It\u2019s the right hat.', 'A stack of forms, sold as reading.']],
]
