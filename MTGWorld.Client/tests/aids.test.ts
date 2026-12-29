import assert from 'node:assert/strict'
import { test } from 'node:test'
import { errors, note } from '../src/ui/aids/errors.ts'
import { spot } from '../src/ui/aids/where.ts'
import { debugging, parse } from '../src/settings.ts'
import { field } from './field.ts'

test('a bug report says where the player stands, who is near and what they are up against, in what json can hold', () => {
  const sim = field(), p = sim.player, foe = sim.spawn('roam', p.x + 3, p.y, 2)
  sim.spawn('roam', p.x + 40, p.y, 2)
  sim.encounter = { foe, how: 'challenge', left: 1 }
  const said = JSON.parse(JSON.stringify(spot(sim)))
  assert.deepEqual([said.seed, said.day, said.x, said.y], [sim.world.seed, sim.day, Math.round(p.x * 100) / 100, Math.round(p.y * 100) / 100])
  assert.equal(said.encounter.with, foe.name)
  assert.deepEqual(said.near.map((n: { name: string; far: number }) => [n.name, n.far]), [[foe.name, 3]])
})

test('the last errors of the page are kept, and only so many', () => {
  for (let i = 0; i < 30; i++) note(new Error(`number ${i}`))
  note('told:', { why: 'so' })
  assert.equal(errors().length, 20)
  assert.match(errors().at(-2)!.text, /number 29/)
  assert.equal(errors().at(-1)!.text, 'told: {"why":"so"}')
})

test('the buttons of whoever works on the game are there only once asked for', () => {
  const s = parse(null), on = parse('{"decide":true,"skip":true}')
  assert.deepEqual([s.decide, s.skip, on.decide, on.skip], [false, false, true, true])
  assert.deepEqual([s.debug, on.debug], [false, true], 'what was in use before there was a debug mode switches it on')
})

test('the debug mode brings its buttons with it, and takes all it offers away again', () => {
  const on = parse(JSON.stringify({ music: 0.2, ...debugging(true) })), used = { ...on, mobs: false, teleport: true, day: 'night' }
  assert.deepEqual([on.debug, on.decide, on.skip, on.mobs, on.teleport, on.day], [true, true, true, true, false, 'passes'])
  assert.deepEqual(parse(JSON.stringify(used)), used)
  assert.deepEqual(parse(JSON.stringify({ ...used, ...debugging(false) })), { ...parse(null), music: 0.2 })
  assert.deepEqual(parse(JSON.stringify({ ...used, debug: false })), { ...parse(null), music: 0.2 })
})
