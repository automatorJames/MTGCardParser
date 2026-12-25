import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit, Pixels, type RGB } from '../../../art/pixels.ts'
import { run, type Waters } from '../../../world/dungeons/library.ts'
import { hash2, rng } from '../../../world/rng.ts'
import type { Style } from './frame.ts'

// The blue library: walls that are books to the top, green lamps still burning, light off the water wandering over all of it,
// a flat sheet of sea that comes in over the carpet and goes out again, and books that would rather not be read just now.

const WOOD = hex('#4f3a4a'), PLANK = hex('#7a5a52'), BRASS = hex('#d2a24a')
const SPINES = ['#b8495a', '#3f7fae', '#d0a04a', '#4f9a80', '#8a5aa8', '#c8c0b0', '#2f5a86', '#a86a3a'].map(hex)

function books(m: Model, x: number, y: number, z: number, w: number, r: () => number, deep = 0.14, most = 0.3) {
  for (let u = 0; u < w - 0.05;) {
    const t = 0.05 + r() * 0.055, h = most * (0.68 + r() * 0.3)
    if (r() < 0.09) { u += t; continue }
    const c = lit(SPINES[Math.floor(r() * 8)], 0.8 + r() * 0.3)
    m.box(x + u, y, z, Math.min(t, w - u) - 0.008, h, deep, c)
    if (t > 0.075) m.box(x + u, y + h * 0.7, z + deep, t - 0.01, 0.02, 0.005, BRASS)
    u += t
  }
}
/** A bookcase on its back, which is a raft. */
function raft(): Model {
  const m = new Model(), r = rng(12)
  m.box(-1.45, -0.26, -0.46, 2.9, 0.2, 0.92, lit(PLANK, 0.72)); m.box(-1.45, -0.06, -0.46, 2.9, 0.06, 0.92, PLANK)
  for (let i = 0; i < 4; i++) m.box(-1.45 + i * 0.95, 0, -0.46, 0.06, 0.03, 0.92, lit(PLANK, 1.2))
  for (const z of [-0.46, 0.4]) m.box(-1.45, 0, z, 2.9, 0.03, 0.06, lit(PLANK, 1.15))
  for (let i = 0; i < 9; i++) { const c = SPINES[Math.floor(r() * 8)]; m.box(-1.3 + i * 0.3, -0.01, -0.3 + r() * 0.3, 0.2, 0.022, 0.26, lit(c, 0.95)) }
  return m
}
function wheel(): { post: Model; round: Model } {
  const post = new Model(), round = new Model()
  post.box(-0.3, 0, -0.26, 0.6, 0.14, 0.5, lit(BRASS, 0.5)); post.tube([0, 0.14, -0.05], [0, 1.0, -0.05], 0.13, 0.11, 8, hex('#3f7f86')); post.tube([0, 0.5, -0.05], [0, 0.6, -0.05], 0.17, 0.17, 8, BRASS); post.tube([0, 1.0, -0.12], [0, 1.0, 0.2], 0.1, 0.07, 8, BRASS)
  post.tube([-0.34, 0.14, -0.1], [-0.34, 1.75, -0.1], 0.07, 0.07, 7, hex('#3f7f86')); post.tube([-0.34, 0.8, -0.1], [0, 0.8, -0.1], 0.05, 0.05, 6, hex('#3f7f86'))
  const n = 12, at = (i: number): [number, number, number] => [Math.cos((i / n) * 6.283) * 0.42, Math.sin((i / n) * 6.283) * 0.42, 0]
  for (let i = 0; i < n; i++) round.tube(at(i), at(i + 1), 0.05, 0.05, 6, hex('#d8485a'))
  for (let i = 0; i < 6; i++) { const [x, y] = at(i * 2); round.tube([0, 0, 0], [x, y, 0], 0.03, 0.03, 5, BRASS); round.soft(x * 1.14, y * 1.14, 0, 0.06, 0.06, 0.06, BRASS, rng(i)) }
  round.soft(0, 0, 0.03, 0.09, 0.09, 0.07, BRASS, rng(2))
  return { post, round }
}
function caustics(): Pixels {
  const p = new Pixels(64, 64)
  p.rect(0, 0, 64, 64, (x, y) => {
    // Repeats at its edges.
    const a = (x / 64) * 6.283, b = (y / 64) * 6.283, v = Math.sin(a * 2 + Math.sin(b * 3) * 1.1) + Math.sin(b * 2 + Math.sin(a * 2 + 1) * 1.4) + Math.sin(a + b * 2 + Math.sin(a * 3) * 0.7)
    const q = Math.max(0, 1 - Math.abs(v) * 2.1)
    return q > 0.6 ? [150, 214, 236] : q > 0.25 ? [54, 104, 136] : [0, 0, 0]
  })
  return p
}
function book(open: boolean): Pixels {
  const p = new Pixels(14, 10)
  if (open) { p.poly([[7, 7], [0, 1], [0, 4], [7, 10]], hex('#f6efdc')); p.poly([[7, 7], [14, 1], [14, 4], [7, 10]], hex('#e8dcc0')); p.line(0, 4, 7, 9, hex('#a83a4a')); p.line(13, 4, 7, 9, hex('#a83a4a')) }
  else { p.poly([[7, 5], [0, 7], [0, 9], [7, 7]], hex('#f6efdc')); p.poly([[7, 5], [14, 7], [14, 9], [7, 7]], hex('#e8dcc0')); p.line(0, 9, 7, 7, hex('#a83a4a')); p.line(13, 9, 7, 7, hex('#a83a4a')) }
  return p.outline()
}
/** Whoever lives in it, from above: mostly tail, and in spectacles. */
function shadow(): Pixels {
  const p = new Pixels(96, 34), c: RGB = [8, 26, 46]
  p.ellipse(62, 17, 26, 11, c); p.poly([[40, 12], [12, 4], [2, 0], [9, 17], [2, 33], [12, 30], [40, 22]], c); p.poly([[60, 8], [48, 0], [70, 8]], c); p.poly([[60, 26], [48, 34], [70, 26]], c)
  for (const y of [11, 22]) { p.ellipse(82, y, 3.4, 3.4, [150, 214, 236]); p.ellipse(82, y, 2, 2, c) }
  p.line(82, 14, 82, 19, [150, 214, 236])
  return p
}

