import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { type Blame, type Format, formatOf, judge, legalWords, stands, WORDS } from '../src/cup/legal.ts'

interface Case { say: string; released: number; main: { name: string; count: number }[]; side: { name: string; count: number }[]; troubles: string[]; cards: Record<string, string> }
const cases = JSON.parse(readFileSync(new URL('../../MTGWorld.Tests/legality.json', import.meta.url), 'utf8')) as Case[]

/** The rules as far as the cases need them; the server's own are tested there (FormatTests). */
const rules = (released: number): Format => formatOf({ released, name: '', word: '', sets: [], legal: ['Grizzly Bears', 'Lightning Bolt', 'Llanowar Elves', 'Giant Growth', 'Craw Wurm', 'Dark Ritual', 'Mox Ruby', 'Mox Pearl', 'Serra Angel', 'Nicol Bolas'],
  banned: ['Mind Twist'], restricted: ['Mox Ruby', 'Mox Pearl'], legends: ['Nicol Bolas'], past: ['Black Lotus'] })

test('A deck is judged as the server judges it', () => {
  assert.ok(cases.length >= 5)
  for (const x of cases) {
    const v = judge(rules(x.released), x.main, x.side)
    assert.deepEqual(v.troubles, x.troubles, x.say)
    // The server calls a card whose sets have left "out".
    assert.deepEqual(Object.fromEntries([...v.cards].map(([k, why]) => [k, why === 'past' ? 'out' : why])), x.cards, x.say)
    assert.equal(v.legal, !x.troubles.length)
  }
})

test('Cards the player hasn\u2019t got, or has played to rags, keep a deck out too', () => {
  const v = judge(rules(0), [{ name: 'Forest', count: 57 }, { name: 'Serra Angel', count: 3 }], [], () => 2)
  assert.deepEqual([v.legal, v.troubles, v.cards.get('Serra Angel')], [false, ['1 card missing or worn'], 'lacks'])
  assert.ok(judge(rules(0), [{ name: 'Forest', count: 57 }, { name: 'Serra Angel', count: 3 }], [], () => 3).legal)
})

test('Every reason is a sentence of its own, and basic lands are free', () => {
  assert.equal(new Set(Object.values(WORDS)).size, Object.keys(WORDS).length)
  assert.deepEqual(stands(rules(0), 'Snow-Covered Forest'), { most: Infinity, why: null })
  assert.equal(stands(rules(0), 'Nicol Bolas').why satisfies Blame | null, 'legend')
  assert.match(legalWords(rules(0), 'Black Lotus'), /any more/)
  assert.equal(legalWords(rules(0), 'Craw Wurm'), 'Legal in tournaments.')
})
