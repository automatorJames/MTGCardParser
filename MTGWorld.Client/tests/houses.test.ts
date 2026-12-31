import assert from 'node:assert/strict'
import { test } from 'node:test'
import { buildHouse } from '../src/art/houses/build.ts'
import { streetOf } from '../src/art/houses/index.ts'
import { MANNERS } from '../src/art/houses/street.ts'
import type { Splendor } from '../src/world/shop.ts'
import { makeTown } from '../src/world/town.ts'
import { worldSeven } from './field.ts'

// As grand as they come, one after another, so that every outline of a shop is built in several sizes.
const towns = worldSeven().sites.filter(s => s.kind === 'town').map((s, i) => makeTown(s, (i % 4) as Splendor))

test('no two houses of a town are alike: not in outline, and not in the color of the roof for as many as there are colors', () => {
  for (const a of towns) {
    const all = streetOf(a)
    assert.equal(all.length, 9)
    assert.equal(new Set(all.map(l => l.form)).size, 9, `${a.name}: ${all.map(l => l.form)}`)
    assert.equal(new Set(all.slice(0, 6).map(l => String(l.roof))).size, 6, a.name)
    assert.ok(all.every(l => new Set(l.extras).size === l.extras.length), a.name)
  }
})

test('a house looks the same each time, as the land builds, and a land\u2019s towns are not all of the same homes', () => {
  for (const a of towns) { const { name, seed, region } = a, again = makeTown({ ...worldSeven().sites.find(s => s.name === name)! }); assert.equal(again.seed, seed); assert.deepEqual(streetOf(again), streetOf(a)); for (const n of [3, 6, 7]) assert.ok(MANNERS[region[0]].homes.includes(streetOf(a)[n].form)) }
  const homes = new Map<number, Set<string>>()
  for (const a of towns) homes.set(a.region[0], (homes.get(a.region[0]) ?? new Set()).add(streetOf(a).filter((_, n) => [3, 6, 7].includes(n)).map(l => l.form).sort().join()))
  assert.ok([...homes.values()].filter(s => s.size > 1).length >= 5)
})

test('every house keeps to its ground but for its eaves, has its way in clear, and is no more to draw than it should be', () => {
  let most = 0, shops = 0, sum = 0, count = 0
  for (const a of towns) a.houses.forEach((h, n) => {
    const look = streetOf(a)[n], { model, smoke } = buildHouse(h, look), what = `${a.name} ${n}: ${look.form} ${look.way} ${look.extras}`
    let tris = 0
    for (const { pos } of model.parts.values()) {
      tris += pos.length / 9
      for (let i = 0; i < pos.length; i += 3) {
        const [x, y, z] = [pos[i], pos[i + 1], pos[i + 2]]
        assert.ok(Number.isFinite(x + y + z), what)
        // What is over people's heads may stand out a little.
        const out = y > 1 ? 0.65 : 0.12, before = n ? Math.min(out, 0.3) : out
        assert.ok(x > -out && x < h.w + out && z > -out && z < h.d + before + 0.02, `${what}: ${[x, y, z].map(v => v.toFixed(2))}`)
        assert.ok(y > -1.4 && y < (n ? 5.6 : 10), `${what}: ${y}`)
      }
    }
    for (const [x, y, z] of smoke) assert.ok(x > 0 && x < h.w && z > 0 && z < h.d && y > 1.5, what)
    if (n) most = Math.max(most, tris); else shops = Math.max(shops, tris)
    sum += tris; count++
  })
  console.log(`triangles: ${Math.round(sum / count)} a house, ${most} at most, ${shops} the shops`)
  assert.ok(most < 4500, `${most}`)
  assert.ok(shops < 9500, `${shops}`)
})

test('who lives in a cottage can be told from outside', () => {
  const a = towns[0], h = a.houses[6], plain = streetOf(a)[6], bare = JSON.stringify([...buildHouse(h, { ...plain, extras: [] }).model.parts.values()].map(p => p.pos.length))
  for (const owner of ['Clockmaker', 'Gardener', 'Kite Maker', 'Plumber', 'Mapmaker', 'Nurse', 'Librarian', 'Baker', 'Musician', 'Cat Keeper', 'Stargazer', 'Boat Builder', 'Painter', 'Hen Keeper', 'Cook'])
    assert.notEqual(JSON.stringify([...buildHouse(h, { ...plain, extras: [], owner }).model.parts.values()].map(p => p.pos.length)), bare, owner)
})
