import assert from 'node:assert/strict'
import { test } from 'node:test'
import { need, wished } from '../src/cards/lacks.ts'
import type { Player } from '../src/cards/world.ts'
import { printed } from '../src/world/mulligan/edition.ts'
import { Sim } from '../src/world/sim.ts'
import { act, pressed, threatened } from '../src/world/sim/blow.ts'
import { spawn } from '../src/world/sim/people.ts'
import { stroll } from '../src/world/sim/pursuit.ts'
import { NOBODY, paperOn } from '../src/world/systems/paper.ts'
import { wishingOf } from '../src/world/systems/wish.ts'
import { news } from '../src/world/trade/words.ts'
import { DT, worldSeven } from './field.ts'

// What a collector has yet to get (src/cards/lacks.ts), and how it is talked about.

const having = (cards: [string, ...string[]][], wish: unknown = null) => { let id = 0; return { cards: cards.map(([name, ...sets]) => ({ name, count: sets.length, copies: sets.map(set => ({ id: ++id, set })) })), parts: { wish } } as unknown as Player }

test('a card is lacked if there is none, or none of its set', () => {
  const p = having([['Fog', 'leb'], ['Clone', 'arn', 'ice']])
  assert.equal(need(p, 'Fog', 'lea'), null, 'Alpha and Beta share a pocket')
  assert.equal(need(p, 'Fog', 'ice'), 'set')
  assert.equal(need(p, 'Fog'), null)
  assert.equal(need(p, 'Lich', 'lea'), 'none')
  assert.equal(need(p, 'Forest', 'ice'), null, 'nobody lacks a forest')
  assert.equal(need(null, 'Lich'), null)
  // What has only just come is news.
  assert.equal(need(p, 'Fog', 'lea', 1), 'none')
  assert.equal(need(p, 'Clone', 'arn', 2), 'set')
})

test('one card is wished for, until it has come', () => {
  assert.ok(wished(having([], { name: 'Lich', set: 'lea', copy: null }), 'Lich', '2ed'))
  assert.ok(!wished(having([], { name: 'Lich', set: 'lea', copy: null }), 'Lich', 'ice'))
  assert.ok(!wished(having([], { name: 'Lich', set: 'lea', copy: 5 }), 'Lich', 'lea'))
  assert.ok(!wished(having([]), 'Lich'))
})

test('the crier, the paper and a keeper all know of the wish', () => {
  const sim = new Sim(7, 4, worldSeven()), towns = sim.world.sites.filter(s => s.kind === 'town'), lines = () => sim.actors.find(a => a.look.startsWith('crier/'))!.lines.join(' ')
  sim.enterTown(towns[0])
  assert.ok(!lines().includes('Air Elemental'))
  wishingOf(sim).heard(sim, 'Air Elemental', null)
  assert.match(lines(), /Air Elemental/)
  assert.doesNotMatch(lines(), /\b[Aa] Air/)
  wishingOf(sim).heard(sim, 'Air Elemental', towns[1].id)
  assert.match(lines(), new RegExp(towns[1].name))
  const paper = paperOn(sim)
  assert.equal(paper.called, NOBODY)
  paper.known = 'Maro'
  assert.equal(paper.read(sim, []).ads.filter(a => /Air Elemental/.test(a.body) && /Maro/.test(a.body)).length, 1)
  paper.call('Oram')
  assert.equal(paper.called, 'Oram')
  assert.equal(printed({ player: 'Maro', town: 'Here', land: 0, color: 0, news: [], since: null, falls: 0, newTown: false, where: () => null, told: [] }, 3, 1).ads.length, 5)
  const says = news(0, { taste: 'elves', talk: { season: 0, sought: null, stale: null, rumor: null, wish: { town: 4, name: 'Lich' } }, missing: null, towns: [{ id: 4, name: 'Elmstead' }], shelf: [], n: 1 })
  assert.match(says[0], /Lich/)
  assert.match(says[0], /Elmstead/)
})

test('one that only stands about is no reason not to talk to whoever it stands behind, and strolls off', () => {
  const sim = new Sim(7, 4, worldSeven()), man = sim.world.sites.find(s => s.piece === 'scarecrow')!
  sim.mobs.length = 0
  sim.teleport(man.ex, man.ey)
  const a = spawn(sim, 'roam', man.x + 0.6, man.y + 0.6, 3)
  sim.step(DT, { x: 0, y: 0 })
  a.mood = 'idle'
  a.x = sim.player.x + 0.8; a.y = sim.player.y
  assert.equal(sim.near, man)
  assert.ok(threatened(sim) && !pressed(sim))
  sim.wants.length = 0
  act(sim)
  assert.ok(sim.wants.some(w => w.kind === 'open') || sim.speech, 'he is talked to')
  a.mood = 'chase'
  assert.ok(pressed(sim))
  a.mood = 'idle'
  const home = Math.hypot(a.hx - man.x, a.hy - man.y)
  for (let i = 0; i < 60; i++) { a.timer = -1; a.mood = 'idle'; stroll(sim, a, DT, 1.6); assert.ok(Math.hypot(a.tx - man.x, a.ty - man.y) > 1.7 || (a.tx === a.x && a.ty === a.y)) }
  assert.ok(home < 1.2 && Math.hypot(a.hx - man.x, a.hy - man.y) > 1.7, 'and lives somewhere else from then on')
})

test('no two rings of stones in a world have the same name', () => {
  const names = worldSeven().sites.filter(s => s.kind === 'shrine').map(s => s.name)
  assert.equal(new Set(names).size, names.length)
})
