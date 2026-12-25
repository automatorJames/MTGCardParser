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
  /** Settles how they look: the trade in thousands, and a number of their own. */
  variant: number
  size: number
}

export const tradeOf = (variant: number): Trade => TRADES[Math.floor(variant / 1000)]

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
      variant: t * 1000 + Math.floor(r() * 1000),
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
  stall: { name: 'Market Stall', lines: ['Fruit, buttons, and a jar of something green.', 'A sign says \u201cBack soon.\u201d It has cobwebs on it.', 'The apples look good. The price does not.'] },
} as const
