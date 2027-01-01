import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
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
/** Something long and round along a way, thick to thin, with the light on its upper side and the dark on its lower. */
const tube = (p: Pixels, way: Pt[], wide: number, end: number, hi: RGB, f: RGB, lo: RGB) => {
  const r = (i: number) => Math.max(0.7, (wide + ((end - wide) * i) / (way.length - 1)) / 2)
  way.forEach(([x, y], i) => p.ellipse(x, y, r(i), r(i), lo))
  way.forEach(([x, y], i) => { const k = r(i); if (k > 0.9) p.ellipse(x - k * 0.18, y - k * 0.28, k * 0.78, k * 0.72, f) })
  way.forEach(([x, y], i) => { const k = r(i); if (k > 1.5) p.ellipse(x - k * 0.35, y - k * 0.5, k * 0.34, k * 0.3, hi); else if (i % 3 && k > 1) p.set(x - 0.5, y - 0.8, f) })
}
/** The way of a tentacle: from a place, in a direction (0 right, a quarter turn down), bending by `c0` at its root and `c1` at its tip, in whole turns over its length. */
const coil = (x: number, y: number, h: number, long: number, c0: number, c1: number): Pt[] => {
  const out: Pt[] = [[x, y]]
  let a = h * Math.PI * 2
  for (let i = 1; i <= long * 1.25; i++) { const t = i / (long * 1.25); a += ((c0 * (1 - t) * 2 + c1 * t * t * t * 4) * Math.PI * 2) / (long * 1.25); x += Math.cos(a) * 0.8; y += Math.sin(a) * 0.8; out.push([x, y]) }
  return out
}
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A leaf from its stalk to its tip, one half in the light, with a rib and a pale edge. */
const leaf = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, hi: RGB, f: RGB, lo: RGB) => {
  const l = Math.hypot(x1 - x0, y1 - y0) || 1, dx = (x1 - x0) / l, dy = (y1 - y0) / l, up = dx > 0 ? 1 : -1
  for (let j = 0; j <= l; j += 0.45) { const t = j / l, r = (wide / 2) * (t < 0.35 ? 0.35 + t * 1.86 : ((1 - t) / 0.65) ** 0.8); for (let v = -r; v <= r; v += 0.45) { const s = v * up; q.set(x0 + dx * j - dy * v, y0 + dy * j + dx * v, Math.abs(v) < 0.5 && wide > 4 ? lo : s < -r + 1 ? hi : s < 0 ? f : lit(f, (Math.floor(j / 3) % 2) ? 0.66 : 0.76)) } }
}
/** A stone with the builders' marks on it, as they hang about the old ones. */
const hedron = (p: Pixels, x: number, y: number, r: number, f: RGB) => before(p, q => { q.poly([[x - r, y - r * 0.9], [x, y - r * 1.2], [x + r, y - r * 0.8], [x + r * 0.9, y + r * 0.4], [x, y + r * 1.4], [x - r * 0.9, y + r * 0.3]], (u, v) => (v < y - r * 0.6 ? lit(f, 1.5) : u > x + r * 0.2 ? lit(f, 0.65) : f)) })
const gull = (p: Pixels, x: number, y: number, up: boolean, c: RGB) => { p.rect(x, y, 1, 1, c); for (const u of [-1, 1]) { p.set(x + u, y - (up ? 1 : 0), c); p.set(x + u * 2, y - (up ? 1 : -1), c) } }

