import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, rises, type Site, SOLID, tileAt } from '../src/world/area.ts'
import { pieceArt } from '../src/art/pieces/index.ts'
import { ODDS } from '../src/art/stores/odds/index.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { splendorOf, type Splendor } from '../src/world/shop.ts'
import { build, enter, roomAt, type Shop } from '../src/world/shops/house.ts'
import { LANDS } from '../src/world/shops/lands/index.ts'
import { scenes } from '../src/world/shops/scenes.ts'
import { SLOTS } from '../src/world/shops/slots.ts'
import { shopOf, townOf } from '../src/world/shops/stores.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until } from './field.ts'

// The card shops of several rooms: whatever a land tells of them, everything in them has to be gone up to, and every room and story to be entered and left.

const WORLDS = [7, 1, 2, 23, 42, 1234], made = new Map<number, Area>(), worldOf = (seed: number) => made.get(seed) ?? made.set(seed, makeOverworld(seed)).get(seed)!, DOOR = { id: 0, kind: 'door', name: 'Card Shop', region: 0, x: 0, y: 0, ex: 0, ey: 0, v: 0 } as Site
const townsOf = (w: Area) => w.sites.filter(s => s.kind === 'town')

/** A shop drawn with letters, for whoever has to find out what is wrong with it. */
export function plan(shop: Shop): string {
  const a = enter(shop, DOOR, 'x'), rows = Array.from({ length: a.h }, (_, y) => Array.from({ length: a.w }, (_, x) => (a.blocked[y * a.w + x] === SOLID ? '#' : '.')))
  shop.furniture.forEach(({ on: [x0, y0, x1, y1] }, n) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) rows[y][x] = String.fromCharCode(n < 26 ? 97 + n : 39 + n) })
  const say = (list: { x: number; y: number }[], c: string) => { for (const s of list) rows[Math.floor(s.y)][Math.floor(s.x)] = c }
  if (shop.stairs) for (let y = shop.stairs.y0; y <= shop.stairs.y1; y++) for (const x of [shop.stairs.x0, shop.stairs.x1]) rows[y][x] = '='
  say(shop.chairs, '1'); say(shop.seats, '2'); say(shop.about, '3'); say(shop.kids, '4'); say([shop.marshal], '5'); say([shop.keeper, ...(shop.hand ? [shop.hand] : [])], '6')
  return rows.map(r => r.join('')).join('\n') + '\n' + shop.furniture.map((f, n) => `${String.fromCharCode(n < 26 ? 97 + n : 39 + n)} ${f.piece}`).join(', ')
}

