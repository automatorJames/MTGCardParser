// The deck builder's pure logic (src/decks/deck.ts), run with `npm test` (Node's test runner, types stripped).
import assert from 'node:assert/strict'
import test from 'node:test'
import { add, applyBatch, countOf, emptyDeck, hold, move, pips, planLands, remove, sameCards, setPrinting, toText, withLandArt, type Deck, type DeckEntry, type LandPlan } from '../src/decks/deck.ts'
import { parsePrintings, printingFor, printingLabel, printingUrl } from '../src/decks/printings.ts'
import type { Pool, PoolCard } from '../src/decks/pool.ts'

function card(name: string, manaCost: string, manaValue: number, types: string[], limit: number | null = 4): PoolCard {
  return { name, faces: [name], manaCost, manaValue, colors: [], identity: [], typeLine: types.join(' '), types, rarity: 'common', set: 'tst', sets: ['tst'], scan: null, art: null, limit }
}

const CARDS = [
  card('Lightning Bolt', '{R}', 1, ['Instant']),
  card('Goblin Guide', '{R}', 1, ['Creature']),
  card('Lava Spike', '{R}', 1, ['Sorcery']),
  card('Boros Charm', '{R}{W}', 2, ['Instant']),
  card('Llanowar Elves', '{G}', 1, ['Creature']),
  card('Kitchen Finks', '{1}{G/W}{G/W}', 3, ['Creature']),
  card('Birthing Pod', '{3}{G/P}', 4, ['Artifact']),
  card('Wurmcoil Engine', '{6}', 6, ['Artifact', 'Creature']),
  card('Inferno Titan', '{4}{R}{R}', 6, ['Creature']),
  card('Stomping Ground', '', 0, ['Land']),
  ...['Plains', 'Island', 'Swamp', 'Mountain', 'Forest', 'Wastes'].map((n) => card(n, '', 0, ['Basic', 'Land'], null)),
]
const pool = { byName: new Map(CARDS.map((c) => [c.name, c])) } as unknown as Pool
const deckOf = (main: DeckEntry[]): Deck => ({ ...emptyDeck(), main })
const lands = (plan: ReturnType<typeof planLands>) => (typeof plan === 'string' ? plan : Object.fromEntries(plan.basics.map((x) => [x.name, x.count])))

test('pips count colored symbols, sharing hybrids and counting phyrexian and {2/W} as their color', () => {
  assert.deepEqual(pips('{2}{R}{R}'), { R: 2 })
  assert.deepEqual(pips('{1}{G/W}{G/W}'), { G: 1, W: 1 })
  assert.deepEqual(pips('{3}{G/P}'), { G: 1 })
  assert.deepEqual(pips('{2/W}{X}{S}'), { W: 1 })
  assert.deepEqual(pips('{6}'), {})
  assert.deepEqual(pips(''), {})
})

test('a cheap mono-red deck (every spell one mana) gets 20 Mountains for 40 spells', () => {
  const plan = planLands(deckOf([{ name: 'Lightning Bolt', count: 4 }, { name: 'Goblin Guide', count: 4 }, { name: 'Lava Spike', count: 32 }]), pool)
  assert.deepEqual(lands(plan), { Mountain: 20 })
})

test('colors split by their symbols, and existing basics are replaced rather than added to', () => {
  const deck = deckOf([{ name: 'Inferno Titan', count: 12 }, { name: 'Llanowar Elves', count: 12 }, { name: 'Mountain', count: 40 }])
  const plan = planLands(deck, pool)
  assert.ok(typeof plan !== 'string')
  // Average mana value 3.5: a 43.75% share, 24 spells → 19 lands; red has 24 symbols to green's 12.
  assert.equal(plan.lands, 19)
  assert.deepEqual(lands(plan), { Mountain: 13, Forest: 6 })
  assert.equal(plan.main.find((x) => x.name === 'Mountain')?.count, 13)
  // Planning again from the result gives the same lands.
  assert.deepEqual(lands(planLands({ ...deck, main: plan.main }, pool)), lands(plan))
})

