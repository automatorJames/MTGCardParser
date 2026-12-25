import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, type RGB } from '../../../art/pixels.ts'
import { beat, type Forge, heat } from '../../../world/dungeons/foundry.ts'
import { hash2, rng } from '../../../world/rng.ts'
import type { Style } from './frame.ts'

// The red foundry: black iron and red brick, plates that glow and then burn, wheels in the walls that go round a tooth to the
// beat, hammers that come down on it, and a belt along the north wall with something very familiar coming along on it.

const IRON = hex('#57505e'), BRICK = hex('#7d3f38'), HOT = hex('#ff7a26'), WHITE_HOT = hex('#fff0a8'), TIN = hex('#c9ced8'), COPPER = hex('#c87a4a')

function cog(r: number, teeth: number, c: RGB): Model {
  const m = new Model()
  m.tube([0, 0, -0.05], [0, 0, 0.07], r * 0.84, r * 0.84, 16, c); m.tube([0, 0, 0.07], [0, 0, 0.1], r * 0.6, r * 0.6, 14, lit(c, 0.62)); m.tube([0, 0, 0.1], [0, 0, 0.14], r * 0.22, r * 0.2, 8, lit(c, 1.4))
  for (let i = 0; i < teeth; i++) { const a = (i / teeth) * 6.283, w = (r * 1.7) / teeth, x = Math.cos(a), y = Math.sin(a); const p = (q: number, k: number, z: number): [number, number, number] => [x * q - y * k, y * q + x * k, z]; m.quad(p(r * 0.8, -w, 0.07), p(r * 1.04, -w * 0.7, 0.07), p(r * 1.04, w * 0.7, 0.07), p(r * 0.8, w, 0.07), lit(c, 1.1)); m.quad(p(r * 1.04, -w * 0.7, -0.05), p(r * 1.04, w * 0.7, -0.05), p(r * 1.04, w * 0.7, 0.07), p(r * 1.04, -w * 0.7, 0.07), lit(c, 0.8)) }
  for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283; m.tube([0, 0, 0.11], [Math.cos(a) * r * 0.62, Math.sin(a) * r * 0.62, 0.11], 0.035, 0.035, 5, lit(c, 1.15)) }
  return m
}
/** The hero in tin, holding still for once. */
function tin(): Model {
  const m = new Model(), r = rng(3), c = TIN
  m.box(-0.12, 0, -0.07, 0.24, 0.03, 0.14, IRON); for (const s of [-1, 1]) m.box(s * 0.055 - 0.035, 0.03, -0.035, 0.07, 0.12, 0.07, lit(c, 0.75)); m.box(-0.1, 0.14, -0.05, 0.2, 0.17, 0.1, c); m.soft(0, 0.41, 0, 0.105, 0.1, 0.1, lit(c, 1.08), r); m.tube([0, 0.48, 0], [0, 0.6, -0.02], 0.1, 0.01, 7, lit(c, 0.85)); m.tube([0, 0.475, 0], [0, 0.49, 0], 0.15, 0.15, 9, lit(c, 0.9))
  for (const s of [-1, 1]) m.box(s * 0.13 - 0.025, 0.16, -0.025, 0.05, 0.14, 0.05, lit(c, 0.9)); m.box(0.13, 0.2, 0.02, 0.025, 0.26, 0.02, lit(c, 1.25)); for (const s of [-1, 1]) m.box(s * 0.04 - 0.012, 0.41, 0.09, 0.024, 0.03, 0.012, hex('#2a2430'))
  // Wound up from behind.
  m.box(-0.015, 0.22, -0.13, 0.03, 0.03, 0.08, COPPER); m.box(-0.06, 0.19, -0.15, 0.12, 0.09, 0.02, COPPER)
  return m
}

