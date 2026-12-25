import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ROSTER } from '../src/world/mobs.ts'
import { type Bounty, COLLECTIONS, FETCHES, HUNTS, type Rule } from '../src/world/bounties/written.ts'

const all: Bounty[] = [...HUNTS, ...FETCHES, ...COLLECTIONS]
const SETS = [...new Set(ROSTER.map(k => k.set))]
const EXODUS = SETS.indexOf('Exodus'), LANDS = [0, 1, 2, 3, 4, 8]
const count = <T>(of: T[]) => { const n = new Map<T, number>(); for (const x of of) n.set(x, (n.get(x) ?? 0) + 1); return n }

/** Cards that show each collection can be made: the place of the set it first came out in, its name, colors, type line, rarity then, and painter then. */
const CARDS: [out: number, name: string, colors: string, typeLine: string, rarity: string, artist: string][] = [
  [0, 'Lightning Bolt', 'R', 'Instant', 'common', 'Christopher Rush'],
  [0, 'Plague Rats', 'B', 'Creature \u2014 Rat', 'common', 'Anson Maddocks'],
  [0, 'Giant Growth', 'G', 'Instant', 'common', 'Sandra Everingham'],
  [0, 'Fog', 'G', 'Instant', 'common', 'Jesper Myrfors'],
  [8, 'Carrier Pigeons', 'W', 'Creature \u2014 Bird', 'common', 'Pat Lewis'],
  [0, 'Wall of Wood', 'G', 'Creature \u2014 Wall', 'common', 'Mark Tedin'],
  [0, 'Wall of Stone', 'R', 'Creature \u2014 Wall', 'uncommon', 'Dan Frazier'],
  [0, 'Wall of Ice', 'G', 'Creature \u2014 Wall', 'uncommon', 'Richard Thomas'],
  [0, 'Wall of Air', 'U', 'Creature \u2014 Wall', 'uncommon', 'Richard Thomas'],
  [0, 'Hill Giant', 'R', 'Creature \u2014 Giant', 'common', 'Dan Frazier'],
  [0, 'Giant Spider', 'G', 'Creature \u2014 Spider', 'common', 'Sandra Everingham'],
  [0, 'Stone Giant', 'R', 'Creature \u2014 Giant', 'uncommon', 'Dameon Willich'],
  [0, 'Merfolk of the Pearl Trident', 'U', 'Creature \u2014 Merfolk', 'common', 'Jeff A. Menges'],
  [0, 'Sea Serpent', 'U', 'Creature \u2014 Serpent', 'common', 'Jeff A. Menges'],
  [0, 'Prodigal Sorcerer', 'U', 'Creature \u2014 Human Wizard Sorcerer', 'common', 'Douglas Shuler'],
  [0, 'Hurloon Minotaur', 'R', 'Creature \u2014 Minotaur', 'common', 'Anson Maddocks'],
  [0, 'Llanowar Elves', 'G', 'Creature \u2014 Elf Druid', 'common', 'Anson Maddocks'],
  [0, 'Paralyze', 'B', 'Enchantment \u2014 Aura', 'common', 'Anson Maddocks'],
  [0, 'Ironclaw Orcs', 'R', 'Creature \u2014 Orc', 'common', 'Anson Maddocks'],
  [0, 'Drudge Skeletons', 'B', 'Creature \u2014 Skeleton', 'common', 'Sandra Everingham'],
  [0, 'Scathe Zombies', 'B', 'Creature \u2014 Zombie', 'common', 'Jesper Myrfors'],
  [0, 'Terror', 'B', 'Instant', 'common', 'Ron Spencer'],
  [0, 'Raise Dead', 'B', 'Sorcery', 'common', 'Jeff A. Menges'],
  [0, 'Fear', 'B', 'Enchantment \u2014 Aura', 'common', 'Mark Poole'],
  [0, 'Circle of Protection: Red', 'W', 'Enchantment', 'common', 'Mark Tedin'],
  [0, 'Circle of Protection: Blue', 'W', 'Enchantment', 'common', 'Dameon Willich'],
  [0, 'Circle of Protection: Black', 'W', 'Enchantment', 'common', 'Jesper Myrfors'],
  [0, "Mons's Goblin Raiders", 'R', 'Creature \u2014 Goblin', 'common', 'Jeff A. Menges'],
  [4, 'Goblins of the Flarg', 'R', 'Creature \u2014 Goblin Warrior', 'common', 'Tom Wänerstrand'],
  [4, 'Goblin Hero', 'R', 'Creature \u2014 Goblin', 'common', 'Mark Tedin'],
  [0, 'Sol Ring', '', 'Artifact', 'uncommon', 'Mark Tedin'],
  [0, 'Jade Statue', '', 'Artifact', 'uncommon', 'Dan Frazier'],
  [2, 'Ornithopter', '', 'Artifact Creature \u2014 Thopter', 'common', 'Amy Weber'],
  [2, 'Clay Statue', '', 'Artifact Creature \u2014 Golem', 'common', 'Jesper Myrfors'],
  [2, 'Yotian Soldier', '', 'Artifact Creature \u2014 Soldier', 'common', 'Christopher Rush'],
  [6, 'Snow Devil', 'U', 'Enchantment \u2014 Aura', 'common', 'Ken Meyer, Jr.'],
  [6, 'Snowfall', 'U', 'Enchantment', 'common', 'Phil Foglio'],
  [6, 'Goblin Snowman', 'R', 'Creature \u2014 Goblin', 'uncommon', 'Daniel Gelon'],
]
const holds = (w: Rule, [, name, colors, typeLine, rarity, artist]: typeof CARDS[number]) => {
  const [types, subtypes = ''] = typeLine.split(' \u2014 ')
  return (!w.color || colors.includes(w.color)) && (!w.type || types.split(' ').includes(w.type)) && (!w.subtype || subtypes.split(' ').includes(w.subtype))
    && (!w.rarity || w.rarity === rarity) && (!w.nameHas || name.toLowerCase().includes(w.nameHas.toLowerCase())) && (!w.artist || w.artist === artist)
}

