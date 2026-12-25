import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../../art/pixels.ts'
import type { Dark } from '../../../world/dungeons/catacomb.ts'
import { hash2, rng } from '../../../world/rng.ts'
import { turnTo } from '../../../world/sim.ts'
import { candles } from './crypt.ts'
import type { Style } from './frame.ts'

// The black catacomb: as dark as can be, but for one small flame that goes on ahead, and the candles it leaves burning behind it
// on every ledge. In the walls are skulls, on shelves, by the hundred. They are all looking.

const BONE = hex('#e9dfc4'), STONE = hex('#4a4256'), WAX = hex('#f3e2b4'), INK = hex('#140d1c')

/** A skull that looks south, a little pleased about something. */
function skull(): Model {
  const m = new Model(), r = rng(5)
  m.soft(0, 0.16, -0.01, 0.135, 0.13, 0.14, BONE, r); m.box(-0.085, 0.015, -0.02, 0.17, 0.07, 0.13, lit(BONE, 0.9))
  for (const s of [-1, 1]) { m.soft(s * 0.055, 0.155, 0.115, 0.038, 0.042, 0.025, INK, r); m.soft(s * 0.1, 0.09, 0.07, 0.04, 0.03, 0.05, lit(BONE, 0.95), r) }
  m.tri([-0.018, 0.085, 0.137], [0.018, 0.085, 0.137], [0, 0.12, 0.132], INK)
  for (let i = 0; i < 4; i++) m.box(-0.07 + i * 0.037, 0.03, 0.108, 0.026, 0.035, 0.012, lit(BONE, 1.15))
  return m
}
function wisp(): Pixels {
  const p = new Pixels(26, 30)
  p.poly([[13, 1], [20, 13], [21, 21], [13, 28], [5, 21], [6, 12]], hex('#7ad8ff')); p.poly([[13, 7], [18, 16], [18, 22], [13, 26], [8, 22], [8, 15]], hex('#c8f4ff')); p.ellipse(13, 20, 4.4, 5, hex('#ffffff'))
  p.rect(10, 18, 2, 3, hex('#2a4a7a')); p.rect(15, 18, 2, 3, hex('#2a4a7a')); p.rect(12, 23, 3, 1, hex('#5a8ac0'))
  return p
}

