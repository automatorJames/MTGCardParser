import * as THREE from 'three'
import { Model } from '../../../art/models.ts'
import { hex, lit } from '../../../art/pixels.ts'
import { type Car, HALF } from '../../../world/dungeons/archive.ts'
import { hash2, rng } from '../../../world/rng.ts'
import type { Style } from './frame.ts'

// The archive of no color: walls that are drawers from top to bottom, which slide out to have a look as one goes by, brass tubes
// with somebody's post in them, and a reading room with a lamp and a rug that runs on rails over a very long drop.

const STEEL = hex('#9aa39c'), PAPER = hex('#efe9d8'), BRASS = hex('#c8a252'), GREEN = hex('#4f7a68'), WOOD = hex('#8a6a50'), INK = hex('#2a2a30')

/** The front of a drawer, looking south, a third of a tile wide, with its body behind it. */
function drawer(): Model {
  const m = new Model()
  m.box(-0.15, 0, -0.5, 0.3, 0.26, 0.5, lit(STEEL, 0.7)); m.box(-0.158, -0.01, -0.02, 0.316, 0.28, 0.035, lit(STEEL, 1.08)); m.box(-0.075, 0.13, 0.015, 0.15, 0.08, 0.01, PAPER); m.box(-0.05, 0.05, 0.015, 0.1, 0.03, 0.03, BRASS)
  for (let i = 0; i < 6; i++) m.box(-0.12, 0.24, -0.44 + i * 0.07, 0.24, 0.05 + (i % 3) * 0.015, 0.012, i % 4 === 1 ? hex('#d86a5a') : PAPER)
  return m
}
/** The room that goes about: floor, a rail round it, a lamp, and everything one needs for a short wait. */
function car(): Model {
  const m = new Model(), r = rng(6), n = HALF
  m.box(-n + 0.05, -0.34, -n + 0.05, n * 2 - 0.1, 0.3, n * 2 - 0.1, lit(WOOD, 0.55)); m.box(-n + 0.05, -0.06, -n + 0.05, n * 2 - 0.1, 0.06, n * 2 - 0.1, lit(WOOD, 1.05), 'roof')
  m.box(-1.7, 0, -1.7, 3.4, 0.015, 3.4, hex('#8a4a50')); m.box(-1.5, 0.004, -1.5, 3, 0.016, 3, hex('#a85e5e')); m.box(-1.2, 0.01, -1.2, 2.4, 0.014, 2.4, hex('#c89a70')); m.box(-1, 0.016, -1, 2, 0.012, 2, hex('#a85e5e'))
  // Low panels at the corners; the middles are its doors.
  for (const s of [-1, 1]) for (const t of [-1, 1]) {
    const box = (x0: number, z0: number, x1: number, z1: number) => { m.box(Math.min(x0, x1), 0, Math.min(z0, z1), Math.abs(x1 - x0), 0.72, Math.abs(z1 - z0), GREEN, 'roof'); m.box(Math.min(x0, x1) - 0.03, 0.72, Math.min(z0, z1) - 0.03, Math.abs(x1 - x0) + 0.06, 0.07, Math.abs(z1 - z0) + 0.06, BRASS) }
    box(s * 1.5, t * (n - 0.3), s * (n - 0.08), t * (n - 0.12)); box(s * (n - 0.3), t * 1.5, s * (n - 0.12), t * (n - 0.3)); m.tube([s * (n - 0.2), 0, t * (n - 0.2)], [s * (n - 0.2), t < 0 ? 2.3 : 1.05, t * (n - 0.2)], 0.09, 0.08, 7, BRASS); m.soft(s * (n - 0.2), t < 0 ? 2.38 : 1.12, t * (n - 0.2), 0.13, 0.13, 0.13, lit(BRASS, 1.2), r)
  }
  m.box(-n + 0.2, 2.22, -n + 0.14, n * 2 - 0.4, 0.09, 0.12, BRASS)
  m.box(-2.3, 0, -1.95, 0.8, 0.4, 0.75, hex('#6a4a68')); m.box(-2.3, 0.4, -2.02, 0.8, 0.45, 0.2, hex('#7d5a7a')); m.box(-2.26, 0.4, -1.8, 0.72, 0.1, 0.56, hex('#8d6a8a')); m.tube([-2.1, 0, 1.75], [-2.1, 1.3, 1.75], 0.035, 0.035, 6, BRASS); m.tube([-2.1, 1.25, 1.75], [-2.1, 1.6, 1.75], 0.28, 0.13, 10, hex('#ffe6a8'), 'glow')
  return m
}
function handle(way: 1 | -1): { post: Model; arm: Model } {
  const post = new Model(), arm = new Model()
  post.box(-0.2, 0, -0.16, 0.4, 0.62, 0.32, GREEN); post.box(-0.24, 0.62, -0.2, 0.48, 0.07, 0.4, BRASS); const c = way > 0 ? hex('#5fae6a') : hex('#c85a4a'); post.tri([-0.09, 0.3 - way * 0.07, 0.17], [0.09, 0.3 - way * 0.07, 0.17], [0, 0.3 + way * 0.11, 0.17], c); post.tri([0.09, 0.3 - way * 0.07, 0.17], [-0.09, 0.3 - way * 0.07, 0.17], [0, 0.3 + way * 0.11, 0.17], c)
  arm.tube([0, 0, 0], [0, 0.6, 0], 0.03, 0.025, 6, BRASS); arm.soft(0, 0.64, 0, 0.09, 0.09, 0.09, c, rng(1))
  return { post, arm }
}

