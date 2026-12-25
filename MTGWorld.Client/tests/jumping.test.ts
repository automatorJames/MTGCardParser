import assert from 'node:assert/strict'
import { test } from 'node:test'
import { gapAt, Ground, Hurdle } from '../src/world/area.ts'
import { Sim } from '../src/world/sim.ts'
import { worldSeven } from './field.ts'

const DT = 1 / 60

/** Every barrier lying across a road, with the way the road runs. */
function barriers(sim: Sim) {
  const { hurdle, ground, w } = sim.world, road = (k: number) => (ground[k] === Ground.Road || ground[k] === Ground.Bridge) && !hurdle[k]
  const all: { k: number; dx: number; dy: number }[] = []
  hurdle.forEach((u, k) => {
    if (!u || ground[k] === Ground.Natural || ground[k] === Ground.Sand) return
    if (road(k - 1) && road(k + 1)) all.push({ k, dx: 1, dy: 0 })
    else if (road(k - w) && road(k + w)) all.push({ k, dx: 0, dy: 1 })
    else assert.fail(`barrier at ${k % w}, ${(k / w) | 0} has no clear road either side`)
  })
  return all
}

test('worlds have barriers of both sorts, each with clear road before and after', () => {
  for (let seed = 1; seed <= 6; seed++) {
    const sim = new Sim(seed, 0), all = barriers(sim)
    const pits = all.filter(b => sim.world.hurdle[b.k] === Hurdle.Pit).length
    assert.ok(all.length >= 12 && pits >= 2 && pits < all.length, `seed ${seed}: ${all.length} barriers, ${pits} of them pits`)
  }
})

test('every barrier stops a walker, lets a jumper over, and is crossed unaided by one sent with a click', () => {
  const sim = new Sim(7, 0, worldSeven()), p = sim.player, { w } = sim.world
  sim.actors.length = 0
  // This takes longer than a day, and robbers would come.
  sim.held = 12
  for (const { k, dx, dy } of barriers(sim)) for (const way of [1, -1]) {
    const cx = (k % w) + 0.5, cy = ((k / w) | 0) + 0.5, ux = dx * way, uy = dy * way
    const past = () => (p.x - cx) * ux + (p.y - cy) * uy
    const place = () => { Object.assign(p, { x: cx - ux * 1.45, y: cy - uy * 1.45, z: 0, vx: 0, vy: 0, vz: 0, kx: 0, ky: 0, mood: 'idle' }) }
    const name = `barrier at ${cx}, ${cy} going ${ux}, ${uy}`
    place()
    let waded = false
    for (let t = 0; t < 1; t += DT) { sim.step(DT, { x: ux, y: uy }); waded ||= sim.wading }
    // Missing planks only drop the player into the water, which they can wade.
    if (gapAt(sim.world, cx, cy)) assert.ok(waded, `${name}: not in the water`)
    else assert.ok(past() < 0, `${name}: walked across`)
    place()
    for (let t = 0; t < 1; t += DT) { if (past() > -0.95 && past() < -0.6) sim.jump(); sim.step(DT, { x: ux, y: uy }) }
    assert.ok(past() > 0.5 && p.z < 0.9, `${name}: jumped only to ${past()}`)
    place()
    sim.walkTo(cx + ux * 1.4, cy + uy * 1.4)
    for (let t = 0; t < 4 && past() < 1.2; t += DT) sim.step(DT, { x: 0, y: 0 })
    assert.ok(past() > 1, `${name}: a click got only to ${past()}`)
  }
})

test('who falls into a pit is set back where they jumped from', () => {
  const sim = new Sim(7, 0, worldSeven()), p = sim.player, a = sim.world
  sim.actors.length = 0
  a.blocked.fill(0); a.hurdle.fill(0); a.ground.fill(0); a.level.fill(1); a.region.fill(3)
  for (let y = 78; y < 83; y++) for (let x = 82; x < 86; x++) a.hurdle[y * a.w + x] = Hurdle.Pit
  p.x = 81; p.y = 80.5
  sim.step(DT, { x: 0, y: 0 })
  sim.jump()
  let fell = false
  for (let t = 0; t < 1.6; t += DT) { sim.step(DT, { x: fell ? 0 : 1, y: 0 }); fell ||= sim.player.mood === 'fallen' }
  assert.ok(fell)
  assert.ok(p.x < 82 && p.z === 0 && p.mood !== 'fallen', `at ${p.x}, ${p.z}, ${p.mood}`)
})