/** Everything that is wrong with a shop, as far as it is to be seen from its plan. */
function wrong(shop: Shop): string[] {
  const a = enter(shop, DOOR, 'x'), { w, h } = a, bad: string[] = [], seen = new Uint8Array(w * h), todo = [tileAt(a, a.start.x, a.start.y)]
  while (todo.length) {
    const k = todo.pop()!, x = k % w, y = Math.floor(k / w)
    if (seen[k] || a.blocked[k]) continue
    seen[k] = 1
    for (const [u, v] of [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]]) if (u >= 0 && v >= 0 && u < w && v < h && !rises(a, x + 0.5, y + 0.5, u, v)) todo.push(v * w + u)
  }
  const free = (what: string, x: number, y: number) => { if (!seen[tileAt(a, x, y)]) bad.push(`${what} is out of reach at ${x.toFixed(1)}, ${y.toFixed(1)}`) }
  shop.furniture.forEach((f, n) => {
    if (f.use) {
      free(f.piece, f.use.from[0], f.use.from[1])
      const off = Math.hypot(f.use.from[0] - f.at[0], f.use.from[1] - f.at[1])
      if (off > f.use.reach - 0.08) bad.push(`${f.piece} is ${off.toFixed(2)} from where it is looked at, and its reach ${f.use.reach}`)
    }
    if (!shop.rooms.some(r => f.on[0] > r.x && f.on[2] < r.x + r.w - 1 && f.on[1] > r.y && f.on[3] < r.y + r.h - 1)) bad.push(`${f.piece} stands in a wall`)
    shop.furniture.slice(n + 1).forEach(o => { if (f.on[0] <= o.on[2] && o.on[0] <= f.on[2] && f.on[1] <= o.on[3] && o.on[1] <= f.on[3]) bad.push(`${f.piece} and ${o.piece} stand in one place`) })
  })
  for (const o of shop.about) free('somebody', o.x, o.y)
  for (const o of [shop.marshal, ...shop.kids]) if (![[0, 1], [0, -1], [1, 0], [-1, 0]].some(([u, v]) => seen[tileAt(a, o.x + u, o.y + v)])) bad.push(`somebody can't be talked to at ${o.x.toFixed(1)}, ${o.y.toFixed(1)}`)
  for (const c of shop.chairs) free('below a chair', c.x, c.y + 1)
  for (const g of shop.gaps) for (let y = g.y0; y <= g.y1; y++) for (const x of [g.x - 1, g.x, g.x + 1]) free('a doorway', x + 0.5, y + 0.5)
  if (shop.stairs) for (const x of [shop.stairs.x0, shop.stairs.x1]) { free('the head of the stairs', x + 0.5, shop.stairs.y0 - 0.5); free('the foot of the stairs', x + 0.5, shop.stairs.y1 + 1.5) }
  for (let y = shop.h - 3; y < shop.h - 1; y++) free('before the door', shop.door + 0.5, y + 0.5)
  for (const r of shop.rooms) if (!seen.some((s, k) => s && k % w > r.x && k % w < r.x + r.w - 1 && Math.floor(k / w) > r.y && Math.floor(k / w) < r.y + r.h - 1)) bad.push(`the ${r.name} can't be entered`)
  for (const s of Object.keys(SLOTS)) if (shop.furniture.filter(f => f.piece === `store ${s}`).length !== 1) bad.push(`there isn't one ${s}`)
  if (shop.chairs.length !== 4) bad.push('there aren’t four chairs')
  if (shop.seats.length + shop.about.length < 7) bad.push(`there are only ${shop.seats.length + shop.about.length} places for people`)
  for (const g of shop.gaps) for (const o of [...shop.chairs, ...shop.seats, ...shop.about, ...shop.kids, shop.marshal]) if (Math.abs(o.x - g.x - 0.5) < 1.5 && o.y > g.y0 && o.y < g.y1 + 1) bad.push(`somebody stands in a doorway at ${o.x.toFixed(1)}, ${o.y.toFixed(1)}`)
  const all = [shop.keeper, shop.marshal, ...shop.chairs, ...shop.seats, ...shop.about, ...shop.kids]
  all.forEach((p, i) => all.slice(i + 1).forEach(q => { if (Math.hypot(p.x - q.x, p.y - q.y) < 0.6) bad.push(`two stand at ${p.x.toFixed(1)}, ${p.y.toFixed(1)}`) }))
  // Whatever a land draws by its moving parts alone (render/insides/stores.ts) has no looks of its own.
  for (const { piece } of shop.furniture) if (piece !== 'tide gondola') { if (piece.startsWith('odd ')) { if (!ODDS[piece.slice(4)]) bad.push(`${piece} has no looks`) } else try { pieceArt(piece) } catch { bad.push(`${piece} has no looks`) } }
  return [...new Set(bad)]
}

for (const [land, tell] of LANDS.entries()) test(`every shop that land ${land} can tell is sound: each town of six worlds, and as if it were plainer or grander`, () => {
  for (const seed of WORLDS) {
    const world = worldOf(seed), store = scenes()
    for (const t of townsOf(world).filter(o => o.region === land)) for (const as of [undefined, 0, 1, 2, 3] as (Splendor | undefined)[]) {
      const shop = as === undefined ? shopOf(world, t) : build(tell(townOf(world, t, as)), townOf(world, t, as), store), bad = wrong(shop), n = as ?? splendorOf(world, t)
      assert.deepEqual(bad, [], `world ${seed}, town ${t.id}, splendor ${n}\n${plan(shop)}`)
      assert.equal(shop.rooms.length, [2, 3, 3, 4][n]); assert.equal(new Set(shop.rooms.map(r => r.level)).size, n > 1 ? 2 : 1)
    }
  }
})

