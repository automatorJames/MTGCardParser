import assert from 'node:assert/strict'
import { test } from 'node:test'
import { WARES } from '../src/world/people.ts'
import { makeTown, spotsNear, trodden } from '../src/world/town.ts'
import { BOASTS } from '../src/world/towns/boasts.ts'
import { SOLID, tileAt } from '../src/world/area.ts'
import { worldSeven } from './field.ts'

const towns = () => worldSeven().sites.filter(s => s.kind === 'town')

test('in every town each door, stall and the way out can be walked to, and so can what it is known for', () => {
  for (const t of towns()) {
    const a = makeTown(t), open = trodden(a)
    for (const s of a.sites) assert.ok(open[tileAt(a, s.ex, s.ey)], `${t.name} (land ${t.region}, number ${t.which}): ${s.name} at ${s.ex}, ${s.ey}`)
    assert.equal(a.houses.length, 9)
    for (let i = 0; i < 9; i++) assert.equal(a.sites[i].id, i, 'the houses and their doors are in the same order')
  }
})

test('no two houses of a town touch, and nothing grows or is paved in one', () => {
  for (const t of towns()) {
    const a = makeTown(t)
    a.houses.forEach((h, i) => {
      assert.ok(h.x > 1 && h.y > 1 && h.x + h.w < a.w - 1, `${t.name}: house ${i} is at the edge`)
      for (const o of a.houses.slice(i + 1)) assert.ok(h.x + h.w < o.x || o.x + o.w < h.x || h.y + h.d < o.y || o.y + o.d < h.y, `${t.name}: house ${i} and the one at ${o.x}, ${o.y}`)
      for (let y = h.y; y < h.y + h.d; y++) for (let x = h.x; x < h.x + h.w; x++) assert.ok(a.blocked[y * a.w + x] === SOLID && a.level[y * a.w + x] === 1, `${t.name}: house ${i} at ${x}, ${y}`)
      assert.ok(!a.props.some(p => p.x > h.x && p.x < h.x + h.w && p.y > h.y && p.y < h.y + h.d), `${t.name}: something stands in house ${i}`)
    })
  }
})

test('neighbors of a land differ: no two towns in a row are known for the same, and every other one lies the other way about', () => {
  const by = new Map<number, string[]>()
  for (const t of towns()) by.set(t.region, [...(by.get(t.region) ?? []), makeTown(t).sites.find(s => s.piece === 'boast')!.name])
  assert.equal(by.size, 9)
  for (const [land, names] of by) for (let i = 1; i < names.length; i++) assert.notEqual(names[i], names[i - 1], `land ${land}`)
  const all = BOASTS.flat().map(b => b.name)
  assert.equal(new Set(all).size, all.length)
  assert.equal(WARES.length, BOASTS.length)
})

test('the way out can only be left by the way out, and there is room to stand about the square', () => {
  for (const t of towns()) {
    const a = makeTown(t), open = trodden(a), out = a.sites.find(s => s.kind === 'exit')!
    for (let x = 0; x < a.w; x++) if (Math.abs(x + 0.5 - out.x) > 1) assert.ok(!open[Math.floor(out.y) * a.w + x], `${t.name}: past the way out at ${x}`)
    assert.ok(spotsNear(a, a.square!.x, a.square!.y, 8).length > 30, t.name)
  }
})
