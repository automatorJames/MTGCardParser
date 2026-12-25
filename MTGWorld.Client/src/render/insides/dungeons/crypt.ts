import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, mix, type RGB } from '../../../art/pixels.ts'
import { hash2, rng } from '../../../world/rng.ts'
import { type Bells, WAVE } from '../../../world/dungeons/crypt.ts'
import { bars, ring, type Stage, type Style, type V3 } from './frame.ts'
import { shaft } from '../inside.ts'

// The white crypt: pale marble and gold, moonlight through colored glass lying about on the floor, bells on frames, and saints in
// their niches, who look up as a note goes by them.

const MARBLE = hex('#d9d6e4'), GOLD = hex('#f0c048'), SHADE = hex('#8d88a6'), DARK = hex('#4c4666'), WAX = hex('#fff3d2'), OAK = hex('#7a5238')
/** A color to a note, low to high. */
export const NOTES = ['#7a6cff', '#4aa8ff', '#54e0a8', '#ffd34a', '#ff7ab8', '#fff2c0']
const GLASS = ['#ff6a8a', '#5aa8ff', '#ffd05a', '#7adf9a', '#b08aff'].map(hex)

/** One of the saints: a robe, folded hands, and a face that has seen every kind of funeral. */
function saint(v: number): Model {
  const m = new Model(), r = rng(Math.floor(v * 999)), c = lit(MARBLE, 0.98), low = lit(SHADE, 1)
  m.tube([0, 0, 0], [0, 0.42, 0], 0.17, 0.12, 8, c); m.tube([0, 0.42, 0], [0, 0.62, 0], 0.13, 0.1, 8, lit(c, 1.03)); m.soft(0, 0.74, 0, 0.105, 0.12, 0.1, lit(c, 1.08), r)
  for (const s of [-1, 1]) { m.tube([s * 0.13, 0.55, 0.02], [s * 0.03, 0.42, 0.14], 0.045, 0.035, 5, c); m.box(s * 0.045 - 0.018, 0.745, 0.095, 0.036, 0.016, 0.01, DARK) }
  if (v > 0.66) m.tube([0, 0.84, 0], [0, 1.0, 0], 0.09, 0, 6, c)
  else if (v > 0.33) { m.box(0.1, 0.36, 0.1, 0.1, 0.13, 0.04, low) } else m.soft(0, 0.65, 0.09, 0.06, 0.09, 0.04, low, r)
  return m
}

function bellModel(size: number): Model {
  const m = new Model(), k = size, g = GOLD
  const rings: [number, number][] = [[0, 0.46], [-0.06, 0.44], [0.16, 0.33], [0.42, 0.25], [0.56, 0.17], [0.62, 0.06]]
  for (let i = 1; i < rings.length - 1; i++) m.tube([0, (rings[i][0] - 0.62) * k, 0], [0, (rings[i + 1][0] - 0.62) * k, 0], rings[i][1] * k, rings[i + 1][1] * k, 14, lit(g, i === 1 ? 1.16 : 0.88 + i * 0.06))
  m.tube([0, -0.7 * k, 0], [0, -0.68 * k, 0], 0.47 * k, 0.44 * k, 14, lit(g, 0.72)); m.tube([0, -0.4 * k, 0], [0, -0.36 * k, 0], 0.355 * k, 0.35 * k, 14, lit(g, 0.68))
  m.tube([0, -0.08 * k, 0], [0, 0.04, 0], 0.05, 0.05, 6, DARK); m.tube([0, -0.55 * k, 0], [0, -0.8 * k, 0], 0.03, 0.035, 6, DARK); m.soft(0, -0.82 * k, 0, 0.08 * k, 0.08 * k, 0.08 * k, DARK, rng(1))
  return m
}
function frameModel(note: number): Model {
  const m = new Model(), c = hex(NOTES[note])
  for (const s of [-1, 1]) { m.box(s * 0.66 - 0.07, 0, -0.07, 0.14, 1.95, 0.14, OAK); m.box(s * 0.66 - 0.14, 0, -0.3, 0.28, 0.12, 0.6, lit(OAK, 0.8)); m.quad([s * 0.66 - 0.03, 0.12, 0.28], [s * 0.66 + 0.03, 0.12, 0.28], [s * 0.66 + 0.03, 0.7, 0.07], [s * 0.66 - 0.03, 0.7, 0.07], lit(OAK, 1.1)) }
  m.box(-0.86, 1.9, -0.09, 1.72, 0.16, 0.18, lit(OAK, 1.08)); m.box(-0.2, 2.06, -0.05, 0.4, 0.07, 0.1, lit(c, 1), 'glow')
  return m
}