export const library: Style = {
  mood: { light: [120, 190, 236], sky: [84, 140, 190], bright: 0.5, fog: [6, 20, 36], haze: 0.22, mote: [170, 230, 255], moteFall: -0.12, motes: 0.7 },
  lantern: ['#ffd9a0', 9, 8.5],
  floor(p, kind) {
    const base = kind % 3 === 0 ? hex('#41597a') : hex('#3b5071')
    p.rect(0, 0, 16, 16, (x, y) => {
      const row = Math.floor(y / 4), seam = (x + row * 5 + kind * 3) % 16 === 0
      if (y % 4 === 0 || seam) return lit(base, 0.7)
      return hash2(x >> 1, y, kind) > 0.86 ? lit(base, 0.88) : hash2(row, kind, 3) > 0.5 ? lit(base, 1.08) : base
    })
    if (kind > 8) { const c = kind === 11 ? hex('#7d3f5c') : hex('#8a4763'); p.rect(0, 0, 16, 16, (x, y) => (kind === 9 && (x < 2 || x === 3) ? BRASS : kind === 10 && (x > 13 || x === 12) ? BRASS : hash2(x, y, kind) > 0.8 ? lit(c, 0.88) : (x + y) % 8 === 0 && (x - y + 16) % 8 === 0 ? lit(c, 1.25) : c)) }
  },
  // A long carpet down the middle of every room.
  lay(d, i, j) { const o = d.rooms.find(q => i >= q.x0 && i <= q.x1 && j > q.y0 && j < q.y1), u = o ? i - Math.floor(o.x) : 9; return Math.abs(u) < 2 ? (u === -1 ? 9 : u === 1 ? 10 : 11) : Math.floor(hash2(i, j, 21) * 9) },
  wall: { side: hex('#2c4058'), cap: hex('#5b7a94'), foot: WOOD, tall: 2.35 },
  front(m, x, z, nth, r, s) {
    // Books to the top, with a lamp here and there and a ladder where nobody needs one.
    m.box(x, 0, z, 1, 2.3, 0.04, lit(WOOD, 0.6))
    for (let v = 0; v < 5; v++) { m.box(x, 0.1 + v * 0.44, z, 1, 0.05, 0.3, PLANK); books(m, x + 0.05, 0.15 + v * 0.44, z + 0.06, 0.92, r, 0.16, 0.36) }
    m.box(x - 0.03, 0, z, 0.07, 2.36, 0.32, WOOD); m.box(x, 2.3, z, 1, 0.08, 0.34, lit(PLANK, 1.1))
    if (nth % 4 === 1) { m.tube([x + 0.5, 1.62, z + 0.3], [x + 0.5, 1.62, z + 0.52], 0.025, 0.025, 5, BRASS); m.tube([x + 0.5, 1.56, z + 0.5], [x + 0.5, 1.72, z + 0.5], 0.17, 0.08, 8, hex('#5fe0a0'), 'glow'); s.light(x + 0.5, 1.45, z + 0.8, 7, '#8affc0') }
    else if (nth % 9 === 4) { for (const u of [0.24, 0.62]) m.tube([x + u, 0, z + 0.75], [x + u, 2.2, z + 0.34], 0.03, 0.03, 5, lit(PLANK, 1.25)); for (let v = 1; v < 7; v++) m.tube([x + 0.24, v * 0.31, z + 0.75 - v * 0.058], [x + 0.62, v * 0.31, z + 0.75 - v * 0.058], 0.02, 0.02, 5, lit(PLANK, 1.25)) }
  },
  stand(m, what, x, z, v, r) {
    if (what === 'stack') { for (let i = 0, y = 0; i < 4 + v * 6; i++) { const t = 0.07 + r() * 0.05, a = (r() - 0.5) * 0.14, c = SPINES[Math.floor(r() * 8)]; m.box(x - 0.26 + a, y, z - 0.19, 0.5, t, 0.38, c); m.box(x - 0.25 + a, y + 0.015, z + 0.185, 0.5, t - 0.03, 0.012, hex('#f0e6cc')); y += t }; return }
    if (what === 'globe') { m.tube([x, 0, z], [x, 0.1, z], 0.24, 0.2, 8, WOOD); m.tube([x, 0.1, z], [x, 0.38, z], 0.04, 0.04, 6, BRASS); m.soft(x, 0.7, z, 0.32, 0.32, 0.32, hex('#3f8fc0'), r); for (let i = 0; i < 6; i++) { const a = r() * 6.28, b = (r() - 0.5) * 1.6; m.soft(x + Math.cos(a) * Math.cos(b) * 0.28, 0.7 + Math.sin(b) * 0.28, z + Math.sin(a) * Math.cos(b) * 0.28, 0.1, 0.09, 0.1, hex('#7ab86a'), r) } return }
    m.tube([x, 0, z], [x, 0.3, z], 0.17, 0.27, 9, hex('#3f7f86')); m.tube([x, 0.3, z], [x, 0.52, z], 0.27, 0.15, 9, hex('#4f97a0')); m.tube([x, 0.52, z], [x, 0.6, z], 0.15, 0.21, 9, BRASS)
    for (let i = 0; i < 6; i++) { const a = i * 1.05, c = hex(i % 2 ? '#ff8a7a' : '#ffb86a'); m.tube([x, 0.58, z], [x + Math.cos(a) * 0.2, 0.86 + (i % 3) * 0.08, z + Math.sin(a) * 0.16], 0.03, 0.05, 5, c) }
  },
  // The ways the water has to do with are trenches, whatever stands in them.
  holes: (d, area) => new Set((d.trick as Waters).wet.flatMap(w => run(w.link)).map(([x, y]) => y * area.w + x)),
  hole: { side: hex('#456a86'), floor: hex('#0c2238'), down: 1.5 },
  fountain: { stone: hex('#8fa9b8'), water: '#6ad8ff' },
  fit(s) {
    const t = s.d.trick as Waters, { kit, area } = s, { group } = kit, still = s.still
    // Stairs of stone down through the trench and up again, or shelves afloat in it.
    const rafts: { g: THREE.Group; n: number }[] = []
    for (const w of t.wet) {
      const l = w.link, long = l.ns ? l.y1 - l.y0 + 1 : l.x1 - l.x0 + 1
      for (let i = 0; i < long; i++) {
        const u = l.ns ? l.x : l.x0 + i + 0.5, v = l.ns ? l.y0 + i + 0.5 : l.y
        if (w.how === 'stairs') {
          const c = lit(hex('#9ab0ba'), 0.82 + (i % 2) * 0.12)
          still.box(u - (l.ns ? 1.35 : 0.48), -1.5, v - (l.ns ? 0.48 : 1.35), l.ns ? 2.7 : 0.96, 1.48, l.ns ? 0.96 : 2.7, c, 'brick')
          // Weed, which it is all over whenever it isn't under.
          for (let k = 0; k < 3; k++) { const h = hash2(i, k, l.id); still.soft(u - (l.ns ? 1 : 0.3) + h * (l.ns ? 2 : 0.6), -0.01, v - (l.ns ? 0.3 : 1) + hash2(k, i, 3) * (l.ns ? 0.6 : 2), 0.14, 0.03, 0.1, hex('#4f9a6a'), rng(k + i)) }
        } else { const g = s.put(raft(), u, v, undefined, 0); if (!l.ns) g.rotation.y = Math.PI / 2; rafts.push({ g, n: i }) }
      }
    }
    const wheels = t.wheels.map(w => { const { post, round } = wheel(), g = s.put(post, w.site.x, w.site.y, w.site), o = new THREE.Group(); o.position.set(0, 1.0, 0.24); kit.add(round, o, w.site); g.add(o); s.light(w.site.x, 1.4, w.site.y + 0.8, 8, '#ff9a8a'); return { w, o } })
    // One sheet of water over everything, and its light.
    const light = kit.keep(new THREE.CanvasTexture(caustics().canvas()))
    light.wrapS = light.wrapT = THREE.RepeatWrapping; light.magFilter = THREE.NearestFilter; light.colorSpace = THREE.SRGBColorSpace
    const plane = (y: number, more: THREE.MeshBasicMaterialParameters, k: number) => { const g = kit.keep(new THREE.PlaneGeometry(area.w, area.h)), uv = g.getAttribute('uv'); for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * area.w * k, uv.getY(i) * area.h * k); g.rotateX(-Math.PI / 2); const m = new THREE.Mesh(g, kit.keep(new THREE.MeshBasicMaterial({ transparent: true, depthWrite: false, ...more }))); m.position.set(area.w / 2, y, area.h / 2); group.add(m); return m }
    const sea = plane(0, { color: '#1f6a98', opacity: 0.6 }, 1), shine = plane(0.03, { map: light, blending: THREE.AdditiveBlending, opacity: 0.4 }, 0.16)
    sea.renderOrder = 1; shine.renderOrder = 2
    const fish = s.sheet(shadow(), 4.4, 1.55, { opacity: 0.5 })
    fish.rotation.x = -Math.PI / 2; fish.rotation.order = 'YXZ'; fish.renderOrder = 1; group.add(fish)
    const wings = [book(true), book(false)].map(p => { const m = kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(new THREE.CanvasTexture(p.canvas())), alphaTest: 0.5, side: THREE.DoubleSide })); m.map!.magFilter = THREE.NearestFilter; m.map!.colorSpace = THREE.SRGBColorSpace; m.color.set('#b8cce0'); return m }), sheet = kit.keep(new THREE.PlaneGeometry(0.42, 0.3))
    const flocks = t.flocks.map((f, n) => ({ f, all: Array.from({ length: f.many }, (_, i) => { const m = new THREE.Mesh(sheet, wings[0]), a = hash2(i, n, 1) * 6.28, q = 0.25 + hash2(n, i, 2) * 0.75; group.add(m); return { m, u: Math.cos(a) * q, v: Math.sin(a) * q * 0.7, k: hash2(i, n, 3) } }) }))
    for (const k of [-1, 1]) s.light(s.d.boss[0] + k * 4, 1.6, s.d.boss[1] - 2, 9, '#7ac8ff')
    return {
      frame(sim, clock) {
        const p = sim.player, room = s.d.rooms.find(o => p.x >= o.x0 - 3 && p.x <= o.x1 + 4 && p.y >= o.y0 - 3 && p.y <= o.y1 + 4)
        const e = t.level * t.level * (3 - 2 * t.level), y = -1.3 + 1.36 * e
        sea.position.y = y + Math.sin(clock * 1.1) * 0.012 * e; (sea.material as THREE.MeshBasicMaterial).opacity = 0.42 + 0.2 * (1 - e)
        shine.position.y = Math.max(0.03, y + 0.02); (shine.material as THREE.MeshBasicMaterial).opacity = 0.2 + e * 0.3
        light.offset.set(clock * 0.021, Math.sin(clock * 0.3) * 0.06 + clock * 0.013)
        rafts.forEach(({ g, n }) => { g.position.y = Math.max(-1.24, y - 0.07 + Math.sin(clock * 1.6 + n) * 0.03 * e); g.rotation.x = Math.sin(clock * 1.2 + n * 2) * 0.02 + (1 - e) * (n % 2 ? 0.12 : -0.09) })
        for (const { w, o } of wheels) { const since = Math.min(1, (sim.time - w.turned) / 1.3); o.rotation.z = (t.high ? 1 : -1) * (since < 1 ? 6.28 * (1 - since) * (1 - since) : 0) }
        fish.visible = !!room && e > 0.5
        if (room) { const a = t.round * 6.28 * 0.8, X = room.x + Math.cos(a) * (room.x1 - room.x0) * 0.36, Z = room.y + Math.sin(a) * (room.y1 - room.y0) * 0.33; fish.position.set(X, y + 0.008, Z); fish.rotation.y = -Math.atan2(Math.cos(a) * 0.33 * (room.y1 - room.y0), -Math.sin(a) * 0.36 * (room.x1 - room.x0)) }
        for (const { f, all } of flocks) {
          const since = sim.time - f.up, gone = since < 5.5
          for (const { m, u, v, k } of all) {
            if (!gone) { m.material = wings[1]; m.position.set(f.x + u, Math.max(0.1, y + 0.06) + (k > 0.7 ? Math.max(0, Math.sin(clock * 5 + k * 40)) * 0.05 : 0), f.y + v); m.rotation.set(-0.9, k * 6, 0); m.scale.setScalar(1); continue }
            // Up in a spiral, once round the room, and down again where they were.
            const q = since / 5.5, up = Math.sin(Math.min(1, q) * Math.PI), a = f.way + k * 2 + since * 2.1, far = up * (1.4 + k * 1.6)
            m.material = wings[Math.floor(clock * 11 + k * 9) % 2]
            m.position.set(f.x + u * (1 - up) + Math.cos(a) * far, 0.15 + up * (1.5 + k), f.y + v * (1 - up) + Math.sin(a) * far * 0.6); m.rotation.set(-0.5, 0, Math.sin(clock * 8 + k * 9) * 0.3)
          }
        }
      },
    }
  },
}
