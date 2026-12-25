import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { frameOf, paintBeast } from '../src/art/bestiary.ts'
import { AFTER, hasLearned, LEARNERS, ROSETTE } from '../src/world/learned.ts'
import { rivalsOut, ROSTER, SET_NAMES } from '../src/world/mobs.ts'

const old = ROSTER.filter(k => SET_NAMES.indexOf(k.set) <= LEARNERS)

test('creatures of the first seven sets have learned six sets later, count as one stronger and wear a rosette; the server has a second deck for each', () => {
  const at = (released: number) => new Map(rivalsOut(released).flat().map(k => [k.name, k]))
  const before = at(AFTER - 1), after = at(AFTER), last = at(SET_NAMES.length - 1)
  for (const k of old) {
    const from = SET_NAMES.indexOf(k.set) + AFTER, now = at(from).get(k.name)!
    assert.equal(at(from - 1).get(k.name)!.look, k.look)
    assert.equal(now.look, k.look + ROSETTE)
    assert.equal(now.strength, Math.min(5, k.strength + 1))
  }
  assert.ok(!before.get('Craw Wurm')!.look.endsWith(ROSETTE) && after.get('Craw Wurm')!.look.endsWith(ROSETTE) && !after.get('Kird Ape')!.look.endsWith(ROSETTE))
  assert.equal([...last.values()].filter(k => k.look.endsWith(ROSETTE)).length, old.length)
  assert.ok(!hasLearned(-1, 29) && !hasLearned(LEARNERS + 1, 29))
  const decks = readFileSync(new URL('../../MTGWorld.Server/Rivals/Learned.cs', import.meta.url), 'utf8')
  assert.deepEqual([...decks.matchAll(/^ {8}([^:\n/]+): \d/gm)].map(m => m[1]).sort(), old.map(k => k.name).sort())
  assert.ok(decks.includes(`After = ${AFTER};`))
})

test('the rosette is seen from the front and the side of every one of them, at every step, and nowhere from behind', () => {
  const blue = (look: string, view: 'front' | 'side' | 'back', step: number) => { const p = paintBeast(look, view, step); let n = 0; for (let k = 0; k < p.data.length; k += 4) if (p.data[k] === 0x2f && p.data[k + 1] === 0x6f && p.data[k + 2] === 0xe0) n++; return n }
  for (const k of old) {
    assert.deepEqual(frameOf(k.look + ROSETTE), frameOf(k.look))
    for (const step of [0, 1, 2, 3]) for (const view of ['front', 'side'] as const) assert.ok(blue(k.look + ROSETTE, view, step) - blue(k.look, view, step) >= 20, `${k.look} ${view} ${step}`)
    assert.equal(blue(k.look + ROSETTE, 'back', 0), blue(k.look, 'back', 0))
  }
})