test('other lands stay and count toward the total', () => {
  const plan = planLands(deckOf([{ name: 'Boros Charm', count: 24 }, { name: 'Stomping Ground', count: 4 }]), pool)
  assert.ok(typeof plan !== 'string')
  assert.equal(plan.main.find((x) => x.name === 'Stomping Ground')?.count, 4)
  assert.equal(plan.lands, plan.basics.reduce((n, x) => n + x.count, 0) + 4)
})

test('a one-symbol splash still gets a land', () => {
  const plan = planLands(deckOf([{ name: 'Inferno Titan', count: 20 }, { name: 'Llanowar Elves', count: 1 }]), pool)
  assert.equal(lands(plan).Forest, 1)
})

test('a colorless deck gets Wastes; a deck without spells is refused with why', () => {
  assert.deepEqual(lands(planLands(deckOf([{ name: 'Wurmcoil Engine', count: 20 }]), pool)), { Wastes: 16 })
  assert.match(lands(planLands(deckOf([{ name: 'Mountain', count: 20 }]), pool)) as string, /Add some spells first/)
  assert.match(lands(planLands(emptyDeck(), pool)) as string, /Add some spells first/)
})

test('a fifth copy is refused; basics have no limit', () => {
  let deck: Deck | null = emptyDeck()
  for (let i = 0; i < 4; i++) deck = add(deck!, pool.byName.get('Lightning Bolt')!)
  assert.equal(add(deck!, pool.byName.get('Lightning Bolt')!), null)
  assert.ok(add(deck!, pool.byName.get('Mountain')!, 'main', 60))
})

test('a card added with a printing keeps it; more copies keep the first; moving and both boards follow it', () => {
  const bolt = pool.byName.get('Lightning Bolt')!
  let deck = add(emptyDeck(), bolt, 'main', 1, 'm10:146')!
  deck = add(deck, bolt, 'main', 1, 'lea:161')!
  assert.deepEqual(deck.main, [{ name: 'Lightning Bolt', count: 2, printing: 'm10:146' }])
  deck = move(deck, 'Lightning Bolt', 'main')
  assert.equal(deck.sideboard[0].printing, 'm10:146')
  deck = add(deck, bolt, 'sideboard')!
  assert.equal(deck.sideboard[0].printing, 'm10:146')
  deck = setPrinting(deck, 'Lightning Bolt', 'lea:161')
  assert.ok([...deck.main, ...deck.sideboard].every((x) => x.printing === 'lea:161'))
  deck = setPrinting(deck, 'Lightning Bolt', null)
  assert.ok([...deck.main, ...deck.sideboard].every((x) => !('printing' in x)))
})

test('export writes a chosen printing as Arena does, and only then', () => {
  const deck: Deck = { ...emptyDeck(), main: [{ name: 'Lightning Bolt', count: 4, printing: 'm10:146' }, { name: 'Mountain', count: 20 }], sideboard: [{ name: 'Goblin Guide', count: 2, printing: 'zen:126' }] }
  assert.equal(toText(deck), '4 Lightning Bolt (M10) 146\n20 Mountain\n\nSideboard\n2 Goblin Guide (ZEN) 126\n')
})

test('a deck with a different printing is a different deck to save', () => {
  const a: Deck = { ...emptyDeck(), main: [{ name: 'Mountain', count: 20 }] }
  assert.ok(sameCards(a, { ...a, main: [{ name: 'Mountain', count: 20, printing: null }] }))
  assert.ok(!sameCards(a, { ...a, main: [{ name: 'Mountain', count: 20, printing: 'lea:291' }] }))
})

test('printings parse from the compact list, flags included', () => {
  assert.deepEqual(parsePrintings('lea:161 2xm:117|borderless,full_art'), [
    { ref: 'lea:161', set: 'lea', number: '161', flags: [] },
    { ref: '2xm:117', set: '2xm', number: '117', flags: ['borderless', 'full_art'] },
  ])
})

test('with sets chosen, a card shows its newest printing among them, the plain one of that set', () => {
  const printings = parsePrintings('lea:161 leb:162 m10:146 m10:300|showcase 2xm:117 2xm:300|borderless')
  assert.equal(printingFor(printings, ['lea']), 'lea:161')
  assert.equal(printingFor(printings, ['lea', 'm10']), 'm10:146')
  assert.equal(printingFor(printings, ['m10', 'lea', '2xm']), '2xm:117')
  assert.equal(printingFor(printings, ['zen']), undefined)
  assert.equal(printingFor(printings, []), undefined)
  assert.equal(printingFor(undefined, ['lea']), undefined)
})

