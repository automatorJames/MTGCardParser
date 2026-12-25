import assert from 'node:assert/strict'
import { test } from 'node:test'
import { NOTES } from '../src/books/notes.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { ADS, BLANKS, CHESS, CORRECTIONS, type Happening, HOROSCOPES, LETTERS, STORIES, WEATHER } from '../src/world/mulligan/pages.ts'

const EVERYWHERE = ['player', 'town']
const blanks = (s: string) => [...s.matchAll(/\{(\w*)\}/g)].map(m => m[1])
/** As long as each is apt to be. */
const LONG: Record<string, string> = {
  player: 'Bartholomew', town: 'Lanternstone', foe: 'Two-Headed Giant of Foriys', card: 'Goblin Balloon Brigade', turns: '14', life: '13', count: '12', price: '1950', worth: '3900',
  title: 'King of the Forest, Four Hundred Years from Now', place: 'the Old King’s Pantry', set: 'Mercadian Masques', bounty: 'The Bear Who Owes Everybody', loss: 'Goblin Balloon Brigade', winner: 'White', loser: 'Black',
}
const filled = (s: string) => s.replace(/\{(\w+)\}/g, (_, b: string) => LONG[b])
/** What is wrong with a piece of writing, if anything: too long, a blank that nobody fills, a stray brace or straight quote, or a line that ends badly. */
function faults(s: string, most: number, may: readonly string[] = EVERYWHERE): string[] {
  const wrong = blanks(s).filter(b => !may.includes(b)).map(b => `{${b}} isn't to be had`)
  if (s.length >= most) wrong.push(`${s.length} long`)
  if (/[{}]/.test(s.replace(/\{\w+\}/g, ''))) wrong.push('a stray brace')
  if (/['"\u2014]| {2}|^ | $/.test(s)) wrong.push('a straight quote, a dash or a stray space')
  return wrong.map(w => `${w}: ${s}`)
}
const none = (all: string[]) => assert.deepEqual(all, [])
const distinct = (all: string[]) => assert.equal(new Set(all).size, all.length)

test('every creature has its note, short enough for the page', () => {
  none(ROSTER.map(k => k.name).filter(name => !NOTES[name]))
  none(Object.values(NOTES).flatMap(s => faults(s, 170, [])))
  distinct(Object.values(NOTES))
})

test('every happening has four stories or more, that ask only for what it can tell', () => {
  for (const when of Object.keys(BLANKS) as Happening[]) {
    const all = STORIES.filter(s => s.when === when), may: readonly string[] = [...EVERYWHERE, ...BLANKS[when]]
    assert.ok(all.length >= 4, when)
    // One of them at least can always be told.
    assert.ok(all.some(s => !s.needs && !s.home), when)
    none(all.flatMap(s => [...faults(s.headline, 60, may), ...faults(s.body, 240, may), ...Object.keys(s.needs ?? {}).filter(b => !may.includes(b))]))
  }
  assert.ok(STORIES.length >= 70)
  distinct(STORIES.map(s => s.headline))
})

test('headlines still fit with long names in them', () => none(STORIES.map(s => filled(s.headline)).filter(s => s.length >= 60)))

test('the rest of the paper is all there, and fits', () => {
  assert.deepEqual([WEATHER, ADS, LETTERS, CORRECTIONS, CHESS, HOROSCOPES].map(all => all.length), [25, 40, 15, 20, 10, 12])
  const text = [...WEATHER.map(w => w.text), ...ADS.map(a => a.body), ...LETTERS.map(l => l.body), ...CORRECTIONS, ...CHESS.map(c => c.body), ...HOROSCOPES.map(h => h.text)]
  none(text.flatMap(s => faults(s, 240)))
  none([...ADS.map(a => a.title), ...CHESS.map(c => c.headline), ...LETTERS.map(l => l.from)].flatMap(s => faults(s, 60, [])))
  distinct(text)
  distinct(HOROSCOPES.map(h => `${h.color} ${h.mood}`))
  // Fair weather or foul, every land has some of its own.
  for (let region = 0; region <= 8; region++) assert.ok(WEATHER.some(w => w.region === region))
})