export const foundry: Style = {
  mood: { light: [255, 150, 96], sky: [150, 70, 70], bright: 0.42, fog: [14, 5, 8], haze: 0.09, mote: [255, 170, 70], moteFall: -0.5, motes: 1 },
  lantern: ['#ffc890', 8, 8],
  floor(p, kind) {
    const base = mix(hex('#5c5058'), hex('#6e5650'), (kind % 4) * 0.22)
    p.rect(0, 0, 16, 16, (x, y) => {
      if (x === 0 || y === 0) return lit(base, 0.5)
      if (x === 1 || y === 1) return lit(base, 1.22)
      if ((x === 3 || x === 13) && (y === 3 || y === 13)) return lit(base, 1.5)
      if (kind < 5) return (x + y) % 4 === 0 && x > 3 && x < 13 && y > 3 && y < 13 ? lit(base, 1.16) : base
      return kind > 9 && x % 3 && y > 3 && y < 13 && x > 2 && x < 14 ? lit(base, 0.42) : hash2(x, y, kind) > 0.92 ? lit(base, 0.78) : base
    })
  },
  wall: { side: BRICK, cap: lit(IRON, 1.05), foot: lit(IRON, 0.8), tall: 2.2 },
  front(m, x, z, nth, r, s) {
    const k = nth % 7
    // A furnace mouth, a wheel, pipes.
    if (k === 0) {
      m.box(x + 0.04, 0, z, 0.92, 1.3, 0.12, IRON); m.box(x + 0.16, 0.2, z + 0.1, 0.68, 0.72, 0.04, lit(HOT, 1), 'glow'); m.box(x + 0.26, 0.2, z + 0.13, 0.48, 0.42, 0.02, WHITE_HOT, 'glow'); for (let i = 0; i < 4; i++) m.box(x + 0.22 + i * 0.17, 0.18, z + 0.15, 0.045, 0.78, 0.03, lit(IRON, 0.6)); m.box(x, 1.26, z, 1, 0.12, 0.2, lit(IRON, 1.3))
      s.light(x + 0.5, 0.8, z + 0.9, 13, '#ff7a30')
    } else if (k === 3) ((s as Works).wheels ??= []).push([x + 0.5, 1.25, z + 0.1])
    else if (k === 5) { m.tube([x + 0.3, 0, z + 0.12], [x + 0.3, 2.2, z + 0.12], 0.1, 0.1, 8, COPPER); m.tube([x + 0.3, 0.9, z + 0.12], [x + 0.3, 1.02, z + 0.12], 0.14, 0.14, 8, lit(COPPER, 0.7)); m.tube([x + 0.68, 0, z + 0.1], [x + 0.68, 2.2, z + 0.1], 0.06, 0.06, 7, lit(IRON, 1.2)); m.tube([x + 0.3, 1.5, z + 0.12], [x + 0.3, 1.5, z + 0.24], 0.13, 0.13, 10, hex('#e8e0d0')); m.box(x + 0.29, 1.5, z + 0.245, 0.02, 0.09, 0.01, hex('#c0302a')) }
    else if (r() < 0.4) m.box(x + 0.2, 0.7, z, 0.6, 0.5, 0.03, lit(BRICK, 0.7))
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'press') { ((s as Works).hammers ??= []).push([x, z]); m.box(x - 0.36, 0, z - 0.3, 0.72, 0.3, 0.6, IRON); m.box(x - 0.22, 0.3, z - 0.18, 0.44, 0.06, 0.36, lit(HOT, 0.9), 'glow'); for (const k of [-1, 1]) m.box(x + k * 0.34 - 0.05, 0.3, z - 0.08, 0.1, 1.35, 0.14, lit(IRON, 0.85)); m.box(x - 0.44, 1.6, z - 0.14, 0.88, 0.2, 0.28, lit(IRON, 1.2)); return }
    if (what === 'anvil') { m.box(x - 0.2, 0, z - 0.17, 0.4, 0.14, 0.34, lit(IRON, 0.7)); m.box(x - 0.11, 0.14, z - 0.1, 0.22, 0.2, 0.2, IRON); m.box(x - 0.28, 0.34, z - 0.14, 0.5, 0.15, 0.28, lit(IRON, 1.3)); m.tube([x + 0.2, 0.42, z], [x + 0.46, 0.44, z], 0.08, 0.01, 6, lit(IRON, 1.3)); m.box(x - 0.2, 0.5, z - 0.05, 0.3, 0.05, 0.07, lit(HOT, 1.1), 'glow'); if (v > 0.5) { m.tube([x - 0.05, 0.55, z + 0.02], [x + 0.2, 0.62, z + 0.2], 0.02, 0.02, 5, hex('#8a5f38')) } return }
    m.box(x - 0.32, 0, z - 0.26, 0.64, 0.42, 0.52, hex('#7a5238')); for (const y of [0.06, 0.32]) m.box(x - 0.335, y, z - 0.275, 0.67, 0.05, 0.55, lit(IRON, 1.1)); for (let i = 0; i < 9; i++) m.soft(x - 0.22 + r() * 0.44, 0.44, z - 0.16 + r() * 0.32, 0.08, 0.07, 0.08, lit(hex('#3a3038'), 0.8 + r() * 0.6), r, 0.35)
  },
  hole: { side: BRICK, floor: hex('#ff6a1a') },
  fountain: { stone: hex('#8a7a78'), water: '#9fd8ff' },
  fit(s) {
    const t = s.d.trick as Forge, w = s as Works, { kit, d } = s, b = beat(d)
    const plates: { f: Forge['floors'][number]; x: number; y: number }[] = t.floors.flatMap(f => { const all = []; for (let y = f.y0; y <= f.y1; y++) for (let x = f.x0; x <= f.x1; x++) all.push({ f, x, y }); return all })
    const slab = new Model(); slab.box(-0.45, -0.01, -0.45, 0.9, 0.05, 0.9, [255, 255, 255], 'glow')
    const all = s.many(slab, plates.length), at = new THREE.Matrix4(), color = new THREE.Color(), pos = new THREE.Vector3(), q = new THREE.Quaternion(), one = new THREE.Vector3(1, 1, 1)
    all.castShadow = all.receiveShadow = false
    const tone = plates.map(() => 0), COLD = new THREE.Color('#2e252c'), WARN = new THREE.Color('#c8380e'), BURN = new THREE.Color('#e8892a')
    plates.forEach((o, i) => { at.makeTranslation(o.x + 0.5, 0, o.y + 0.5); all.setMatrixAt(i, at); all.setColorAt(i, COLD) })
    for (const f of t.floors) for (const [x, y] of [[f.x0 + 1.5, f.y0 + 1.5], [f.x1 - 0.5, f.y0 + 1.5], [f.x0 + 1.5, f.y1 - 0.5], [f.x1 - 0.5, f.y1 - 0.5]]) s.light(x, 0.9, y, 6, '#ff7a30', sim => 0.25 + (heat(d, f, x, y, sim.time) === 2 ? 0.9 : 0))
    const wheels = (w.wheels ?? []).map(([x, y, z], n) => { const g = s.put(cog(0.62, 12, n % 2 ? COPPER : lit(IRON, 1.5)), x, z, undefined, y), h = s.put(cog(0.34, 8, n % 2 ? lit(IRON, 1.5) : COPPER), x + 0.78, z, undefined, y - 0.52); return { g, h } })
    const hammers = (w.hammers ?? []).map(([x, z]) => { const m = new Model(); m.box(-0.2, 0, -0.16, 0.4, 0.34, 0.32, lit(IRON, 1.5)); m.tube([0, 0.34, 0], [0, 1.1, 0], 0.07, 0.07, 7, lit(IRON, 1.1)); return s.put(m, x, z, undefined, 0.36) })
    // A belt along the north wall of the room halfway and of the last, west to east, where there is no door in it.
    const belts = d.rooms.filter(o => o.role === 'fountain' || o.role === 'boss' || o.role === 'entry').flatMap(o => { const mx = Math.floor(o.x), z = o.y0 + 0.02, spans = o.role === 'boss' ? [[o.x0, mx - 2], [mx + 3, o.x1 + 1]] : [[o.x0, mx - 1], [mx + 2, o.x1 + 1]]; return spans.map(([x0, x1]) => ({ x0, x1, z })) })
    const frames = new Model(); for (const o of belts) { frames.box(o.x0, 0.66, o.z, o.x1 - o.x0, 0.1, 0.36, hex('#2e2830')); frames.box(o.x0, 0.6, o.z + 0.34, o.x1 - o.x0, 0.16, 0.04, lit(IRON, 1.3)); for (let x = o.x0 + 0.3; x < o.x1; x += 1.2) frames.box(x, 0, o.z + 0.28, 0.08, 0.6, 0.08, IRON) }
    kit.add(frames)
    const riders = belts.flatMap((o, n) => Array.from({ length: Math.floor((o.x1 - o.x0) / 0.62) }, (_, i) => ({ o, n: i, v: hash2(i, n, 6) }))), men = s.many(tin(), riders.length)
    return {
      frame(sim, clock, dt) {
        const now = sim.time, turn = Math.floor(now / b), part = Math.min(1, ((now / b) % 1) / 0.28), step = turn + part * part * (3 - 2 * part), swift = 1 - Math.exp(-dt * 16)
        plates.forEach(({ f, x, y }, i) => {
          const h = heat(d, f, x + 0.5, y + 0.5, now), want = h === 2 ? 1 : h === 1 ? 0.45 + Math.sin(clock * 22) * 0.06 : 0
          tone[i] += (want - tone[i]) * (h ? swift : swift * 0.45)
          const k = tone[i]; if (k < 0.5) color.lerpColors(COLD, WARN, k * 2); else color.lerpColors(WARN, BURN, k * 2 - 1)
          all.setColorAt(i, color)
          at.compose(pos.set(x + 0.5, k * 0.03 - 0.02, y + 0.5), q.identity(), one); all.setMatrixAt(i, at)
        })
        if (all.instanceColor) all.instanceColor.needsUpdate = true
        all.instanceMatrix.needsUpdate = true
        for (const { g, h } of wheels) { g.rotation.z = -step * (6.283 / 12); h.rotation.z = step * (6.283 / 8) + 0.2 }
        const four = ((now / b) % 4), drop = four > 2.72 && four < 3.05 ? (four - 2.72) / 0.33 : four >= 3.05 ? 1 - (four - 3.05) / 0.95 : 0
        for (const h of hammers) h.position.y = 1.02 - 0.64 * Math.max(0, Math.min(1, drop)) ** 2
        riders.forEach(({ o, n, v }, i) => { const long = o.x1 - o.x0 - 0.3, u = (n * 0.62 + step * 0.155) % long, hop = Math.sin(part * Math.PI) * 0.03, end = Math.min(1, u * 3, (long - u) * 3); at.compose(pos.set(o.x0 + 0.15 + u, 0.76 + hop, o.z + 0.18), q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), (v - 0.5) * 0.7), one.clone().setScalar(Math.max(0.001, end))); men.setMatrixAt(i, at) })
        men.instanceMatrix.needsUpdate = true
      },
    }
  },
}
interface Works { wheels?: [number, number, number][]; hammers?: [number, number][] }