export const catacomb: Style = {
  mood: { light: [96, 104, 168], sky: [66, 60, 104], bright: 0.13, fog: [5, 3, 9], haze: 0.05, mote: [160, 210, 255], moteFall: -0.03, motes: 0.25 },
  lantern: ['#ff9a5a', 2.6, 4.4],
  floor(p, kind) {
    const base = mix(STONE, hex('#6a5f78'), 0.35 + (kind % 3) * 0.12), split = kind % 4
    p.rect(0, 0, 16, 16, (x, y) => {
      if (x === 0 || y === 0 || (split === 1 && x === 8) || (split === 2 && y === 8)) return lit(base, 0.5)
      if (x === 1 || y === 1) return lit(base, 1.16)
      return hash2(x, y, kind) > 0.9 ? lit(base, 0.82) : base
    })
    // Somebody lies under some of them, and has had it written down.
    if (kind === 7) { p.rect(3, 4, 10, 9, lit(base, 0.86)); for (const [y, w] of [[6, 7], [8, 5], [10, 6]]) p.rect(4, y, w, 1, lit(base, 0.55)) }
    if (kind === 11) { p.ellipse(8, 7, 3.4, 3, lit(BONE, 0.62)); p.rect(6, 9, 5, 3, lit(BONE, 0.58)); p.rect(6, 6, 2, 2, INK); p.rect(9, 6, 2, 2, INK) }
  },
  wall: { side: lit(STONE, 0.9), cap: lit(STONE, 1.28), foot: lit(STONE, 0.6) },
  front(m, x, z, nth, _, s) {
    // Two shelves cut into the rock, with whoever is on them.
    if (nth % 5 === 0) { m.box(x + 0.32, 0, z, 0.36, 2.0, 0.2, lit(STONE, 1.05), 'brick'); m.box(x + 0.26, 1.92, z, 0.48, 0.14, 0.26, lit(STONE, 1.3)); return }
    for (const y of [0.42, 1.12]) { m.box(x + 0.04, y, z, 0.92, 0.56, 0.02, INK); m.box(x, y - 0.07, z, 1, 0.08, 0.26, lit(STONE, 1.3)); m.box(x, y + 0.54, z, 1, 0.06, 0.12, lit(STONE, 1.1)) }
    const heads = ((s as Skulls).heads ??= [])
    for (const y of [0.43, 1.13]) for (let u = 0; u < 3; u++) if (hash2(x * 3 + u, y * 10, 3) > 0.2) heads.push([x + 0.2 + u * 0.3, y, z + 0.1])
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'candles') { candles(m, x, z, r, s, hex('#5a5068'), 5); return }
    if (what === 'coffin') { m.box(x - 0.24, 0, z - 0.44, 0.48, 0.34, 0.84, hex('#5a4038')); m.box(x - 0.26, 0.34, z - 0.46, 0.52, 0.07, 0.88, hex('#76564a')); m.box(x - 0.03, 0.41, z - 0.3, 0.06, 0.02, 0.5, hex('#c8a850')); m.box(x - 0.13, 0.41, z - 0.16, 0.26, 0.02, 0.06, hex('#c8a850')); if (v > 0.5) { m.box(x + 0.17, 0.26, z + 0.1, 0.16, 0.05, 0.05, BONE); for (let i = 0; i < 3; i++) m.box(x + 0.33, 0.2 - i * 0.004, z + 0.085 + i * 0.03, 0.02, 0.09, 0.018, BONE) } return }
    // Bones, stacked by somebody tidy.
    for (let j = 0; j < 4; j++) for (let i = 0; i < 5 - j; i++) { const u = x - 0.3 + i * 0.15 + j * 0.075, y = 0.07 + j * 0.12; m.tube([u, y, z - 0.3], [u, y, z + 0.3], 0.045, 0.045, 6, lit(BONE, 0.8 + r() * 0.2)); for (const e of [-0.3, 0.3]) { m.soft(u - 0.035, y, z + e, 0.045, 0.045, 0.04, BONE, r); m.soft(u + 0.035, y, z + e, 0.045, 0.045, 0.04, BONE, r) } }
  },
  hole: { side: lit(STONE, 0.7), floor: hex('#06030a'), down: 2.6 },
  fountain: { stone: hex('#6e6480'), water: '#8ab8ff' },
  fit(s) {
    const t = s.d.trick as Dark, { kit, area } = s, { group } = kit, heads = (s as Skulls).heads ?? []
    const all = s.many(skull(), heads.length), yaw = heads.map(() => 0), at = new THREE.Matrix4(), q = new THREE.Quaternion(), one = new THREE.Vector3(1, 1, 1), pos = new THREE.Vector3()
    const size = heads.map(([x, , z]) => 0.86 + hash2(x * 7, z, 4) * 0.3), tilt = heads.map(([x, y]) => (hash2(x * 5, y * 9, 8) - 0.5) * 0.5)
    // Candles along the tops of the walls, a few to each.
    const spots: [number, number, number, number][] = []
    for (const w of s.walls) for (let n = 0; n < 2; n++) if (hash2(w.i, w.j, n + 30) > 0.5) spots.push([w.i + 0.25 + hash2(w.j, w.i, n) * 0.5, w.up, w.j + 0.3 + hash2(w.i, n, w.j) * 0.4, w.j * area.w + w.i])
    const stick = new Model(); stick.tube([0, 0, 0], [0, 0.16, 0], 0.05, 0.04, 6, WAX); stick.soft(0, 0.01, 0, 0.09, 0.03, 0.09, WAX, rng(3))
    const wax = s.many(stick, spots.length), tall = spots.map(([x, , z]) => 0.6 + hash2(x * 9, z * 9, 2) * 1.3)
    spots.forEach(([x, y, z], i) => { at.compose(pos.set(x, y, z), q.identity(), one.clone().set(1, tall[i], 1)); wax.setMatrixAt(i, at) })
    const flames = new THREE.InstancedMesh(s.flames.sheet, s.flames.pictures[0], Math.max(1, spots.length)); flames.frustumCulled = false; group.add(kit.keep(flames)); flames.count = spots.length
    // Light from those that have caught, a room's worth at a time and not from each.
    const lit_ = new Map<string, { k: number[] }>()
    for (const w of s.walls) { const key = `${w.i >> 2},${w.j >> 2}`; let o = lit_.get(key); if (!o) lit_.set(key, (o = { k: [] })); o.k.push(w.j * area.w + w.i) }
    for (const { k } of lit_.values()) { const x = k.reduce((n, c) => n + (c % area.w), 0) / k.length + 0.5, z = k.reduce((n, c) => n + Math.floor(c / area.w), 0) / k.length + 0.5; s.light(x, 1.7, z + 0.6, 5.5, '#ffa04a', sim => (k.some(c => (t.caught.get(c) ?? 1e9) < sim.time) ? 1 : 0)) }
    // Its king is alight himself.
    s.light(s.d.boss[0], 2.6, s.d.boss[1] + 1.3, 15, '#ffb56a', sim => (sim.actors.some(a => a.look === 'oldTallow') ? 1 : 0))
    const flame = s.sheet(wisp(), 0.62, 0.72), glow = s.sheet(halo(), 3.4, 3.4, { blending: THREE.AdditiveBlending, opacity: 0.42 }), light = new THREE.PointLight('#8fdcff', 15, 8.5, 1.1)
    flame.renderOrder = 3; glow.rotation.x = -Math.PI / 2; group.add(flame, glow, light)
    const big = one.clone()
    return {
      frame(sim, clock, dt) {
        const p = sim.player, chatters = sim.time - t.chatter < 1.4
        heads.forEach(([x, y, z], i) => {
          // They look round only slowly, and never when one is far enough off not to notice.
          const far = Math.hypot(p.x - x, p.y - z), want = far < 8 ? Math.max(-1.25, Math.min(1.25, Math.atan2(p.x - x, p.y - z))) : 0
          yaw[i] += Math.max(-dt * 2.4, Math.min(dt * 2.4, turnTo(yaw[i], want)))
          q.setFromEuler(new THREE.Euler(chatters && far < 9 ? -0.25 + Math.abs(Math.sin(clock * 24 + i)) * 0.3 : 0, yaw[i], tilt[i] * 0.6))
          at.compose(pos.set(x, y + (chatters && far < 9 ? Math.abs(Math.sin(clock * 24 + i)) * 0.03 : 0), z), q, big.setScalar(size[i])); all.setMatrixAt(i, at)
        })
        all.instanceMatrix.needsUpdate = true
        flames.material = s.flames.pictures[Math.floor(clock * 8) % 3]
        spots.forEach(([x, y, z, k], i) => { const since = sim.time - (t.caught.get(k) ?? 1e9), g = since > 0 ? Math.min(1, since * 3) * (0.26 + Math.sin(clock * 10 + i * 1.7) * 0.03) : 0; q.identity(); at.compose(pos.set(x, y + 0.13 * tall[i], z), q, big.set(Math.max(0.0001, g), Math.max(0.0001, g * 1.25), 1)); flames.setMatrixAt(i, at) })
        flames.instanceMatrix.needsUpdate = true
        const f = t.flame, bob = 0.85 + Math.sin(clock * 3.1) * 0.1 + (f.lingers > 0 && f.lingers < 3.2 ? Math.sin(clock * 16) * 0.12 : 0)
        flame.position.set(f.x, bob, f.y); flame.scale.set(1 + Math.sin(clock * 9) * 0.06, 1 + Math.sin(clock * 7) * 0.09, 1); light.position.set(f.x, bob + 0.5, f.y + 0.25); light.intensity = 14 + Math.sin(clock * 8.3) * 1.4; glow.position.set(f.x, 0.03, f.y)
      },
    }
  },
}
interface Skulls { heads?: [number, number, number][] }
function halo(): Pixels { const p = new Pixels(48, 48); p.rect(0, 0, 48, 48, (x, y) => { const q = 1 - Math.hypot(x - 23.5, y - 23.5) / 24, k = Math.floor(Math.max(0, q) * 6) / 6; return [60 * k, 140 * k, 190 * k] as RGB }); return p }