const still = { x: 0, y: 0 }
/** In the first shop of a land that is this grand, in whichever of the worlds has one. */
function inside(land: number, grand: Splendor): Sim | null {
  for (const seed of WORLDS) {
    const world = worldOf(seed), town = townsOf(world).find(t => t.region === land && splendorOf(world, t) === grand)
    if (!town) continue
    const sim = new Sim(seed, 4, world)
    sim.enterTown(town)
    sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && s.id === 0)!)
    until(sim, () => false, 0.3)
    return sim
  }
  return null
}
for (const land of LANDS.keys()) test(`one walks to everything in the shops of land ${land} however grand they are, up the stairs and down again, and out`, () => {
  for (const grand of [0, 1, 2, 3] as const) {
    const sim = inside(land, grand)
    if (!sim) continue
    const p = sim.player, { area } = sim, shop = area.shop!, lost: string[] = []
    for (const t of area.sites.filter(s => s.kind === 'thing')) {
      sim.speech = null; sim.sinceReach = 9; sim.wants.length = 0
      sim.visit(t)
      if (until(sim, () => sim.speech?.of === t || sim.wants.length > 0, 25) === Infinity) lost.push(`${t.name} from ${p.x.toFixed(1)}, ${p.y.toFixed(1)}`)
      sim.step(DT, still)
    }
    assert.deepEqual(lost, [], `${area.name}, ${grand}\n${plan(shop)}`)
    // From the middle of each room to that of every other, by a click on the floor.
    const kept = new Set<number>()
    for (const r of [...shop.rooms, ...[...shop.rooms].reverse()]) {
      const spots: [number, number][] = []
      for (let y = r.y + 1; y < r.y + r.h - 1; y++) for (let x = r.x + 1; x < r.x + r.w - 1; x++) if (!area.blocked[y * area.w + x] && !sim.actors.some(a => Math.hypot(a.x - x - 0.5, a.y - y - 0.5) < 0.9)) spots.push([x + 0.5, y + 0.5])
      const [x, y] = spots.sort((a, b) => Math.hypot(a[0] - r.x - r.w / 2, a[1] - r.y - r.h / 2) - Math.hypot(b[0] - r.x - r.w / 2, b[1] - r.y - r.h / 2))[0]
      sim.walkTo(x, y)
      assert.ok(until(sim, () => Math.hypot(p.x - x, p.y - y) < 0.6, 25) < 25, `${area.name}: to the ${r.name}, but ${p.x.toFixed(1)}, ${p.y.toFixed(1)}\n${plan(shop)}`)
      assert.equal(roomAt(shop, p.x, p.y).name, r.name)
      until(sim, () => false, 0.5)
      // A game that is saved here is taken up here.
      if (kept.has(r.level)) continue
      kept.add(r.level)
      const again = new Sim(sim.world.seed ?? 7, 4, sim.world, { from: JSON.parse(JSON.stringify(sim.snapshot())) })
      assert.ok(Math.hypot(again.player.x - p.x, again.player.y - p.y) < 0.3 && Math.abs(again.player.z) < 0.05, `${area.name}: saved in the ${r.name}`)
    }
    const out = area.sites.find(s => s.kind === 'exit')!
    sim.walkTo(out.x, out.y - 1)
    until(sim, () => Math.hypot(p.x - out.x, p.y - out.y + 1) < 0.4, 25)
    assert.ok(until(sim, () => sim.area.kind === 'town', 4, () => ({ x: 0, y: 1 })) < 4, `${area.name}: out`)
  }
})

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
