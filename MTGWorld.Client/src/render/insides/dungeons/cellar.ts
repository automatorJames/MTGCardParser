import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../../art/pixels.ts'
import { type Door, QUIET, type Sleepers } from '../../../world/dungeons/cellar.ts'
import { hash2, rng } from '../../../world/rng.ts'
import type { Stage, Style } from './frame.ts'

// The green root cellar: packed earth held up by roots, jam jars of fireflies on shelves, and in the doorways great stumps with
// faces, fast asleep. All along the floor turnips are bedded down for the winter, and duck when they are looked at.

const EARTH = hex('#6d5140'), BARK = hex('#8a6344'), MOSS = hex('#5f8f4a'), GLOW = hex('#c8ff7a'), PALE = hex('#e8c896'), INK = hex('#1c1216'), BRASS = hex('#f0b83c'), PURPLE = hex('#a8518e'), LEAF = hex('#6cb84f')

/** The wood each kind is of, by which one knows it from afar: a yawner is a pale birch, a log dark, and one that sleeps lightly red. */
const WOOD: Record<Door['temper'], RGB> = { yawner: hex('#d8ceb4'), log: hex('#6a4a38'), light: hex('#b0563c') }
/** The face in a door: what never moves of it, its lower jaw, and its eyelids. It looks south, and is three tiles wide. */
function sleeper(o: Door): { back: Model; jaw: Model; lids: Model } {
  const back = new Model(), jaw = new Model(), lids = new Model(), r = rng(o.link.id + 7), c = lit(WOOD[o.temper], 0.95 + r() * 0.1), low = lit(c, 0.6)
  // A mouth to walk in at, with the bark thick around it.
  for (const s of [-1, 1]) { back.box(s * 1.32 - 0.24, 0, -0.34, 0.48, 2.0, 0.68, c); back.soft(s * 1.4, 0.18, 0.1, 0.42, 0.3, 0.5, lit(c, 0.85), r); back.tube([s * 1.35, 0.2, 0.2], [s * 1.85, 0, 0.62], 0.16, 0.05, 6, lit(c, 0.9)) }
  back.box(-1.56, 1.34, -0.4, 3.12, 1.0, 0.8, lit(c, 1.04)); back.soft(0, 2.32, 0, 1.5, 0.3, 0.42, lit(c, 1.1), r); back.box(-1.1, 1.24, -0.3, 2.2, 0.14, 0.6, low)
  for (let i = 0; i < 7; i++) { const x = -0.9 + i * 0.3; if (i !== 3) back.tube([x, 1.32, 0.24], [x + 0.02, 1.12 - (i % 2) * 0.05, 0.28], 0.07, 0.02, 5, PALE) }
  // Bark, in long uneven ridges.
  for (let i = 0; i < 13; i++) { const x = -1.5 + i * 0.25, k = 0.72 + r() * 0.5; back.tube([x, 1.42, 0.4], [x + (r() - 0.5) * 0.14, 2.3, 0.36], 0.05 + r() * 0.05, 0.03, 5, lit(c, k)); jaw.tube([x * 0.7, 0.04, 0.3], [x * 0.72, 1.0, 0.27], 0.05 + r() * 0.05, 0.05, 5, lit(c, k)) }
  for (const s of [-1, 1]) for (let i = 0; i < 4; i++) back.tube([s * (1.14 + i * 0.13), 0.1, 0.34], [s * (1.12 + i * 0.13), 1.4, 0.32], 0.06, 0.05, 5, lit(c, 0.74 + r() * 0.5))
  // Moss for hair, a nose that was a branch, and mushrooms where an ear would be.
  for (let i = 0; i < 11; i++) back.soft(-1.3 + i * 0.26, 2.5 + Math.sin(i * 2.2) * 0.07, 0.1 + r() * 0.2, 0.24, 0.17, 0.24, lit(MOSS, 0.8 + r() * 0.5), r)
  back.tube([0, 1.8, 0.38], [0.08, 1.58, 0.98], 0.23, 0.19, 7, lit(c, 1.3)); back.soft(0.08, 1.57, 1.0, 0.24, 0.2, 0.17, lit(hex('#c8785a'), 1.05), r)
  // One that has to be knocked up has a knocker through its nose. A birch has its black marks, and one that listens has ears for it.
  if (o.temper === 'log') { for (let i = 0; i < 14; i++) { const a = (i / 14) * Math.PI * 2, b = ((i + 1) / 14) * Math.PI * 2; back.tube([0.08 + Math.sin(a) * 0.36, 1.2 - Math.cos(a) * 0.36, 1.12], [0.08 + Math.sin(b) * 0.36, 1.2 - Math.cos(b) * 0.36, 1.12], 0.075, 0.075, 7, BRASS) } back.soft(0.08, 0.83, 1.16, 0.15, 0.15, 0.13, lit(BRASS, 1.1), r) }
  if (o.temper === 'yawner') { for (let i = 0; i < 9; i++) { const x = -1.35 + r() * 2.7, y = 1.48 + r() * 0.75; back.box(x, y, 0.4, 0.2 + r() * 0.2, 0.05, 0.06, INK) } for (let i = 0; i < 9; i++) jaw.box(-0.95 + r() * 1.6, 0.1 + r() * 0.75, 0.31, 0.2 + r() * 0.16, 0.05, 0.05, INK) }
  if (o.temper === 'light') for (const s of [-1, 1]) { back.tube([s * 1.4, 2.0, 0.1], [s * 2.05, 2.75, 0.2], 0.3, 0.05, 7, lit(c, 1.1)); back.tube([s * 1.46, 2.06, 0.26], [s * 1.95, 2.62, 0.3], 0.16, 0.03, 6, hex('#f0a890')) }
  for (const [x, y, k] of [[1.5, 1.6, 1], [1.62, 1.3, 0.7]]) { back.tube([x, y - 0.14, 0.3], [x + 0.06, y, 0.42], 0.05, 0.05, 5, PALE); back.soft(x + 0.08, y + 0.03, 0.44, 0.17 * k, 0.09 * k, 0.17 * k, hex('#d8584a'), r) }
  for (const s of [-1, 1]) { back.soft(s * 0.74, 1.88, 0.42, 0.4, 0.31, 0.14, INK, r); back.soft(s * 0.74, 1.87, 0.5, 0.33, 0.25, 0.12, hex('#f8f4dc'), r); back.soft(s * 0.7, 1.83, 0.62, 0.13, 0.14, 0.05, INK, r); back.tube([s * 0.34, 2.12 + (s > 0 ? 0.1 : 0), 0.5], [s * 1.18, 2.2, 0.44], 0.1, 0.07, 6, lit(MOSS, 1.15)) }
  for (const s of [-1, 1]) { lids.soft(s * 0.74, 0, 0.47, 0.42, 0.33, 0.2, lit(c, 1.5), r); lids.box(s * 0.74 - 0.36, -0.13, 0.62, 0.72, 0.055, 0.05, INK); for (const u of [-0.25, -0.08, 0.09, 0.26]) lids.box(s * 0.74 + u - 0.02, -0.24, 0.6, 0.045, 0.12, 0.05, INK) }
  jaw.box(-1.12, 0, -0.26, 2.24, 1.14, 0.56, lit(c, 0.96)); jaw.box(-1.02, 1.1, -0.2, 2.04, 0.1, 0.5, hex('#8a3a3a')); for (let i = 0; i < 6; i++) jaw.tube([-0.78 + i * 0.31, 1.14, 0.26], [-0.78 + i * 0.31, 1.34 - (i % 2) * 0.06, 0.26], 0.08, 0.02, 5, PALE)
  jaw.box(-0.7, 0.95, 0.29, 1.4, 0.05, 0.03, low); for (let i = 0; i < 8; i++) jaw.tube([-0.7 + i * 0.2, 0.74, 0.28], [-0.72 + i * 0.205, 0.3 - (i % 3) * 0.1, 0.34], 0.075, 0.02, 5, lit(MOSS, 0.75 + (i % 3) * 0.2))
  return { back, jaw, lids }
}
function turnip(): Model {
  const m = new Model(), r = rng(9)
  m.soft(0, 0.16, 0, 0.19, 0.17, 0.19, hex('#efe6dc'), r); m.soft(0, 0.225, 0, 0.185, 0.125, 0.185, PURPLE, r)
  for (let i = 0; i < 5; i++) { const a = i * 1.257; m.tube([0, 0.32, 0], [Math.cos(a) * 0.13, 0.5 + (i % 2) * 0.06, Math.sin(a) * 0.13], 0.015, 0.02, 4, LEAF); m.soft(Math.cos(a) * 0.15, 0.55 + (i % 2) * 0.06, Math.sin(a) * 0.15, 0.075, 0.1, 0.045, lit(LEAF, 0.85 + (i % 3) * 0.16), r) }
  for (const s of [-1, 1]) { m.soft(s * 0.065, 0.2, 0.165, 0.042, 0.048, 0.025, [255, 255, 255], r); m.soft(s * 0.065, 0.195, 0.188, 0.02, 0.025, 0.012, INK, r) }
  return m
}
function jar(m: Model, x: number, y: number, z: number, s: Stage, bright: number) {
  m.tube([x, y, z], [x, y + 0.2, z], 0.09, 0.09, 8, mix(GLOW, hex('#e8fff0'), 0.35), 'glow'); m.tube([x, y + 0.2, z], [x, y + 0.24, z], 0.075, 0.075, 8, hex('#c8a04a')); if (bright) s.light(x, y + 0.2, z + 0.5, bright, '#c4ff6a')
}
const plant = (m: Model, x: number, z: number, k: number, cap: RGB, r: () => number) => { m.tube([x, 0, z], [x + 0.02, 0.3 * k, z], 0.09 * k, 0.07 * k, 7, PALE); m.soft(x + 0.02, 0.32 * k, z, 0.25 * k, 0.15 * k, 0.25 * k, cap, r); for (let i = 0; i < 5; i++) { const a = i * 1.3; m.soft(x + 0.02 + Math.cos(a) * 0.15 * k, 0.4 * k, z + Math.sin(a) * 0.14 * k, 0.04 * k, 0.02, 0.04 * k, hex('#fff4dc'), r) } }

