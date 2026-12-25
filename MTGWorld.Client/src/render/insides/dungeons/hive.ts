import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, type RGB } from '../../../art/pixels.ts'
import { AWAKE, type Hive } from '../../../world/dungeons/hive.ts'
import { hash2, rng } from '../../../world/rng.ts'
import type { Style } from './frame.ts'

// The hive: walls of comb that somebody has chewed, a floor like the back of something asleep, eggs that glow and turn to look,
// and a chasm with shells on stalks. Those of a make have a mark and a color, and do everything together.

const CLAY = hex('#8a4f44'), COMB = hex('#c4793f'), BONE = hex('#f1e2bc'), HONEY = hex('#ffb040'), DEEP = hex('#2a1230'), FLESH = hex('#7a3a66')
/** A claw, a wing and an eye. */
export const TINT: RGB[] = [hex('#e2643c'), hex('#4fa6dc'), hex('#e6c03a')]

const flat = (m: Model, pts: [number, number][], y: number, c: RGB) => { for (let i = 1; i < pts.length - 1; i++) m.tri([pts[0][0], y, pts[0][1]], [pts[i + 1][0], y, pts[i + 1][1]], [pts[i][0], y, pts[i][1]], c, 'glow') }
/** A mark lying flat, to be told from above. */
function mark(m: Model, make: number, y: number, k = 1) {
  const c = lit(TINT[make], 1.25)
  const p = (list: [number, number][]) => list.map(([u, v]) => [u * k, v * k] as [number, number])
  if (make === 0) for (const x of [-0.3, 0, 0.3]) flat(m, p([[x - 0.09, -0.42], [x + 0.09, -0.42], [x + 0.15, 0.1], [x + 0.02, 0.44], [x - 0.03, 0.1]]), y, c)
  if (make === 1) for (const s of [-1, 1]) { const w = p([[s * 0.05, 0.25], [s * 0.16, -0.22], [s * 0.55, -0.44], [s * 0.6, 0], [s * 0.32, 0.12], [s * 0.3, 0.32]]); flat(m, s < 0 ? w.reverse() : w, y, c) }
  if (make === 2) { flat(m, p([[-0.56, 0], [-0.25, -0.3], [0.25, -0.3], [0.56, 0], [0.25, 0.3], [-0.25, 0.3]]), y, c); flat(m, p([[-0.15, 0], [-0.1, -0.2], [0.1, -0.2], [0.15, 0], [0.1, 0.2], [-0.1, 0.2]]), y + 0.012, DEEP) }
}
function shell(make: number): Model {
  const m = new Model(), c = mix(CLAY, TINT[make], 0.55), corner = 0.3
  // A plate with its corners off, a rim, and a stalk that goes down out of sight.
  const eight = (q: number): [number, number][] => [[-q, -q + corner], [-q + corner, -q], [q - corner, -q], [q, -q + corner], [q, q - corner], [q - corner, q], [-q + corner, q], [-q, q - corner]]
  const at = eight(0.97), up = eight(0.86)
  at.forEach((a, i) => { const b = at[(i + 1) % 8], u = up[i], v = up[(i + 1) % 8]; m.quad([b[0], -0.22, b[1]], [a[0], -0.22, a[1]], [a[0], -0.02, a[1]], [b[0], -0.02, b[1]], lit(c, 0.6)); m.quad([b[0], -0.02, b[1]], [a[0], -0.02, a[1]], [u[0], 0.03, u[1]], [v[0], 0.03, v[1]], lit(BONE, 0.9)); m.tri([0, 0.03, 0], [v[0], 0.03, v[1]], [u[0], 0.03, u[1]], lit(c, i % 2 ? 1 : 1.08)) })
  m.tube([0, -3.4, 0], [0, -0.2, 0], 0.2, 0.42, 8, lit(FLESH, 0.8))
  return m
}
const signed = (make: number): Model => { const m = new Model(); mark(m, make, 0.045, 1.25); return m }
function bud(make: number): Model {
  const m = new Model(), r = rng(make + 2), c = TINT[make]
  m.tube([0, 0, 0], [0, 0.5, 0], 0.2, 0.11, 8, FLESH); m.soft(0, 0.78, 0, 0.3, 0.34, 0.3, c, r); m.soft(0, 0.86, 0.13, 0.17, 0.2, 0.17, lit(c, 1.35), r)
  for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283; m.tube([Math.cos(a) * 0.12, 0.48, Math.sin(a) * 0.12], [Math.cos(a) * 0.38, 0.86, Math.sin(a) * 0.38], 0.06, 0.012, 5, BONE) }
  for (let i = 0; i < 4; i++) { const a = i * 1.57 + 0.5; m.tube([0, 0.05, 0], [Math.cos(a) * 0.42, 0.01, Math.sin(a) * 0.42], 0.09, 0.02, 5, lit(FLESH, 0.8)) }
  return m
}

