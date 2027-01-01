import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, legs, sink } from './tools.ts'

type Pt = [number, number]
type Tones = [hi: RGB, mid: RGB, lo: RGB]

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** Something long and round along a way, thick to thin, lit from above; its colors may change on the way from 0 to 1. */
const tube = (p: Pixels, path: Pt[], wide: number, end: number, c: Tones | ((t: number) => Tones)) => {
  const way: Pt[] = path.flatMap((a, i) => { const b = path[i + 1]; if (!b) return [a]; const m = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) * 1.4) || 1; return Array.from({ length: m }, (_, k): Pt => [a[0] + ((b[0] - a[0]) * k) / m, a[1] + ((b[1] - a[1]) * k) / m]) })
  const n = way.length - 1, r = (i: number) => Math.max(0.7, (wide + ((end - wide) * i) / n) / 2), tone = (i: number) => (typeof c === 'function' ? c(i / n) : c)
  way.forEach(([x, y], i) => p.ellipse(x, y, r(i), r(i), tone(i)[2]))
  way.forEach(([x, y], i) => { const k = r(i); if (k > 0.9) p.ellipse(x - k * 0.2, y - k * 0.25, k * 0.76, k * 0.74, tone(i)[1]) })
  way.forEach(([x, y], i) => { const k = r(i); if (k > 1.5) p.ellipse(x - k * 0.38, y - k * 0.48, Math.max(0.85, k * 0.34), Math.max(0.85, k * 0.32), tone(i)[0]) })
}
/** Folds across a tube, as on a worm. */
const folds = (p: Pixels, way: Pt[], wide: number, end: number, every: number, c: RGB) => {
  let gone = 0
  for (let i = 1; i < way.length - 1; i++) {
    const l = Math.hypot(way[i][0] - way[i - 1][0], way[i][1] - way[i - 1][1]); gone += l; if (gone < every || !l) continue
    gone = 0; const r = (wide + ((end - wide) * i) / way.length) / 2 - 1.3, nx = -(way[i][1] - way[i - 1][1]) / l, ny = (way[i][0] - way[i - 1][0]) / l
    p.line(way[i][0] - nx * r, way[i][1] - ny * r, way[i][0] + nx * r, way[i][1] + ny * r, c)
  }
}
const dim = (c: Tones, t: number): Tones => [lit(c[0], t), lit(c[1], t), lit(c[2], t)]
const blend = (a: Tones, b: Tones, t: number): Tones => [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)]
/** Three tones on something round, lit from above and the left. */
const round = (x: number, y: number, rx: number, ry: number, [hi, f, lo]: Tones): Fill => (u, v) => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** Fingers fanned out from a palm: where each ends, by how long it is and how far it turns from the way the hand points. */
const fan = ([x, y]: Pt, way: number, fingers: [turn: number, long: number][]): Pt[][] => fingers.map(([g, l]) => { const a = way + g, b = way + g * 0.55; return [[x, y], [x + Math.cos(a) * l * 0.55, y + Math.sin(a) * l * 0.55], [x + Math.cos(a) * l * 0.55 + Math.cos(b) * l * 0.45, y + Math.sin(a) * l * 0.55 + Math.sin(b) * l * 0.45]] })