export const cellar: Style = {
  mood: { light: [196, 220, 130], sky: [92, 116, 76], bright: 0.42, fog: [14, 16, 8], haze: 0.14, mote: [210, 255, 120], moteFall: 0.02, motes: 1 },
  lantern: ['#ffd890', 9, 8],
  floor(p, kind) {
    const base = lit(EARTH, 0.92 + (kind % 3) * 0.06)
    p.rect(0, 0, 16, 16, (x, y) => { const n = hash2(x, y, kind * 13), q = hash2(x >> 2, y >> 2, kind); return n > 0.95 ? lit(base, 1.34) : n < 0.07 ? lit(base, 0.7) : q > 0.7 ? lit(base, 1.08) : base })
    // Straw, a root come up for air, or moss.
    if (kind > 9) for (let i = 0; i < 9; i++) p.line(hash2(i, kind) * 14, hash2(kind, i) * 14, hash2(i, kind) * 14 + 3, hash2(kind, i) * 14 + (i % 3) - 1, lit(hex('#d0b05a'), 0.8 + (i % 3) * 0.14))
    else if (kind === 8) { p.line(0, 5, 7, 8, lit(BARK, 1.05), 2); p.line(7, 8, 16, 6, lit(BARK, 0.95), 2) } else if (kind > 5) p.ellipse(8, 8, 3 + kind - 5, 4, (x, y) => (hash2(x, y, 4) > 0.35 ? lit(MOSS, 0.72 + hash2(y, x, 2) * 0.35) : null))
  },
  wall: { side: lit(EARTH, 0.86), cap: lit(MOSS, 0.92), foot: lit(BARK, 0.7), skin: 'plain', tall: 2.15 },
  front(m, x, z, nth, r, s) {
    // Roots down the wall, and every so often a shelf of what has been put up for the winter.
    const k = nth % 5
    if (k === 2) {
      for (const y of [0.55, 1.15]) { m.box(x - 0.1, y, z, 1.2, 0.06, 0.26, BARK); for (let i = 0; i < 4; i++) { const u = x + 0.08 + i * 0.27; if (r() < 0.28) jar(m, u, y + 0.06, z + 0.13, s, y > 1 ? 7 : 0); else { const c = [hex('#b8383a'), hex('#d88a2a'), hex('#7a3a78'), hex('#8aa83a')][Math.floor(r() * 4)]; m.tube([u, y + 0.06, z + 0.13], [u, y + 0.25, z + 0.13], 0.085, 0.085, 8, c); m.tube([u, y + 0.25, z + 0.13], [u, y + 0.3, z + 0.13], 0.1, 0.07, 8, i % 2 ? hex('#e8e0d0') : hex('#d05a5a')) } } }
      return
    }
    for (let n = 0; n < 2 + (k === 0 ? 2 : 0); n++) { let u = x + r(), y = 2.15, w = 0.05 + r() * 0.07; while (y > 0.25 && w > 0.02) { const v = u + (r() - 0.5) * 0.34, t = y - 0.3 - r() * 0.25; m.tube([u, y, z + 0.06], [v, Math.max(0, t), z + 0.08], w, w * 0.8, 6, lit(BARK, 0.8 + r() * 0.3)); u = v; y = t; w *= 0.8 } }
    if (r() < 0.25) plant(m, x + 0.5, z + 0.3, 0.6, hex('#e8a04a'), r)
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'barrel') { const c = hex('#a87848'); for (const [y, a, b] of [[0, 0.27, 0.34], [0.25, 0.34, 0.34], [0.45, 0.34, 0.27]]) m.tube([x, y, z], [x, y + 0.25, z], a, b, 10, c, 'roof'); for (const y of [0.12, 0.55]) m.tube([x, y, z], [x, y + 0.05, z], 0.33, 0.33, 10, hex('#5a5058')); if (v > 0.4) jar(m, x + 0.05, 0.7, z, s, 8); else for (let i = 0; i < 6; i++) m.soft(x + (r() - 0.5) * 0.3, 0.72, z + (r() - 0.5) * 0.3, 0.09, 0.08, 0.09, hex('#d8483a'), r); return }
    if (what === 'sacks') { for (const [u, w, y, k] of [[-0.18, 0.05, 0, 1], [0.2, 0, 0, 0.9], [0, 0.02, 0.32, 0.85]]) { m.soft(x + u, 0.2 + y, z + w, 0.24 * k, 0.22 * k, 0.2 * k, lit(hex('#c4a878'), 0.9 + r() * 0.2), r, 0.1); m.tube([x + u, 0.36 + y, z + w], [x + u, 0.48 + y, z + w], 0.05, 0.09, 6, hex('#b09464')) } return }
    plant(m, x, z, 1.5 + v * 0.8, v > 0.5 ? hex('#d8483a') : hex('#8a6ad0'), r); plant(m, x + 0.36, z + 0.26, 0.7, hex('#e8a04a'), r); s.light(x, 0.8, z + 0.6, 4, v > 0.5 ? '#ff9a7a' : '#b8a0ff')
  },
  hole: { side: EARTH, floor: hex('#140c08') },
  fountain: { stone: mix(hex('#8d8f84'), MOSS, 0.3), water: '#8ff0c0' },
  fit(s) {
    const t = s.d.trick as Sleepers, { kit } = s
    const doors = t.doors.map(o => {
      const { back, jaw, lids } = sleeper(o), g = s.put(back, o.link.x, o.link.y, o.site), j = new THREE.Group(), l = new THREE.Group()
      // One that stands across a way that goes east looks at whoever comes from the room before it, as well as it can.
      if (!o.link.ns) g.rotation.y = o.site.ex < o.link.x ? -Math.PI / 2 : Math.PI / 2
      kit.add(jaw, j, o.site); kit.add(lids, l, o.site); g.add(j, l)
      const z = s.sheet(snore(), 0.4, 0.4); z.renderOrder = 4; kit.group.add(z)
      s.light(o.link.x + (o.link.ns ? 0 : o.site.ex < o.link.x ? -1.2 : 1.2), 1.7, o.link.y + (o.link.ns ? 1.3 : 0.3), 9, '#ffd48a')
      return { o, g, j, l, z, wide: 0 }
    })
    const crop = s.many(turnip(), t.turnips.length), at = new THREE.Matrix4(), q = new THREE.Quaternion(), pos = new THREE.Vector3(), one = new THREE.Vector3(), low = t.turnips.map(() => 0)
    const up = new THREE.Vector3(0, 1, 0)
    return {
      frame(sim, clock, dt) {
        const p = sim.player, e = (k: number) => 1 - Math.exp(-dt * k)
        for (const d of doors) {
          const { o } = d, since = sim.time - o.struck, cross = o.cross > 0 || since < 0.9
          d.j.position.y = -1.22 * o.gape + (o.up || o.gape > 0.05 ? 0 : Math.sin(clock * 1.7 + o.link.id) * 0.02); d.j.scale.x = 1 - o.gape * 0.04
          // Its lids lift for a knock, or by a hair for the one that only pretends.
          const peeks = o.temper === 'light' && !o.up ? (o.calm > 0 ? 0.6 * (1 - o.calm / QUIET) : 0.75) : 0
          d.wide += ((o.up ? 0 : cross ? 1 : peeks) - d.wide) * e(12)
          d.l.position.y = 1.87 + d.wide * 0.38; d.l.scale.y = 1 - d.wide * 0.4
          d.g.rotation.z = since < 0.5 ? Math.sin(since * 40) * 0.03 * (1 - since * 2) : 0
          const n = (clock * 0.45 + o.link.id * 0.3) % 1, asleep = d.wide < 0.3
          d.z.visible = asleep; d.z.position.set(o.link.x + 0.6 + Math.sin(n * 7) * 0.12 + n * 0.3, 2.2 + n * 0.9, o.link.y + 0.5); d.z.scale.setScalar(0.4 + n * 0.9); d.z.material.opacity = Math.sin(n * Math.PI)
        }
        t.turnips.forEach((o, i) => {
          const far = Math.hypot(o.x - p.x, o.y - p.y), want = far < 1.9 ? 1 : 0
          low[i] += (want - low[i]) * e(want ? 18 : 2.2)
          const peek = 0.03 * Math.sin(clock * 2 + o.v * 9), turn = far < 7 ? Math.atan2(p.x - o.x, p.y - o.y) : o.v * 6 + Math.sin(clock * 0.3 + o.v * 20) * 0.6
          at.compose(pos.set(o.x, -0.12 - low[i] * 0.3 + peek, o.y), q.setFromAxisAngle(up, turn), one.setScalar(0.85 + o.v * 0.5)); crop.setMatrixAt(i, at)
        })
        crop.instanceMatrix.needsUpdate = true
      },
    }
  },
}
function snore(): Pixels { const p = new Pixels(12, 12), c = hex('#e8f4d0'); p.rect(2, 2, 8, 2, c); p.line(8, 3, 2, 9, c, 2); p.rect(2, 9, 8, 2, c); return p.outline() }
