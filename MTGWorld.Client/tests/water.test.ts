import assert from 'node:assert/strict'
import { test } from 'node:test'
import { WATER } from '../src/world/area.ts'
import { type Antic, type Sim, SURFACE, WALK } from '../src/world/sim.ts'
import { DT, field, gap, until } from './field.ts'

const still = { x: 0, y: 0 }, east = () => ({ x: 1, y: 0 })
/** A river running north to south, so many tiles wide, two tiles east of the player. */
function river(wide: number): Sim {
  const sim = field(), a = sim.world
  for (let y = 0; y < a.h; y++) for (let x = 82; x < 82 + wide; x++) { a.level[y * a.w + x] = 0; a.blocked[y * a.w + x] = WATER }
  return sim
}

test('the player walks into water with a splash, wades at half speed waist-deep, and gets out on the far side only by jumping', () => {
  const sim = river(6), p = sim.player
  sim.happenings = []
  until(sim, () => sim.wading && sim.grounded(p), 3, east)
  assert.ok(sim.happenings.some(h => h.kind === 'splash'))
  assert.ok(SURFACE - p.z > 0.5 && SURFACE - p.z < 0.75, `${SURFACE - p.z} deep`)
  until(sim, () => false, 0.8, east)
  assert.ok(Math.abs(p.vx - WALK / 2) < 0.1, `wades at ${p.vx}`)
  until(sim, () => false, 4, east)
  assert.ok(sim.wading && p.x < 88, `walked out, to ${p.x}`)
  sim.jump(); sim.step(DT, east())
  assert.ok(until(sim, () => p.x > 88.6 && sim.grounded(p), 1.4, east) < 1.4, `stuck at ${p.x}`)
  assert.equal(p.z, 0)
})

test('a narrow river can be jumped from bank to bank, and a wide one is jumped into', () => {
  for (const [wide, dry] of [[1, true], [2, true], [5, false]] as const) {
    const sim = river(wide), p = sim.player
    until(sim, () => p.x > 81.6, 3, east)
    sim.happenings = []
    sim.jump()
    sim.step(DT, east())
    until(sim, () => sim.grounded(p), 2, east)
    assert.equal(sim.wading, !dry, `${wide} wide`)
    const splash = sim.happenings.find(h => h.kind === 'splash')
    assert.equal(!splash, dry)
    if (splash) assert.ok(splash.force > 5, `only ${splash.force}`)
  }
})

test('one can jump about in the water', () => {
  const sim = river(6), p = sim.player
  until(sim, () => sim.wading && sim.grounded(p), 3, east)
  until(sim, () => false, 0.3)
  sim.jump(); sim.step(DT, still)
  let top = -1
  until(sim, () => { top = Math.max(top, p.z); return sim.grounded(p) }, 2)
  assert.ok(top > SURFACE && sim.wading)
  // It is no quicker than wading.
  let fastest = 0
  const from = p.x
  until(sim, () => { if (sim.grounded(p)) sim.jump(); fastest = Math.max(fastest, p.vx); return false }, 1.2, east)
  assert.ok(sim.wading && fastest <= WALK / 2 + 0.05 && p.x - from < 1.2 * WALK / 2 + 0.05, `at ${fastest}`)
})

test('a click across a river, or in it, is walked to', () => {
  for (const x of [84.5, 95.5]) {
    const sim = river(6), p = sim.player
    sim.walkTo(x, 80.5)
    assert.ok(until(sim, () => !sim.path.length, 12) < 12)
    assert.ok(Math.abs(p.x - x) < 0.2, `at ${p.x} for ${x}`)
  }
})

/** A mob that has run up to the bank after a player who stands in the river. */
function thwarted() {
  const sim = river(9), p = sim.player
  until(sim, () => p.x > 85, 4, east)
  until(sim, () => false, 0.4)
  const a = sim.spawn('roam', 79, 80.5, 1)
  a.traits!.pace = 0.9; a.traits!.sight = 30
  a.mood = 'chase'
  return { sim, a, p }
}

test('no mob follows into the water or gets hold of one who is in it', () => {
  const { sim, a } = thwarted()
  until(sim, () => { assert.ok(a.x < 82); assert.equal(sim.encounter, null); return false }, 8)
})

test('a mob that can get no nearer to a player standing still fumes on the spot, with hops among other antics', () => {
  const { sim, a } = thwarted()
  assert.ok(until(sim, () => a.mood === 'fume', 5) < 5)
  const x = a.x, y = a.y, antics = new Set<Antic>()
  let hops = 0, up = false
  until(sim, () => { antics.add(a.antic); if (a.z > 0.05 && !up) hops++; up = a.z > 0.05; return false }, 20)
  assert.equal(a.mood, 'fume')
  assert.ok(Math.hypot(a.x - x, a.y - y) < 0.55)
  assert.equal(antics.size, 5)
  assert.ok(hops >= 3, `${hops} hops`)
})

test('it gives chase again the moment the player moves', () => {
  const { sim, a } = thwarted()
  until(sim, () => a.mood === 'fume', 5)
  assert.ok(until(sim, () => a.mood === 'chase', 1, () => ({ x: 0, y: 1 })) < 0.2)
  until(sim, () => false, 1.5, () => ({ x: 0, y: 1 }))
  assert.equal(a.mood, 'chase')
  assert.ok(a.y > 81.5, 'and keeps up along the bank')
})

test('a mob with a clear way to a player standing still never fumes, however slow', () => {
  const sim = field(), a = sim.spawn('roam', 74, 80.5, 1)
  a.traits!.pace = 0.3; a.traits!.sight = 30
  a.mood = 'chase'; sim.grace = 0
  assert.ok(until(sim, () => { assert.notEqual(a.mood, 'fume'); return !!sim.encounter }, 12) < 12, `${gap(sim, a)} off`)
})