/** The cantor: a clockwork monk who is mostly beard and key. */
function cantor(): { body: Model; arm: Model } {
  const body = new Model(), arm = new Model(), r = rng(4), robe = hex('#8a5a3c'), skin = hex('#f0c8a0')
  body.tube([0, 0, 0], [0, 0.16, 0], 0.4, 0.38, 10, SHADE, 'brick'); body.tube([0, 0.16, 0], [0, 0.72, 0], 0.32, 0.17, 10, robe); body.tube([0, 0.4, 0], [0, 0.45, 0], 0.27, 0.26, 10, WAX)
  body.soft(0, 0.9, 0, 0.19, 0.19, 0.18, skin, r); body.tube([0, 1.0, 0], [0, 1.05, 0], 0.17, 0.12, 9, lit(robe, 0.7)); body.soft(0, 1.07, 0, 0.1, 0.03, 0.1, lit(skin, 1.08), r)
  body.soft(0, 0.77, 0.13, 0.13, 0.17, 0.07, hex('#f4f0ea'), r); body.soft(0, 0.9, 0.19, 0.045, 0.045, 0.045, hex('#e88a7a'), r)
  for (const s of [-1, 1]) { body.box(s * 0.08 - 0.02, 0.94, 0.155, 0.04, 0.045, 0.02, DARK); body.box(s * 0.08 - 0.045, 1.0, 0.15, 0.09, 0.022, 0.02, hex('#f4f0ea')) }
  body.tube([0, 0.5, -0.2], [0, 0.5, -0.4], 0.025, 0.025, 6, GOLD); for (const s of [-1, 1]) body.soft(s * 0.09, 0.5, -0.42, 0.09, 0.07, 0.02, GOLD, r)
  arm.tube([0, 0, 0], [0, 0.02, 0.28], 0.06, 0.045, 6, lit(robe, 1.1)); arm.soft(0, 0.02, 0.31, 0.05, 0.05, 0.05, skin, r); arm.tube([0, 0.02, 0.31], [0, 0.34, 0.42], 0.018, 0.012, 5, WAX)
  return { body, arm }
}

