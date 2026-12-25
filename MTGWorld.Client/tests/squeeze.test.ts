import assert from 'node:assert/strict'
import { test } from 'node:test'
import { GROWTH, SOLID, tileAt } from '../src/world/area.ts'
import { type Actor, Sim } from '../src/world/sim.ts'
import { DT, field, gap, until } from './field.ts'

/** A courier at the end of a blind alley three tiles long, walled so thick with something, and the player at the mouth of it. */
function alley(what: number, thick = 2): { sim: Sim; a: Actor } {
  const sim = field(), g = sim.world, p = sim.player
  for (let y = 80 - thick; y <= 80 + thick; y++) for (let x = 82; x <= 85 + thick; x++) if (y !== 80 || x > 85) g.blocked[y * g.w + x] = what
  const a = sim.spawn('flee', 84.5, 80.5, 1, 4)
  a.mood = 'flee'; a.timer = 9; a.nerve = 99
  p.x = 81; sim.grace = 0
  return { sim, a }
}
/** Goes straight for it, as far as anything lets one. */
const after = (sim: Sim, a: Actor) => () => { const d = gap(sim, a) || 1; return { x: (a.x - sim.player.x) / d, y: (a.y - sim.player.y) / d } }

test('a cornered courier forces its way through trees and gets clean away', () => {
  for (const thick of [1, 2, 3]) {
    const { sim, a } = alley(GROWTH, thick), g = sim.world
    let went = false
    until(sim, () => { went ||= a.mood === 'squeeze'; assert.equal(sim.encounter, null, `${thick} thick: caught`); return went && a.mood !== 'squeeze' }, 8, after(sim, a))
    assert.ok(went && a.mood !== 'squeeze', `${thick} thick: ${a.mood}`)
    assert.ok(!g.blocked[Math.floor(a.y) * g.w + Math.floor(a.x)], 'and comes out on open ground')
    assert.ok(gap(sim, a) > 1.5, `only ${gap(sim, a)} off`)
    assert.ok(sim.player.x < 86, 'where the player can not follow')
  }
})

test('it shows the struggle, and is slower in the thick of it than on open ground', () => {
  const { sim, a } = alley(GROWTH, 3)
  sim.happenings = []
  until(sim, () => a.mood === 'squeeze', 4, after(sim, a))
  const from = [a.x, a.y], t = until(sim, () => a.mood !== 'squeeze', 8, after(sim, a))
  assert.ok(Math.hypot(a.x - from[0], a.y - from[1]) / t < 3.6)
  assert.ok(sim.happenings.filter(h => h.kind === 'wriggle').length > 4 && sim.happenings.some(h => h.kind === 'phew'))
})

test('buildings stop it as they stop anyone', () => {
  const { sim, a } = alley(SOLID)
  until(sim, () => { assert.notEqual(a.mood, 'squeeze'); return !!sim.encounter }, 6, after(sim, a))
  assert.equal(sim.encounter?.foe, a)
})

test('with open ground to run to, it just runs', () => {
  const sim = field(), a = sim.spawn('flee', 83, 80.5, 1)
  a.mood = 'flee'; a.nerve = 99
  until(sim, () => { assert.notEqual(a.mood, 'squeeze'); return false }, 6, after(sim, a))
})

test('no other mob, nor the player, gets through', () => {
  const { sim, a } = alley(GROWTH), p = sim.player
  a.x = 110; a.y = 110; a.mood = 'idle'
  const m = sim.spawn('roam', 84.5, 80.5, 1)
  sim.grace = 99
  // The player is led round the wood, but not through it.
  let through = false
  until(sim, () => { m.mood = 'home'; m.hx = 95; m.hy = 80.5; m.timer = 9; through ||= sim.area.blocked[tileAt(sim.area, p.x, p.y)] === GROWTH; return false }, 4, () => ({ x: 1, y: 0 }))
  assert.ok(m.x < 86 && !through)
})

test('in the woods of a real world, couriers under chase are never left stuck', () => {
  let squeezed = 0, chases = 0
  for (let seed = 1; seed <= 5; seed++) {
    const sim = new Sim(seed, 4), g = sim.world, p = sim.player
    sim.mobs.length = 0
    // Clearings with woods close about them.
    const spots: number[] = []
    for (let k = g.w * 12; k < g.w * (g.h - 12) && spots.length < 6; k += 7) {
      const x = k % g.w
      if (x < 12 || x > g.w - 12 || [-1, 0, 1].some(u => g.blocked[k + u] || g.hurdle[k + u])) continue
      let n = 0
      for (let v = -3; v <= 3; v++) for (let u = -3; u <= 3; u++) if (g.blocked[k + v * g.w + u] === GROWTH) n++
      if (n > 15) { spots.push(k); k += g.w * 6 }
    }
    for (const k of spots) {
      sim.mobs.length = 0
      Object.assign(p, { x: (k % g.w) - 0.5, y: Math.floor(k / g.w) + 0.5, z: 0, vx: 0, vy: 0, vz: 0, mood: 'idle' })
      const a = sim.spawn('flee', p.x + 2, p.y, 1)
      a.mood = 'flee'; a.nerve = 99; sim.grace = 0; sim.shield = 0; sim.encounter = null
      chases++
      let was = 0
      until(sim, () => { if (a.mood === 'squeeze') was += DT; else was = 0; assert.ok(was < 7, `seed ${seed}: stuck at ${a.x}, ${a.y}`); squeezed += a.mood === 'squeeze' ? 1 : 0; return !!sim.encounter }, 8, after(sim, a))
      if (sim.encounter) sim.dismiss()
    }
  }
  assert.ok(chases >= 10 && squeezed > 0, `${chases} chases, ${squeezed} steps squeezing`)
})