test('a printing names its images, and labels as SET #number', () => {
  assert.equal(printingUrl('m10:146', 'scan'), '/api/art/m10/146/scan')
  assert.equal(printingUrl('isd:51', 'art', 1), '/api/art/isd/51/art?face=1')
  assert.equal(printingLabel('m10:146'), 'M10 #146')
})

test('land art: the basics a plan adds take the picked printing, else the art the deck had, else none; other cards are left alone', () => {
  const before = deckOf([{ name: 'Lightning Bolt', count: 40, printing: 'm10:146' }, { name: 'Forest', count: 1, printing: 'lea:294' }])
  const plan = planLands(deckOf([{ name: 'Lightning Bolt', count: 20 }, { name: 'Llanowar Elves', count: 20 }]), pool) as LandPlan
  const picked = withLandArt(plan, before, (name) => (name === 'Mountain' ? 'dsk:285' : undefined))
  const art = Object.fromEntries(picked.map((x) => [x.name, x.printing ?? null]))
  assert.equal(art.Mountain, 'dsk:285')
  assert.equal(art.Forest, 'lea:294')
  assert.equal(art['Lightning Bolt'], null)
})

test('land art from the newest filtered set that printed the basic', () => {
  const printings = parsePrintings('lea:294 m10:230 dsk:285')
  assert.equal(printingFor(printings, ['lea', 'dsk']), 'dsk:285')
  assert.equal(printingFor(printings, ['lea', 'mh3']), 'lea:294')
})

test('a batch from the lasso: each picked copy removed or moved, one more of each card added, in one step', () => {
  const deck = deckOf([{ name: 'Lightning Bolt', count: 4 }, { name: 'Goblin Guide', count: 3 }])
  const picks = [{ name: 'Lightning Bolt', board: 'main' as const }, { name: 'Lightning Bolt', board: 'main' as const }, { name: 'Goblin Guide', board: 'main' as const }]
  const removed = applyBatch(deck, 'remove', picks, pool).deck
  assert.deepEqual(removed.main.map((x) => [x.name, x.count]), [['Lightning Bolt', 2], ['Goblin Guide', 2]])
  const moved = applyBatch(deck, 'move', picks, pool).deck
  assert.deepEqual(moved.sideboard.map((x) => [x.name, x.count]).sort(), [['Goblin Guide', 1], ['Lightning Bolt', 2]])
  const added = applyBatch(deck, 'add', picks, pool)
  // Lightning Bolt is at its limit of four already: refused; Goblin Guide gets its fourth.
  assert.deepEqual(added.refused, ['Lightning Bolt'])
  assert.equal(added.deck.main.find((x) => x.name === 'Goblin Guide')?.count, 4)
})

test('one copy of a card that has to stay in the main deck stays there, whatever is done, and the rest is done', () => {
  const deck: Deck = { ...emptyDeck(), main: [{ name: 'Lava Spike', count: 2 }, { name: 'Lightning Bolt', count: 2 }, { name: 'Goblin Guide', count: 1 }], sideboard: [{ name: 'Lightning Bolt', count: 1 }] }
  const held = (after: Deck, before = deck) => hold(before, after, 'Lightning Bolt')
  const one = remove(deck, 'Lightning Bolt')
  assert.equal(held(one), one, 'one of two may go')
  assert.equal(held(remove(one, 'Lightning Bolt'), one), one, 'and the last stays, with nothing done')
  assert.equal(held(move(one, 'Lightning Bolt', 'main'), one), one, 'also out of the sideboard')
  const bare = held({ ...deck, main: [{ name: 'Lava Spike', count: 4 }], sideboard: [] })
  assert.deepEqual(bare.main, [{ name: 'Lava Spike', count: 4 }, { name: 'Lightning Bolt', count: 1 }], 'another list has it too')
  assert.equal(countOf(bare.sideboard, 'Lightning Bolt'), 0)
  const never = { ...deck, main: [{ name: 'Lava Spike', count: 4 }] }
  assert.equal(held(deck, never), deck, 'where there was none nothing is held')
})
