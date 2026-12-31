import assert from 'node:assert/strict'
import { test } from 'node:test'
import { LANDS } from '../src/world/shops/lands/index.ts'
import { shopOf } from '../src/world/shops/stores.ts'
import { Sim } from '../src/world/sim.ts'
import { inside, townsOf, worldOf, WORLDS } from './shopland.ts'

test('every land has its shops looked at, in shops-1 to shops-5', () => assert.equal(LANDS.length, 9))

test('a game of before there were rooms in the shops, saved in one or in the hall that was behind the third door, begins at the door', () => {
  const sim = inside(0, 1)!, town = sim.town!
  Object.assign(sim.player, { x: 3.5, y: 3.5 })
  const { plan: _, ...old } = sim.snapshot(), shop = new Sim(7, 4, sim.world, { from: old })
  assert.ok(shop.area.shop && Math.hypot(shop.player.x - shop.area.start.x, shop.player.y - shop.area.start.y) < 0.5)
  const hall = new Sim(7, 4, sim.world, { from: { ...old, where: old.where.replace(/0$/, '2') } }), door = hall.area.sites.find(s => s.kind === 'door' && s.id === 2)!
  assert.equal(hall.town, town)
  assert.ok(hall.area.kind === 'town' && Math.hypot(hall.player.x - door.ex, hall.player.y - door.ey) < 1)
})

test('no two towns of a world have the same things in their shops, and there are children in some', () => {
  for (const seed of WORLDS) {
    const world = worldOf(seed), shops = townsOf(world).map(t => shopOf(world, t))
    assert.equal(new Set(shops.map(s => [...s.scenes].sort().join())).size, shops.length)
    const loud = shops.filter(s => s.kids.length).length / shops.length
    assert.ok(loud > 0.35 && loud < 0.9, `${loud}`)
  }
})