export const archive: Style = {
  mood: { light: [226, 232, 214], sky: [150, 164, 160], bright: 0.55, fog: [22, 26, 28], haze: 0.12, mote: [240, 236, 214], moteFall: 0.12, motes: 0.6 },
  lantern: ['#ffeccc', 8, 8.5],
  floor(p, kind) {
    const base = kind % 2 ? hex('#8f9a90') : hex('#a7b0a4')
    p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(base, 0.76) : hash2(x, y, kind) > 0.94 ? lit(base, 0.88) : hash2(x + 3, y, kind) > 0.95 ? lit(base, 1.12) : base))
    // A slip of paper that nobody has filed.
    if (kind > 9) { p.poly([[4, 5], [11, 4], [12, 11], [5, 12]], PAPER); for (const y of [6, 8, 10]) p.line(6, y, 10, y, lit(PAPER, 0.62)) }
  },
  lay: (_, i, j) => (hash2(i, j, 8) > 0.94 ? 10 + ((i + j) % 2) : ((i + j) % 2) + 2 * Math.floor(hash2(i, j, 21) * 4)),
  wall: { side: lit(STEEL, 0.82), cap: lit(STEEL, 1.12), foot: lit(GREEN, 0.9), skin: 'plain', tall: 2.2 },
  front(m, x, z, nth, _, s) {
    m.box(x, 0, z, 1, 2.12, 0.05, lit(STEEL, 0.52))
    const all = ((s as Drawers).all ??= [])
    if (nth % 6 === 5) { m.box(x + 0.1, 1.3, z + 0.03, 0.8, 0.62, 0.04, PAPER); m.box(x + 0.06, 1.26, z + 0.02, 0.88, 0.7, 0.03, WOOD); m.tube([x + 0.5, 1.61, z + 0.07], [x + 0.5, 1.61, z + 0.09], 0.24, 0.24, 14, lit(PAPER, 1)); ((s as Drawers).clocks ??= []).push([x + 0.5, 1.61, z + 0.1]); for (let i = 0; i < 9; i++) all.push([x + 0.17 + (i % 3) * 0.33, 0.16 + Math.floor(i / 3) * 0.31, z + 0.06]); s.light(x + 0.5, 1.7, z + 0.9, 6, '#ffe8b8'); return }
    for (let i = 0; i < 18; i++) all.push([x + 0.17 + (i % 3) * 0.33, 0.16 + Math.floor(i / 3) * 0.31, z + 0.06])
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'cabinet') { const c = v > 0.5 ? GREEN : lit(STEEL, 0.95); m.box(x - 0.28, 0, z - 0.26, 0.56, 0.98, 0.5, c); for (let i = 0; i < 3; i++) { const out = i === Math.floor(v * 7) % 3 ? 0.16 : 0; m.box(x - 0.25, 0.06 + i * 0.31, z + 0.22, 0.5, 0.27, 0.035 + out, lit(c, 1.18)); m.box(x - 0.07, 0.17 + i * 0.31, z + 0.255 + out, 0.14, 0.04, 0.03, BRASS) } m.box(x - 0.2, 0.98, z - 0.16, 0.36, 0.05 + v * 0.2, 0.28, PAPER); return }
    if (what === 'lampdesk') { m.box(x - 0.4, 0.5, z - 0.24, 0.8, 0.07, 0.5, WOOD); for (const [u, w] of [[-0.36, -0.2], [0.3, -0.2], [-0.36, 0.18], [0.3, 0.18]]) m.box(x + u, 0, z + w, 0.06, 0.5, 0.06, lit(WOOD, 0.75)); m.tube([x + 0.18, 0.57, z - 0.05], [x + 0.18, 0.82, z - 0.05], 0.02, 0.02, 5, BRASS); m.tube([x + 0.18, 0.8, z - 0.05], [x + 0.18, 0.93, z - 0.05], 0.17, 0.08, 9, hex('#6ae0a0'), 'glow'); m.box(x - 0.3, 0.57, z - 0.1, 0.24, 0.02, 0.3, PAPER); m.box(x - 0.05, 0.57, z + 0.05, 0.08, 0.09, 0.05, hex('#c8423a')); s.light(x + 0.18, 0.95, z + 0.5, 9, '#c8ffd8'); return }
    for (let k = 0; k < 3; k++) { const u = x - 0.2 + k * 0.2, n = 3 + Math.floor(r() * 9); for (let i = 0; i < n; i++) m.box(u - 0.11 + (r() - 0.5) * 0.05, i * 0.045, z - 0.16 + (k % 2) * 0.12 + (r() - 0.5) * 0.05, 0.24, 0.04, 0.3, lit(PAPER, 0.86 + r() * 0.16)) }
  },
  hole: { side: lit(STEEL, 0.62), floor: hex('#0c0f12'), down: 5 },
  fountain: { stone: hex('#c4c9c0'), water: '#a8e0e8' },
  fit(s) {
    const c = s.d.trick as Car, { kit, d } = s, { group } = kit, w = s as Drawers, spots = w.all ?? []
    const all = s.many(drawer(), spots.length), at = new THREE.Matrix4(), out = spots.map(() => 0)
    spots.forEach(([x, y, z], i) => { all.setMatrixAt(i, at.makeTranslation(x, y, z)) })
    const rails = new Model(), north = c.stops.at(-1)!.y - HALF, south = c.stops[0].y + HALF + 1
    for (const u of [-1.6, 1.6]) rails.box(c.x + u - 0.06, -0.62, north, 0.12, 0.12, south - north, lit(STEEL, 0.9)); for (let y = north + 0.5; y < south; y += 1.1) rails.box(c.x - 2.2, -0.72, y, 4.4, 0.1, 0.24, lit(WOOD, 0.6))
    kit.add(rails)
    const room = new THREE.Group(); kit.add(car(), room); group.add(room)
    const pulls = c.handles.map(({ site, way }) => { const { post, arm } = handle(way), g = s.put(post, site.x, site.y, site), a = new THREE.Group(); a.position.y = 0.66; kit.add(arm, a, site); g.add(a); return { site, way, g, a } })
    s.light(c.x - 2.1, 1.7, c.y + 2, 11, '#ffdf9a'); const glow = s.fires.at(-1)!
    // The drawers with something in them stand open a little, and lit.
    const files = c.drawers.map(o => { const m = new Model(); m.box(-0.4, 0, -0.3, 0.8, 1.3, 0.5, GREEN); m.box(-0.44, 1.3, -0.34, 0.88, 0.07, 0.58, BRASS); for (const y of [0.08, 0.96]) m.box(-0.34, y, 0.2, 0.68, 0.28, 0.03, lit(GREEN, 1.25)); const g = s.put(m, o.site.x, o.site.y, o.site), t = new Model(), slide = new THREE.Group(); t.box(-0.34, 0.44, -0.25, 0.68, 0.42, 0.5, lit(GREEN, 1.5)); t.box(-0.1, 0.6, 0.25, 0.2, 0.05, 0.05, BRASS); for (let i = 0; i < 6; i++) t.box(-0.28, 0.84, -0.2 + i * 0.07, 0.56, 0.08 + (i === 3 ? 0.1 : 0), 0.015, i === 3 ? hex('#ffd05a') : PAPER, i === 3 ? 'glow' : 'plain'); kit.add(t, slide, o.site); g.add(slide); s.light(o.site.x, 1.5, o.site.y + 0.9, 9, '#ffd878', () => (o.pulled ? 0.25 : 1)); return { o, slide, far: o.pulled ? 1 : 0 } })
    // Tubes along the tops of the walls, with post in them.
    const long: { x0: number; x1: number; z: number }[] = d.rooms.filter(o => o.role !== 'entry').map(o => ({ x0: o.x0, x1: o.x1 + 1, z: o.y0 - 0.1 })), pipes = new Model()
    for (const o of long) { pipes.tube([o.x0 - 0.4, 2.52, o.z], [o.x1 + 0.4, 2.52, o.z], 0.045, 0.045, 6, BRASS); pipes.tube([o.x0 - 0.4, 2.78, o.z], [o.x1 + 0.4, 2.78, o.z], 0.045, 0.045, 6, BRASS); for (let x = o.x0; x <= o.x1; x += 1.5) pipes.tube([x, 2.65, o.z], [x + 0.08, 2.65, o.z], 0.17, 0.17, 10, BRASS); for (const x of [o.x0 - 0.4, o.x1 + 0.4]) pipes.soft(x, 2.65, o.z, 0.2, 0.2, 0.2, lit(BRASS, 0.8), rng(2)) }
    kit.add(pipes)
    const pill = new Model(); pill.tube([-0.16, 0, 0], [0.16, 0, 0], 0.1, 0.1, 8, hex('#e87a5a')); pill.tube([-0.2, 0, 0], [-0.16, 0, 0], 0.12, 0.12, 8, INK); pill.tube([0.16, 0, 0], [0.2, 0, 0], 0.12, 0.12, 8, INK)
    const post = long.map((o, n) => ({ o, g: s.put(pill, o.x0, o.z, undefined, 2.65), n }))
    // The way to the management: a shutter, which goes up when one is filed for it.
    const last = d.links.at(-1)!, shutter = new Model(); for (let i = 0; i < 7; i++) shutter.box(0, i * 0.27, -0.05, 3, 0.25, 0.1, lit(STEEL, i % 2 ? 0.9 : 1.1)); shutter.box(1, 0.9, 0.06, 1, 0.5, 0.02, PAPER); shutter.box(1.1, 1.18, 0.08, 0.8, 0.08, 0.01, hex('#c8423a')); for (let i = 0; i < 2; i++) shutter.box(1.15, 0.98 + i * 0.09, 0.08, 0.6, 0.03, 0.01, INK)
    s.gate({ ...last, get open() { return last.open }, y: last.y - 0.5 }, shutter)
    const hands = (w.clocks ?? []).map(([x, y, z]) => { const m = new Model(); m.box(-0.012, 0, 0, 0.024, 0.19, 0.012, INK); return s.put(m, x, z, undefined, y) })
    return {
      frame(sim, clock, dt) {
        const p = sim.player, ease = (k: number) => 1 - Math.exp(-dt * k)
        room.position.set(c.x, c.to === null ? 0 : Math.sin(clock * 31) * 0.012, c.y)
        for (const { site, way, g, a } of pulls) { g.position.set(site.x, room.position.y, site.y); const on = c.to !== null && Math.sign(c.stops[c.at].y - c.stops[c.to].y) === way; a.rotation.x += ((on ? 0.75 : -0.35) - a.rotation.x) * ease(12) }
        glow.at.set(c.x - 2.1, 1.7, c.y + 2)
        // A ripple of drawers goes along the wall with whoever walks by it.
        spots.forEach(([x, y, z], i) => {
          const far = Math.hypot(p.x - x, (p.y - z) * 0.8), like = hash2(i, 3, 9), want = far < 2.6 && like > 0.45 ? (1 - far / 2.6) * (0.24 + like * 0.3) : 0
          if (Math.abs(want - out[i]) < 0.001) return
          out[i] += (want - out[i]) * ease(want > out[i] ? 9 : 4); all.setMatrixAt(i, at.makeTranslation(x, y, z + out[i]))
        })
        all.instanceMatrix.needsUpdate = true
        for (const f of files) { f.far += ((f.o.pulled ? 1 : 0.32 + Math.sin(clock * 2) * 0.05) - f.far) * ease(7); f.slide.position.z = f.far * 0.42 }
        for (const { o, g, n } of post) { const t = (clock * 0.33 + n * 0.37) % 1.6; g.visible = t < 1; g.position.x = o.x0 + (o.x1 - o.x0) * (n % 2 ? 1 - t : t) }
        for (const h of hands) h.rotation.z = -Math.floor(clock * 2) * 0.35
      },
    }
  },
}
interface Drawers { all?: [number, number, number][]; clocks?: [number, number, number][] }