/** Battle for Zendikar. */
export const BATTLEFORZENDIKAR = {
  /** A tower of red sinew laced in pale ribs, with a long neck and no face: a hollow cap of bone from which a plate hangs like a beard. Tusks stand on its shoulder, its blue arms part at the elbow and end in great violet hands, and ringed red tentacles arch over it and roll along the ground. */
  ulamogTheCeaselessHunger: { w: 128, h: 120, body: 46, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, d = sink(step), a = (step * Math.PI) / 2, w = [0, 1.5, 0, -1.5][step % 4]
    const bone: Tones = [hex('#f4ecdf'), hex('#cfc4bb'), hex('#8c8391')], slate: Tones = [hex('#8f95a0'), hex('#666b7a'), hex('#40435a')], red: Tones = [hex('#e8794f'), hex('#c04a33'), hex('#7c2931')], worm: Tones = [hex('#f2a288'), hex('#cb5f4b'), hex('#87353c')], ring = hex('#9c4240')
    const blue: Tones = [hex('#6f9ad0'), hex('#3a5c9e'), hex('#25386c')], violet: Tones = [hex('#9a6cdc'), hex('#6238ae'), hex('#3b2274')], nail = hex('#221a3c'), pit = hex('#2a2230')
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d]), P = (q: Pixels, at: Pt[], f: Fill) => q.poly(M(at), f)
    const hand = (x: number, y: number, way: number, t: number, k = 1) => before(p, q => {
      const c = dim(violet, t), f = fan([x, y], way + w * 0.05, [[-0.75, 12 * k], [-0.25, 16 * k], [0.2, 16 * k], [0.62, 13 * k]])
      for (const g of f) { const m = M(g); tube(q, curve(m, 8), 4.4, 2.2, c); q.line(m[2][0], m[2][1], m[2][0] + (m[2][0] - m[1][0]) * 0.45, m[2][1] + (m[2][1] - m[1][1]) * 0.45 + 1, nail, 2) }
      const [[a0, b0]] = M([[x, y]]); q.ellipse(a0, b0, 4.6 * k, 4.4 * k, round(a0, b0, 4.6, 4.4, c))
    })
    const arm = (at: Pt[], wide: number, end: number, t: number, from = 0) => before(p, q => { const c = curve(M(at)); tube(q, c, wide, end, k => dim(blend(blue, violet, Math.min(1, from + k * (1 - from))), t)); for (let i = 6; i < c.length - 3; i += 9) q.line(c[i][0], c[i][1], c[i + 3][0], c[i + 3][1], lit(mix(blue[2], violet[2], i / c.length), t)) })
    const snake = (at: Pt[], wide: number, end: number, i: number, t = 1) => before(p, q => { const c = curve(at.map(([u, v], j) => [cx + e * u + (j ? Math.sin(a + i * 1.7 + j) * 1.4 : 0), v + (j ? Math.cos(a + i * 1.3 + j) * 1.2 : 0)] as Pt), 18); tube(q, c, wide, end, dim(worm, t)); folds(q, c, wide, end, 4, lit(ring, t)) })
    // A loop of tentacle that comes out of the ground and goes back into it.
    const loop = (u: number, wide: number, high: number, r: number, i: number, t = 1) => { const h = high + Math.sin(a + i * 1.9) * 2; before(p, q => { const c = curve([[cx + e * (u - wide), 116], [cx + e * (u - wide * 0.8), 116 - h * 0.7], [cx + e * u, 116 - h], [cx + e * (u + wide * 0.8), 116 - h * 0.7], [cx + e * (u + wide), 116]], 14); tube(q, c, r, r, dim(worm, t)); folds(q, c, r, r, 4, lit(ring, t)) }) }
    const tusk = (u: number, v: number, x: number, y: number, r: number, t = 1) => before(p, q => tube(q, curve(M([[u, v], [(u + x) / 2 - (y < v ? 1 : 0), (v + y) / 2 + 2], [x, y]])), r, 0.8, dim(bone, t)))
    const arches = () => {
      snake([[-14, 92], [-40, 82], [-53, 58], [-40, 26], [-18, 10], [-6, 13]], 11, 4, 0, 0.82)
      snake([[10, 88], [20, 60], [26, 28], [42, 11], [56, 14], [57, 25]], 12, 4, 1, 0.9)
    }
    const nest = () => { loop(4, 11, 32, 12, 5, 0.72); loop(-27, 15, 27, 11, 0); loop(27, 14, 25, 11, 1, 0.92); loop(-6, 17, 25, 14, 2); loop(-46, 8, 15, 9, 3, 0.85); loop(46, 8, 17, 9, 4, 0.85); loop(17, 8, 12, 9, 6, 1.04) }
    const flesh = (x: number): Fill => (u, v) => { const n = Math.sin((u - x) * 0.9 + Math.sin(v * 0.22) * 2); return u > x + 9 ? red[2] : n > 0.72 ? red[0] : n < -0.8 ? red[2] : red[1] }
    if (side) {
      snake([[-8, 92], [-34, 84], [-48, 56], [-36, 26], [-14, 10], [-2, 12]], 11, 4, 0, 0.85); snake([[-12, 96], [-44, 98], [-58, 76], [-53, 54], [-45, 52]], 9, 3, 1, 0.8)
      arm([[8, 50], [22, 50], [36, 40 - w]], 8, 6, 0.7); hand(38, 39 - w, -0.5, 0.72, 0.85); arm([[8, 58], [24, 64], [38, 68 + w]], 8, 6, 0.7); hand(40, 69 + w, 0.9, 0.72, 0.85)
      before(p, q => { P(q, [[-13, 50], [-8, 42], [2, 38], [3, 26], [14, 26], [14, 42], [17, 52], [14, 66], [8, 78], [10, 96], [-12, 96], [-10, 76], [-14, 62]], flesh(cx)); for (let i = 0; i < 3; i++) P(q, [[3, 31 + i * 5], [-1, 30 + i * 5], [3, 34 + i * 5]], bone[2]) })
      before(p, q => { for (let i = 0; i < 6; i++) tube(q, curve(M([[17 - i * 1.3, 47 + i * 6], [9 - i * 0.6, 52 + i * 6], [-1, 50 + i * 6]])), 3.6, 1.2, bone) })
      nest()
      before(p, q => { P(q, [[2, 20], [0, 30], [-5, 42], [-2, 45], [2, 40], [5, 43], [8, 30]], (u, v) => (u < cx + 1 ? slate[1] : (v + u) % 7 < 1 ? slate[0] : slate[2])) })
      before(p, q => { const [[x, y]] = M([[9, 17]]); q.ellipse(x, y, 11, 11.5, round(x, y, 11, 11.5, bone)); P(q, [[7, 18], [12, 11], [20, 11], [21, 22], [18, 27], [9, 27]], pit); P(q, [[9, 19], [12, 14], [13, 25], [10, 25]], slate[2]); q.line(x + 4, y - 3, x + 8, y + 5, slate[0], 2) })
      before(p, q => { P(q, [[13, 24], [25, 22], [20, 28], [20, 40], [24, 48], [13, 47], [15, 39], [13, 31]], (u, v) => (u < cx + 15 ? bone[2] : v > 42 + d ? bone[0] : u > cx + 18 ? bone[0] : bone[1])) })
      tusk(1, 46, -4, 26, 7); tusk(-2, 47, -15, 24, 8.5); tusk(-5, 51, -26, 33, 8.5); tusk(-8, 55, -27, 46, 6)
      arm([[-2, 54], [-14, 58], [-20, 60]], 12, 9, 1); arm([[-20, 60], [-33, 52], [-39, 40 + w]], 8, 6, 1, 0.35); arm([[-20, 60], [-14, 72], [0, 80 - w]], 9, 6.5, 1, 0.35)
      hand(-40, 37 + w, -1.75, 1); hand(3, 81 - w, 1.1, 1); return
    }
    const low = () => { arm([[-35, 57], [-34, 68], [-30, 77 - w]], 10, 7, 1, 0.35); hand(-29, 81 - w, 1.5, 1, 1.15) }
    const arms = () => {
      arm([[14, 50], [30, 49], [42, 47 - w]], 9, 6, back ? 1 : 0.85); hand(45, 48 - w, 0.75, back ? 1 : 0.9, 0.9)
      arm([[12, 60], [27, 66], [39, 74 + w]], 9, 6, back ? 1 : 0.85); hand(42, 76 + w, 1.05, back ? 1 : 0.9, 0.9)
      arm([[-13, 51], [-26, 54], [-35, 57]], 12, 10, 1); arm([[-35, 57], [-43, 46], [-45, 34 + w]], 9, 6.5, 1, 0.35); if (back) low()
      hand(-45, 31 + w, -1.5, 1)
    }
    const trunk = () => {
      before(p, q => { P(q, [[-19, 50], [-12, 43], [-5, 40], [-5, 24], [7, 24], [7, 40], [13, 43], [18, 50], [16, 62], [10, 76], [13, 98], [-13, 98], [-10, 76], [-17, 62]], flesh(cx)) })
      before(p, q => {
        if (back) { for (let i = 0; i < 7; i++) { const [[x, y]] = M([[0, 40 + i * 7]]); q.poly([[x - 4, y], [x + 4, y], [x, y + 7]], i % 2 ? bone[1] : bone[0]) } for (let i = 0; i < 4; i++) for (const s of [-1, 1]) tube(q, curve(M([[s * 3, 50 + i * 7], [s * 9, 49 + i * 7], [s * (14 - i), 53 + i * 7]])), 2.6, 1, bone) }
        else for (let i = 0; i < 6; i++) for (const s of [-1, 1]) tube(q, curve(M([[s, 58 + i * 6], [s * (7 - i * 0.3), 55 + i * 6], [s * (14 - i * 1.4), 47 + i * 6]])), 3.8, 1.2, s > 0 ? dim(bone, 0.86) : bone)
      })
    }
    const tusks = () => { tusk(-7, 44, -13, 23, 8); tusk(-10, 47, -23, 24, 9); tusk(-13, 51, -32, 35, 8.5); tusk(-14, 55, -30, 47, 6); tusk(12, 47, 21, 33, 6.5, 0.85); tusk(9, 44, 13, 32, 5.5, 0.85) }
    const head = () => {
      before(p, q => { P(q, [[6, 16], [14, 20], [14, 32], [19, 44], [14, 43], [12, 47], [9, 44], [7, 30]], (u, v) => ((u + v) % 8 < 1 ? slate[0] : e * (u - cx) > 12 ? slate[2] : slate[1])) })
      before(p, q => {
        const [[x, y]] = M([[1, 17]]); q.ellipse(x, y, 12, 12, round(x, y, 12, 12, bone)); P(q, [[-11, 18], [-13, 27], [-8, 28]], bone[0]); P(q, [[12, 18], [13, 26], [8, 28]], bone[2])
        if (back) { q.line(x, y - 11, x - 1, y + 10, bone[2]); q.line(x - 6, y - 8, x - 7, y + 6, bone[2]); q.line(x + 6, y - 8, x + 6, y + 6, slate[2]); return }
        // The hollow where a face would be, with a few shreds of bone across it.
        P(q, [[-9, 17], [-5, 10], [2, 9], [8, 14], [8, 24], [3, 27], [-6, 27], [-9, 23]], pit); P(q, [[3, 9], [8, 14], [8, 23], [5, 20]], slate[2]); q.line(x - 6, y - 1, x - 2, y + 5, slate[0], 2); q.line(x + 2, y - 7, x + 3, y + 3, slate[1])
      })
      if (!back) before(p, q => { P(q, [[-15, 23], [-7, 25], [-3, 23], [2, 25], [10, 20], [8, 28], [4, 31], [4, 39], [9, 47], [3, 46], [0, 49], [-4, 46], [-9, 47], [-5, 39], [-5, 30], [-9, 28]], u => (u < cx - 2 ? bone[0] : u > cx + 2 ? bone[2] : bone[1])); const [[x, y]] = M([[0, 32]]); q.line(x, y, x, y + 9, bone[0], 2) })
    }
    if (back) { arms(); trunk(); tusks(); head(); arches(); nest(); return }
    arches(); arms(); trunk(); tusks(); nest(); low(); head()
  } },

  /** A vampire in black leather who hangs in the air with her toes down: a crown of long black thorns, red paint across her pale face, a red scarf, green jewels at her hips, a hooked white blade flung out in one hand and fire in the other, and a dark cloak spread to both sides that ends in red points. */
  dranaLiberatorOfMalakir: { w: 116, h: 108, body: 52, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 57, d = [0, 1, 0, 1][step % 4], s = legs(step), w = [0, 2.5, 0, -2.5][step % 4], f2 = [2, 0, -2, 0][step % 4]
    const black: Tones = [hex('#6b6070'), hex('#3b3442'), hex('#221d2a')], horn: Tones = [hex('#75687a'), hex('#2e2733'), hex('#1b1620')], cloak: Tones = [hex('#5d4640'), hex('#41302f'), hex('#2a1f24')], red = hex('#c5342f'), wine = hex('#7f2229'), skin = hex('#f0dccf'), rose = hex('#c9a497'), hair = hex('#35202a'), teal = hex('#3fc9a4'), mint = hex('#b5f5d2'), pale = hex('#f3ecd2'), steel = hex('#b9ad90')
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d]), P = (q: Pixels, at: Pt[], f: Fill) => q.poly(M(at), f)
    // Cloth in long folds, and red where it runs out to a point.
    const wing = (at: Pt[], tip: Pt, root: Pt, t = 1) => before(p, q => {
      const [[tx, ty], [rx, ry]] = M([tip, root]), l = Math.hypot(tx - rx, ty - ry)
      P(q, at, (x, y) => { const k = ((x - rx) * (tx - rx) + (y - ry) * (ty - ry)) / l / l, v = Math.abs(Math.atan2(y - ry, Math.abs(x - rx) + 0.01) * 9) % 2; return k > 0.7 + (v > 1 ? 0.06 : 0) ? (v > 1.1 ? lit(wine, t * 1.15) : lit(red, t)) : lit(v > 1.55 ? cloak[0] : v > 0.7 ? cloak[1] : cloak[2], t) })
    })
    const thorn = (q: Pixels, at: Pt[], r: number) => tube(q, curve(M(at), 8), r, 0.9, horn)
    const limbs = (q: Pixels, at: Pt[], wide: number, end: number, t = 1) => tube(q, curve(M(at), 12), wide, end, dim(black, t))
    const leg = (at: Pt[], t: number) => before(p, q => {
      const [h, k, n, o] = at; limbs(q, [h, k], 9.5, 7, t); limbs(q, [k, n], 7.4, 4.6, t); limbs(q, [n, o], 4.4, 1.6, t)
      P(q, [[k[0] - 4, k[1] - 3], [k[0] + 4, k[1] - 4], [k[0] + 2, k[1] + 5]], lit(black[0], t)); const [[a, b], [u, v]] = M([k, n]); for (let i = 1; i < 4; i++) q.line(a + ((u - a) * i) / 4 - 2, b + ((v - b) * i) / 4, a + ((u - a) * i) / 4 + 2, b + ((v - b) * i) / 4 + 1, lit(black[2], t)); P(q, [[k[0] + 3, k[1] - 2], [k[0] + 7, k[1] - 6], [k[0] + 4, k[1] + 3]], horn[1]); P(q, [[n[0] - 2, n[1] - 4], [n[0] - 6, n[1] - 7], [n[0] - 2, n[1]]], horn[1])
    })
    const sword = ([x, y]: Pt, t = 1) => before(p, q => {
      P(q, [[x + 1, y + 1], [x - 7, y - 1], [x - 15, y - 9], [x - 22, y - 23], [x - 22, y - 11], [x - 17, y - 1], [x - 10, y + 5], [x - 8, y + 2]].map(([u, v]) => [u, v] as Pt), (_, v) => (v > y - 4 + d ? lit(pale, t) : lit(mix(pale, steel, 0.3), t)))
      limbs(q, [[x + 2, y + 1], [x - 6, y - 3], [x - 14, y - 11]], 4, 1.6); for (const [u, v] of [[-3, -2], [-7, -5], [-11, -9]]) P(q, [[x + u - 1, y + v + 1], [x + u - 3, y + v - 6], [x + u + 2, y + v]], horn[1]); const [[a, b]] = M([[x, y]]); q.ellipse(a, b, 2.4, 2.4, hex('#54474f'))
    })
    const crown = (at: Pt[][], r = 4) => before(p, q => { for (const g of at) thorn(q, g, r) })
    if (side) {
      // The cloak streams behind, in two tongues.
      wing([[2, 38], [-12, 46], [-30, 52 + w], [-52, 48 + f2], [-36, 62 + w], [-18, 70], [-2, 62]], [-52, 48 + f2], [0, 40], 0.85); wing([[2, 38], [-10, 52], [-26, 70 + w], [-50, 82 - f2], [-30, 86 + w], [-16, 84], [0, 70]], [-50, 82 - f2], [0, 40])
      before(p, q => { limbs(q, [[4, 45], [14, 55], [24, 55]], 6, 4, 0.75); const [[x, y]] = M([[26, 54]]); q.ellipse(x, y, 2.6, 2.2, hex('#8d5c43')); q.rect(x + 1, y - 4, 1, 3, hex('#8d5c43')); q.rect(x - 2, y - 4, 1, 3, hex('#8d5c43')) })
      leg([[0, 63], [7 + s, 77], [0 + s * 2, 92], [-2 + s * 2, 102]], 0.75); leg([[-1, 63], [2 - s, 79], [-8 - s * 2, 93], [-13 - s * 2, 103]], 1)
      before(p, q => { P(q, [[-5, 39], [3, 36], [8, 42], [8, 48], [4, 55], [6, 65], [-5, 66], [-5, 55], [-7, 46]], u => (u < cx - 3 ? black[0] : u > cx + 3 ? black[2] : black[1])); P(q, [[-5, 57], [4, 56], [5, 59], [-5, 60]], horn[0]); P(q, [[-3, 60], [2, 59], [1, 66], [-3, 75], [-5, 68]], teal); P(q, [[-2, 61], [1, 61], [-2, 69]], mint) })
      before(p, q => { const t = w; P(q, [[-4, 20], [2, 19], [1, 30], [-4, 37], [-12 - t, 41], [-9, 35], [-14 - t, 34], [-7, 28]], (x, y) => ((x + y) % 5 < 1 ? hex('#5d3a42') : hair)); P(q, [[-1, 21], [6, 21], [8, 26], [9, 29], [7, 30], [6, 34], [1, 34], [-1, 29]], skin); P(q, [[-1, 27], [2, 26], [2, 34], [-1, 31]], rose); P(q, [[2, 25], [8, 24], [8, 28], [3, 29]], red); const [[x, y]] = M([[5, 26]]); q.rect(x, y, 2, 1, hex('#1a1018')); q.rect(x + 1, y + 5, 2, 1, hex('#a02430')) })
      before(p, q => { P(q, [[-5, 35], [4, 33], [8, 37], [4, 41], [-5, 40]], (x, y) => ((x + y * 2) % 5 < 2 ? wine : red)) })
      crown([[[0, 21], [-8, 20], [-17, 24 + f2 * 0.3]], [[0, 20], [-8, 15], [-19, 14]], [[1, 20], [-3, 11], [-12, 4]], [[4, 20], [5, 10], [3, 3]], [[6, 21], [12, 15], [16, 7]]]); before(p, q => P(q, [[-3, 23], [0, 18], [6, 18], [9, 23], [5, 22], [2, 24]], horn[1]))
      // Her blade is swung ahead of her.
      before(p, q => { P(q, [[-5, 39], [-9, 33], [-1, 37], [3, 41], [-3, 45]], black[0]); limbs(q, [[-1, 42], [11, 38], [21, 33 + w * 0.6]], 7, 4.4); for (const u of [6, 12, 17]) P(q, [[u - 2, 38 - (u - 6) * 0.3], [u - 3, 32 - (u - 6) * 0.3], [u + 2, 37 - (u - 6) * 0.3]], horn[1]) })
      before(p, q => { const x = 23, y = 32 + w * 0.6; P(q, [[x - 1, y + 1], [x + 7, y - 1], [x + 15, y - 9], [x + 22, y - 23], [x + 22, y - 11], [x + 17, y - 1], [x + 10, y + 5], [x + 8, y + 2]], (_, v) => (v > y - 4 + d ? pale : mix(pale, steel, 0.3))); limbs(q, [[x - 2, y + 1], [x + 6, y - 3], [x + 14, y - 11]], 4, 1.6); for (const [u, v] of [[3, -2], [7, -5], [11, -9]]) P(q, [[x + u + 1, y + v + 1], [x + u + 3, y + v - 6], [x + u - 2, y + v]], horn[1]); const [[a, b]] = M([[x, y]]); q.ellipse(a, b, 2.4, 2.4, hex('#54474f')) })
      return
    }
    const cape = () => {
      wing([[-5, 42], [-14, 62], [-18, 84 + w], [-7, 93 - w], [0, 72]], [-60, 190], [-4, 40], 0.8)
      wing([[-5, 37], [-15, 41], [-29, 54 + w], [-40, 67 + w], [-55, 74 + f2], [-38, 74 + w], [-24, 72 + w], [-10, 66]], [-54, 74 + f2], [-6, 40]); wing([[5, 37], [15, 42], [27, 54 - w], [40, 57 - w], [55, 49 - f2], [44, 62 - w], [29, 68 - w], [10, 64]], [54, 49 - f2], [6, 40])
    }
    const armR = () => { before(p, q => { limbs(q, [[-8, 41], [-18, 37], [-28, 31 + w * 0.6]], 7, 4.4); for (const u of [-12, -18, -24]) P(q, [[u + 2, 38 + (u + 12) * 0.55], [u + 3, 31 + (u + 12) * 0.55], [u - 3, 36 + (u + 12) * 0.55]], horn[1]) }); sword([-31, 30 + w * 0.6]) }
    const armL = () => before(p, q => { limbs(q, [[8, 42], [18, 48], [28, 43]], 7, 4); const [[x, y]] = M([[30, 41]]); q.ellipse(x, y, 3.4, 2.4, hex('#8d5c43')); for (const k of [-3, 0, 3]) q.rect(x + k, y - 4, 1, 3, hex('#b57a55')) })
    const body = () => {
      leg([[5, 62], [9 + s, 78], [15 + s * 1.5, 92], [21 + s * 2, 102]], back ? 1 : 0.85); leg([[-5, 62], [-5 - s, 79], [-7 - s * 1.5, 94], [-9 - s * 2, 104]], back ? 0.85 : 1)
      before(p, q => {
        P(q, [[-9, 39], [-3, 36], [3, 36], [9, 39], [8, 47], [5, 54], [9, 64], [4, 68], [0, 65], [-4, 68], [-9, 64], [-5, 54], [-8, 47]], u => (u < cx - 4 ? black[0] : u > cx + 3 ? black[2] : black[1])); const [[x, y]] = M([[0, 42]])
        if (back) { q.line(x, y, x, y + 20, black[2]) } else { for (let i = 0; i < 4; i++) { q.line(x - 4, y + 2 + i * 3, x, y + 4 + i * 3, black[2]); q.line(x, y + 4 + i * 3, x + 4, y + 2 + i * 3, horn[0]) } }
        P(q, [[-7, 56], [7, 56], [8, 59], [-8, 59]], horn[0])
        if (!back) { P(q, [[-9, 58], [-4, 58], [-5, 65], [-8, 77], [-11, 74], [-10, 65]], teal); P(q, [[-8, 59], [-5, 59], [-8, 70], [-9, 66]], mint); P(q, [[5, 58], [9, 59], [11, 66], [8, 66]], teal); P(q, [[6, 59], [8, 60], [9, 63]], mint) }
      })
      before(p, q => { P(q, [[-8, 44], [-14, 35], [-8, 37], [-6, 33], [-3, 39]], black[0]); P(q, [[8, 44], [14, 35], [8, 37], [6, 33], [3, 39]], black[1]) })
    }
    const head = () => {
      before(p, q => { const t = w * 0.7; P(q, [[-5, 20], [6, 19], [8, 26], [13 + t, 31], [10, 32], [14 + t, 37], [7, 38], [4, 34], [-5, 34], [-6, 27]], (x, y) => ((x * 2 + y) % 7 < 1 ? hex('#5d3a42') : hair)); if (back) P(q, [[-6, 22], [6, 22], [7, 38], [2, 42], [-3, 39], [-7, 41]], (x, y) => ((x + Math.round(Math.sin(y * 0.35) * 1.5) + 200) % 4 < 1 ? hex('#5d3a42') : hair)) })
      if (!back) before(p, q => {
        P(q, [[-5, 22], [4, 22], [5, 28], [3, 33], [0, 36], [-2, 36], [-5, 32], [-6, 27]], u => (u > cx + 2 ? rose : skin)); P(q, [[-6, 26], [5, 26], [5, 29], [1, 30], [-2, 30], [-6, 29]], red); const [[x, y]] = M([[0, 27]]); q.rect(x - 4, y, 3, 1, hex('#1a1018')); q.rect(x + 1, y, 3, 1, hex('#1a1018')); q.rect(x - 3, y, 1, 1, hex('#ffe9a0')); q.rect(x + 2, y, 1, 1, hex('#ffe9a0')); q.rect(x - 2, y + 6, 3, 1, hex('#a02430')); q.rect(x - 1, y + 3, 1, 2, rose)
      })
      if (!back) before(p, q => P(q, [[-7, 34], [-2, 37], [4, 35], [8, 33], [8, 38], [2, 42], [-3, 42], [-7, 39]], (x, y) => ((x + y * 2) % 5 < 2 ? wine : red)))
      crown([[[-4, 23], [-12, 22], [-23, 22]], [[-4, 21], [-12, 16], [-22, 14]], [[-3, 20], [-7, 12], [-13, 6]], [[1, 20], [3, 11], [2, 3]], [[4, 21], [12, 14], [16, 4]], [[5, 23], [12, 21], [17, 17]]]); before(p, q => P(q, [[-7, 26], [-5, 19], [-1, 17], [3, 17], [6, 20], [6, 26], [3, 23], [-1, back ? 26 : 25], [-4, 23]], u => (e * (u - cx) < -2 ? horn[0] : horn[1])))
    }
    if (back) { armR(); armL(); body(); head(); before(p, q => P(q, [[-9, 38], [0, 35], [9, 38], [11, 60], [6, 82 + w], [1, 76], [-6, 88 - w], [-11, 62]], x => (Math.abs((x - cx) * 0.9) % 6 < 2 ? cloak[2] : cloak[1]))); cape(); before(p, q => P(q, [[-7, 22], [7, 22], [9 + w, 37], [3, 41], [-2, 38], [-8, 40]], (x, y) => ((x + Math.round(Math.sin(y * 0.35) * 1.5) + 200) % 4 < 1 ? hex('#5d3a42') : hair))); return }
    cape(); armR(); armL(); body(); head()
  }, spark(p, view, step) {
    const side = view === 'side', x = side ? 57 + 26 : view === 'back' ? 57 - 30 : 57 + 30, y = (side ? 52 : 39) + sink(step)
    // Her handful of fire.
    for (const [u, t, r, c] of [[-2, 13, 4, '#e8641e'], [2, 17, 4, '#f08a28'], [0, 11, 3.4, '#ffc23e'], [1, 7, 2.4, '#fff2b0']] as [number, number, number, string][]) { const h = t + Math.sin(step * 1.6 + u) * 2.5, l = Math.sin(step * 1.57 + u * 2) * 2; p.poly([[x + u - r, y - 3], [x + u - r * 0.8, y - h * 0.5], [x + u + l, y - h], [x + u + r * 0.7, y - h * 0.45], [x + u + r, y - 3], [x + u, y]], hex(c)) }
    p.set(x - 4 + step, y - 18 - (step % 2) * 2, hex('#ffc23e')); p.set(x + 4 - step, y - 15 - step, hex('#f08a28'))
  } },

  /** A great headless egg of green light on two thick legs of the same, with four arms that turn to molten rock on the way to their splayed claws; red lightning runs about in it, green smoke curls off it, and black stones hang in the air around. */
  omnathLocusOfRage: { w: 128, h: 116, body: 40, glow: 0.45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, d = sink(step) + 4, a = (step * Math.PI) / 2, s = legs(step), w = [0, 2, 0, -2][step % 4]
    const green: Tones = [hex('#7be88c'), hex('#35b767'), hex('#1b7a50')], lava: Tones = [hex('#ffd257'), hex('#f5812a'), hex('#c23a1c')], lime: Tones = [hex('#e0ff9a'), hex('#a9dc4e'), hex('#5da344')]
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d])
    const rock = (u: number, v: number, r: number, i: number) => { const x = cx + e * u, y = v + 4 + Math.round(Math.sin(a + i * 2) * 1.5); before(p, q => q.poly([[x - r, y - r * 0.4], [x - r * 0.2, y - r], [x + r, y - r * 0.5], [x + r * 0.8, y + r * 0.6], [x - r * 0.1, y + r], [x - r * 0.9, y + r * 0.5]], (m, n) => (n < y - r * 0.35 ? hex('#6e7a70') : m > x + r * 0.2 ? hex('#1f2728') : hex('#38423f')))) }
    // Green at the shoulder, lime where it heats, then rock with fire in its cracks.
    const heat = (k: number, t: number): Tones => dim(k < 0.3 ? green : k < 0.48 ? lime : lava, t)
    const arm = (at: Pt[], way: number, t = 1, wide = 13, k = 1) => {
      const [x, y] = at[at.length - 1], f = fan([x, y], way + w * 0.05, [[-1.15, 13 * k], [-0.4, 17 * k], [0.2, 17 * k], [0.85, 14 * k]])
      before(p, q => {
        for (const g of f) tube(q, curve(M(g), 9), 5.4 * k, 1.5, j => dim(j > 0.6 ? [hex('#fff0a0'), hex('#ffc04a'), hex('#e0701e')] : lava, t))
        const c = curve(M(at), 16); tube(q, c, wide, 8 * k, j => heat(j, t)); const [[u, v]] = M([[x, y]]); q.ellipse(u, v, 5.4 * k, 5 * k, round(u, v, 5.4, 5, dim(lava, t)))
        for (let i = Math.floor(c.length * 0.5); i < c.length - 2; i += 5) { const [m, n] = c[i], z = i % 2 ? 1 : -1; q.line(m - 3, n + z * 2, m, n - z, lit(hex('#fff0a0'), t)); q.line(m, n - z, m + 2, n + z * 2, lit(hex('#8a2416'), t)) }
      })
    }
    const leg = (at: Pt[], lift: number, t: number) => before(p, q => {
      const c = curve(at.map(([u, v], i) => [cx + e * u, v + (i === 0 ? d : i === 2 ? 4 - lift : 4 - lift * 0.6)] as Pt), 18); tube(q, c, 20, 14, k => dim(k < 0.25 ? green : [hex('#9af0a0'), hex('#3fc070'), hex('#1f8558')], t)); const [x, y] = c[c.length - 1], o = side ? 3 : 0
      q.poly([[x - 7, y - 5], [x + 7 + o, y - 5], [x + 8 + o * 2, y], [x + 8 + o * 2, y + 4], [x - 8, y + 4], [x - 8, y]], (_, v) => (v > y + 1.5 ? lit(green[2], t) : lit(green[1], t))); for (let i = 4; i < c.length - 5; i += 11) q.line(c[i][0] - 4, c[i][1] + 2, c[i + 5][0] - 1, c[i + 5][1] + 2, lit(lime[0], t))
    })
    const light: Fill = (u, v) => {
      const g = Math.hypot((u - cx - (side ? 5 : -2)) / 1.1, v - 26 - d) + Math.sin(u * 0.42 + v * 0.3 + a) * 2 + Math.sin(u * 0.2 - v * 0.5) * 1.6
      return back ? (g < 10 ? green[0] : g < 26 ? green[1] : hex('#2a9a5c')) : g < 6 ? hex('#f4ffb8') : g < 11 ? hex('#cdf57c') : g < 17 ? hex('#8be070') : g < 27 ? hex('#4ecb6c') : g < 37 ? green[1] : hex('#23905a')
    }
    const egg = (rx: number) => before(p, q => { const y = 38 + d; q.ellipse(cx, y, rx, 30, (u, v) => (((u - cx) / rx) ** 2 + ((v - y) / 30) ** 2 > 0.87 ? (v < y - 12 || (u < cx && v < y) ? green[0] : green[2]) : light(u, v))) })
    // Limbs run into the body without a seam.
    const melt = (at: [number, number, number][]) => { for (const [u, v, r] of at) p.ellipse(cx + e * u, v + d, r, r, light) }
    // Pale whorls where its belly is.
    const whorl = (u: number, v: number, r: number) => { for (let i = 0; i < 40; i++) { const k = i * 0.24 + step * 0.5, z = r * (1 - i / 44); p.set(cx + u + Math.cos(k) * z, d + v + Math.sin(k) * z * 0.8, hex('#d6ffd8')) } }
    const lf = s > 0 ? 4 : 0, rf = s < 0 ? 4 : 0
    if (side) {
      arm([[8, 28], [26, 26], [38, 14 + w]], -0.75, 0.75, 12, 0.85); arm([[10, 46], [26, 54], [36, 54 - w]], 0.35, 0.75, 11, 0.85)
      leg([[3, 62], [4 + s * 5, 84], [2 + s * 10, 106]], rf, 0.72); leg([[-2, 62], [0 - s * 5, 84], [-3 - s * 10, 106]], lf, 1)
      egg(19); melt([[-2, 60, 8]]); whorl(9, 54, 4)
      arm([[-5, 44], [2, 56], [17, 60 + w]], 0.35, 1, 12); arm([[-4, 28], [-20, 27], [-33, 17 - w]], -2.5)
      rock(50, 34, 4, 0); rock(-52, 36, 5, 1); rock(22, 8, 3, 2); rock(46, 76, 4, 3); return
    }
    const arms = () => {
      arm([[-13, 32], [-30, 32], [-44, 24 + w]], -2.6, back ? 0.9 : 1); arm([[13, 22], [32, 28], [45, 17 - w]], -0.85, back ? 1 : 0.95, 15, 1.05)
      arm([[-14, 48], [-26, 54], [-35, 62 - w]], 2.2, back ? 0.9 : 1, 10, 0.85); arm([[14, 42], [30, 46], [42, 60 + w]], 1.05, back ? 1 : 0.95, 12, 0.9)
    }
    arms(); leg([[-8, 60], [-12, 82], [-13, 106]], lf, back ? 0.88 : 1); leg([[8, 60], [15, 80], [22, 106]], rf, back ? 1 : 0.88)
    egg(23)
    melt([[-19, 32, 6], [18, 24, 7], [-18, 48, 5], [20, 42, 6], [-9, 61, 8], [9, 61, 8]]); if (!back) { whorl(6, 56, 5); whorl(-6, 62, 3.5) }
    rock(30, 10, 4, 0); rock(53, 40, 4, 1); rock(-54, 46, 5, 2); rock(4, 82, 3, 3); rock(24, 60, 3, 4)
  }, spark(p, view, step) {
    // Red lightning, somewhere else at every step.
    const side = view === 'side', bolts: Pt[][] = [[[-8, 20], [-2, 24], [0, 20], [7, 26], [12, 23], [14, 31]], [[-14, 34], [-8, 32], [-5, 38], [2, 36], [5, 43]], [[2, 12], [6, 17], [3, 21], [10, 28], [8, 34]], [[-12, 26], [-7, 29], [-8, 36], [0, 40], [2, 48]]]
    for (const b of [bolts[step % 4], bolts[(step + 1) % 4].map(([u, v]) => [-u, v + 12] as Pt)]) for (let i = 0; i + 1 < b.length; i++) p.line(64 + b[i][0], b[i][1] + 6, 64 + b[i + 1][0], b[i + 1][1] + 6, i % 2 ? hex('#ff9a4a') : hex('#e8402a'))
    // Green smoke that curls off it, thin enough to see through.
    const e = view === 'back' ? -1 : 1, a = (step * Math.PI) / 2
    const puffs: Pt[][] = side ? [[[-8, 16], [-22, 8], [-34, 12], [-44, 5]], [[-16, 50], [-30, 52], [-38, 62], [-50, 58]], [[-6, 66], [-18, 74], [-22, 86], [-34, 88]]] : [[[-14, 20], [-22, 10], [-34, 12], [-42, 5], [-50, 8]], [[2, 9], [10, 2], [20, 4], [28, 0]], [[-14, 62], [-28, 78], [-42, 78], [-50, 90]], [[14, 62], [32, 74], [44, 86], [38, 96]]]
    puffs.forEach((b, i) => { const c = curve(b.map(([u, v], j) => [64 + e * u + Math.sin(a + i + j) * 1.6, v + 5 + Math.cos(a + i * 2 + j) * 1.5] as Pt)); c.forEach(([x, y], k) => { const r = (i === 1 ? 2.4 : 3.2) * (1 - k / c.length) + 0.9; for (let m = -Math.ceil(r); m <= r; m++) for (let n = -Math.ceil(r); n <= r; n++) { const g = Math.floor(x) + m, h = Math.floor(y) + n; if (m * m + n * n <= r * r && h > 1 && (g + h) % 2 && !p.solid(g, h)) p.set(g, h, k % 9 < 4 ? hex('#8ff0a4') : hex('#4fd07c')) } }) })
    for (let i = 0; i < 7; i++) { const u = ((i * 37) % 100) - 50, v = (96 - ((i * 29 + step * 6) % 90)); if (!p.solid(64 + u, v) && !(side && Math.abs(u) < 10)) p.rect(64 + u, v, i % 3 ? 1 : 2, 1, i % 2 ? hex('#ffb04a') : hex('#8dffa0')) }
  } },

  /** Something like a dead tree that bows: a skirt of pink roots, a thin bent trunk, and a small skull with a round white snout, a bristling crown and a tusk; its arms fork like antlers in front and end in hooks behind. */
  oblivionSower: { w: 128, h: 126, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, d = sink(step), a = (step * Math.PI) / 2, w = [0, 1.6, 0, -1.6][step % 4]
    const pink: Tones = [hex('#eeb3a4'), hex('#bd7a73'), hex('#704553')], dusk: Tones = [hex('#8d7488'), hex('#5f4c63'), hex('#3b2f45')], limbs: Tones = [hex('#c98a7c'), hex('#8c5451'), hex('#4f303b')], tip: Tones = [hex('#6d4a52'), hex('#44303a'), hex('#2b1f2a')], pale: Tones = [hex('#fbf3ec'), hex('#d9cdc9'), hex('#9d8f97')], pit = hex('#231a24')
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d])
    const root = (at: Pt[], r: number, end: number, c: Tones, i: number, t = 1) => before(p, q => tube(q, curve(at.map(([u, v], j) => [cx + e * u + (j > 1 ? Math.sin(a + i * 1.9 + j) * 1.5 : 0), v + (j > 1 ? Math.cos(a + i * 1.3 + j) * 1 : d)] as Pt), 16), r, end, dim(c, t)))
    /** A limb, and the prongs it ends in, which darken to their points. */
    const arm = (at: Pt[], r: number, prongs: Pt[][], t = 1, c = limbs) => before(p, q => { const m = at[at.length - 1]; for (const g of prongs) tube(q, curve(M([m, ...g]), 12), r * 0.78, 0.9, k => dim(blend(c, tip, Math.min(1, k * 1.3)), t)); tube(q, curve(M(at), 14), r * 1.15, r * 0.9, dim(c, t)) })
    const spine = (u: number, v: number, x: number, y: number, r = 3, c = limbs) => before(p, q => tube(q, curve(M([[u, v], [(u + x) / 2, (v + y) / 2 + 1.5], [x, y]]), 8), r, 0.8, c))
    const bark = (x: number, lo: Tones) => (u: number, v: number): RGB => { const n = Math.sin((u - x) * 0.8 + Math.sin(v * 0.14) * 3); return n > 0.8 ? lit(lo[1], 1.15) : n < -0.75 ? lo[2] : lo[1] }
    if (side) {
      // The hooks behind, and the one that reaches straight up.
      arm([[-8, 30], [-17, 26], [-21, 20 + w]], 8, [[[-25, 11 + w], [-21, 3 + w]]], 0.8); arm([[-8, 36], [-22, 36 + w]], 8, [[[-38, 37 + w], [-46, 30 + w], [-38, 26 + w]], [[-36, 30 + w], [-36, 22 + w]]], 0.85); arm([[-6, 46], [-24, 46 - w]], 8, [[[-42, 40 - w], [-52, 46 - w], [-53, 57 - w]], [[-38, 50 - w], [-45, 57 - w], [-43, 66 - w]]])
      root([[-6, 76], [-16, 98], [-34, 104], [-38, 114], [-50, 117], [-56, 107]], 8, 2, dusk, 0); root([[-4, 76], [-14, 100], [-20, 121]], 11, 7, dusk, 1); root([[4, 74], [20, 98], [38, 110], [51, 120]], 12, 7, pink, 2, 0.8)
      before(p, q => { const at = curve(M([[2, 28], [-2, 42], [-7, 54], [-7, 70], [-2, 96], [0, 120]]), 16); at.forEach(([x, y], i) => { const k = i / at.length, r = 9.5 - Math.sin(Math.min(1, k * 2.6) * Math.PI) * 1.6 + Math.max(0, k - 0.34) * 23; q.rect(Math.round(x - r), Math.round(y), Math.round(r * 2), 2, (u, v) => (u < x - r * 0.35 ? (Math.sin(u + v * 0.3) > 0.6 ? dusk[0] : dusk[1]) : bark(x, limbs)(u, v))) }) })
      for (const [u, v] of [[-14, 60], [-14, 67], [-15, 75]]) spine(u + 2, v, u - 7, v - 1 + w * 0.5, 3)
      root([[-2, 62], [10, 78], [13, 96], [26, 108], [40, 120]], 12, 9, pink, 3); root([[-4, 66], [4, 84], [2, 102], [10, 120]], 13, 9, pink, 4); root([[-6, 72], [-8, 92], [-6, 108], [-12, 121]], 11, 8, limbs, 5); root([[-10, 84], [-22, 100], [-32, 96], [-36, 86], [-29, 84]], 6, 2, pink, 6)
      spine(3, 70, 24, 72 + w, 4, pink); spine(-1, 60, 12, 59 - w, 3, pink)
      arm([[2, 44], [14, 51]], 7, [[[24, 56 - w], [33, 63 - w]], [[24, 53 - w], [33, 54 - w]]]); arm([[1, 37], [14, 41], [27, 41 + w]], 9, [[[38, 32 + w], [43, 18 + w], [53, 6 + w]], [[40, 29 + w], [39, 18 + w], [43, 12 + w]], [[42, 39 + w], [57, 29 + w]], [[42, 46 + w], [58, 42 + w]]])
      skull(0); return
    }
    function skull(x: number) {
      if (side) {
        for (const [u, v, m, n] of [[2, 19, -14, 15], [3, 24, -16, 23], [6, 16, -6, 8], [10, 15, 4, 6], [4, 28, -12, 31]]) spine(u, v, m, n + w * 0.3, 3.6, pink)
        spine(22, 30, 43, 35, 4.5, pink)
        before(p, q => { q.poly(M([[-3, 20], [4, 14], [14, 14], [20, 18], [22, 27], [14, 31], [9, 36], [-4, 34]]), (u, v) => { const k = (u - cx - 12) * 0.05 - (v - 23 - d) * 0.09; return k > 0.35 ? pink[0] : k < -0.62 ? pink[2] : pink[1] }); const [[m, n]] = M([[12, 21]]); q.ellipse(m, n, 5.4, 4, pale[1]); q.ellipse(m, n, 3.8, 2.6, pit) })
        before(p, q => { const [[m, n]] = M([[22, 24]]); q.ellipse(m, n, 6, 5.4, round(m, n, 6, 5.4, pale)); q.line(m - 1, n + 4, m + 3, n + 4, pale[2]) }); return
      }
      for (const [u, v, m, n] of [[-6, 20, -17, 16], [-5, 17, -12, 7], [0, 15, -3, 4], [4, 16, 7, 6], [6, 20, 17, 14], [-7, 25, -18, 25], [7, 25, 18, 24]]) spine(x + u, v, x + m, n + w * 0.3, 3.6, pink)
      if (!back) { spine(-3, 34, -9, 47, 4.5, pink); spine(4, 34, 9, 45, 4, pink) }
      before(p, q => { q.poly(M([[-9, 20], [-4, 14], [4, 14], [9, 20], [9, 28], [5, 34], [-5, 34], [-9, 28]]), (u, v) => (v < 18 + d ? pink[0] : u > cx + 5 ? pink[2] : pink[1])); if (back) { q.ellipse(cx, 25 + d, 9.5, 10.5, round(cx, 25 + d, 9.5, 10.5, pink)); for (const v of [18, 24, 30]) q.line(cx - 2, v + d, cx + 1, v + 2 + d, pink[2], 2); return } for (const u of [-5, 5]) { const [[m, n]] = M([[u, 22]]); q.ellipse(m, n, 4.2, 4, pale[1]); q.ellipse(m, n, 2.8, 2.6, pit) } })
      if (!back) before(p, q => { const [[m, n]] = M([[0, 30]]); q.ellipse(m, n, 6, 5.6, round(m, n, 6, 5.6, pale)); q.rect(m - 3, n + 2, 1, 2, pale[2]); q.rect(m + 2, n + 2, 1, 2, pale[2]) })
    }
    const arms = () => {
      arm([[7, 36], [20, 32], [27, 26 - w]], 8, [[[36, 20 - w], [35, 9 - w], [30, 5 - w]], [[40, 24 - w], [50, 16 - w], [47, 8 - w]]], 0.8); arm([[-7, 36], [-17, 30], [-21, 24 + w]], 8, [[[-27, 15 + w], [-24, 6 + w]]], 0.8)
      arm([[8, 46], [24, 48 + w]], 8, [[[40, 42 + w], [52, 46 + w], [53, 58 + w]], [[36, 52 + w], [45, 58 + w], [42, 68 + w]]], back ? 1 : 0.9); arm([[-8, 43], [-20, 45], [-30, 42 - w]], 9, [[[-40, 32 - w], [-45, 18 - w], [-54, 7 - w]], [[-40, 28 - w], [-40, 18 - w], [-44, 12 - w]], [[-45, 41 - w], [-58, 32 - w]], [[-44, 48 - w], [-58, 45 - w]]]); arm([[-6, 52], [-16, 58]], 6.5, [[[-25, 62 + w], [-33, 69 + w]], [[-26, 59 + w], [-35, 59 + w]]])
    }
    const skirt = () => {
      root([[6, 78], [22, 96], [38, 102], [46, 114], [56, 112], [54, 102]], 9, 2, dusk, 0); root([[-6, 78], [-20, 98], [-36, 108], [-50, 120]], 12, 7, pink, 2, 0.8)
      before(p, q => q.poly(M([[-8, 30], [8, 30], [9, 46], [7, 58], [9, 72], [18, 96], [22, 119], [-22, 119], [-18, 96], [-9, 72], [-7, 58], [-9, 46]]), (u, v) => bark(cx, back || u > cx + 4 ? dusk : limbs)(u, v)))
      root([[5, 68], [13, 88], [22, 104], [33, 121]], 12, 8, back ? dusk : limbs, 1); root([[-4, 64], [-13, 84], [-17, 100], [-31, 120]], 13, 9, back ? limbs : pink, 3); root([[2, 68], [6, 88], [5, 104], [13, 121]], 12, 9, pink, 4, 0.92); root([[-2, 74], [-5, 94], [-4, 106], [-11, 121]], 11, 8, back ? dusk : limbs, 5)
      root([[9, 84], [24, 92], [33, 88], [34, 78], [27, 78]], 5, 2, pink, 6)
      spine(-5, 66, -23, 67 + w, 4, pink); spine(5, 60, 17, 57 - w, 3, pink); spine(6, 70, 20, 69 + w, 3, pink)
      if (back) for (const v of [42, 50, 58, 66]) spine(0, v, e * 3, v - 6, 4, pink)
    }
    arms(); skirt(); skull(0)
  } },

  /** A starved, stooping thing with no face, only a smooth white egg of bone hung between its shoulders: a cage of dark ribs with grey quills on it, arms that part at the elbow and reach to the ground on long claws, and a heavy skirt of wine-red ropes. */
  ruinProcessor: { w: 128, h: 110, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, foot = 107, s = legs(step), d = sink(step) + 2, a = (step * Math.PI) / 2, w = [0, 1, 0, -1][step % 4]
    const wine: Tones = [hex('#b04843'), hex('#7c2830'), hex('#471724')], dark: Tones = [hex('#7c4550'), hex('#4b2733'), hex('#2b1822')], violet: Tones = [hex('#7a62ae'), hex('#433259'), hex('#271c38')], quill: Tones = [hex('#c9bfc4'), hex('#8c8089'), hex('#544a56')], egg: Tones = [hex('#ffffff'), hex('#dcdce4'), hex('#a5a5b6')], rib: Tones = [hex('#c7b4ae'), hex('#8f7675'), hex('#54404a')]
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d])
    const quills = (u: number, v: number, way: number, n = 5, t = 1) => before(p, q => { for (let i = 0; i < n; i++) { const g = way + (i / (n - 1) - 0.5) * 1.9, l = 12 + (i * 5) % 4, [m, o] = M([[u + Math.cos(g) * 3, v + Math.sin(g) * 2], [u + Math.cos(g) * l, v + Math.sin(g) * l]]); tube(q, curve([m, o], 8), 4.6, 1, dim(quill, t)) } const [[x, y]] = M([[u, v]]); q.ellipse(x, y, 5.5, 4.5, round(x, y, 5.5, 4.5, dim(dark, t))) })
    /** From the shoulder to the elbow, and from there two forearms to two hands, whose claws touch the ground or lift off it. */
    const arm = (at: Pt, elbow: Pt, hands: [at: Pt, way: number][], t = 1) => {
      for (const [h, way] of hands) before(p, q => {
        const m: Pt = [(elbow[0] + h[0]) / 2 + (h[0] < elbow[0] ? -2 : 2), (elbow[1] + h[1]) / 2 - 3], c = curve(M([elbow, m, h]), 14)
        for (const g of fan(h, way, [[-0.85, 10], [-0.3, 15], [0.25, 15], [0.8, 11]])) tube(q, curve(M(g), 8), 2.8, 0.9, dim(violet, t * 0.75))
        tube(q, c, 7, 4, k => dim(blend(dark, violet, Math.min(1, k * 2.2)), t)); const [[x, y]] = M([h]); q.ellipse(x, y, 3.2, 3, lit(violet[2], t * 1.2))
      })
      before(p, q => { const c = curve(M([at, [(at[0] + elbow[0]) / 2, (at[1] + elbow[1]) / 2 - 2], elbow]), 14); tube(q, c, 8.5, 6.5, dim([wine[0], hex('#6b2a36'), dark[2]], t)); for (let i = 4; i < c.length - 3; i += 6) q.line(c[i][0], c[i][1], c[i + 3][0], c[i + 3][1], lit(dark[2], t)); const [[x, y]] = M([elbow]); q.poly([[x - 2, y - 2], [x - e * (at[0] < elbow[0] ? -6 : 6), y - 7], [x + 3, y - 1]], lit(quill[1], t)) })
    }
    const rope = (at: Pt[], r: number, end: number, i: number, t = 1) => before(p, q => { const c = curve(at.map(([u, v], j) => [cx + e * u + (j > 1 ? Math.sin(a + i * 1.7 + j) * 1.4 : 0), v + (j > 1 ? 0 : d)] as Pt), 16); tube(q, c, r, end, k => dim(blend(wine, dark, k * 0.75), t)) })
    const ribs = (q: Pixels, at: (i: number) => Pt[], n: number, t = 1) => { for (let i = 0; i < n; i++) tube(q, curve(M(at(i)), 10), 3.2, 1.3, dim(rib, t)) }
    const face = (x: number, y: number, rx: number, ry: number) => before(p, q => { const [[m, n]] = M([[x, y]]); q.ellipse(m, n, rx, ry, round(m, n, rx, ry, egg)) })
    if (side) {
      const l = s * 3
      arm([20, 36], [31, 56], [[[35 + l, 87 - (s > 0 ? 3 : 0)], 1.1], [[44 - l, 82 - (s < 0 ? 3 : 0)], 0.7]], 0.8); quills(18, 33, 0.1, 5, 0.85)
      rope([[-22, 62], [-29, 70], [-25, 79], [-16, 80]], 5, 2, 7, 0.7)
      rope([[-16, 58], [-22, 76], [-14, 94], [-20, foot - 3]], 13, 11, 0, 0.75); rope([[-4, 58], [12, 68], [22, 86], [29, foot - 2]], 13, 9, 1, 0.8); rope([[-6, 56], [6, 69], [14, 86], [20, foot - 3]], 11, 9, 2, 0.95); rope([[-8, 57], [1, 72], [6, 88], [9, foot - 3]], 11, 9, 4); rope([[-16, 57], [-14, 74], [-10, 90], [-13, foot - 3]], 12, 10, 5, 0.9); rope([[-12, 56], [-6, 74], [-1, 90], [-2, foot - 2]], 12, 10, 3, 1.06)
      // The back in an arch, the cage of ribs hung under it, open below.
      before(p, q => { q.poly(M([[-22, 60], [-23, 48], [-20, 34], [-18, 22], [-10, 13], [2, 14], [14, 20], [22, 31], [20, 42], [10, 46], [-2, 42], [-6, 50], [-5, 59], [-11, 67], [-18, 65]]), (u, v) => (Math.sin(v * 0.9 + u * 0.15) > 0.75 ? dark[1] : v < 24 + d ? hex('#6b2a36') : dark[2])); ribs(q, i => [[-15 + i * 6, 19 + i * 1.7], [-15 + i * 5.4, 33 + i * 1.6], [-7 + i * 5, 43 + i * 0.6]], 6) ; for (let i = 0; i < 4; i++) { const [[x, y]] = M([[-22 + (i === 0 ? 2 : 0), 30 + i * 8]]); q.poly([[x, y], [x - 5, y + 2], [x + 2, y + 5]], quill[2]) } for (let i = 0; i < 4; i++) { const [[x, y], [m, n]] = M([[-5, 45 + i * 4], [1 - i, 46 + i * 4]]); q.line(x, y, m, n, rib[1]) } })
      before(p, q => { tube(q, curve(M([[8, 20], [17, 22], [22, 15]])), 9, 6, [wine[0], hex('#6b2a36'), dark[2]]); for (const [u, v] of [[3, 15], [8, 17], [13, 18]]) q.poly(M([[u, v + 2], [u - 3, v - 5], [u + 3, v + 2]]), quill[1]) })
      before(p, q => q.poly(M([[18, 8], [24, 4], [25, 20], [19, 19], [21, 14], [14, 11], [20, 11]]), dark[1])); face(31, 15, 9.5, 11.5); before(p, q => { q.poly(M([[22, 9], [26, 14], [25, 21], [20, 18]]), dark[1]); q.poly(M([[30, 22], [38, 21], [34, 29]]), egg[2]) })
      arm([-14, 17], [-33, 27], [[[-50 + l, 80 - (s > 0 ? 3 : 0)], 1.75], [[-32 - l, 89 - (s < 0 ? 3 : 0)], 1.5]]); quills(-13, 15, -1.9, 6); return
    }
    const arms = () => { for (const k of [-1, 1]) { const u = k * s * 1, t = k > 0 ? 0.88 : 1; arm([k * 17, 23], [k * 36, 32 + w * k], [[[k * 53, 80 - (u > 0 ? 4 : 0)], Math.PI / 2 - k * 0.25], [[k * 39, 92 - (u < 0 ? 4 : 0)], Math.PI / 2 + k * 0.1]], t) } }
    const skirt = () => {
      rope([[-9, 60], [-20, 74], [-25, 90], [-33, foot - 3]], 10, 8, 0, 0.72); rope([[9, 60], [20, 74], [25, 90], [33, foot - 3]], 10, 8, 1, 0.68); rope([[0, 62], [1, 78], [-2, 92], [1, foot - 4]], 13, 12, 4, 0.72)
      rope([[7, 59], [14, 74], [16, 90], [22, foot - 2]], 10, 8, 2, 0.88); rope([[-7, 59], [-13, 74], [-15, 90], [-21, foot - 2]], 11, 9, 3); rope([[3, 60], [7, 76], [7, 92], [11, foot - 2]], 10, 8, 5, 0.95); rope([[-3, 60], [-5, 76], [-4, 92], [-8, foot - 2]], 11, 9, 6, 1.06)
    }
    const chest = () => before(p, q => {
      q.poly(M([[-20, 20], [-10, 13], [10, 13], [20, 20], [18, 34], [12, 46], [6, 51], [7, 58], [0, 67], [-7, 58], [-6, 51], [-12, 46], [-18, 34]]), (u, v) => (v < 20 + d ? hex('#6b2a36') : Math.sin(v * 0.9 + Math.cos(u * 0.3)) > 0.75 ? dark[1] : dark[2]))
      if (back) { for (let i = 0; i < 7; i++) q.poly(M([[-3, 16 + i * 6], [3, 16 + i * 6], [0, 23 + i * 6]]), quill[i % 2]); for (const k of [-1, 1]) ribs(q, i => [[k * 4, 22 + i * 5], [k * (11 - i * 0.6), 22 + i * 5], [k * (16 - i * 1.6), 27 + i * 5]], 5) }
      else for (const k of [-1, 1]) ribs(q, i => [[k * (17 - i * 1.3), 22 + i * 5], [k * (11 - i * 0.6), 30 + i * 5], [k * 3, 31 + i * 4.6]], 5, k > 0 ? 0.88 : 1)
    })
    const shoulders = () => { quills(-18, 21, -2.1, 6); quills(18, 21, -1.05, 6, 0.9) }
    if (back) { face(0, 17, 9.5, 11.5); arms(); skirt(); chest(); shoulders(); return }
    arms(); skirt(); chest(); shoulders()
    before(p, q => q.poly(M([[-11, 13], [-5, 8], [5, 8], [11, 13], [9, 24], [-9, 24]]), (u, v) => (Math.sin(u + v * 0.4) > 0.5 ? wine[2] : dark[1]))); face(0, 24 + (step % 2 ? 1 : 0), 9.5, 12.5); before(p, q => q.poly(M([[-10, 15], [-7, 10], [0, 8], [7, 10], [10, 15], [5, 13], [3, 16], [0, 13], [-3, 16], [-5, 13]]), dark[1]))
  } },
} satisfies Record<string, Beast>
