import type { Rng } from './rng.ts'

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
  build?: 'child' | 'wide' | 'old'
}

export const TRADES: Trade[] = [
  { name: 'Baker', hats: ['cap', 'scarf', null], apron: '#f3ead0', hold: 'basket' },
  { name: 'Smith', hats: [null, null, 'cap'], apron: '#5a4030', build: 'wide' },
  { name: 'Farmer', hats: ['brim', 'brim', null] },
  { name: 'Fisher', hats: ['brim', 'cap', null], hold: 'basket' },
  { name: 'Innkeeper', hats: [null, 'cap'], apron: '#c9b98a', build: 'wide' },
  { name: 'Weaver', hats: ['scarf', null], robe: true },
  { name: 'Healer', hats: ['hood'], robe: true, hold: 'staff' },
  { name: 'Elder', hats: [null, null, 'hood'], robe: true, hold: 'cane', build: 'old' },
  { name: 'Child', hats: [null, null, 'cap'], build: 'child' },
  { name: 'Hunter', hats: ['hood', 'feather'], cape: true },
  { name: 'Card Trader', hats: ['feather', 'brim'], cape: true },
  { name: 'Watch', hats: ['helm'], hold: 'staff' },
  { name: 'Minstrel', hats: ['feather'] },
  { name: 'Traveler', hats: ['brim', 'hood', null], pack: true, cape: true },
]

const NAMES = [
  ['Alda', 'Bram', 'Celia', 'Dorin', 'Elsbeth', 'Garrick', 'Hale', 'Isolde', 'Joss', 'Linnet', 'Marten', 'Orla', 'Perrin', 'Rosalind', 'Tobias', 'Wenna'],
  ['Amaris', 'Brine', 'Corin', 'Delphi', 'Finnian', 'Isla', 'Kai', 'Lirren', 'Marlow', 'Nerys', 'Ondine', 'Pell', 'Rill', 'Sabine', 'Teague', 'Wade'],
  ['Ansgar', 'Bramble', 'Corvina', 'Drusk', 'Edda', 'Grisel', 'Hesper', 'Ivo', 'Lorn', 'Morwen', 'Nettle', 'Osric', 'Ravenna', 'Sable', 'Thessaly', 'Yorick'],
  ['Asha', 'Brannoc', 'Cinder', 'Dagna', 'Emberly', 'Farrow', 'Garnet', 'Hask', 'Jarl', 'Kessa', 'Magda', 'Orrin', 'Ruska', 'Sorrel', 'Torvald', 'Vesna'],
  ['Aspen', 'Briony', 'Cedric', 'Dell', 'Eamon', 'Fennel', 'Gwill', 'Hazel', 'Ivy', 'Linden', 'Maren', 'Nolan', 'Oakley', 'Rowan', 'Sylvie', 'Tamsin'],
  ['Arden', 'Bryn', 'Carrow', 'Dilys', 'Effie', 'Gorsey', 'Hob', 'Innes', 'Lachlan', 'Merrin', 'Nessa', 'Peigi', 'Ronan', 'Skye', 'Tansy', 'Wren'],
  ['Abel', 'Blanche', 'Calder', 'Dune', 'Esker', 'Flora', 'Gale', 'Halite', 'Juniper', 'Lorne', 'Mica', 'Nadir', 'Opal', 'Quill', 'Sandor', 'Zeph'],
  ['Axel', 'Bolton', 'Clement', 'Dottie', 'Etta', 'Ferris', 'Gimble', 'Hinge', 'Ida', 'Knurl', 'Lathe', 'Mabel', 'Otto', 'Piston', 'Rivet', 'Winnie'],
  ['Ada', 'Beryl', 'Cobb', 'Dara', 'Emmet', 'Flange', 'Gauge', 'Hollis', 'Iris', 'Jory', 'Kelvin', 'Lumen', 'Nickel', 'Pascal', 'Sterling', 'Tess'],
]


export interface Person {
  name: string
  /** Settles how they look: the trade in thousands, a number of their own, and whether they are a man or a woman (sexOf). */
  variant: number
  size: number
}

export const tradeOf = (variant: number): Trade => TRADES[Math.floor(variant / 1000) % 100] ?? TRADES[0]
/** Those of the names that are men's. */
export const MEN = new Set('Bram Dorin Garrick Hale Joss Marten Perrin Tobias Corin Finnian Kai Marlow Teague Wade Ansgar Drusk Ivo Lorn Osric Yorick Brannoc Farrow Hask Jarl Orrin Torvald Cedric Eamon Gwill Linden Nolan Rowan Oakley Arden Carrow Hob Innes Lachlan Ronan Abel Calder Esker Lorne Nadir Quill Sandor Zeph Axel Bolton Clement Ferris Gimble Knurl Lathe Otto Piston Rivet Cobb Emmet Flange Hollis Kelvin Lumen Pascal Sterling Nickel Oswin Pomfrey'.split(' '))
/** Whether a number is a man's or a woman's, if it says: 100000 more is a man, and 200000 a woman. */
export const sexOf = (variant: number): 'm' | 'f' | null => [null, 'm' as const, 'f' as const][Math.floor(variant / 100000)] ?? null

/** The people of one town: no two of a name, and trades only repeated once every trade is there. */
export function townsfolk(r: Rng, region: number, count: number): Person[] {
  const names = [...NAMES[region]], people: Person[] = []
  let trades: number[] = []
  while (people.length < count && names.length) {
    if (!trades.length) trades = TRADES.map((_, i) => i)
    const t = trades.splice(Math.floor(r() * trades.length), 1)[0], trade = TRADES[t]
    const name = names.splice(Math.floor(r() * names.length), 1)[0]
    const child = trade.build === 'child'
    people.push({
      name: child ? name : `${name} the ${trade.name === 'Watch' ? 'Watchful' : trade.name}`,
      variant: t * 1000 + Math.floor(r() * 1000) + (MEN.has(name) ? 100000 : 200000),
      size: child ? 0.74 + r() * 0.08 : trade.build === 'old' ? 0.88 + r() * 0.06 : 0.92 + r() * 0.16,
    })
    // The dice are thrown on past what each once had to say, so that whoever comes next is who they have always been.
    for (let i = 0; i < 4; i++) r()
  }
  return people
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