export const hive: Style = {
  mood: { light: [255, 176, 110], sky: [140, 84, 140], bright: 0.46, fog: [18, 7, 20], haze: 0.09, mote: [255, 205, 110], moteFall: -0.25, motes: 0.9 },
  lantern: ['#ffd9a0', 8.5, 8.5],
  floor(p, kind) {
    const base = mix(hex('#7a4a55'), hex('#8a5648'), (kind % 4) * 0.25)
    // Plates that lap over each other, as on a back.
    p.rect(0, 0, 16, 16, (x, y) => { const row = Math.floor(y / 8), u = (x + row * 8) % 16, v = y % 8, edge = 7.5 - Math.sqrt(Math.max(0, 1 - ((u - 7.5) / 8.4) ** 2)) * 7; return v < edge ? lit(base, 0.62) : v < edge + 1.2 ? lit(base, 1.26) : hash2(x, y, kind) > 0.93 ? lit(base, 0.84) : lit(base, 0.96 + v * 0.012) })
  },
  wall: { side: CLAY, cap: lit(hex('#6a3a52'), 1.02), foot: lit(FLESH, 0.8), skin: 'plain', tall: 2.2 },
  front(m, x, z, nth, r, s) {
    const k = nth % 6
    if (k === 1 || k === 4) {
      // Comb, some of it full.
      for (let v = 0; v < 4; v++) for (let u = 0; u < 3; u++) { const cx = x + 0.2 + u * 0.3 + (v % 2) * 0.15, cy = 0.4 + v * 0.42, full = r() < 0.34; m.tube([cx, cy, z], [cx, cy, z + 0.12], 0.17, 0.16, 6, COMB); m.tube([cx, cy, z + 0.115], [cx, cy, z + 0.126], 0.115, 0.115, 6, full ? HONEY : DEEP, full ? 'glow' : 'plain') }
      s.light(x + 0.5, 1, z + 0.8, 8, '#ffac4a')
    } else if (k === 2) { m.tube([x + 0.5, 0, z + 0.05], [x + 0.36, 1.3, z + 0.14], 0.12, 0.09, 6, lit(FLESH, 1.1)); m.tube([x + 0.36, 1.3, z + 0.14], [x + 0.62, 2.2, z + 0.05], 0.09, 0.05, 6, lit(FLESH, 1.1)) }
    else if (r() < 0.4) for (let i = 0; i < 3; i++) m.tube([x + 0.2 + i * 0.28, 0.9 + r() * 0.8, z], [x + 0.25 + i * 0.28, 1.1 + r() * 0.9, z + 0.3], 0.06, 0.01, 5, BONE)
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'comb') { for (let i = 0; i < 4; i++) m.tube([x - 0.24 + (i % 2) * 0.44, 0, z - 0.18 + (i >> 1) * 0.36], [x - 0.24 + (i % 2) * 0.44, 0.35 + ((i * 7 + v * 9) % 4) * 0.16, z - 0.18 + (i >> 1) * 0.36], 0.23, 0.22, 6, lit(COMB, 0.86 + (i % 3) * 0.12)); m.tube([x + 0.2, 0.52, z - 0.18], [x + 0.2, 0.9, z - 0.18], 0.12, 0.12, 6, HONEY, 'glow'); return }
    if (what === 'spine') { for (let i = 0; i < 3; i++) m.tube([x + (i - 1) * 0.2, 0, z], [x + (i - 1) * 0.42, 1.1 - Math.abs(i - 1) * 0.3, z - 0.1], 0.13, 0.01, 6, lit(BONE, 0.92 + i * 0.06)); m.soft(x, 0.08, z, 0.4, 0.14, 0.32, FLESH, r); return }
    ;((s as Nest).eggs ??= []).push([x, z, v]); s.light(x, 0.8, z + 0.4, 5, '#ffb860')
    m.soft(x, 0.06, z, 0.42, 0.12, 0.38, lit(FLESH, 0.9), r)
  },
  hole: { side: FLESH, floor: DEEP, down: 3 },
  // Under the shells there is nothing, whether they are up or down.
  holes(d, area) { const all = new Set<number>(); for (const c of (d.trick as Hive).chasms) for (let y = c.y0; y <= c.y1; y++) for (let x = c.x0; x <= c.x1; x++) all.add(y * area.w + x); return all },
  fountain: { stone: hex('#a8746a'), water: '#ffc870' },
  fit(s) {
    const t = s.d.trick as Hive, shells = t.chasms.flatMap(c => c.shells.map(o => ({ c, o, g: s.put(shell(o.make), (o.x0 + o.x1 + 1) / 2, (o.y0 + o.y1 + 1) / 2), sign: signed(o.make), at: c.how === 'sink' ? 0 : -2.9 })))
    for (const q of shells) { const m = new THREE.Group(); s.kit.add(q.sign, m); q.g.add(m) }
    const buds = t.buds.map(b => { const g = s.put(bud(b.make), b.site.x, b.site.y, b.site); s.light(b.site.x, 1, b.site.y + 0.4, 6, `rgb(${TINT[b.make].join()})`, sim => (sim.time - b.struck < AWAKE ? 1.6 : 0.5)); return { b, g } })
    for (const c of t.chasms) for (const x of [c.x0 + 2, c.x1 - 1]) s.light(x, -0.4, (c.y0 + c.y1) / 2, 9, '#b05ad8')
    const eggs = ((s as Nest).eggs ?? []).map(([x, z, v]) => { const m = new Model(), r = rng(9); m.soft(0, 0.42, 0, 0.27, 0.38, 0.27, hex('#f0c080'), r); m.soft(0, 0.42, 0.13, 0.17, 0.2, 0.17, HONEY, r); m.box(-0.04, 0.4, 0.28, 0.08, 0.1, 0.03, DEEP); return { g: s.put(m, x, z), x, z, v } })
    return {
      frame(sim, clock, dt) {
        for (const q of shells) {
          const under = q.c.under[q.o.make], give = q.c.how === 'sink' ? (q.c.down[q.o.make] ? -2.6 : -under * 0.34 + (under > 0.55 ? Math.sin(clock * 46) * 0.025 : 0)) : -under * 2.9
          q.at += (give - q.at) * (1 - Math.exp(-dt * (q.c.how === 'sink' && q.c.down[q.o.make] ? 7 : 16)))
          // Asleep they show no mark.
          q.g.children[q.g.children.length - 1].visible = q.at > -1.5
          q.g.position.y = q.at + (q.c.how === 'sleep' && under > 0.9 ? Math.sin(clock * 1.3 + q.o.make) * 0.08 : 0)
        }
        for (const { b, g } of buds) { const since = sim.time - b.struck, k = since < 1.2 ? Math.sin(since * 22) * 0.16 * (1 - since / 1.2) : 0, big = 1 + (since < AWAKE ? 0.14 : 0) + Math.sin(clock * 2 + b.make) * 0.025; g.rotation.z = k; g.scale.set(big, big, big) }
        // The eggs all turn to whoever goes by, all at once.
        for (const e of eggs) { const near = Math.hypot(e.x - sim.player.x, e.z - sim.player.y) < 7; e.g.rotation.y += ((near ? Math.atan2(sim.player.x - e.x, sim.player.y - e.z) : 0) - e.g.rotation.y) * (1 - Math.exp(-dt * 3)); e.g.rotation.z = Math.sin(clock * 1.6) * 0.05 }
      },
    }
  },
}
interface Nest { eggs?: [number, number, number][] }