test('thirty hunts, twenty fetches and fourteen collections, no two of one id, one giver or one notice', () => {
  assert.deepEqual([HUNTS.length, FETCHES.length, COLLECTIONS.length], [30, 20, 14])
  for (const part of [(b: Bounty) => b.id, (b: Bounty) => b.giver, (b: Bounty) => b.notice, (b: Bounty) => b.thanks, (b: Bounty) => b.name]) assert.equal(new Set(all.map(part)).size, all.length)
  for (const b of all) assert.match(b.id, /^[a-z]+(-[a-z]+)*$/)
})

test('what is written fits where it goes', () => {
  for (const b of all) {
    assert.ok(b.notice.length > 80 && b.notice.length < 260, `${b.id}: a notice of ${b.notice.length}`)
    const spoken = b.kind === 'hunt' ? [b.greet, b.beaten, b.thanks] : b.kind === 'fetch' ? [b.joke, b.found, b.thanks] : [b.thanks]
    for (const line of spoken) assert.ok(line.length > 3 && line.length < 100, `${b.id}: ${line.length} in ${line}`)
    assert.ok(b.name.length <= 34 && b.giver.length <= 40 && b.giver.includes(', '), b.id)
    // Quotes are curly, and nothing is left with a space too many.
    for (const line of [b.name, b.giver, b.notice, ...spoken]) assert.ok(!/['"]|  |^ | $/.test(line), `${b.id}: ${line}`)
    if (b.kind === 'hunt') assert.ok(b.title.length <= 32, b.id)
    if (b.kind === 'fetch') assert.ok(b.look.length < 90, b.id)
  }
})

test('every bounty pays, and says from which set on it is offered', () => {
  for (const b of all) {
    assert.ok(Number.isInteger(b.from) && b.from >= 0 && b.from <= EXODUS, b.id)
    assert.ok(b.reward.coins >= (b.kind === 'collect' ? 20 : 30) && b.reward.coins <= 200 && (b.reward.pack ?? 1) === 1, b.id)
  }
  // With Alpha alone there is a board's worth of each kind.
  for (const list of [HUNTS, FETCHES, COLLECTIONS]) assert.ok(list.filter(b => b.from === 0).length >= 9)
})

test('the hunted are creatures of the game, out by then, five at least of each home land', () => {
  for (const h of HUNTS) {
    const k = ROSTER.find(k => k.name === h.creature)
    assert.ok(k, h.creature)
    assert.equal(h.from, SETS.indexOf(k.set), h.id)
    assert.ok(Math.abs(h.strength - k.strength) <= 1, `${h.id}: ${h.strength} for ${k.strength}`)
  }
  assert.equal(new Set(HUNTS.map(h => h.creature)).size, HUNTS.length)
  for (const land of LANDS) assert.ok(HUNTS.filter(h => ROSTER.find(k => k.name === h.creature)!.home.includes(land)).length >= 5, `land ${land}`)
  assert.ok(HUNTS.filter(h => h.from < 7).length > HUNTS.length / 2)
  const marks = count(HUNTS.map(h => h.mark))
  assert.equal(marks.size, 8)
  assert.ok([...marks.values()].every(n => n >= 3 && n <= 5))
  assert.equal(count(HUNTS.map(h => h.strength)).size, 5)
})

test('a lost thing has a place, and a picture of sixteen by sixteen in its own colors', () => {
  assert.deepEqual([...count(FETCHES.map(f => f.where)).values()], [4, 4, 4, 4, 4])
  for (const { id, picture: { palette, rows } } of FETCHES) {
    assert.equal(rows.length, 16, id)
    rows.forEach((r, y) => assert.equal(r.length, 16, `${id}, row ${y}`))
    const used = new Set(rows.join('').replaceAll('.', ''))
    assert.deepEqual([...used].sort(), Object.keys(palette).sort(), id)
    for (const c of Object.values(palette)) assert.match(c, /^#[0-9a-f]{6}$/)
    assert.ok(rows.join('').replaceAll('.', '').length > 70, `${id} is hardly there`)
  }
  assert.equal(new Set(FETCHES.map(f => f.picture.rows.join())).size, FETCHES.length)
})

test('what is collected is out by then, and there are cards enough that will do', () => {
  for (const { id, from, wants: w } of COLLECTIONS) {
    assert.ok(w.count >= 3 && w.count <= 8, id)
    if ('card' in w) {
      const card = CARDS.find(c => c[1] === w.card)
      assert.ok(card && card[0] <= from && card[4] === 'common', id)
    } else {
      assert.ok(w.color || w.type || w.subtype || w.rarity || w.nameHas || w.artist, `${id} takes anything`)
      const good = CARDS.filter(c => c[0] <= from && holds(w, c))
      assert.ok(good.length >= (w.different ? w.count : 1), `${id}: only ${good.map(c => c[1])}`)
    }
  }
})