/** Rise of the Eldrazi. */
export const ELDRAZI = {
  /** A mountain torn out of the sky: two great shells, brown crags above and blue beneath, parted over a red lattice of flesh that narrows downward with a pink light in its cleft; and under it a thicket of dark tentacles that curl at their ends, and two long hanging arms. */
  emrakul: { w: 128, h: 116, body: 46, flies: true, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, d = sink(step), e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4]
    const crag = hex('#a8703f'), sun = hex('#e0aa6a'), umber = hex('#6b4230'), blue = hex('#41609f'), ice = hex('#8fb0dc'), deep = hex('#26325f'), lilac = hex('#a79cd0'), mauve = hex('#6e639f'), red = hex('#c42f3c'), hot = hex('#ee6658'), wine = hex('#571a36'), plum = hex('#43304f'), dusk = hex('#271b35'), sheen = hex('#8a78a4'), slate = hex('#4c5a92')
    // A shell: crag along its upper edge, blue below it, all of it furrowed toward the heart.
    const shell = (pts: Pt[], stone = 0.36, hi = ice, f = blue, lo = deep, hx = cx, hy = 72) => before(p, q => {
      const m = new Pixels(q.w, q.h); m.poly(pts.map(([x, y]) => [x, y + d] as Pt), INK)
      for (let x = 0; x < q.w; x++) { let t = -1, b = 0; for (let y = 0; y < q.h; y++) if (m.solid(x, y)) { if (t < 0) t = y; b = y } if (t < 0) continue
        for (let y = t; y <= b; y++) if (m.solid(x, y)) { const g = Math.atan2(y - hy, x - hx), r = Math.hypot(x - hx, y - hy), k = (y - t) / Math.max(7, b - t), n = Math.sin(g * 27 + Math.sin(r * 0.27 + g * 5) * 1.5) + Math.sin(g * 61 + r * 0.3) * 0.45, z = k + n * 0.1; q.set(x, y, z < stone ? (n > 0.6 || y < t + 1.5 ? sun : n < -0.7 ? umber : crag) : y > b - 1.5 ? hi : n > 0.95 ? hi : n < -0.6 ? lo : f) } }
    })
    const flesh = (pts: Pt[]) => before(p, q => q.poly(pts.map(([x, y]) => [x, y + d] as Pt), (x, y) => { const u = (x - cx) / (1.45 - (y - 30) / 80), n = Math.abs(Math.sin(u * 0.36 + Math.sin(y * 0.26) * 1.3)), m = Math.abs(Math.sin(u * 0.21 - y * 0.24 + Math.sin(y * 0.4))); return n < 0.26 || m < 0.2 ? hot : n < 0.56 || m < 0.5 ? red : wine }))
    const arms = (list: [number, number, number, number, number, number, number][], t = 1, hi = sheen, f = plum, lo = dusk) => list.forEach(([x, y, h, long, c0, c1, r], i) => before(p, q => tube(q, coil(X(x), y + d, back ? 0.5 - h : h, long, e * (c0 + Math.sin(a + i * 1.9) * 0.05), e * (c1 + Math.cos(a + i * 1.3) * 0.1)), r, 1.4, lit(hi, t), lit(f, t), lit(lo, t))))
    const reach = (at: Pt[], dir: number) => before(p, q => { const at2 = at.map(([x, y], i) => [x, y + d + (i > 1 ? w : 0)] as Pt); limb(q, at2, 8, (x, y) => { const n = Math.sin(x * 0.9 - y * 0.16); return n > 0.75 ? sheen : n < -0.5 ? dusk : plum }, 5); const [x, y] = at2[at.length - 1]; for (const [u, v] of [[-5, 5], [-2, 9], [2, 9], [5, 6]]) tube(q, curve([[x + u * 0.3, y], [x + u, y + v * 0.6], [x + u + dir * 2, y + v]]), 3, 1.2, sheen, plum, dusk) })
    // The light in the cleft.
    const light = (x: number, y: number, rx: number, ry: number) => { p.ellipse(x, y + d, rx, ry, hex('#b0408a')); p.ellipse(x, y + d, rx - 1.5, ry - 1.5, (u, v) => ((Math.floor(u) * 3 + Math.floor(v) * 5 + step * 2) % 7 < 2 ? WHITE : (Math.floor(u) + Math.floor(v) + step) % 3 ? hex('#f4a6dc') : hex('#d267b8'))) }
    const far: [number, number, number, number, number, number, number][] = [[-14, 74, 0.45, 44, 0.12, 0.7, 4], [14, 74, 0.05, 44, -0.12, -0.7, 4], [-10, 80, 0.38, 40, 0.1, -0.8, 4], [10, 80, 0.12, 40, -0.1, 0.8, 4], [-5, 82, 0.29, 32, 0.05, 0.7, 4], [5, 82, 0.21, 31, -0.05, -0.7, 4]]
    const near: [number, number, number, number, number, number, number][] = [[-13, 70, 0.5, 46, -0.14, -0.8, 6], [14, 68, 0.0, 47, 0.1, 0.75, 6], [-9, 76, 0.42, 38, -0.2, 0.75, 5.5], [10, 76, 0.08, 38, 0.2, -0.75, 5.5], [-2, 82, 0.27, 26, 0.1, -0.7, 5]]
    if (side) {
      arms(far, 1, ice, slate, deep)
      shell([[40, 48], [22, 44], [3, 50], [14, 55], [20, 61], [32, 62], [48, 68], [64, 60], [84, 62], [98, 56], [108, 52], [92, 44]], -1, lilac, mauve, slate)
      flesh([[32, 40], [98, 38], [90, 52], [80, 64], [75, 84], [54, 84], [50, 64], [40, 52]])
      light(90, 42, 7, 8)
      shell([[98, 20], [104, 24], [112, 23], [122, 32], [118, 35], [124, 41], [112, 43], [102, 49], [92, 40], [86, 28]])
      shell([[4, 38], [18, 28], [28, 14], [36, 17], [44, 4], [52, 12], [60, 6], [70, 14], [80, 12], [96, 24], [93, 33], [82, 38], [80, 47], [66, 44], [56, 52], [44, 46], [32, 52], [24, 44], [14, 45]])
      reach([[58, 78], [50, 90], [58, 104]], 1); arms(near); arms([[13, 60, 0.9, 40, 0.3, -0.9, 6]])
      reach([[72, 76], [86, 86], [90, 99]], 1); return
    }
    arms(far, 1, ice, slate, deep)
    for (const u of [-1, 1]) shell(([[18, 44], [34, 42], [61, 46], [52, 51], [50, 56], [38, 58], [30, 66], [16, 64]] as Pt[]).map(([x, y]) => [cx + u * x, y + (u * e > 0 ? 0 : 3)]), -1, lilac, mauve, slate)
    flesh([[cx - 36, 36], [cx + 36, 36], [cx + 27, 52], [cx + 17, 64], [cx + 12, 84], [cx - 12, 84], [cx - 17, 64], [cx - 27, 52]])
    const M = (pts: Pt[]) => pts.map(([x, y]) => [X(x), y] as Pt)
    if (!back) { before(p, q => q.poly([[cx - 1, 34 + d], [cx + 4, 34 + d], [cx + 2, 60 + d], [cx - 1, 78 + d], [cx - 2, 58 + d]], wine)); light(cx, 29 + d, 9, 13) }
    shell(M([[0, 18], [8, 15], [12, 5], [20, 9], [26, 4], [32, 14], [44, 14], [42, 19], [55, 20], [60, 31], [52, 32], [55, 40], [42, 38], [38, 46], [28, 42], [20, 50], [13, 41], [7, 34]]))
    shell(M([[-62, 38], [-48, 28], [-38, 15], [-31, 17], [-25, 6], [-18, 10], [-12, 3], [-5, 14], [-2, 22], [-5, 31], [-10, 41], [-18, 38], [-22, 49], [-32, 42], [-42, 46], [-46, 39], [-54, 41]]))
    if (back) shell([[cx - 8, 20], [cx, 6], [cx + 7, 18], [cx + 20, 34], [cx + 14, 48], [cx + 8, 46], [cx + 3, 60], [cx - 4, 48], [cx - 14, 52], [cx - 19, 36]])
    reach([[X(-9), 80], [X(-21), 92], [X(-14), 103]], e); reach([[X(8), 80], [X(15), 92], [X(8), 104]], -e); arms(near)
    if (!back) arms([[-15, 64, 0.72, 42, 0.03, 0.75, 6.5], [15, 62, 0.95, 44, -0.2, 0.85, 6.5]])
  }, spark(p, view, step) {
    const d = sink(step)
    for (let i = 0; i < 3; i++) gull(p, (view === 'back' ? 20 : 106) + i * 6 - 4 + [0, 1, 2, 1][step], 88 + ((i * 5) % 8), (step + i) % 2 === 0, INK)
    if (view === 'back') return
    const x = view === 'side' ? 88 : 65, y = view === 'side' ? 42 : 37
    for (let i = 0; i < 4; i++) { const t = (chance(i) + step / 4) % 1; const u = x + (chance(i + 9) - 0.5) * 9, v = y + d + 6 + t * 20; if (p.solid(u, v)) p.rect(u, v, 1, 2, hex('#f8b8e6')) }
  } },
  /** A giant like a headland in the clouds: no head but a hump between plates of green stone, with one round mouth of teeth in the top of it; arms flung wide, one with its claw on high and one with a bare blade of bone, a trunk that fades to mist, and brown tentacles rising about its foot. */
  kozilek: { w: 128, h: 114, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4]
    const hide = hex('#6b5448'), light = hex('#8c7060'), dark = hex('#453639'), rust = hex('#a2573c'), moss = hex('#7a7a5c'), lichen = hex('#bdb885'), pit = hex('#474639'), haze = hex('#a89a8c'), mist = hex('#d2c9bb'), claw = hex('#e2b2a6'), pink = hex('#a8626a'), horn = hex('#7a4434'), worm = hex('#754a40'), wormy = hex('#ad7a62'), under = hex('#402830')
    const skin = (x: number, y: number, rx: number, ry: number, t = 1) => (u: number, v: number): RGB => { const n = Math.sin(u * 0.5 + v * 0.24) + Math.sin(u * 0.19 - v * 0.47); return lit(n > 1.25 ? light : n < -1.35 ? dark : round(x, y, rx, ry, light, hide, dark)(u, v), t) }
    const scale = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => { const n = Math.sin(u * 0.95 + Math.sin(v * 0.6) * 1.4) + Math.sin(v * 1.1 + u * 0.3), k = ((u - x) / rx) * 0.4 + ((v - y) / ry) * 0.8; return n + k * -1.4 > 1.15 ? lichen : n + k * -1.2 < -1.1 ? pit : k > 0.5 ? pit : moss }
    const tentacle = (x: number, y: number, h: number, long: number, c0: number, c1: number, r: number, i: number, t = 1) => before(p, q => tube(q, coil(X(x), y, back ? 0.5 - h : h, long, e * (c0 + Math.sin(a + i * 2) * 0.05), e * (c1 + Math.cos(a + i * 2) * 0.1)), r, 1.6, lit(wormy, t), lit(worm, t), lit(under, t)))
    // From the hips down there is less and less of him: the clouds have it.
    const trunk = (x: number, half: number) => before(p, q => q.poly([[x - half, 62 + d], [x + half, 62 + d], [x + half + 3, 82], [x + half + 2, 112], [x - half - 2, 112], [x - half - 3, 82]], (u, v) => { const k = (u - x) / half, n = v + Math.sin(u * 0.28 + a) * 3; return n > 107 ? mist : n > 98 ? (k > 0.45 ? lit(haze, 0.85) : haze) : v > 70 && (v + Math.round(k * k * 3)) % 9 === 0 ? dark : Math.abs(k + 0.25) < 0.05 || Math.abs(k - 0.4) < 0.05 ? dark : n > 88 ? mix(hide, haze, 0.5) : k < -0.55 ? light : k > 0.55 ? dark : hide }))
    const fog = (x: number, half: number) => before(p, q => { for (let i = 0; i < 7; i++) { const u = x + ((i - 3) / 3) * half, r = [5, 7, 6, 8, 6, 7, 4][i], y = 110 - r * 0.8 + Math.sin(a + i * 1.9) * 0.8; q.ellipse(u, y, r * 1.25, r, (_, v) => (v < y - r * 0.6 ? hex('#ebe5da') : v > y + r * 0.1 ? haze : mist)) } q.rect(x - half - 3, 108, half * 2 + 6, 3, haze) })
    const fingers = (x: number, y: number, list: Pt[], r = 4.4) => before(p, q => { for (const [u, v] of list) tube(q, curve([[x, y], [x + u * 0.65 - v * 0.14, y + v * 0.5], [x + u, y + v]]), r, 1, WHITE, claw, pink); q.ellipse(x, y, 5.5, 5, round(x, y, 5.5, 5, claw, pink, dark)) })
    const spur = (from: Pt, to: Pt, bend: number, r = 6) => before(p, q => { const [x0, y0] = from, [x1, y1] = to; tube(q, curve([from, [(x0 + x1) / 2 + bend, (y0 + y1) / 2], to]), r, 1.2, hex('#c08a6c'), horn, dark) })
    // The round mouth, which is all the face there is; it opens and shuts a little.
    const maw = (x: number, y: number, rx: number, ry: number) => before(p, q => {
      q.ellipse(x, y, rx, ry, (u, v) => (Math.floor(Math.atan2(v - y, u - x) * 3.4) % 2 ? lichen : hex('#e2e0aa'))); q.ellipse(x, y, rx - 2, ry - 2, INK)
      const n = Math.round(rx * 0.55); for (let i = -n; i <= n; i++) { const u = x + i * 2.2, r = Math.sqrt(Math.max(0, 1 - (i / (n + 0.8)) ** 2)) * (ry - 2); q.rect(u - 0.5, y - r, 1, 2.6, hex('#efe6c8')); q.rect(u - 0.5, y + r - 2.2, 1, 2, hex('#cdbf96')) }
      q.ellipse(x, y + 0.5, rx * 0.36, ry * 0.36 - (step === 2 ? 1 : 0), hex('#7a5a3c')); q.rect(x - 1, y, 2, 1 + (step % 2), INK); q.rect(x - 2, y - 1, 1, 1, WHITE)
    })
    if (side) {
      const x = 60
      hedron(p, 20, 62 + w * 1.5, 5, hex('#3c3a40')); hedron(p, 112, 84 - w, 4, hex('#3c3a40'))
      before(p, q => limb(q, [[x + 8, 42 + d], [x + 28, 50 + d - s], [x + 42, 40 + d - s]], 13, skin(x + 26, 46, 20, 9, 0.7), 8)); fingers(x + 45, 37 + d - s, [[3, -12], [9, -8], [11, -1], [7, 6]]); spur([x + 28, 50 + d - s], [x + 32, 68 + d - s], -3)
      trunk(x - 2, 15); fog(x - 2, 20)
      before(p, q => { q.poly([[x - 24, 44 + d], [x - 18, 28 + d], [x - 4, 18 + d], [x + 12, 20 + d], [x + 21, 32 + d], [x + 20, 48 + d], [x + 15, 64 + d], [x + 14, 72 + d], [x - 17, 72 + d], [x - 16, 62 + d]], (u, v) => (Math.hypot((u - x - 13) / 7, (v - 47 - d) / 13) < 1 && Math.sin(u + v * 0.6) > -0.5 ? rust : skin(x - 2, 46 + d, 24, 30)(u, v))) })
      before(p, q => q.poly([[x - 25, 42 + d], [x - 20, 26 + d], [x - 6, 14 + d], [x + 8, 9 + d], [x + 18, 13 + d], [x + 22, 22 + d], [x + 20, 30 + d], [x + 9, 31 + d], [x - 4, 32 + d], [x - 15, 38 + d]], scale(x, 24 + d, 24, 18))); maw(x + 15, 20 + d, 6.5, 8.5)
      tentacle(-34, 109, 0.72, 52, 0.12, 0.7, 11, 0); tentacle(2, 110, 0.9, 58, -0.34, 0.75, 10, 1); tentacle(32, 110, 0.8, 40, -0.08, 0.75, 8, 2)
      before(p, q => limb(q, [[x - 4, 40 + d], [x - 20, 54 + d + s], [x - 6, 66 + d + s]], 15, skin(x - 14, 52 + d, 14, 14), 9)); spur([x - 20, 53 + d + s], [x - 40, 20 + d + s], -3, 7); fingers(x - 2, 68 + d + s, [[10, -3], [11, 4], [6, 10], [0, 11]])
      before(p, q => q.ellipse(x - 4, 38 + d, 13, 10, scale(x - 4, 38 + d, 13, 10))); return
    }
    hedron(p, X(-38), 74 + w * 1.5, 5.5, hex('#3c3a40')); hedron(p, X(54), 90 - w * 1.5, 6, hex('#3c3a40')); hedron(p, X(-30), 20 - w, 3, hex('#75706c'))
    if (back) { tentacle(-34, 109, 0.72, 50, 0.12, 0.7, 11, 0); tentacle(30, 109, 0.84, 40, -0.16, -0.85, 9, 2) } else tentacle(42, 110, 0.8, 42, -0.1, -0.75, 8, 3, 0.85)
    const uplifted = () => { const y = d + s; spur([X(-49), 46 + y], [X(-50), 72 + y], -e * 3, 8); before(p, q => limb(q, [[X(-26), 42 + d], [X(-49), 44 + y], [X(-54), 26 + y], [X(-46), 14 + y]], 15, skin(X(-44), 36 + y, 18, 20), 8)); fingers(X(-45), 12 + y, [[e * -6, -7], [e * 1, -9], [e * 8, -7], [e * 10, 1]], 4) }
    const bladed = () => { const y = d - s; spur([X(47), 52 + y], [X(58), 8 + y], -e * 5, 9); before(p, q => limb(q, [[X(26), 42 + d], [X(40), 50 + y], [X(49), 60 + y]], 15, skin(X(36), 46 + y, 16, 12), 10)); fingers(X(50), 62 + y, [[e * -9, 9], [e * -3, 13], [e * 4, 12], [e * 9, 5]]) }
    uplifted(); bladed(); trunk(cx, 19); fog(cx, 25)
    before(p, q => q.poly([[cx - 35, 42 + d], [cx - 26, 30 + d], [cx, 22 + d], [cx + 26, 30 + d], [cx + 35, 42 + d], [cx + 30, 56 + d], [cx + 21, 67 + d], [cx + 20, 74 + d], [cx - 20, 74 + d], [cx - 21, 67 + d], [cx - 30, 56 + d]], (u, v) => { const g = Math.abs(u - cx), y = v - d; if (back) return g < 1.2 || (g < 15 && Math.abs(((y + g * 0.5) % 10) - 5) < 0.8) ? dark : skin(cx, 48 + d, 36, 26)(u, v); return Math.hypot((u - cx) / 20, (y - 47) / 9) + Math.sin(u * 0.6 + v * 0.8) * 0.14 < 0.9 ? (Math.sin(u * 0.5 - v) > 0.3 ? rust : lit(rust, 0.78)) : g < 17 && Math.abs(y - 62 - g * 0.3 - Math.sin(g * 0.5)) < 0.8 ? dark : g < 1 && y > 57 ? dark : skin(cx, 48 + d, 36, 26)(u, v) }))
    before(p, q => q.poly([[cx - 27, 36 + d], [cx - 22, 23 + d], [cx - 12, 12 + d], [cx - 4, 8 + d], [cx + 5, 8 + d], [cx + 13, 12 + d], [cx + 22, 23 + d], [cx + 27, 36 + d], [cx + 13, 35 + d], [cx, 39 + d], [cx - 13, 35 + d]], scale(cx, 24 + d, 26, 16)))
    for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 15, 31 + d], [cx + u * 24, 26 + d], [cx + u * 36, 32 + d], [cx + u * 41, 44 + d], [cx + u * 36, 49 + d], [cx + u * 28, 42 + d], [cx + u * 19, 45 + d]], scale(cx + u * 27, 36 + d, 14, 11)))
    if (back) { before(p, q => { for (let i = 0; i < 4; i++) q.poly([[cx - 4, 17 + i * 8 + d], [cx, 10 + i * 8 + d], [cx + 4, 17 + i * 8 + d], [cx, 20 + i * 8 + d]], i % 2 ? moss : lichen) }); tentacle(2, 110, 0.9, 50, -0.34, 0.75, 9, 1); return }
    maw(cx, 20 + d, 11, 9.5)
    tentacle(-36, 110, 0.74, 54, 0.08, 0.62, 12, 0); tentacle(4, 111, 0.56, 66, 0.44, -0.62, 11, 1)
  }, spark(p, view, step) {
    for (let i = 0; i < 3; i++) { const t = (step / 4) * Math.PI * 2 + i * 2.1, x = (view === 'side' ? 88 : view === 'back' ? 44 : 78) + i * 5 + Math.cos(t) * 3, y = 76 + ((i * 7) % 11) + Math.sin(t) * 2; gull(p, x, y, (step + i) % 2 === 0, WHITE) }
  } },
  /** A blank mask of bone on a body like raw red clay, its mouthless chin turned down to one side; blue-black arms spread like boughs that fork at the elbow into two hands each, thin red feelers at its back, and a nest of smooth red tentacles for legs. */
  ulamog: { w: 128, h: 112, body: 45, glow: 0.05, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u, w = [0, 1.5, 0, -1.5][step % 4]
    const bone = hex('#b59a88'), pale = hex('#ecd8c0'), shade = hex('#6e5358'), red = hex('#b23a2c'), hot = hex('#ec7a4a'), wine = hex('#601f2c'), night = hex('#2c3350'), blue = hex('#5f7ba0'), pit = hex('#181a2c'), coral = hex('#cf5540'), blush = hex('#f6a684'), blood = hex('#7c2732')
    const sinew = (x: number, y: number): RGB => { const n = Math.sin(x * 0.55 + y * 0.5) + Math.sin(x * 0.2 - y * 0.8); return n > 1.1 ? blue : n < -0.9 ? pit : night }
    const hand = (x: number, y: number, dir: number, h: number, t = 1) => before(p, q => { const tips: Pt[] = [-0.11, -0.03, 0.05, 0.13].map((g, i) => { const k = (h + g * dir) * Math.PI * 2, l = [13, 16, 15, 11][i]; return [x + Math.cos(k) * l, y + Math.sin(k) * l + Math.sin(a + i) * 0.7] }); for (let i = 0; i < 3; i++) q.poly([[x, y], [x + (tips[i][0] - x) * 0.7, y + (tips[i][1] - y) * 0.7], [x + (tips[i + 1][0] - x) * 0.7, y + (tips[i + 1][1] - y) * 0.7]], lit(night, t * 0.9)); for (const g of tips) tube(q, curve([[x, y], g]), 3.4, 1, lit(blue, t), lit(hex('#45587e'), t), lit(pit, t)); q.ellipse(x, y, 3.4, 3.2, lit(night, t)) })
    const arm = (at: Pt[], up: Pt, down: Pt, dir: number, hu: number, hd: number, t = 1) => { const f: Fill = (x, y) => lit(sinew(x, y), t), m = at[at.length - 1]; before(p, q => limb(q, [m, down], 6.5, f, 4.5)); hand(down[0], down[1], dir, hd, t); before(p, q => { limb(q, at, 11, f, 7.5); limb(q, [m, up], 7.5, f, 5); q.line(at[0][0], at[0][1] - 4, m[0], m[1] - 3, lit(blue, t)) }); hand(up[0], up[1], dir, hu, t) }
    const leg = (at: Pt[], r: number, i: number, t = 1) => before(p, q => tube(q, curve(at.map(([x, y], j) => [X(x * (side ? 0.82 : 1)) + (j > 1 ? Math.sin(a + i * 1.7 + j) * 1.3 : 0), y + (j > 1 ? Math.cos(a + i * 1.3 + j) * 0.9 : d)] as Pt), 18), r, 2.4, lit(blush, t), lit(coral, t), lit(blood, t)))
    const feeler = (x: number, y: number, h: number, long: number, c0: number, c1: number, i: number, f = coral) => before(p, q => tube(q, coil(X(x), y + d, back ? 0.5 - h : h, long, e * (c0 + Math.sin(a + i) * 0.06), e * c1), 4.5, 1, lit(f, 1.3), f, wine))
    // Flesh in folds, one sagging over the next, hot where the light comes through low down.
    const clay = (x: number, top: number, low: number): Fill => (u, v) => { const k = (v - top) / (low - top), n = Math.sin(v * 0.62 + Math.sin((u - x) * 0.24) * 2.4) + Math.sin((u - x) * 0.7 + v * 0.2) * 0.45; return n > 0.95 ? (k > 0.5 ? hot : hex('#d6614a')) : n < -0.75 ? wine : k > 0.72 && Math.abs(u - x + 2) < 5 ? hot : u > x + 9 ? blood : red }
    const under = () => { leg([[-6, 76], [-22, 78], [-38, 90], [-52, 92], [-57, 83], [-51, 80]], 10, 4, 0.72); leg([[6, 76], [22, 79], [36, 91], [50, 95], [57, 87], [52, 82]], 10, 5, 0.72); leg([[3, 78], [12, 92], [6, 106], [18, 108]], 11, 6, 0.72) }
    const nest = () => { leg([[-4, 79], [-19, 76], [-27, 90], [-36, 104], [-48, 106], [-52, 99], [-46, 97]], 13, 0); leg([[5, 79], [19, 77], [26, 92], [36, 105], [47, 105], [50, 98], [44, 97]], 13, 1); leg([[0, 80], [-10, 92], [-15, 103], [-25, 107]], 11, 2); leg([[-6, 104], [-9, 90], [1, 80], [12, 87], [12, 100], [22, 107], [31, 103]], 13, 3) }
    if (side) {
      const x = 62, hx = 74, hy = 25 + d
      feeler(-6, 42, 0.68, 40, 0.1, -0.3, 0); feeler(-9, 48, 0.6, 40, 0.14, 0.3, 1, blood)
      arm([[x + 6, 42 + d], [x + 20, 42 + d - w]], [x + 40, 24 + d - w], [x + 38, 54 + d - w], 1, 0.9, 0.06, 0.72)
      under()
      before(p, q => q.poly([[x - 12, 42 + d], [x - 4, 34 + d], [x + 8, 33 + d], [x + 15, 40 + d], [x + 16, 50 + d], [x + 10, 60 + d], [x + 8, 72 + d], [x + 10, 82 + d], [x - 10, 82 + d], [x - 8, 70 + d], [x - 13, 56 + d]], clay(x, 34 + d, 80 + d)))
      nest()
      before(p, q => { q.poly([[hx - 11, hy - 6], [hx - 6, hy - 13], [hx + 3, hy - 14], [hx + 9, hy - 8], [hx + 11, hy], [hx + 9, hy + 9], [hx + 12, hy + 17], [hx + 5, hy + 15], [hx - 1, hy + 8], [hx - 9, hy + 5]], round(hx, hy, 11, 14, pale, bone, shade)); q.poly([[hx + 1, hy - 3], [hx + 10, hy - 1], [hx + 9, hy + 3], [hx + 3, hy + 4]], INK); q.line(hx - 4, hy - 12, hx - 7, hy + 4, shade); q.line(hx + 1, hy - 5, hx + 10, hy - 3, pale); q.line(hx + 4, hy + 6, hx + 8, hy + 14, shade) })
      arm([[x + 1, 44 + d], [x - 18, 42 + d + w]], [x - 38, 22 + d + w], [x - 38, 54 + d + w], -1, 0.6, 0.45); before(p, q => q.ellipse(x + 2, 43 + d, 8, 7, (u, v) => (Math.sin(u * 0.7 + v * 0.8) > 0.5 ? hex('#d6614a') : round(x + 2, 43 + d, 8, 7, red, red, wine)(u, v)))); return
    }
    const hx = X(3), hy = 25 + d
    const feelers = () => { feeler(-8, 40, 0.68, 42, 0.08, -0.26, 0); feeler(12, 40, 0.77, 38, -0.06, 0.4, 1); feeler(-12, 42, 0.62, 30, 0.1, 0.4, 2, blood) }
    const armsOut = () => { arm([[X(-12), 43 + d], [X(-31), 39 + d + w]], [X(-47), 21 + d + w], [X(-44), 52 + d + w], -e, back ? 0.9 : 0.6, back ? 0.08 : 0.42); arm([[X(13), 43 + d], [X(32), 37 + d - w]], [X(46), 18 + d - w], [X(46), 49 + d - w], e, back ? 0.62 : 0.88, back ? 0.42 : 0.08) }
    const torso = () => before(p, q => { q.poly([[cx - 18, 40 + d], [cx - 10, 35 + d], [cx + 10, 35 + d], [cx + 18, 40 + d], [cx + 17, 51 + d], [cx + 11, 61 + d], [cx + 9, 72 + d], [cx + 12, 82 + d], [cx - 12, 82 + d], [cx - 9, 72 + d], [cx - 12, 61 + d], [cx - 17, 51 + d]], clay(cx, 35 + d, 80 + d)); if (back) for (let i = 0; i < 6; i++) q.ellipse(cx, 42 + i * 6 + d, 2.4, 2, hot) })
    const mask = () => before(p, q => {
      const k = e
      if (back) { q.ellipse(hx, hy - 1, 11.5, 13, round(hx, hy, 11, 13, pale, bone, shade)); q.line(hx, hy - 13, hx, hy + 9, shade); q.line(hx - 6, hy - 10, hx - 8, hy + 5, shade); q.line(hx + 6, hy - 10, hx + 8, hy + 5, shade); return }
      q.poly([[hx - 11, hy - 4], [hx - 7, hy - 12], [hx, hy - 15], [hx + 7, hy - 12], [hx + 12, hy - 4], [hx + 11, hy + 5], [hx + 5, hy + 10], [hx - 2 * k, hy + 16], [hx - 8 * k, hy + 20], [hx - 7, hy + 11], [hx - 11, hy + 4]], round(hx, hy, 12, 16, pale, bone, shade))
      q.poly([[hx - 10, hy - 2], [hx - 2, hy + 1], [hx - 3, hy + 5], [hx - 8, hy + 4]], INK); q.poly([[hx + 10, hy - 3], [hx + 1, hy + 1], [hx + 3, hy + 5], [hx + 8, hy + 3]], INK); q.line(hx - 10, hy - 4, hx - 2, hy - 1, pale); q.line(hx + 1, hy - 1, hx + 9, hy - 5, pale)
      q.line(hx, hy - 14, hx, hy - 3, shade); q.line(hx - 5, hy - 12, hx - 6, hy - 6, pale); q.line(hx - 1, hy + 5, hx - 4, hy + 15, shade); q.line(hx + 6, hy - 11, hx + 7, hy - 7, shade)
    })
    if (back) { under(); armsOut(); torso(); nest(); mask(); feelers(); return }
    feelers(); under(); armsOut(); torso(); nest(); mask()
  } },
  /** A curtain of golden light, folded like cloth and as high as a cliff, with great pointed stones standing in it whose carved marks flare one after another; it rises from a bright pool between black rocks and bare twigs, and pebbles hang before it. */
  wallOfOmens: { w: 120, h: 102, body: 46, glow: 0.35, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 60, X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4]
    const white = hex('#fff6cf'), cream = hex('#f8dc98'), gold = hex('#e2b36c'), tan = hex('#bd8654'), brown = hex('#875a42'), umber = hex('#5e3f38'), rock = hex('#2e2428'), edge = hex('#5d4840'), twig = hex('#1f181c'), rune = hex('#a8713c')
    const veil = (half: number) => {
      const top = (u: number) => 6 + 9 * Math.abs(Math.sin(u * 0.21 + Math.sin(u * 0.09) + w * 0.25)) ** 0.7 + 3 * Math.sin(u * 0.13 + a) + (Math.abs(u) / half) ** 4 * 8
      before(p, q => { for (let x = cx - half; x < cx + half; x++) { const u = e * (x - cx), t = top(u); for (let y = Math.floor(t); y < 92; y++) { const v = y / 92, f = Math.sin(u * 0.17 + Math.sin(y * 0.06 + a) * 0.9 + (v * v * 3) * (u < 0 ? -1 : 1)) + 0.6 * Math.sin(u * 0.43 - y * 0.06 + a), z = f * 0.75 + (v - 0.4) * 1.9 - (y < t + 3 ? 0.5 : 0) - (Math.abs(u) / half) ** 3 * 0.9; q.set(x, y, z > 1.35 ? white : z > 0.75 ? cream : z > 0 ? gold : z > -0.95 ? tan : brown) } } })
      // Strands of light that sweep down and pool.
      for (let i = 0; i < 5; i++) { const g = i % 2 ? 1 : -1, x0 = X(g * (half * (0.2 + i * 0.16))), c = curve([[x0, 34 + i * 5], [x0 - e * g * 4 + w * 2, 60 + i * 2], [X(g * (half * 0.1 * i - 3)) + w * 2, 78 + i], [X(-g * half * 0.5), 88]]); c.forEach(([x, y], k) => { if (p.solid(x, y)) { p.set(x, y, k > 14 ? white : cream); if (k > 24) p.set(x, y + 1, cream) } }) }
    }
    // A pointed stone: a lit face with marks in lines, and a side in shadow. The marks flare as its turn comes.
    const stone = (x: number, y: number, r: number, long: number, lean: number, n: number, dim = 0) => before(p, q => {
      const b = Math.sin(a + n * 2.1) * 1.3, lit1 = step === n % 4, face = mix(white, tan, dim), at = (u: number, v: number): Pt => [x + e * (u * r + lean * v), y + b + v * long]
      q.poly([at(-0.5, 0), at(0.1, -0.14), at(1, 0.14), at(0.25, 0.26)], mix(hex('#ffeebd'), tan, dim)); q.poly([at(1, 0.14), at(0.25, 0.26), at(-0.3, 1)], mix(hex('#a8713c'), umber, dim)); q.poly([at(-0.5, 0), at(0.25, 0.26), at(-0.3, 1)], mix(hex('#c8935a'), brown, dim))
      const c = [at(-0.66, 0.02), at(0.62, 0.24), at(-0.3, 1)]; q.poly(c, face)
      if (back) return
      const m = new Pixels(q.w, q.h); m.poly([at(-0.5, 0.1), at(0.4, 0.26), at(-0.27, 0.86)], INK)
      for (let v = 0; v < q.h; v++) for (let u = 0; u < q.w; u++) if (m.solid(u, v)) { const j = Math.floor((v - b - y) / 1), k = Math.floor((u - x) / 1); if (j % 4 !== 0 && (j % 4 === 2 ? chance(k * 3 + j * 17 + n) > 0.35 : chance(k * 3 + Math.floor(j / 4) * 17 + n) > 0.62)) q.set(u, v, lit1 ? hex('#f08a2c') : mix(rune, brown, dim)) }
    })
    const pool = (half: number) => before(p, q => q.ellipse(cx, 92, half, 6.5, (x, y) => (y % 3 === 0 && Math.sin(x * 0.19 + y * 1.7 + a) > -0.3 ? white : y > 95 ? gold : cream)))
    const crag = (pts: Pt[]) => before(p, q => q.poly(pts.map(([u, v]) => [X(u), v] as Pt), (x, y) => { const n = Math.sin(x * 0.5 + y * 0.8) + Math.sin(x * 0.23 - y * 0.6); return n > 1.05 ? edge : n < -1.2 ? twig : rock }))
    const branch = (at: Pt[], shoots: [number, number, number][], r = 2.6) => before(p, q => { const c = curve(at.map(([u, v], i) => [X(u) + i * w * 0.35, v] as Pt)); c.forEach(([x, y], i) => q.ellipse(x, y, Math.max(0.8, (r * (1 - (i / c.length) * 0.7)) / 2), Math.max(0.8, (r * (1 - (i / c.length) * 0.7)) / 2), twig)); for (const [k, u, v] of shoots) { const [x, y] = c[Math.round(k * (c.length - 1))]; q.line(x, y, x + e * u, y + v, twig); q.line(x + e * u * 0.6, y + v * 0.6, x + e * u * 0.5, y + v * 1.2, twig) } })
    if (side) {
      veil(17); stone(cx - 3, 20, 9, 50, 2, 1); stone(cx + 8, 34, 6, 32, 1, 2, 0.25); pool(23)
      crag([[-26, 99], [-24, 90], [-17, 86], [-11, 92], [-5, 99]]); crag([[6, 99], [12, 93], [20, 88], [26, 92], [28, 99]])
      branch([[-20, 90], [-22, 74], [-19, 60], [-24, 47]], [[0.35, 6, -8], [0.6, -6, -7], [0.8, 5, -6]]); branch([[21, 92], [23, 78], [20, 66], [25, 56]], [[0.3, -5, -8], [0.55, 6, -6]], 2.2); return
    }
    veil(52)
    stone(X(-31), 20, 13, 42, 2, 0, 0.3); stone(X(34), 38, 9, 38, 1, 2, 0.15); stone(X(2), 15, 15, 62, -3, 1); pool(44)
    crag([[-57, 99], [-57, 78], [-51, 72], [-46, 79], [-40, 81], [-35, 89], [-25, 93], [-17, 99]]); crag([[19, 99], [27, 94], [38, 91], [44, 86], [52, 84], [57, 89], [57, 99]])
    branch([[-50, 76], [-49, 62], [-53, 48], [-50, 38]], [[0.3, 7, -8], [0.55, -4, -8], [0.75, 6, -6]]); branch([[-43, 82], [-38, 70], [-39, 60]], [[0.4, 6, -5], [0.7, -5, -6]], 2)
    branch([[46, 88], [44, 70], [48, 54], [43, 36], [46, 24]], [[0.25, 8, -9], [0.4, -8, -8], [0.6, 7, -9], [0.8, -7, -6]], 3); branch([[36, 93], [32, 78], [34, 66]], [[0.4, -6, -6], [0.7, 5, -6]], 2)
  }, spark(p, view, step) {
    const e = view === 'back' ? -1 : 1, k = view === 'side' ? 0.35 : 1, a = (step * Math.PI) / 2
    for (const [i, u, v, r] of [[0, -16, 66, 3], [1, -26, 72, 2], [2, -20, 80, 2], [3, 18, 78, 2], [4, 10, 70, 1]]) { const x = 60 + e * u * k, y = v + Math.round(Math.sin(a + i * 1.6) * 2); p.rect(x, y, r, r, hex('#43302c')); p.rect(x, y, r, 1, hex('#8a6046')) }
    for (let i = 0; i < 8; i++) { const t = (chance(i + 5) + step / 4) % 1; p.set(60 + (chance(i + 30) - 0.5) * 84 * k, 84 - t * 60, WHITE) }
  } },
  /** A beast all of leaves, low in front and high in the shoulder: a pale leaf folded down over its face like a beak, hot little eyes beside it, a mane of blades with one long striped horn laid back, arms that end in great yellow drooping claws, and cold mist and thorns where it treads. */
  vengevine: { w: 128, h: 94, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 92, back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u, w = [0, 1.5, 0, -1.5][step % 4]
    const deep = hex('#26311f'), moss = hex('#46572c'), green = hex('#6b8238'), lime = hex('#a3b04c'), pale = hex('#dde08c'), straw = hex('#c6bd58'), gloom = hex('#171d16'), jade = hex('#4e8a5c'), sea = hex('#9fd0b0'), foam = hex('#d8f0dc')
    const tone = (i: number): [RGB, RGB, RGB] => [[pale, lime, moss], [lime, green, deep], [hex('#8ba450'), moss, gloom], [sea, jade, deep]][i % 4] as [RGB, RGB, RGB]
    const blades = (list: [Pt, Pt, number, number][]) => list.forEach(([b, t, r, k], i) => before(p, q => leaf(q, b, [t[0] + Math.sin(i * 1.7 + (step * Math.PI) / 2) * 1.3, t[1] + Math.cos(i * 1.3 + (step * Math.PI) / 2)], r, ...tone(k))))
    const vines = (x: number, y: number, rx: number, ry: number) => (u: number, v: number): RGB => { const n = Math.sin((u - x) * 0.42 + Math.sin(v * 0.16) * 2.4) + 0.4 * Math.sin(v * 0.5 + u * 0.2), k = ((u - x) / rx) * 0.4 + ((v - y) / ry) * 0.8; return n - k > 0.95 ? lime : n - k > 0.35 ? green : n - k < -0.85 ? gloom : n - k < -0.2 ? deep : moss }
    const mist = (x: number, n = 5) => { for (let i = 0; i < n; i++) { const u = x + (i - (n - 1) / 2) * 6, h = 6 + chance(i + step + x) * 8, b = i % 2 ? 1 : -1; before(p, q => tube(q, curve([[u - b * 2, foot - 1], [u + b * 1.5, foot - h * 0.5], [u - b + w, foot - h]]), 5, 1, foam, sea, jade)) } }
    const thorn = (x: number, y: number, dir: number, long: number) => before(p, q => tube(q, curve([[x, y], [x + dir * long * 0.35, y - long * 0.35], [x + dir * long * 0.25 + w * 0.5, y - long]]), 5, 1, pale, lime, moss))
    // An arm of twisted vine, and the sheaf of dry leaves that is its hand.
    const claw = (at: Pt[], dir: number, t = 1) => { before(p, q => { limb(q, at, 10, (x, y) => lit(vines(at[1][0], at[1][1], 12, 20)(x, y), t), 7) }); const [x, y] = at[at.length - 1]; for (const [u, v, r, k] of [[-10, 11, 6, 1], [13, 10, 6, 0], [-4, 16, 6.5, 0], [9, 16, 6.5, 1], [3, 18, 6, 0]] as [number, number, number, number][]) before(p, q => leaf(q, [x + dir * u * 0.15, y - 4], [x + dir * u, Math.min(foot, y + v)], r, lit(k ? straw : pale, t), lit(k ? green : straw, t), lit(moss, t))); before(p, q => { leaf(q, [x - dir * 5, y - 10], [x + dir * 7, y + 3], 8, lit(lime, t), lit(green, t), lit(deep, t)) }) }
    const haunch = (x: number, y: number, x1: number, lift: number, dir: number, t = 1) => { before(p, q => { const f: Fill = (u, v) => lit(vines(x, y, 11, 18)(u, v), t); q.ellipse(x, y, 10, 12, f); limb(q, [[x, y + 4], [x - dir * 5 + (x1 - x) * 0.3, y + 15], [x1, foot - 4 - lift]], 8, f, 5); for (const u of [-2, 2, 6]) leaf(q, [x1, foot - 5 - lift], [x1 + dir * (u + 3), foot - lift], 4, lit(pale, t), lit(straw, t), lit(moss, t)) }) }
    const horn = (from: Pt, mid: Pt, to: Pt, r: number) => before(p, q => { const c = curve([from, mid, to], 24); c.forEach(([x, y], i) => { const t = i / (c.length - 1), k = (r / 2) * (t < 0.25 ? 0.5 + t * 2 : ((1 - t) / 0.75) ** 0.7); q.ellipse(x, y, Math.max(0.8, k), Math.max(0.8, k), i % 7 < 2 ? deep : jade) }); c.forEach(([x, y], i) => { const t = i / (c.length - 1), k = (r / 2) * (t < 0.25 ? 0.5 + t * 2 : ((1 - t) / 0.75) ** 0.7); q.rect(x - 0.5, y - k, 1, 1.5, i % 7 < 2 ? lime : pale) }) })
    if (side) {
      const hx = 92, hy = 44 + d
      claw([[74, 48 + d], [84, 60 + d], [88 - s * 8, 70 + (s < 0 ? -3 : 0)]], 1, 0.62); haunch(36, 58 + d, 34 + s * 8, s > 0 ? 3 : 0, 1, 0.6)
      blades([[[30, 54 + d], [6, 44 + w], 9, 2], [[28, 58 + d], [4, 60 + w], 8, 1], [[32, 48 + d], [14, 30 + w], 9, 3]])
      before(p, q => { q.ellipse(40, 54 + d, 18, 14, vines(40, 52 + d, 18, 16)); q.ellipse(62, 44 + d, 22, 19, vines(62, 42 + d, 22, 20)); q.ellipse(78, 46 + d, 14, 13, vines(78, 44 + d, 14, 14)) })
      blades([[[34, 46 + d], [16, 22], 10, 1], [[42, 40 + d], [26, 10], 10, 2], [[50, 36 + d], [38, 5], 11, 0], [[58, 34 + d], [54, 3], 11, 1], [[44, 48 + d], [24, 36], 9, 1], [[54, 44 + d], [34, 26], 9, 0], [[66, 34 + d], [70, 5], 11, 3], [[62, 42 + d], [46, 20], 9, 2]])
      haunch(32, 62 + d, 28 - s * 8, s < 0 ? 3 : 0, 1)
      horn([hx - 2, hy - 8], [hx - 22, hy - 28], [hx - 50, hy - 24], 13)
      blades([[[hx - 8, hy - 2], [hx - 28, hy + 6], 9, 2], [[hx - 6, hy - 8], [hx - 10, hy - 34], 10, 0], [[hx - 10, hy + 4], [hx - 24, hy + 18], 8, 1], [[hx - 2, hy - 8], [hx + 6, hy - 32], 11, 3], [[hx + 2, hy - 7], [hx + 18, hy - 24], 10, 0]])
      before(p, q => { q.ellipse(hx, hy + 1, 12, 10, vines(hx, hy, 12, 10)); q.poly([[hx - 2, hy + 6], [hx + 12, hy + 8], [hx + 8, hy + 13], [hx + 2, hy + 13], [hx - 6, hy + 9]], gloom); for (const u of [3, 7, 10]) q.poly([[hx + u - 1.5, hy + 7], [hx + u + 1.5, hy + 7], [hx + u + 0.5, hy + 12]], pale) })
      before(p, q => leaf(q, [hx - 8, hy - 10], [hx + 20, hy + 15], 13, pale, lime, moss)); before(p, q => { q.poly([[hx - 5, hy + 1], [hx + 4, hy + 4], [hx + 2, hy + 7], [hx - 5, hy + 5]], gloom); q.rect(hx - 2, hy + 3, 4, 2, hex('#ff9a3c')) })
      claw([[74, 50 + d], [90, 60 + d], [98 + s * 7, 70 + (s > 0 ? -3 : 0)]], 1); blades([[[68, 42 + d], [86, 58 + d], 13, 1], [[66, 38 + d], [84, 46 + d], 10, 0]])
      mist(32, 6); mist(66, 4); thorn(50, foot, 1, 20); thorn(20, foot, -1, 16); return
    }
    const hx = X(-4), hy = 50 + d
    if (back) { claw([[X(-28), 42 + d], [X(-41), 52 + d], [X(-44), 68 - s * 2]], -e, 0.8); claw([[X(27), 38 + d], [X(43), 42 + d], [X(46), 60 + s * 2]], e, 0.8) }
    for (const u of [-1, 1]) haunch(cx + u * 17, 62 + d, cx + u * 22, u * s > 0 ? 4 : 0, u, u > 0 ? 0.72 : 0.9)
    const mane = (k = 0) => blades([[[X(-20), 40 + d], [X(-46), 30], 10, 1], [[X(20), 38 + d], [X(48), 22], 10, 2], [[X(-16), 32 + d], [X(-40), 12], 11, 3], [[X(-10), 28 + d], [X(-26), 4], 11, k], [[X(0), 28 + d], [X(-8), 3], 11, 1], [[X(8), 28 + d], [X(10), 4], 11, 2], [[X(14), 30 + d], [X(28), 6], 11, k]])
    mane(); before(p, q => { q.ellipse(cx, 50 + d, 30, 23, vines(cx, 48 + d, 30, 23)) })
    if (back) {
      horn([X(2), 38 + d], [X(22), 26 + d], [X(50), 8 + d], 13)
      blades([[[cx - 14, 34 + d], [cx - 24, 58 + d], 11, 1], [[cx + 14, 34 + d], [cx + 25, 58 + d], 11, 2], [[cx - 5, 32 + d], [cx - 10, 60 + d], 12, 0], [[cx + 6, 32 + d], [cx + 10, 62 + d], 12, 1], [[cx, 30 + d], [cx, 54 + d], 12, 3], [[cx, 54 + d], [cx - 2 + w * 2, 82 + d], 12, 1]])
      mist(cx - 22, 5); mist(cx + 24, 5); thorn(cx - 8, foot, -1, 14); return
    }
    claw([[X(27), 38 + d], [X(43), 40 + d], [X(47), 56 + s * 2]], 1); claw([[X(-26), 44 + d], [X(-41), 56 + d], [X(-44), 72 - s * 2]], -1)
    blades([[[X(22), 32 + d], [X(44), 44 + d], 13, 1], [[X(-20), 36 + d], [X(-42), 50 + d], 13, 1]])
    horn([hx + 5, hy - 12], [hx + 24, hy - 24], [hx + 54, hy - 42], 13)
    blades([[[hx - 8, hy - 4], [hx - 28, hy - 20], 11, 0], [[hx + 9, hy - 2], [hx + 27, hy - 8], 10, 1], [[hx - 8, hy + 2], [hx - 26, hy + 2], 9, 1], [[hx - 5, hy - 9], [hx - 16, hy - 36], 12, 3], [[hx + 5, hy - 8], [hx + 10, hy - 34], 11, 0], [[hx + 8, hy + 5], [hx + 22, hy + 16], 8, 2], [[hx - 8, hy + 6], [hx - 20, hy + 18], 8, 2]])
    before(p, q => { q.ellipse(hx, hy + 2, 13, 12, vines(hx, hy, 13, 12)); q.poly([[hx - 10, hy + 7], [hx + 10, hy + 7], [hx + 7, hy + 16], [hx, hy + 19], [hx - 7, hy + 16]], gloom); for (const u of [-7, -4, 4, 7]) q.poly([[hx + u - 1.5, hy + 8], [hx + u + 1.5, hy + 8], [hx + u * 0.8, hy + 14]], pale); for (const u of [-1, 1]) { q.poly([[hx + u * 4, hy + 3], [hx + u * 12, hy - 1], [hx + u * 11, hy + 4], [hx + u * 6, hy + 6]], gloom); q.rect(hx + u * 8 - 2, hy + 2, 4, 2, hex('#ff9a3c')) } })
    before(p, q => leaf(q, [hx - 1, hy - 17], [hx, hy + 15], 12, pale, lime, moss))
    mist(cx - 20, 5); mist(cx + 22, 5); thorn(X(-12), foot, -1, 15); thorn(X(10), foot, 1, 18)
  }, spark(p, view, step) {
    const d = sink(step), hot = hex('#ffe08a')
    if (view === 'front') for (const u of [-1, 1]) p.rect(60 + u * 8 - 1, 52 + d, 2, 1, hot)
    if (view === 'side') p.rect(92, 47 + d, 2, 1, hot)
    for (let i = 0; i < 4; i++) { const t = (chance(i) + step / 4) % 1; p.rect(20 + chance(i + 20) * 88, 84 - t * 50, 2, 1, i % 2 ? hex('#a3b04c') : hex('#26311f')) }
  } },
} satisfies Record<string, Beast>
