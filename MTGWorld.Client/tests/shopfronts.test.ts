import assert from 'node:assert/strict'
import { test } from 'node:test'
import { buildHouse } from '../src/art/houses/build.ts'
import { EMBLEMS } from '../src/art/houses/emblems.ts'
import { streetOf } from '../src/art/houses/index.ts'
import { outlineOf, OUTLINES } from '../src/art/houses/shops.ts'
import { hangSign, paintSign } from '../src/art/houses/signs.ts'
import { Builder } from '../src/art/houses/kit.ts'
import { tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import type { Splendor } from '../src/world/shop.ts'
import { signOf, STORES } from '../src/world/shops/names.ts'
import { storeOf } from '../src/world/talk/who.ts'
import { makeTown, trodden } from '../src/world/town.ts'
import { PLANS } from '../src/world/towns/plans.ts'

const SEEDS = [7, 1, 2, 3, 4, 5, 11, 19, 23, 42, 77, 1234]
const worlds = SEEDS.map(seed => ({ seed, world: makeOverworld(seed) })), townsOf = (n: number) => worlds[n].world.sites.filter(s => s.kind === 'town')

test('every card shop of a world has a name of its own and a sign unlike any other, with an emblem there is', () => {
  for (const [n, { seed, world }] of worlds.entries()) {
    const names = townsOf(n).map(t => storeOf(world, t).name), signs = townsOf(n).map(t => signOf(t.region, t.which!, t.name))
    assert.equal(new Set(names).size, names.length, `world ${seed}`)
    assert.deepEqual(signs.map(s => s.name), names)
    assert.equal(new Set(signs.map(s => [s.shape, s.board, s.rim, s.ink, s.emblem, s.letters].join())).size, signs.length, `world ${seed}`)
  }
  for (const s of STORES.flat()) { assert.ok(s.emblem in EMBLEMS, s.name); assert.ok(s.name.length <= 22, s.name) }
})

test('the name fits its board, and the board the house, with letters large enough to be read from the square', () => {
  for (const [region, all] of STORES.entries()) for (const s of all) {
    const p = paintSign({ ...s, ink: '#ff00fe' }), hung = hangSign(new Builder(region, () => 0.5), p, 0, 0, 0, 4.6, p.h > 38 ? 2.1 : 1.55)
    assert.ok(hung.w <= 4.61 && hung.h <= 2.11, s.name)
    assert.ok(hung.k > 0.033, `${s.name}: ${hung.k}`)
    // Whatever is written is on the board: all round its ink there is something of it.
    const ink = [255, 0, 254], at = (x: number, y: number) => p.at[y * p.w + x]
    let written = 0
    for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (at(x, y)?.every((v, i) => Math.abs(v - ink[i]) < 2)) { written++; assert.ok(x > 0 && y > 0 && x < p.w - 1 && y < p.h - 1 && at(x - 1, y) && at(x + 1, y) && at(x, y - 1) && at(x, y + 1), `${s.name}: written over the edge at ${x}, ${y}`) }
    assert.ok(written > 30, s.name)
  }
})

test('the shop has another place in each town of a land, and neither place nor outline is that of the nearest other', () => {
  for (const [region, plan] of PLANS.entries()) { assert.equal(plan.stands.length, 5); assert.equal(plan.lots.length, 8); assert.equal(new Set(OUTLINES[region]).size, 5) }
  for (const [n, { seed }] of worlds.entries()) for (let region = 0; region < PLANS.length; region++) {
    const towns = townsOf(n).filter(t => t.region === region)
    if (towns.length > 1) assert.ok(new Set(towns.map(t => t.stand)).size >= Math.min(5, towns.length) - 1, `world ${seed}, land ${region}`)
    for (const t of towns) {
      const near = towns.filter(o => o !== t).sort((p, q) => Math.hypot(p.x - t.x, p.y - t.y) - Math.hypot(q.x - t.x, q.y - t.y))[0]
      if (near) assert.notEqual(t.stand, near.stand, `world ${seed}: ${t.name} and ${near.name}`)
    }
    for (let i = 1; i < 25; i++) assert.notEqual(outlineOf(region, i), outlineOf(region, i - 1))
  }
})

test('the shop is wider, deeper and taller than any other house of its town, however grand it is, and nothing stands before it', () => {
  for (const t of townsOf(0)) for (const splendor of [0, 1, 2, 3] as Splendor[]) {
    const a = makeTown(t, splendor), [shop, ...others] = a.houses, looks = streetOf(a), open = trodden(a), front = shop.y + shop.d
    assert.equal(shop.splendor, splendor)
    const tall = a.houses.map((h, n) => Math.max(...[...buildHouse(h, looks[n]).model.parts.values()].map(p => { let y = 0; for (let i = 1; i < p.pos.length; i += 3) y = Math.max(y, p.pos[i]); return y })))
    for (const [i, h] of others.entries()) {
      assert.ok(shop.w > h.w && shop.d > h.d, `${t.name}: ${i + 1}`)
      assert.ok(tall[0] > tall[i + 1], `${t.name} ${splendor}: ${looks[i + 1].form} is ${tall[i + 1]}, the shop ${tall[0]}`)
      // Nor does the roof of a house to the south hide the door, or the shop the door of a house to the north.
      if (Math.abs(h.x + h.w / 2 - shop.x - shop.w / 2) < 2) assert.ok(h.y < front || h.y - front > 5, `${t.name}: ${i + 1} stands before the shop`)
      const door = a.sites[i + 1]; if (door.ex > shop.x - 0.5 && door.ex < shop.x + shop.w + 0.5) assert.ok(door.ey > shop.y || shop.y - door.ey > 4, `${t.name}: the shop hides door ${i + 1}`)
    }
    for (const s of a.sites) assert.ok(open[tileAt(a, s.ex, s.ey)], `${t.name} ${splendor}: ${s.name} can\u2019t be got to`)
  }
})