export const crypt: Style = {
  mood: { light: [214, 218, 255], sky: [176, 172, 214], bright: 0.62, fog: [22, 20, 40], haze: 0.1, mote: [255, 244, 214], moteFall: 0.05, motes: 0.55 },
  lantern: ['#ffe6b8', 8, 9],
  floor(p, kind) {
    const base = kind % 2 ? hex('#a9a5bf') : hex('#c2bed3'), vein = hex('#8b86a8')
    p.rect(0, 0, 16, 16, (x, y) => {
      if (x === 0 || y === 0) return lit(base, 0.72)
      if (x === 1 || y === 1) return lit(base, 1.1)
      const q = Math.sin(x * 0.45 + kind * 2.1 + Math.sin(y * 0.5 + kind) * 1.6)
      return q > 0.965 && kind > 5 ? mix(base, vein, 0.4) : hash2(x, y, kind) > 0.94 ? lit(base, 1.08) : base
    })
    // A gold stud where four meet, on one in six.
    if (kind === 10 || kind === 11) p.poly([[8, 3], [13, 8], [8, 13], [3, 8]], (x, y) => (Math.abs(x - 7.5) + Math.abs(y - 7.5) > 3.6 ? lit(GOLD, 0.72) : lit(base, 1.12)))
  },
  // Black and white, as it were, but gently; with a line of gold down the middle of every way.
  lay: (_, i, j) => (hash2(i, j, 5) > 0.93 ? 10 + ((i + j) % 2) : ((i + j) % 2) + 2 * Math.floor(hash2(i, j, 21) * 5)),
  wall: { side: lit(MARBLE, 0.92), cap: hex('#f1eff7'), foot: lit(GOLD, 0.7), skin: 'plain' },
  front(m, x, z, nth, r, s) {
    // Every third is a niche, and every third after that a window of colored glass.
    const at = nth % 6
    if (at === 0) {
      m.box(x + 0.14, 0.42, z, 0.72, 1.3, 0.03, lit(SHADE, 0.62)); m.tube([x + 0.5, 1.72, z - 0.02], [x + 0.5, 1.72, z + 0.03], 0.36, 0.36, 12, lit(SHADE, 0.62)); m.box(x + 0.06, 0.34, z, 0.88, 0.1, 0.26, lit(MARBLE, 1.05))
      m.box(x + 0.04, 0.44, z, 0.1, 1.3, 0.07, lit(MARBLE, 1.02)); m.box(x + 0.86, 0.44, z, 0.1, 1.3, 0.07, lit(MARBLE, 1.02));
      (s as Saints).saints ??= []; (s as Saints).saints!.push([x + 0.5, z + 0.12, r()])
    } else if (at === 3) {
      m.box(x + 0.1, 0.5, z, 0.8, 1.5, 0.05, lit(GOLD, 0.62))
      for (let v = 0; v < 5; v++) for (let u = 0; u < 3; u++) m.box(x + 0.16 + u * 0.235, 0.56 + v * 0.28, z + 0.03, 0.205, 0.25, 0.04, lit(GLASS[Math.floor(hash2(x * 3 + u, v, 8) * 5)], 0.9), 'glow');
      (s as Saints).panes ??= []; (s as Saints).panes!.push([x, z])
    } else if (at === 1 || at === 5) { m.box(x + (at === 1 ? 0.7 : 0.1), 0, z, 0.2, 1.95, 0.14, lit(MARBLE, 1.04)); m.box(x + (at === 1 ? 0.64 : 0.04), 1.9, z, 0.32, 0.12, 0.2, lit(GOLD, 0.9)) }
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'coffin') {
      const turn = v > 0.5, w = turn ? 0.42 : 0.8, d = turn ? 0.8 : 0.42
      m.box(x - w / 2 - 0.05, 0, z - d / 2 - 0.05, w + 0.1, 0.12, d + 0.1, lit(SHADE, 0.9)); m.box(x - w / 2, 0.12, z - d / 2, w, 0.34, d, lit(MARBLE, 0.94)); m.box(x - w / 2 - 0.04, 0.46, z - d / 2 - 0.04, w + 0.08, 0.09, d + 0.08, lit(MARBLE, 1.1))
      // Whoever is in there sleeps in a nightcap, which hangs out.
      if (v < 0.25) { m.tube([x + w / 2, 0.44, z + 0.08], [x + w / 2 + 0.16, 0.3, z + 0.14], 0.07, 0.02, 6, hex('#d8546a')); m.soft(x + w / 2 + 0.17, 0.27, z + 0.15, 0.04, 0.04, 0.04, WAX, r) }
      else m.box(x - 0.05, 0.55, z - 0.14, 0.1, 0.02, 0.28, GOLD)
      return
    }
    candles(m, x, z, r, s, GOLD)
  },
  hole: { side: SHADE, floor: hex('#141022') },
  fountain: { stone: lit(MARBLE, 0.95), water: '#8fc8ff' },
  fit(s) {
    const t = s.d.trick as Bells, { kit } = s, all = s as Saints
    // Light through the glass, lying on the floor before each window in its colors.
    for (const [x, z] of all.panes ?? []) {
      const beam = kit.soft(shaft([[x + 0.1, 1.9, z + 0.05], [x + 0.9, 1.9, z + 0.05]], [[x + 0.5, 0.05, z + 2.7], [x + 1.6, 0.05, z + 2.7]], '#e8e4ff'), 0.16)
      kit.group.add(beam)
      const pos: number[] = [], col: number[] = [], k = new THREE.Color()
      for (let v = 0; v < 5; v++) for (let u = 0; u < 3; u++) {
        const c = GLASS[Math.floor(hash2(x * 3 + u, v, 8) * 5)], X = x + 0.35 + u * 0.3 + (4 - v) * 0.09, Z = z + 0.7 + (4 - v) * 0.36
        k.setRGB(c[0] / 255, c[1] / 255, c[2] / 255, THREE.SRGBColorSpace)
        for (const [a, b] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) { pos.push(X + a * 0.27 + b * 0.09, 0.02, Z + b * 0.33); col.push(k.r, k.g, k.b) }
      }
      const g = new THREE.BufferGeometry()
      g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3))
      kit.group.add(kit.soft(g, 0.42))
    }
    const gone: { g: THREE.Group; halo: THREE.Mesh; x: number; z: number; woke: number }[] = (all.saints ?? []).map(([x, z, v]) => {
      const g = s.put(saint(v), x, z, undefined, 0.44), halo = ring(kit, '#ffd86a')
      halo.scale.setScalar(0.17); halo.position.set(x, 1.5, z); halo.rotation.x = 0.5; kit.group.add(halo)
      return { g, halo, x, z, woke: 9 }
    })
    const bells = t.bells.map(b => {
      const size = 1.12 - b.note * 0.13, sw = new THREE.Group()
      s.put(frameModel(b.note), b.site.x, b.site.y, b.site)
      sw.position.set(b.site.x, 1.9, b.site.y)
      kit.add(bellModel(size), sw, b.site); kit.group.add(sw)
      s.light(b.site.x, 1.1, b.site.y + 0.7, 8, NOTES[b.note], sim => Math.max(0.12, 1.4 - (sim.time - b.rung) * 1.2))
      return { b, sw, size }
    })
    const cantors = t.cantors.map(c => { const { body, arm } = cantor(), g = s.put(body, c.site.x, c.site.y, c.site), a = [-1, 1].map(k => { const o = new THREE.Group(); o.position.set(k * 0.19, 0.62, 0.04); kit.add(arm, o, c.site); g.add(o); return o }); s.light(c.site.x, 1.3, c.site.y + 0.6, 6, '#ffd890'); return { c, g, a } })
    const waves = Array.from({ length: 10 }, () => { const m = ring(kit, '#ffffff'); m.visible = false; kit.group.add(m); return m })
    for (const c of t.cantors) s.gate(c.link, bars(lit(GOLD, 0.86), hex('#fff0b0')))
    for (const [x, y] of [s.d.boss]) for (const k of [-1, 1]) s.light(x + k * 4, 1.4, y - 2, 9, k > 0 ? '#ffb0c8' : '#a8c8ff')
    return {
      frame(sim, clock, dt) {
        for (const { b, sw } of bells) { const since = sim.time - b.rung; sw.rotation.x = since >= 0 && since < 4 ? Math.sin(since * 7) * 0.62 * Math.exp(-since * 1.1) : 0 }
        for (const { c, g, a } of cantors) {
          const beats = c.playing >= 0 ? 1 : 0
          g.position.y = Math.abs(Math.sin(clock * (beats ? 10 : 2))) * (beats ? 0.05 : 0.012)
          a.forEach((o, k) => { o.rotation.x = c.link.open ? -1.1 + Math.sin(clock * 9 + k * 3) * 0.4 : beats ? (((c.playing + k) % 2 ? -1 : 0.1) + Math.sin(clock * 10) * 0.12) : -0.15 })
          const p = sim.player, near = Math.hypot(p.x - c.site.x, p.y - c.site.y) < 5
          g.rotation.y += ((near ? Math.atan2(p.x - c.site.x, p.y - c.site.y) * 0.6 : 0) - g.rotation.y) * (1 - Math.exp(-dt * 5))
        }
        waves.forEach((m, i) => {
          const w = t.waves[t.waves.length - 1 - i]
          m.visible = !!w
          if (!w) return
          m.position.set(w.x, 0.05, w.y); m.scale.set(0.3 + w.t * WAVE.pace, 1, 0.3 + w.t * WAVE.pace)
          const stuff = m.material as THREE.MeshBasicMaterial
          stuff.color.set(NOTES[w.note]); stuff.opacity = 1.1 * Math.max(0, 1 - w.t / WAVE.time)
        })
        for (const o of gone) {
          if (t.waves.some(w => Math.abs(Math.hypot(w.x - o.x, w.y - o.z) - w.t * WAVE.pace) < 0.5)) o.woke = 0
          o.woke += dt
          const up = Math.max(0, 1 - o.woke / 0.9)
          o.g.rotation.x = -0.28 * up; o.halo.position.y = 1.44 + 0.3 * Math.sin(Math.min(1, up) * Math.PI) ; (o.halo.material as THREE.MeshBasicMaterial).opacity = 0.35 + up
        }
      },
    }
  },
}
interface Saints extends Stage { saints?: [number, number, number][]; panes?: [number, number][] }

/** A stand of candles of different heights, all burning. */
export function candles(m: Model, x: number, z: number, r: () => number, s: Stage, metal: RGB, lights = 8) {
  m.tube([x, 0, z], [x, 0.06, z], 0.2, 0.17, 8, lit(metal, 0.7)); m.tube([x, 0.06, z], [x, 0.7, z], 0.035, 0.035, 6, metal); m.tube([x, 0.7, z], [x, 0.76, z], 0.3, 0.34, 10, lit(metal, 0.85))
  const spots: V3[] = [[0, 0, 0], [-0.2, 0, 0.05], [0.2, 0, 0.04], [0.06, 0, 0.2]]
  spots.forEach(([u, , w], i) => { const t = 0.12 + r() * 0.22 + (i ? 0 : 0.1); m.tube([x + u, 0.76, z + w], [x + u, 0.76 + t, z + w], 0.05, 0.045, 6, WAX); s.fire(x + u, 0.75 + t, z + w + 0.01, 0.2, i ? 0 : lights) })
}
