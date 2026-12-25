import assert from 'node:assert/strict'
import { test } from 'node:test'
import { GROWTH, type PropType } from '../src/world/area.ts'
import { OOF, Sim } from '../src/world/sim.ts'
import { DT, field, until } from './field.ts'

/** The player two tiles west of something that fills a tile. */
function before(type: PropType) {
  const sim = field(), w = sim.world, p = sim.player
  w.blocked[80 * w.w + 84] = GROWTH
  w.props.push({ type, x: 84.5, y: 80.5, v: 0.3, region: 0 })
  Object.assign(p, { x: 82, y: 80.5 })
  return { sim, p }
}
const east = () => ({ x: 1, y: 0 }), seen = (sim: Sim, kind: string) => sim.happenings.some(h => h.kind === kind)

test('jumping at a rock too big for it throws the player back, and they are soon up again', () => {
  const { sim, p } = before('rock')
  until(sim, () => p.x > 82.9, 2, east)
  sim.jump()
  until(sim, () => sim.oof !== null, 1, east)
  assert.ok(seen(sim, 'oof'))
  const from = p.x, t = until(sim, () => sim.oof === null, 3, east)
  assert.ok(t > OOF * 0.9 && t < OOF + 0.3, `${t} s`)
  assert.ok(p.x < from - 0.4, `thrown back ${from - p.x}`)
  assert.equal(p.z, 0)
  assert.equal(p.facing, 0)
  sim.jump()
  assert.ok(p.vz > 0, 'and can jump again')
})

test('standing right against it will do as well', () => {
  const { sim, p } = before('cog')
  p.x = 83.7
  sim.jump()
  assert.ok(until(sim, () => sim.oof !== null, 1, east) < 1)
})

test('nothing of the kind comes of walking into it, jumping past it, jumping into a tree or away from it', () => {
  const never = (type: PropType, y: number, jump: boolean, way = east) => {
    const { sim, p } = before(type)
    p.y = y
    for (let i = 0; i < 3 / DT; i++) { if (jump && i % 40 === 20) sim.jump(); sim.step(DT, way()); assert.equal(sim.oof, null, `${type} at ${y}`) }
  }
  never('rock', 80.5, false)
  never('rock', 81.4, true)
  never('oak', 80.5, true)
  never('rock', 80.5, true, () => ({ x: -1, y: 0 }))
})

test('a jump goes as high however long it is made to last', () => {
  const high = (k: number) => {
    const sim = field(), p = sim.player
    sim.airs = n => n * k
    sim.jump()
    let top = 0
    const t = until(sim, () => { top = Math.max(top, p.z); return sim.grounded(p) }, 2)
    return { top, t }
  }
  const [a, b, c] = [0.88, 1, 1.27].map(high)
  assert.ok(Math.abs(a.top - b.top) < 0.05 && Math.abs(c.top - b.top) < 0.05, `${a.top} ${b.top} ${c.top}`)
  assert.ok(a.t < b.t && b.t < c.t && Math.abs(c.t / b.t - 1.27) < 0.06, `${a.t} ${b.t} ${c.t}`)
})

test('the mobs can be sent away, and come back as they were', () => {
  const sim = new Sim(5, 2), n = sim.mobs.length, first = sim.mobs[0]
  sim.peace(true); sim.peace(true)
  // But for the guardians, without whom the gates would stay shut.
  assert.equal(sim.actors.filter(a => !a.post?.startsWith('guardian/')).length, 0)
  assert.equal(sim.actors.length, 8)
  for (let i = 0; i < 60; i++) sim.step(DT, { x: 1, y: 0 })
  sim.peace(false)
  assert.equal(sim.mobs.length, n)
  assert.equal(sim.actors[0], first)
})
