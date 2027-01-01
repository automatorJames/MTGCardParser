import { hex, type Fill, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink } from './tools.ts'

type At = [x: number, y: number]
type Joint = [x: number, y: number, r: number]
const COOL = hex('#171425')
/** From lit to shaded, by how far something is turned from the light: -1 toward it, 1 away. */
const tones = (f: RGB, shine = lit(f, 1.35)) => { const hi = lit(f, 1.14), lo = mix(f, COOL, 0.32), deep = mix(f, COOL, 0.58); return (t: number) => (t < -0.66 ? shine : t < -0.2 ? hi : t < 0.28 ? f : t < 0.68 ? lo : deep) }
interface Parts {
  box(x: number, y: number, w: number, h: number, f: Fill): void
  poly(pts: At[], f: Fill): void
  line(x0: number, y0: number, x1: number, y1: number, f: Fill, w?: number): void
  limb(joints: Joint[], f: RGB, shine?: RGB): void
  orb(x: number, y: number, rx: number, ry: number, f: RGB, shine?: RGB): void
  plate(pts: At[], f: RGB, shine?: RGB): void
  spike(x: number, y: number, tx: number, ty: number, wide: number, f: RGB, shine?: RGB): void
  path(pts: At[], f: Fill, w?: number): void
  layer(part: (g: Parts) => void): void
}
/** What paints the parts of these, on either hand: turned over, what was on the left is on the right, and the light stays where it is. */
function brush(p: Pixels, flip = false, dx = 0): Parts {
  const X = (x: number) => (flip ? p.w - x - dx : x + dx), turn = (pts: At[]) => pts.map(([x, y]): At => [X(x), y])
  const box = (x: number, y: number, w: number, h: number, f: Fill) => p.rect(flip ? X(x) - w : X(x), y, w, h, f)
  const poly = (pts: At[], f: Fill) => p.poly(turn(pts), f)
  const line = (x0: number, y0: number, x1: number, y1: number, f: Fill, w = 1) => p.line(flip ? X(x0) - w : X(x0), y0, flip ? X(x1) - w : X(x1), y1, f, w)
  /** Something round that follows its joints, as thick at each as it says. */
  const limb = (joints: Joint[], f: RGB, shine?: RGB) => {
    const at = joints.map(([x, y, r]): Joint => [X(x), y, r]), tone = tones(f, shine), big = Math.max(...at.map(a => a[2])) + 1
    const x0 = Math.min(...at.map(a => a[0])) - big, x1 = Math.max(...at.map(a => a[0])) + big, y0 = Math.min(...at.map(a => a[1])) - big, y1 = Math.max(...at.map(a => a[1])) + big
    for (let y = Math.floor(y0); y <= y1; y++) for (let x = Math.floor(x0); x <= x1; x++) {
      let best = 1, t = 0
      for (let i = 0; i + 1 < at.length; i++) {
        const [ax, ay, ar] = at[i], [bx, by, br] = at[i + 1], u = bx - ax, v = by - ay, k = Math.max(0, Math.min(1, ((x + 0.5 - ax) * u + (y + 0.5 - ay) * v) / (u * u + v * v || 1)))
        const r = ar + (br - ar) * k, dx = (x + 0.5 - ax - u * k) / r, dy = (y + 0.5 - ay - v * k) / r, d = Math.hypot(dx, dy)
        if (d <= best) { best = d; t = dx * 0.6 + dy * 0.8 }
      }
      if (best < 1) p.set(x, y, tone(t))
    }
  }
  const orb = (x: number, y: number, rx: number, ry: number, f: RGB, shine?: RGB) => { const tone = tones(f, shine), c = X(x); p.ellipse(c, y, rx, ry, (a, b) => tone(((a + 0.5 - c) / rx) * 0.6 + ((b + 0.5 - y) / ry) * 0.8)) }
  /** A flat plate, lit at its upper left. */
  const plate = (pts: At[], f: RGB, shine?: RGB) => {
    const q = turn(pts), xs = q.map(a => a[0]), ys = q.map(a => a[1]), x = Math.min(...xs), y = Math.min(...ys), w = Math.max(...xs) - x || 1, h = Math.max(...ys) - y || 1, tone = tones(f, shine)
    p.poly(q, (a, b) => tone(((a - x) / w) * 1 + ((b - y) / h) * 1.1 - 1.05))
  }
  /** A spike from the middle of its foot to its point, with an edge down it. */
  const spike = (x: number, y: number, tx: number, ty: number, wide: number, f: RGB, shine = lit(f, 1.3)) => {
    const a = X(x), b = X(tx), l = Math.hypot(b - a, ty - y) || 1, nx = -(ty - y) / l * wide / 2, ny = (b - a) / l * wide / 2, up = nx * 0.6 + ny * 0.8 < 0, dim = mix(f, COOL, 0.35)
    p.poly([[a + nx, y + ny], [b, ty], [a - nx, y - ny]], f)
    p.poly([[a + nx, y + ny], [b, ty], [a, y]], up ? shine : dim); p.poly([[a - nx, y - ny], [b, ty], [a, y]], up ? dim : shine)
    p.line(a, y, b, ty, f)
  }
  const path = (pts: At[], f: Fill, w = 1) => { for (let i = 0; i + 1 < pts.length; i++) line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], f, w) }
  /** A part with an edge of its own, which stands out from what is behind it. */
  const layer = (part: (g: Parts) => void) => {
    const q = new Pixels(p.w, p.h), e = new Pixels(p.w, p.h)
    part(brush(q, flip, dx)); e.data.set(q.data); e.outline(0.25)
    for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (q.solid(x, y) || (e.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [e.data[k], e.data[k + 1], e.data[k + 2]]) }
  }
  return { box, poly, line, limb, orb, plate, spike, path, layer }
}

// The knight.
const BRONZE = hex('#665a50'), SHEEN = hex('#f0cf8c'), MASK = hex('#3d3438'), GILT = hex('#c98e38'), FAIR = hex('#e9ac86'), BLOND = hex('#fbe6b4')
/** Her pale hair, cropped on one side and hanging to the chin on the other, and a cool look under it. */
function heroHead(g: Parts, x: number, y: number, view: string) {
  const dim = mix(BLOND, hex('#b06a4c'), 0.5), shade = lit(FAIR, 0.8)
  g.box(x + 3, y + 8, 3, 3, shade); g.box(x + 2, y + 9, 5, 1, INK)
  if (view === 'back') { g.box(x + 1, y + 1, 7, 8, FAIR); g.box(x + 7, y, 2, 4, mix(FAIR, hex('#a06848'), 0.45)); g.box(x, y, 7, 5, BLOND); g.box(x + 1, y - 1, 7, 1, lit(BLOND, 1.5)); g.box(x, y + 4, 4, 5, BLOND); g.box(x - 1, y + 3, 2, 7, BLOND); g.box(x + 4, y + 5, 4, 1, dim); g.box(x + 3, y + 1, 1, 7, dim); g.box(x + 7, y + 1, 1, 4, dim); return }
  g.box(x + 1, y + 1, 7, 8, FAIR); g.box(x, y + 2, 8, 5, FAIR)
  if (view === 'side') {
    const crop = mix(FAIR, hex('#a06848'), 0.45)
    g.box(x, y + 1, 6, 3, crop); g.box(x, y + 4, 2, 3, crop); g.box(x, y, 7, 2, BLOND); g.box(x + 1, y - 1, 7, 2, BLOND); g.line(x + 1, y + 1, x + 6, y + 1, dim); g.box(x + 2, y - 2, 5, 1, lit(BLOND, 1.5)); g.box(x + 6, y, 3, 3, BLOND); g.box(x + 8, y + 2, 2, 7, BLOND); g.box(x + 9, y + 9, 1, 2, BLOND); g.box(x + 8, y + 4, 1, 5, dim)
    g.box(x + 2, y + 4, 1, 2, shade); g.box(x + 6, y + 4, 1, 2, INK); g.box(x + 5, y + 3, 3, 1, hex('#8a5038')); g.box(x + 6, y + 7, 2, 1, hex('#a8443c')); return
  }
  const crop = mix(FAIR, hex('#a06848'), 0.45)
  g.box(x, y + 1, 4, 2, crop); g.box(x, y + 3, 1, 3, crop); g.box(x + 2, y - 1, 7, 2, BLOND); g.box(x + 3, y - 2, 5, 1, lit(BLOND, 1.5)); g.box(x + 3, y + 1, 6, 2, BLOND); g.box(x + 2, y + 1, 1, 1, BLOND); g.box(x + 6, y + 3, 4, 2, BLOND); g.box(x + 7, y + 5, 3, 5, BLOND); g.box(x + 8, y + 10, 2, 2, BLOND); g.box(x + 9, y + 12, 1, 1, dim)
  g.line(x + 4, y + 1, x + 8, y + 5, dim); g.box(x + 8, y + 5, 1, 5, dim); g.box(x + 10, y + 3, 1, 7, dim)
  g.box(x + 2, y + 4, 1, 2, INK); g.box(x + 5, y + 4, 1, 2, INK); g.box(x + 1, y + 3, 2, 1, hex('#8a5038')); g.box(x + 3, y + 7, 2, 1, hex('#a8443c'))
}

// The colossus.
const DREAD = hex('#47587a'), DUSK = hex('#303a54'), LAVA = hex('#ff7d1c'), SEAR = hex('#ffd25a'), CRACK = hex('#c23d12')
/** A hoop of light around something: what passes behind is hidden by it, and the bright head of it runs round. */
function hoop(p: Pixels, cx: number, cy: number, rx: number, ry: number, tilt: number, turn: number) {
  const n = Math.ceil(rx * 7)
  for (let i = 0; i < n * 0.8; i++) {
    const t = i / n, a = (t + turn) * Math.PI * 2, x = cx + Math.cos(a) * rx, y = cy + Math.sin(a) * ry + Math.cos(a) * tilt
    if (Math.sin(a) < 0 && p.solid(x, y)) continue
    p.set(x, y, t > 0.62 ? hex('#fff6c8') : t > 0.25 ? hex('#ffd873') : hex('#d99a3c'))
  }
}
/** The ring and the stroke through it that all Phyrexia wears. */
function phi(g: Parts, x: number, y: number, rx: number, ry: number) {
  for (let i = 0; i < 40; i++) { const a = i / 40 * Math.PI * 2; g.box(Math.round(x + Math.cos(a) * rx), Math.round(y + Math.sin(a) * ry), 1, 1, SEAR) }
  g.line(x, y - ry - 4, x, y + ry + 4, SEAR)
}

// The sphinx.
const AMBER = hex('#f2992b'), VEIN = hex('#3a2230'), HIDE = hex('#5b3a34'), PALLOR = hex('#dccbc8'), LENS = hex('#bfeaf2'), SINEW = hex('#8f5236')
/** A wing of amber skin on dark ribs, paler cells by its root, and hooks at its edge. */
function vane(g: Parts, root: At, wrist: At, ends: At[], dim = 1) {
  const skin = lit(AMBER, dim), rib = lit(VEIN, dim), rim: At[] = [root, wrist]
  ends.forEach((e, i) => { rim.push(e); const n = ends[i + 1]; if (n) rim.push([(e[0] + n[0]) * 0.42 + wrist[0] * 0.16, (e[1] + n[1]) * 0.42 + wrist[1] * 0.16]) })
  const pale = lit(skin, 1.35), dark = mix(skin, hex('#8c3a1c'), 0.5), last = ends[ends.length - 1]
  g.poly(rim, skin)
  ends.forEach((e, i) => { const n = ends[i + 1] ?? root, m: At = [(e[0] + n[0]) * 0.36 + wrist[0] * 0.28, (e[1] + n[1]) * 0.36 + wrist[1] * 0.28]; g.poly([wrist, e, m], dark); g.poly([[wrist[0] * 0.8 + n[0] * 0.2, wrist[1] * 0.8 + n[1] * 0.2], m, [wrist[0] * 0.4 + m[0] * 0.6, wrist[1] * 0.4 + m[1] * 0.6 + 2]], pale) })
  for (const e of ends) { g.line(wrist[0], wrist[1], e[0], e[1], rib); g.line(wrist[0], wrist[1], wrist[0] * 0.5 + e[0] * 0.5, wrist[1] * 0.5 + e[1] * 0.5, rib, 2) }
  g.line(root[0], root[1], wrist[0], wrist[1], rib, 3); g.line(root[0], root[1], last[0], last[1], dark)
  g.spike(wrist[0], wrist[1] + 1, wrist[0] + (wrist[0] - root[0]) * 0.12, wrist[1] - 5, 4, rib)
}
/** One lock of the crest on its head, curled over at the end. */
const curl = (g: Parts, x: number, y: number, dir: number, tall: number) => g.limb([[x, y, 2.5], [x - dir * 1.2, y - tall * 0.45, 2.1], [x, y - tall * 0.85, 1.5], [x + dir * 2.6, y - tall, 1.1], [x + dir * 4, y - tall + 2.2, 0.8]], hex('#522e22'), hex('#d09458'))
const claws = (g: Parts, x: number, y: number, dir: number, open: number) => { g.orb(x, y, 3, 2.2, PALLOR, hex('#fff4ee')); for (const k of [-1.5, -0.5, 0.5, 1.5]) g.limb([[x + k * 1.4, y, 1], [x + k * 3.6 * open, y + 4, 1], [x + k * 3.4 * open + dir * 0.6, y + 8, 0.8], [x + k * 2.9 * open + dir * 2, y + 12 - Math.abs(k), 0.55]], PALLOR, hex('#fff4ee')) }

// The crusader.
const PITCH = hex('#3f3c4c'), GLEAM = hex('#e2e5f0'), BRUISE = hex('#7d4a8c'), BONE = hex('#e6dab2')
/** A blade like a broken crown: two long prongs, and barbs below them. */
function forkBlade(g: Parts, x: number, y: number) {
  const s = hex('#9ca0b2')
  g.spike(x - 1, y - 5, x - 8, y - 10, 5, s, GLEAM); g.spike(x + 1, y - 4, x + 7, y - 8, 4, s, GLEAM)
  g.plate([[x - 3, y], [x - 4, y - 9], [x - 2, y - 15], [x - 4, y - 23], [x + 1, y - 17], [x + 2, y - 14], [x + 4, y - 18], [x + 6, y - 21], [x + 5, y - 12], [x + 3, y - 6], [x + 3, y]], s, GLEAM)
  g.line(x, y - 2, x, y - 13, hex('#55566a')); g.line(x - 2, y - 2, x - 2, y - 13, GLEAM); g.box(x - 3, y - 1, 7, 2, PITCH)
}

// The troll.
const MOSS = hex('#7fa53c'), BARK = hex('#39332f'), CARVED = hex('#c9983c')
/** Rows of dark blades, each over the next, hung along a slope. */
function mantle(g: Parts, rows: { from: At; to: At; n: number; long: number; fan: number }[], sway: number) {
  rows.forEach(({ from, to, n, long, fan }, j) => g.layer(g => { for (let i = 0; i < n; i++) { const t = n > 1 ? i / (n - 1) : 0.5, x = from[0] + (to[0] - from[0]) * t, y = from[1] + (to[1] - from[1]) * t - Math.sin(t * Math.PI) * 3, tall = long * (i % 2 ? 1 : 0.8); g.spike(x, y, x + (t - 0.5) * fan + sway, y + tall, 7, (i + j) % 3 === 0 ? hex('#4d443c') : BARK, (i + j) % 2 ? hex('#8a7a62') : hex('#675c4d')) } }))
}
/** A staff of gilded root: gnarled, with a crooked fist of thorns for a head. */
function rootStaff(g: Parts, x: number, y: number, foot: number) {
  const root = hex('#a87a36'), sun = hex('#ffdf8c')
  g.limb([[x + 2, y + 6, 2.4], [x, y + 13, 1.6], [x + 2, y + 21, 2], [x + 2, foot - 10, 1.5], [x + 4, foot, 1]], root, sun)
  for (const [u, v, tu, tv, w] of [[-4, 3, -7, -1, 4], [0, 2, -1, -5, 5], [4, 3, 6, -2, 4], [4, 7, 9, 5, 4]]) g.spike(x + u, y + v, x + tu, y + tv, w, root, sun)
  g.limb([[x + 3, y + 7, 3], [x + 1, y + 4, 3.2], [x - 4, y + 5, 2.5], [x - 7, y + 9, 1]], root, sun); g.path([[x - 4, y + 6], [x, y + 5], [x + 2, y + 8]], hex('#5f3f18')); g.box(x + 1, y + 16, 2, 1, hex('#5f3f18')); g.box(x + 2, y + 27, 1, 2, hex('#5f3f18'))
}
const carve = (g: Parts, x: number, y: number, n: number, dx: number, dy: number) => { for (let i = 0; i < n; i++) g.box(Math.round(x + dx * i), Math.round(y + dy * i), 1, 2, hex('#7a5320')) }

export const BESIEGED = {
  /** A cool-eyed woman with pale hair to one side and a gilded shoulder, on a horse of dark metal whose great neck bows until its crested mask hangs at its chest. */
  heroOfBladehold: { w: 66, h: 62, body: 41, paint(p, view, step) {
    const g = brush(p, view === 'back', 1), s = legs(step), d = sink(step), foot = 59, dark = lit(BRONZE, 0.62)
    const leg = (x: number, y: number, k: number, bend: number, f: RGB, r = 4.6) => { const up = k > 0 ? 1.5 : 0; g.limb([[x, y, r], [x + k * 2 + bend, y + 9, 3.1], [x + k * 4, foot - 3 - up, 2.8]], f); g.plate([[x + k * 4 - 3, foot - 3 - up], [x + k * 4 + 3, foot - 3 - up], [x + k * 4 + 4, foot + 1 - up], [x + k * 4 - 4, foot + 1 - up]], MASK) }
    if (view === 'side') {
      g.path([[8, 33 + d], [4, 37 + d], [3, 44], [2 + d, 52]], hex('#a08a60'), 2); for (let i = 0; i < 4; i++) g.box(3, 37 + d + i * 3, 2, 1, MASK)
      leg(15, 41, -s, -1, dark); leg(35, 41, s, 1, dark)
      leg(11, 40, s, -1, BRONZE, 6); leg(31, 41, -s, 1, BRONZE, 5.5)
      g.limb([[12, 36 + d, 8], [22, 38 + d, 7.5], [32, 35 + d, 9.5]], BRONZE, SHEEN)
      // The bow of its neck, and the mask down the outside of it.
      g.limb([[33, 33 + d, 10], [37, 24 + d, 9], [43, 17 + d, 7.5], [50, 17 + d, 6.5], [55, 23 + d, 5.5], [55, 31 + d * 2, 4.3], [51, 37 + d * 2, 2.8]], BRONZE, SHEEN)
      g.limb([[45, 9 + d, 1.5], [52, 12 + d, 2.8], [58, 18 + d, 3.2], [60, 26 + d, 2.9], [57, 34 + d * 2, 2.7], [52, 39 + d * 2, 2]], MASK, hex('#a8906a'))
      g.spike(49, 11 + d, 39, 4 + d, 6, MASK, hex('#a8906a')); g.box(54, 27 + d * 2, 3, 1, INK); g.box(54, 28 + d * 2, 2, 1, hex('#ffc23c')); g.box(51, 37 + d * 2, 1, 1, INK)
      const seam = mix(BRONZE, COOL, 0.6)
      g.path([[38, 14 + d], [43, 19 + d], [47, 26 + d]], seam); g.path([[31, 20 + d], [38, 27 + d], [43, 35 + d]], seam); g.path([[45, 10 + d], [49, 16 + d], [50, 22 + d]], seam)
      g.path([[30, 27 + d], [36, 24 + d], [41, 24 + d], [44, 21 + d], [43, 19 + d]], GILT); g.path([[31, 30 + d], [37, 29 + d], [42, 30 + d]], GILT); g.path([[36, 24 + d], [38, 20 + d], [36, 17 + d]], GILT); g.path([[28, 25 + d], [26, 22 + d], [28, 21 + d]], GILT)
      // The saddle, with its pointed shield at the flank.
      g.plate([[14, 29 + d], [32, 28 + d], [29, 34 + d], [14, 34 + d]], MASK, GILT)
      g.plate([[26, 29 + d], [33, 32 + d], [34, 40 + d], [29, 46 + d], [23, 40 + d]], hex('#5d564e'), SHEEN); g.path([[26, 30 + d], [33, 33 + d], [33, 40 + d], [29, 45 + d], [24, 40 + d], [26, 30 + d]], GILT); g.line(29, 34 + d, 29, 41 + d, GILT)
      const x = 20, y = 20 + d
      g.layer(g => {
      g.limb([[x + 1, y + 11, 2.9], [x + 5, y + 15, 2.5], [x + 3, y + 22, 1.9]], hex('#6b4534')); g.plate([[x + 1, y + 21], [x + 5, y + 21], [x + 8, y + 25], [x + 1, y + 25]], MASK); g.box(x + 3, y + 14, 4, 2, GILT)
      g.plate([[x - 3, y + 1], [x + 4, y], [x + 5, y + 11], [x - 3, y + 12]], hex('#96602e'), hex('#f2c265')); g.box(x - 3, y + 7, 8, 1, hex('#5a3520')); g.box(x - 3, y + 10, 8, 2, hex('#5a3520')); g.box(x + 1, y + 10, 2, 2, GILT)
      heroHead(g, x - 4, y - 10, view)
      const k = s * 0.8; g.limb([[x, y + 3, 1.9], [x + 2 + k, y + 8, 1.7], [x + 8 + k, y + 9, 1.6]], FAIR); g.limb([[x + 3 + k, y + 9, 2], [x + 7 + k, y + 9, 1.9]], GILT); g.spike(x + 3 + k, y + 8, x - 2 + k, y + 4, 2, GILT)
      g.plate([[x - 5, y + 1], [x - 2, y - 2], [x + 4, y - 1], [x + 4, y + 4], [x - 3, y + 6]], GILT, hex('#ffe59a')); g.spike(x - 3, y, x - 7, y - 4, 3, GILT); g.spike(x - 4, y + 3, x - 8, y + 1, 3, GILT); g.line(x - 3, y + 3, x + 3, y + 2, hex('#7a4b20'))
      })
      return
    }
    const back = view === 'back', y = 17 + d, x = 32
    for (const k of [-1, 1]) leg(x + k * 7, 42, 0, 0, dark)
    if (!back) g.orb(x, 38 + d, 11, 10, dark)
    else { g.orb(x, 24 + d, 11, 9, dark); g.spike(x, 15 + d, x, 9 + d, 5, MASK) }
    const rider = (g: Parts) => {
      for (const k of [-1, 1]) { g.limb([[x + k * 4, y + 13, 2.8], [x + k * 12, y + 17, 2.6], [x + k * 13, y + 24, 2]], hex('#6b4534')); g.box(x + k * 13 - 2, y + 16, 4, 2, GILT); g.plate([[x + k * 13 - 2, y + 24], [x + k * 13 + 2, y + 24], [x + k * 13 + 3, y + 28], [x + k * 13 - 3, y + 28]], MASK) }
      g.plate([[x - 5, y + 1], [x + 5, y + 1], [x + 4, y + 9], [x + 6, y + 15], [x - 6, y + 15], [x - 4, y + 9]], hex('#96602e'), hex('#f2c265')); g.box(x - 4, y + 9, 8, 2, hex('#5a3520')); g.box(x - 1, y + 9, 2, 2, GILT); if (back) g.box(x - 1, y + 2, 1, 7, hex('#5a3520')); else { g.line(x - 4, y + 5, x - 1, y + 7, hex('#5a3520')); g.line(x + 3, y + 5, x, y + 7, hex('#5a3520')) }
      for (const k of [-1, 1]) { g.limb([[x + k * 6, y + 3, 1.8], [x + k * 9, y + 8 - s * k * 0.7, 1.7], [x + k * 6, y + 13 - s * k * 0.7, 1.6]], FAIR); g.limb([[x + k * 9, y + 9 - s * k * 0.7, 2], [x + k * 7, y + 12 - s * k * 0.7, 2]], GILT); g.spike(x + k * 9, y + 9, x + k * 14, y + 5, 2, GILT) }
      heroHead(g, x - 4, y - 11, view)
      g.plate([[x - 11, y + 2], [x - 8, y - 1], [x - 4, y], [x - 4, y + 5], [x - 10, y + 7]], GILT, hex('#ffe59a')); g.spike(x - 9, y + 1, x - 13, y - 4, 3, GILT); g.spike(x - 6, y, x - 8, y - 5, 3, GILT); g.line(x - 10, y + 4, x - 5, y + 3, hex('#7a4b20'))
    }
    if (back) {
      for (const k of [-1, 1]) leg(x + k * 8, 42, k * s * 0.01, 0, BRONZE, 5)
      g.orb(x, 39 + d, 13, 10, BRONZE, SHEEN); g.layer(rider); g.plate([[x - 9, 31 + d], [x + 9, 31 + d], [x + 7, 35 + d], [x - 7, 35 + d]], MASK, GILT)
      g.path([[x - 1, 36 + d], [x - 1 + s, 42], [x - 1 - s, 47], [x - 1 + s * 2, 52]], hex('#a08a60'), 2); for (let i = 0; i < 4; i++) g.box(x - 1, 38 + i * 3, 2, 1, MASK)
      return
    }
    g.layer(rider)
    for (const k of [-1, 1]) { const up = k === s ? 2 : 0; g.limb([[x + k * 8, 42, 5], [x + k * 8, 48 - up, 3.6], [x + k * 8, foot - 3 - up, 3]], BRONZE); g.plate([[x + k * 8 - 3, foot - 3 - up], [x + k * 8 + 3, foot - 3 - up], [x + k * 8 + 4, foot + 1 - up], [x + k * 8 - 4, foot + 1 - up]], MASK) }
    g.limb([[x, 39 + d, 11.5], [x, 31 + d, 8.5]], BRONZE, SHEEN)
    for (const k of [-1, 1]) { g.path([[x + k * 5, 27 + d], [x + k * 8, 32 + d], [x + k * 7, 37 + d], [x + k * 10, 40 + d], [x + k * 9, 43 + d]], GILT) }
    g.layer(g => {
    g.plate([[x - 5, 26 + d], [x, 23 + d], [x + 5, 26 + d], [x + 5, 34 + d], [x + 3, 43 + d * 2], [x, 46 + d * 2], [x - 3, 43 + d * 2], [x - 5, 34 + d]], MASK, hex('#b39a70')); g.spike(x, 27 + d, x, 18 + d, 5, MASK, hex('#b39a70')); g.line(x, 26 + d, x, 40 + d * 2, hex('#8f7c5e'))
    g.orb(x, 44 + d * 2, 4, 3, BRONZE, SHEEN)
    for (const k of [-1, 1]) { g.spike(x + k * 4, 28 + d, x + k * 7, 22 + d, 3, MASK, hex('#b39a70')); g.box(k < 0 ? x - 4 : x + 2, 33 + d, 2, 1, hex('#ffc23c')); g.box(k < 0 ? x - 5 : x + 2, 32 + d, 3, 1, INK); g.box(k < 0 ? x - 2 : x + 1, 43 + d * 2, 1, 1, INK) }
    })
  } },

  /** A mountain of dark blue plates with fire in its seams: no head but three burning slits under a cowl, one hand of hooks, one a wedge, the sign of Phyrexia on its belly, and hoops of light round all of it. */
  blightsteelColossus: { w: 72, h: 62, body: 33, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', g = brush(p, back, 4), s = legs(step), d = sink(step), foot = 59, pale = hex('#9fb4d4')
    const pillar = (x: number, out: number, k: number, f: RGB, on = g) => {
      const g = on
      const up = k > 0 ? 2 : 0
      g.limb([[x, 40 + d, 6], [x + out, 48 - up, 5.5], [x + out * 1.3, foot - 4 - up, 5.5]], f, pale)
      g.plate([[x + out * 1.3 - 7, foot + 1 - up], [x + out * 1.3 - 5, foot - 6 - up], [x + out * 1.3 + 5, foot - 6 - up], [x + out * 1.3 + 7, foot + 1 - up]], f, pale)
      g.plate([[x + out - 5, 41 + d], [x + out + 5, 41 + d], [x + out + 3, 47], [x + out, 51 - up], [x + out - 3, 47]], lit(f, 1.1), pale)
      g.spike(x + out * 1.8, 47 - up, x + out * 3.6, 40 - up, 5, f, pale); g.spike(x + out * 1.8, 54 - up, x + out * 3.6, 48 - up, 4, f, pale)
      g.box(x + out - 1, 52 - up, 3, 1, CRACK)
    }
    const talons = (g: Parts, x: number, y: number, dir: number) => { g.orb(x, y, 5, 3, DUSK, pale); for (const [i, k] of [-1.5, -0.5, 0.5, 1.5].entries()) g.limb([[x + k * 3.2, y, 1.6], [x + k * 4.8 - dir, y + 5, 1.4], [x + k * 4.6, y + 9, 1.1], [x + k * 4.4 + dir * 2.5, y + 13 - Math.abs(k) * 1.4, 0.6]], i % 2 ? lit(DREAD, 1.2) : lit(DREAD, 1.05), pale) }
    if (view === 'side') {
      // Far arm, the wedge, held out ahead.
      g.limb([[38, 21 + d, 5], [46, 29 + d, 4], [50, 35 + d - s, 3.6]], DUSK); g.layer(g => { g.plate([[46, 33 - s], [54, 33 - s], [62, 45 - s], [47, 53 - s], [45, 43 - s]], DUSK, pale); g.poly([[51, 37 - s], [62, 45 - s], [47, 53 - s]], hex('#232a3d')); g.line(51, 37 - s, 47, 52 - s, pale) })
      pillar(36, s * 4 + 1, s, DUSK); g.layer(g => pillar(26, -s * 4 - 1, -s, DREAD, g))
      g.plate([[20, 13 + d], [30, 8 + d], [42, 12 + d], [47, 22 + d], [43, 34 + d], [36, 43 + d], [25, 43 + d], [21, 34 + d], [17, 22 + d]], DREAD, pale)
      for (const [x, y, tx, ty] of [[20, 15, 11, 9], [18, 22, 9, 18], [21, 30, 13, 28]]) g.spike(x, y + d, tx, ty + d, 7, DUSK, pale)
      // The cowl, seen from beside it, and the burning slits looking out.
      g.layer(g => { g.orb(37, 13 + d, 9, 7, DUSK, pale); g.poly([[38, 9 + d], [46, 11 + d], [46, 17 + d], [39, 18 + d]], INK); g.box(41, 11 + d, 1, 5, LAVA); g.box(43, 11 + d, 1, 5, SEAR); g.box(45, 12 + d, 1, 4, LAVA) })
      g.plate([[35, 19 + d], [38, 16 + d], [41, 19 + d], [44, 16 + d], [48, 18 + d], [47, 23 + d], [36, 23 + d]], DREAD, pale); g.spike(33, 9 + d, 27, 2 + d, 5, DREAD, pale)
      g.path([[45, 24 + d], [39, 31 + d], [41, 38 + d]], CRACK, 2); g.path([[45, 24 + d], [39, 31 + d], [41, 38 + d]], LAVA); g.line(44, 27 + d, 42, 36 + d, SEAR); for (const [x, y] of [[36, 26], [34, 30], [35, 35]]) { g.box(x, y + d, 2, 2, CRACK); g.box(x, y + d, 1, 1, SEAR) }
      // Near arm, with the hooks.
      g.layer(g => { g.limb([[28, 21 + d, 6], [23 - s * 2, 31, 4.8], [26 - s * 4, 39, 4.6]], DREAD, pale); talons(g, 27 - s * 4, 42, 1); g.box(Math.round(24 - s * 4), 37, 5, 1, LAVA); g.spike(20 - s * 2, 33, 14 - s * 2, 25, 5, DREAD, pale) })
      g.layer(g => { g.orb(28, 19 + d, 8, 7, DREAD, pale); g.plate([[19, 20 + d], [27, 15 + d], [36, 20 + d], [33, 25 + d], [22, 26 + d]], DUSK, pale); g.spike(24, 14 + d, 18, 4 + d, 7, DREAD, pale); g.spike(31, 13 + d, 30, 5 + d, 5, DREAD, pale) })
      return
    }
    pillar(24, -3, s, DREAD); pillar(40, 3, -s, DREAD)
    // The arm with the wedge.
    g.layer(g => { g.limb([[49, 20 + d, 5.5], [53, 29 + d, 4], [54, 36 - s, 3.8]], DREAD, pale); g.spike(54, 29 + d, 61, 24 + d, 5, DREAD, pale) })
    g.layer(g => { g.plate([[49, 34 - s], [57, 34 - s], [66, 44 - s], [46, 56 - s], [47, 43 - s]], DREAD, pale); g.poly([[55, 40 - s], [66, 44 - s], [46, 56 - s]], hex('#1d2335')); g.line(55, 40 - s, 47, 55 - s, pale); g.line(55, 40 - s, 65, 44 - s, pale); g.box(50, 36 - s, 6, 1, CRACK) })
    g.layer(g => { g.orb(49, 18 + d, 7, 7, DREAD, pale); g.spike(50, 13 + d, 50, 4 + d, 6, DREAD, pale); g.spike(54, 15 + d, 59, 7 + d, 6, DREAD, pale); g.spike(54, 20 + d, 61, 16 + d, 5, DUSK, pale) })
    // The body.
    g.plate([[14, 17 + d], [23, 9 + d], [41, 9 + d], [50, 17 + d], [47, 28 + d], [42, 37 + d], [37, 45 + d], [27, 45 + d], [22, 37 + d], [17, 28 + d]], DREAD, pale)
    for (const k of [-1, 1]) { g.spike(32 + k * 12, 35 + d, 32 + k * 18, 42 + d, 6, DUSK, pale); g.line(32 + k * 14, 20 + d, 32 + k * 9, 36 + d, DUSK) }
    g.layer(g => { g.plate([[21, 14 + d], [24, 6 + d], [32, 3 + d], [40, 6 + d], [43, 14 + d], [40, 19 + d], [24, 19 + d]], DUSK, pale) })
    if (back) {
      for (let i = 0; i < 5; i++) { const y = 10 + i * 7 + d, w = 9 - i; g.plate([[32 - w, y], [32, y - 3], [32 + w, y], [32, y + 6]], i % 2 ? DREAD : DUSK, pale); g.spike(32, y + 3, 32, y - 4, 4, DREAD, pale) }
      for (const k of [-1, 1]) g.path([[32 + k * 12, 20 + d], [32 + k * 9, 28 + d], [32 + k * 10, 35 + d]], CRACK)
    } else {
      g.poly([[25, 15 + d], [26, 9 + d], [32, 6 + d], [38, 9 + d], [39, 15 + d], [36, 19 + d], [28, 19 + d]], INK)
      for (const k of [-1, 1]) g.box(32 + k * 4 - 1, 13 + d, 2, 3, hex('#8fa0bd'))
      g.box(29, 10 + d, 1, 6, LAVA); g.box(31, 9 + d, 2, 7, SEAR); g.box(34, 10 + d, 1, 6, LAVA)
      g.plate([[21, 18 + d], [24, 16 + d], [27, 19 + d], [30, 17 + d], [33, 19 + d], [37, 16 + d], [39, 18 + d], [43, 16 + d], [42, 23 + d], [22, 23 + d]], DREAD, pale)
      // Fire in the seams, and the sign between them.
      const seam: At[] = [[32, 23 + d], [23, 33 + d], [30, 43 + d]], other: At[] = [[32, 23 + d], [41, 33 + d], [34, 43 + d]]
      for (const q of [seam, other]) { g.path(q, CRACK, 3); g.path(q, LAVA, 2) }
      phi(g, 32, 33 + d, 4, 4)
      for (const [x, y] of [[20, 22], [21, 27], [24, 26], [43, 22], [42, 27], [39, 25]]) { g.box(x, y + d, 2, 2, CRACK); g.box(x, y + d, 1, 1, SEAR) }
    }
    // The arm with the hooks, under its heap of blades.
    g.layer(g => { g.limb([[13, 21 + d, 6], [8, 31 + d, 4.6], [10, 39 + s, 4.6]], DREAD, pale); g.spike(6, 34 + d, 2, 25 + d, 5, DREAD, pale); g.box(8, 37 + s, 5, 1, LAVA); g.box(7, 32 + d, 3, 1, CRACK); talons(g, 8, 41 + s, 1) })
    g.layer(g => { g.orb(13, 18 + d, 8, 8, DREAD, pale); g.spike(13, 13 + d, 15, 2 + d, 8, DREAD, pale); g.spike(8, 14 + d, 4, 4 + d, 7, DREAD, pale); g.plate([[4, 23 + d], [9, 16 + d], [20, 18 + d], [18, 26 + d], [10, 28 + d]], DUSK, pale); g.spike(6, 21 + d, 1, 15 + d, 5, DUSK, pale) })
  }, spark(p, view, step) {
    const t = step / 4, back = view === 'back', X = (x: number) => (back ? 68 - x : x + 4), d = sink(step)
    if (view === 'side') { hoop(p, 36, 23 + d, 21, 3.5, -3, t); hoop(p, 34, 52, 13, 2.5, 1, t + 0.4); hoop(p, 28 - legs(step) * 3, 34, 9, 2.5, 2, t + 0.7); return }
    hoop(p, 36, 21 + d, 24, 3.5, back ? 3 : -3, t); hoop(p, X(8), 33, 8, 2, back ? -2 : 2, t + 0.3); hoop(p, X(55), 29 + d, 8, 2, back ? 2 : -2, t + 0.6); hoop(p, 36, 53, 15, 2.5, 1, t + 0.5)
  } },

  /** A corpse-pale face with cold blue eyes and a grin, under a crest of brown curls, in a great toothed collar with lenses in it; amber wings, long white claws, and pistons for a tail. */
  consecratedSphinx: { w: 76, h: 58, body: 37, flies: true, paint(p, view, step) {
    const back = view === 'back', g = brush(p, back, 6), s = legs(step), up = [0, -4, 0, 2][step], foot = 55
    const teeth = (pts: At[]) => { for (let i = 0; i + 1 < pts.length; i++) { const [a, b] = [pts[i], pts[i + 1]], n = Math.max(1, Math.round(Math.hypot(b[0] - a[0], b[1] - a[1]) / 3)); for (let j = 0; j < n; j++) g.box(Math.round(a[0] + (b[0] - a[0]) * j / n), Math.round(a[1] + (b[1] - a[1]) * j / n), 2, 2, hex('#8a5c46')) } }
    const lens = (pts: At[], a: At, b: At) => { g.poly(pts, LENS); g.line(a[0], a[1], b[0], b[1], hex('#ffffff'), 1) }
    const piston = (x: number, y: number, dx: number, dy: number) => { g.line(x, y, x + dx, y + dy, hex('#9a8a90'), 2); g.limb([[x + dx * 0.6, y + dy * 0.6, 1.8], [x + dx, y + dy, 2.2]], hex('#6a5560')); g.spike(x + dx, y + dy, x + dx * 1.35, y + dy * 1.35, 4, VEIN) }
    if (view === 'side') {
      vane(g, [30, 27], [35, 9 - up], [[54, 5 - up], [50, 15 - up * 0.5], [38, 21]], 0.72)
      g.path([[16, 35], [5, 39 + s], [-4, 38 - s]], hex('#b9a5a8')); g.path([[16, 36], [5, 40 + s], [-4, 39 - s]], hex('#6a5560')); for (let i = 0; i < 5; i++) g.box(-3 + i * 3, 38 + (i > 1 ? s : -s), 1, 2, VEIN); piston(17, 37, -8, 7 + s); piston(21, 38, -6, 9 - s)
      for (const [x, k, f] of [[20, -s, lit(SINEW, 0.7)], [25, s, SINEW]] as [number, number, RGB][]) { g.limb([[x, 36, 3], [x - 3 + k, 42, 1.8], [x + 1 + k * 2, 47, 1.5]], f); g.spike(x + 1 + k * 2, 46, x + 3 + k * 2, foot, 4, VEIN) }
      g.limb([[42, 31, 3.4], [47, 38 + s, 3], [46 + s, 45, 2.4]], lit(PALLOR, 0.78)); g.spike(45 + s, 45, 45 + s, foot, 3, VEIN); g.spike(48 + s, 44, 50 + s, foot - 2, 3, VEIN)
      g.limb([[18, 35, 4.5], [28, 32, 7], [38, 27, 8]], HIDE, hex('#c08a5c')); g.orb(23, 35, 2, 2, SINEW, AMBER); g.path([[28, 36], [33, 34], [38, 34]], hex('#4fb3a8'), 2); g.path([[18, 32], [25, 29], [30, 27]], hex('#8a5c46'))
      g.layer(g => vane(g, [30, 28], [18, 9 - up], [[-4, 7 - up], [-4, 20 - up], [5, 31 - up * 0.4], [19, 33]]))
      // The collar stands behind its face like an open book.
      g.plate([[33, 14], [40, 9], [46, 21], [47, 32], [38, 34], [33, 26]], HIDE, hex('#b07a50')); teeth([[33, 14], [32, 26], [38, 34]]); lens([[38, 13], [45, 19], [45, 31], [39, 25]], [40, 16], [41, 25])
      g.layer(g => { g.limb([[48, 19, 4.5], [49, 24, 3.6]], PALLOR); g.box(51, 19, 2, 1, INK); g.box(51, 20, 2, 2, hex('#39c9f2')); g.box(53, 22, 1, 2, lit(PALLOR, 0.8)); g.box(49, 25, 5, 2, INK); g.box(50, 25, 1, 1, PALLOR); g.box(52, 25, 1, 1, PALLOR); g.box(48, 22, 2, 2, hex('#a58a90')); g.line(50, 18, 53, 19, INK); g.box(49, 27, 4, 2, PALLOR) })
      curl(g, 41, 15, -1, 7); curl(g, 46, 14, -1, 10); curl(g, 51, 16, 1, 9); g.limb([[41, 15, 2], [51, 17, 1.8]], hex('#522e22'), hex('#d09458'))
      g.layer(g => { g.limb([[38, 27, 3.6], [33 - s, 37, 2.2], [40 - s * 2, 42, 1.8]], PALLOR, hex('#fff4ee')); claws(g, 41 - s * 2, 43, 1, 1.1); g.orb(38, 26, 4, 4, HIDE, hex('#c08a5c')); g.box(37, 25, 2, 2, hex('#e0d2cc')) })
      return
    }
    vane(g, [25, 27], [11, 9 - up], [[-4, 7 - up], [-4, 18 - up], [0, 31 - up * 0.6], [14, 35]])
    vane(g, [39, 27], [54, 17 + up * 0.7], [[68, 15 + up], [67, 29 + up], [61, 43 + up * 0.7], [48, 41]])
    g.path([[30, 38], [22, 44 + s], [12, 46 - s]], hex('#b9a5a8')); piston(29, 38, -9, 5 + s); piston(29, 41, -7, 8 - s)
    for (const [x, k] of [[28, s], [35, -s]]) { g.limb([[x, 36, 3], [x - 2 + k, 42, 1.8], [x + k, 47, 1.6]], SINEW, AMBER); g.spike(x + k, 46, x + 1 + k, foot, 4, VEIN); g.box(Math.round(x - 3 + k), 41, 2, 2, hex('#c98a52')) }
    g.layer(g => { g.limb([[42, 29, 3.5], [46, 36 - s, 3.6], [44, 43 - s, 2.6]], PALLOR, hex('#fff4ee')); g.orb(46, 35 - s, 2.5, 2.5, hex('#8a5c46')); g.spike(42, 43 - s, 40, 51 - s, 3, VEIN); g.spike(45, 43 - s, 46, 52 - s, 3, VEIN) })
    g.limb([[32, 27, 9], [32, 37, 5]], HIDE, hex('#b07a50'))
    g.layer(g => { g.limb([[22, 24, 3], [13, 27 + s * 0.6, 2.2], [11, 36 + s, 1.8]], PALLOR, hex('#fff4ee')); claws(g, 11, 37 + s, -1, 1.2) })
    for (const k of [-1, 1]) { g.orb(32 + k * 10, 25, 4.5, 4.5, HIDE, hex('#c08a5c')); g.box(32 + k * 10 - 1, 24, 2, 2, hex('#e0d2cc')) }
    for (const k of [-1, 1]) {
      const m = (x: number) => 32 + k * x
      g.plate([[m(8), 10], [m(13), 14], [m(13), 24], [m(8), 32], [m(0), 39], [m(1), 30], [m(4), 24]], lit(HIDE, 0.8), hex('#b07a50')); teeth([[m(9) - 1, 10], [m(13) - 1, 15], [m(13) - 1, 24], [m(8) - 1, 32]])
      if (!back) lens([[m(9), 13], [m(12), 18], [m(10), 26], [m(3), 33], [m(7), 24]], [m(10), 17], [m(8), 26])
    }
    if (back) {
      g.plate([[22, 13], [32, 9], [42, 13], [43, 23], [32, 36], [21, 23]], HIDE, hex('#c08a5c')); g.line(32, 11, 32, 33, VEIN); for (let i = 0; i < 4; i++) g.orb(32, 15 + i * 5, 2, 1.6, hex('#8a5c46'), AMBER)
      g.orb(32, 12, 6.5, 5.5, hex('#6d4230'), hex('#c98a52'))
    } else {
      g.path([[31, 32], [30, 37]], hex('#4fb3a8'), 3); g.box(31, 33, 1, 4, hex('#b8f2e6'))
      // The face.
      g.layer(g => {
        g.limb([[32, 18, 5.8], [32, 25, 4]], PALLOR, hex('#fff4ee')); g.box(27, 18, 4, 3, hex('#8c6a70')); g.box(33, 18, 4, 3, hex('#8c6a70')); g.line(27, 17, 30, 18, INK); g.line(36, 17, 33, 18, INK)
        g.box(28, 19, 3, 1, hex('#39c9f2')); g.box(33, 19, 3, 1, hex('#39c9f2')); g.box(29, 19, 1, 1, hex('#e8ffff')); g.box(34, 19, 1, 1, hex('#e8ffff')); g.box(31, 22, 2, 1, hex('#6d4a54'))
        g.box(28, 24, 8, 3, INK); for (const x of [29, 31, 32, 34]) { g.box(x, 24, 1, 1, PALLOR); g.box(x, 26, 1, 1, PALLOR) }; g.box(28, 22, 1, 2, hex('#a58a90')); g.box(35, 22, 1, 2, hex('#a58a90'))
      })
    }
    curl(g, 25, 15, -1, 6); curl(g, 39, 15, 1, 6); curl(g, 29.5, 13, -1, 9.5); curl(g, 34.5, 13, 1, 9.5); g.limb([[27, 14, 1.8], [32, 13, 2.2], [37, 14, 1.8]], hex('#522e22'), hex('#d09458'))
  } },

  /** A stooped heap of black blades with a small bone face low between its shoulders, a broken crown of a sword held high, a bruised claw of plates, and hoses hanging from its middle. */
  phyrexianCrusader: { w: 68, h: 54, body: 34, paint(p, view, step) {
    const back = view === 'back', g = brush(p, back, 3), s = legs(step), d = sink(step), foot = 51
    const greave = (x: number, out: number, k: number, f: RGB) => { const up = k > 0 ? 2 : 0; g.limb([[x, 34 + d, 4.5], [x + out, 41 - up, 4], [x + out * 1.1, foot - 3 - up, 3]], f, GLEAM); g.spike(x + out, 41 - up, x + out * 1.9, 34 - up, 5, f, GLEAM); g.spike(x + out, 46 - up, x + out * 2, 42 - up, 4, f, GLEAM); g.plate([[x + out * 1.1 - 4, foot + 1 - up], [x + out * 1.1 - 3, foot - 4 - up], [x + out * 1.1 + 3, foot - 4 - up], [x + out * 1.1 + 5, foot + 1 - up]], f, GLEAM) }
    const hoses = (x: number, y: number) => { for (let i = 0; i < 4; i++) g.path([[x + i * 4, y], [x - 2 + i * 4 + (i % 2), y + 5 + i % 2 * 2], [x + 3 + i * 4, y + 8 + d], [x + 5 + i * 4, y + 2]], i % 2 ? hex('#6a6678') : hex('#4b4858')) }
    const claw = (x: number, y: number, on = g) => {
      const g = on
      g.spike(x - 2, y - 2, x - 9, y - 7, 5, PITCH, GLEAM); g.spike(x + 1, y - 2, x + 2, y - 11, 4, PITCH, GLEAM); g.plate([[x - 7, y - 2], [x, y - 5], [x + 6, y - 2], [x + 4, y + 5], [x, y + 3], [x - 3, y + 7], [x - 5, y + 3]], BRUISE, hex('#d6a6dc')); g.spike(x - 4, y + 3, x - 8, y + 10, 4, PITCH, GLEAM); g.spike(x, y + 3, x - 1, y + 12, 4, PITCH, GLEAM); g.spike(x + 4, y + 2, x + 6, y + 10, 4, PITCH, GLEAM); g.line(x - 5, y, x + 4, y, PITCH); g.line(x, y - 4, x - 1, y + 3, PITCH) }
    if (view === 'side') {
      claw(44 + s, 37 - s); g.limb([[36, 22 + d, 3], [42 + s, 33, 2.6]], PITCH)
      greave(25, -s * 4 - 2, -s, lit(PITCH, 0.75)); greave(29, s * 4 + 2, s, PITCH); hoses(20, 29 + d)
      g.limb([[24, 34 + d, 5.5], [24, 26 + d, 7], [31, 20 + d, 8.5]], PITCH, GLEAM); g.plate([[21, 26 + d], [32, 27 + d], [31, 32 + d], [25, 36 + d], [20, 32 + d]], PITCH, GLEAM); g.line(23, 30 + d, 31, 30 + d, hex('#8d90a2'))
      for (const [x, y, tx, ty] of [[20, 27, 10, 27], [21, 21, 9, 17], [24, 16, 14, 7]]) g.spike(x, y + d, tx, ty + d, 6, PITCH, GLEAM)
      // The face, thrust out ahead of it.
      g.layer(g => { g.orb(39, 18 + d, 6, 6, PITCH, GLEAM); g.limb([[42, 18 + d, 4], [43, 22 + d, 3]], BONE); g.box(43, 17 + d, 3, 2, INK); g.box(45, 18 + d, 1, 1, hex('#d78bff')); g.box(42, 22 + d, 5, 1, INK); g.box(43, 24 + d, 1, 1, INK); g.box(45, 24 + d, 1, 1, INK); g.path([[35, 14 + d], [40, 13 + d], [45, 15 + d]], hex('#9ca0b2')); g.path([[35, 17 + d], [40, 16 + d]], hex('#9ca0b2')) })
      g.layer(g => { forkBlade(g, 56, 30 + s); g.limb([[29, 20 + d, 4], [36, 31 + d, 3.2], [54, 32 + s, 2.8]], PITCH, GLEAM); g.spike(36, 32 + d, 32, 39 + d, 4, PITCH, GLEAM); g.spike(46, 32, 48, 38, 3, PITCH, GLEAM); g.orb(56, 32 + s, 2.6, 2.6, hex('#55506a')) })
      g.layer(g => { g.orb(28, 17 + d, 7.5, 7, PITCH, GLEAM); g.spike(25, 13 + d, 21, 2 + d, 6, hex('#5a5868'), GLEAM); g.spike(30, 12 + d, 31, 3 + d, 5, hex('#5a5868'), GLEAM); g.line(23, 20 + d, 33, 20 + d, hex('#8d90a2')) })
      return
    }
    greave(25, -6, s, PITCH); greave(37, 7, -s, PITCH); hoses(22, 30 + d)
    g.layer(g => { forkBlade(g, 53, 25 + s); g.limb([[42, 20 + d, 4.5], [47, 29 + d, 3.3], [53, 27 + s, 2.8]], PITCH, GLEAM); g.spike(47, 30 + d, 49, 38 + d, 4, PITCH, GLEAM); g.orb(53, 27 + s, 2.6, 2.6, hex('#55506a')) })
    g.layer(g => { g.limb([[21, 22 + d, 3.5], [14, 28, 3], [12, 33 - s, 3]], PITCH, GLEAM); claw(11, 35 - s, g) })
    g.limb([[31, 22 + d, 10.5], [31, 32 + d, 6]], PITCH, GLEAM)
    g.plate([[24, 26 + d], [38, 26 + d], [37, 32 + d], [31, 39 + d], [26, 33 + d]], PITCH, GLEAM); for (const y of [28, 31, 34]) g.line(27 + (y - 28) / 3, y + d, 36 - (y - 28) / 2, y + d, hex('#8d90a2'))
    g.layer(g => { g.orb(20, 20 + d, 5.5, 5.5, PITCH, GLEAM); g.spike(17, 20 + d, 4, 17 + d, 5, PITCH, GLEAM); g.spike(17, 23 + d, 8, 25 + d, 4, PITCH, GLEAM); g.spike(19, 16 + d, 14, 9 + d, 5, PITCH, GLEAM) })
    if (back) { for (let i = 0; i < 4; i++) { const y = 15 + i * 6 + d; g.plate([[26 + i * 0.6, y], [31, y - 2], [36 - i * 0.6, y], [31, y + 4]], hex('#5a5868'), GLEAM); g.spike(31, y + 1, 31, y - 4, 3, PITCH, GLEAM) } g.orb(27, 13 + d, 6, 6, PITCH, GLEAM); g.path([[22, 12 + d], [27, 9 + d], [32, 12 + d]], hex('#9ca0b2')); g.path([[22, 15 + d], [27, 12 + d], [32, 15 + d]], hex('#9ca0b2')) }
    else {
      // A ribbed hood, and the bone in it.
      g.layer(g => { g.orb(27, 16 + d, 7, 7.5, PITCH, GLEAM); g.limb([[27, 17 + d, 5], [27, 22 + d, 3.5]], BONE); g.path([[21, 14 + d], [27, 10 + d], [33, 14 + d]], hex('#9ca0b2')); g.line(27, 9 + d, 27, 13 + d, hex('#9ca0b2')) })
      g.box(23, 16 + d, 3, 3, INK); g.box(28, 16 + d, 3, 3, INK); g.box(24, 17 + d, 1, 1, hex('#d78bff')); g.box(29, 17 + d, 1, 1, hex('#d78bff')); g.box(26, 20 + d, 2, 1, INK); g.box(24, 22 + d, 6, 1, INK); for (const x of [25, 27, 29]) g.box(x, 23 + d, 1, 1, INK)
    }
    g.layer(g => { g.orb(41, 17 + d, 8, 7.5, PITCH, GLEAM); g.spike(36, 14 + d, 34, 2 + d, 6, hex('#5a5868'), GLEAM); g.spike(41, 12 + d, 42, 2 + d, 5, hex('#5a5868'), GLEAM); g.spike(46, 17 + d, 50, 11 + d, 4, hex('#5a5868'), GLEAM); g.line(36, 20 + d, 47, 19 + d, hex('#8d90a2')); g.line(37, 23 + d, 46, 22 + d, hex('#8d90a2')) })
  }, spark(p, view, step) {
    for (let i = 0; i < 7; i++) { const x = 12 + i * 6 + Math.round(Math.sin(i * 2.1 + step * 1.6) * 2) + (view === 'back' ? 1 : 0), y = 49 - (i * 3 + step * 2) % 8; if (!p.solid(x, y)) p.set(x, y, hex('#8fbf6a')); if (!p.solid(x + 1, y + 1)) p.set(x + 1, y + 1, hex('#5f8f4c')) }
  } },

  /** An old troll bent double under a cloak of dark blades: green grin, glowing eyes, a mask of carved gold on the brow, a staff of thorned gold root, and gilded tusks hung from the shoulder. */
  thrun: { w: 66, h: 52, body: 32, paint(p, view, step) {
    const back = view === 'back', g = brush(p, back, 3), s = legs(step), d = sink(step), foot = 49, deep = lit(MOSS, 0.62)
    const shoe = (x: number, k: number, f: RGB, side = false) => { const up = k > 0 ? 2 : 0; g.limb([[x, 36, 5], [x, 45 - up, 4.3]], f); g.orb(x + (side ? 2 : 0), 47 - up, 6, 3, f); for (const i of [-1, 0, 1]) g.box(x + (side ? 5 : 0) + i * 3 - 1, 48 - up, 2, 2, hex('#e9ddb0')) }
    const fist = (x: number, y: number) => g.layer(g => { g.orb(x, y, 3.8, 3.2, MOSS); for (let i = 0; i < 3; i++) g.box(Math.round(x) - 2 + i * 2, Math.round(y), 1, 2, deep) })
    const gauntlet = (x0: number, y0: number, x1: number, y1: number) => g.layer(g => { const at = (t: number): At => [x0 + (x1 - x0) * t, y0 + (y1 - y0) * t], l = Math.hypot(x1 - x0, y1 - y0), nx = (y1 - y0) / l, ny = -(x1 - x0) / l; g.limb([[x0, y0, 4.6], [...at(0.25), 3.4], [...at(0.8), 2.8], [x1, y1, 3.4]], CARVED, hex('#ffe08a')); for (const t of [0.2, 0.42, 0.64, 0.84]) { const [u, v] = at(t); g.line(u + nx * 3, v + ny * 3, u - nx * 2 + (x1 - x0) / l * 2, v - ny * 2, hex('#7a5320')) } })
    if (view === 'side') {
      shoe(21, -s, deep, true); shoe(29, s, MOSS, true)
      g.limb([[24, 32 + d, 11], [32, 26 + d, 10]], deep)
      // The head hangs low, out ahead of the hump.
      g.limb([[38, 23 + d, 7.5], [42, 27 + d, 6.5]], MOSS); g.box(38, 29 + d, 9, 1, hex('#1d2a18')); g.box(37, 28 + d, 1, 1, hex('#1d2a18')); g.spike(45, 30 + d, 46, 25 + d, 2.6, hex('#f2e6b8')); g.spike(41, 30 + d, 41, 27 + d, 2, hex('#f2e6b8')); g.orb(47, 25 + d, 2.2, 2, MOSS); g.box(41, 21 + d, 5, 3, hex('#1d2a18')); g.box(43, 22 + d, 3, 2, hex('#b6ff4a'))
      g.plate([[36, 21 + d], [35, 13 + d], [32, 9 + d], [40, 12 + d], [45, 17 + d], [47, 22 + d], [41, 20 + d]], CARVED, hex('#ffe08a')); g.path([[36, 13 + d], [40, 16 + d], [44, 20 + d]], hex('#7a5320')); g.spike(39, 13 + d, 40, 7 + d, 4, CARVED)
      g.limb([[14, 30 + d, 9], [22, 19 + d, 10.5], [31, 17 + d, 7.5]], BARK, hex('#8a7a62'))
      g.spike(20, 11 + d, 12, 3 + d, 7, BARK, hex('#8a7a62')); g.spike(27, 9 + d, 24, 1 + d, 7, BARK, hex('#8a7a62')); g.spike(33, 11 + d, 34, 4 + d, 6, BARK, hex('#8a7a62')); g.spike(13, 19 + d, 4, 13 + d, 7, BARK, hex('#8a7a62'))
      mantle(g, [{ from: [9, 31 + d], to: [30, 31 + d], n: 5, long: 14, fan: 8 }, { from: [8, 24 + d], to: [31, 23 + d], n: 6, long: 11, fan: 8 }, { from: [14, 15 + d], to: [32, 15 + d], n: 5, long: 10, fan: 8 }], s)
      g.layer(g => rootStaff(g, 52 - s, 7, foot)); gauntlet(31, 34 + d, 50 - s, 35); fist(53 - s, 35)
      return
    }
    shoe(23, s, MOSS); shoe(37, -s, MOSS)
    g.limb([[30, 24 + d, 15], [30, 33 + d, 12]], deep)
    g.limb([[18, 22 + d, 8], [30, 15 + d, 9], [43, 22 + d, 8]], BARK, hex('#8a7a62'))
    for (const [x, y, tx, ty] of [[15, 19, 7, 11], [21, 13, 17, 3], [28, 9, 28, 1], [36, 10, 40, 2], [43, 15, 50, 7], [47, 20, 56, 16]]) g.spike(x, y + d, tx, ty + d, 7, BARK, hex('#8a7a62'))
    if (back) {
      mantle(g, [{ from: [14, 31 + d], to: [46, 31 + d], n: 7, long: 14, fan: 8 }, { from: [12, 24 + d], to: [48, 24 + d], n: 8, long: 13, fan: 10 }, { from: [16, 17 + d], to: [44, 17 + d], n: 6, long: 12, fan: 10 }, { from: [23, 12 + d], to: [38, 12 + d], n: 3, long: 9, fan: 6 }], s * 0.7)
    } else {
      mantle(g, [{ from: [13, 27 + d], to: [18, 30 + d], n: 3, long: 13, fan: 5 }, { from: [42, 30 + d], to: [50, 26 + d], n: 4, long: 14, fan: 5 }, { from: [10, 21 + d], to: [18, 20 + d], n: 4, long: 11, fan: 6 }, { from: [42, 20 + d], to: [51, 21 + d], n: 4, long: 11, fan: 6 }], s * 0.7)
      // The face, sunk between the shoulders.
      g.orb(30, 23 + d, 10, 8.5, MOSS); g.orb(30, 28 + d, 9, 5.5, MOSS); g.box(22, 19 + d, 16, 3, lit(MOSS, 0.4)); for (const k of [-1, 1]) { const e = (n: number) => 30 + k * n - 0.5; for (const [n, v, h] of [[3, 22, 1], [4, 21, 2], [5, 21, 2], [6, 20, 2]]) g.box(e(n) - 0.5, v + d, 1, h, hex('#b6ff4a')); g.box(e(4) - 0.5, 21 + d, 1, 1, hex('#f4ffd0')); g.box(k < 0 ? 23 : 33, 23 + d, 4, 1, lit(MOSS, 0.55)) }
      g.orb(30, 25 + d, 2.8, 2.2, lit(MOSS, 1.1)); g.path([[22, 27 + d], [25, 29 + d], [34, 29 + d], [37, 27 + d]], hex('#1d2a18')); for (const [x, t] of [[24, 4], [28, 2.5], [32, 2.5], [35, 4.5]]) g.spike(x + 0.5, 30 + d, x + 0.5, 30 + d - t, 2.4, hex('#f2e6b8'))
      g.plate([[22, 19 + d], [24, 13 + d], [28, 11 + d], [30, 5 + d], [33, 11 + d], [36, 13 + d], [38, 19 + d], [33, 20 + d], [30, 24 + d], [27, 20 + d]], CARVED, hex('#ffe08a')); g.path([[25, 15 + d], [30, 18 + d], [35, 15 + d]], hex('#7a5320')); g.line(30, 9 + d, 30, 21 + d, hex('#7a5320')); g.box(26, 18 + d, 1, 1, hex('#7a5320')); g.box(34, 18 + d, 1, 1, hex('#7a5320'))
    }
    // The gilded shoulder and the tusks that hang from it.
    g.layer(g => { g.orb(45, 25 + d, 5.5, 4.5, CARVED, hex('#ffe08a')); carve(g, 42, 24 + d, 3, 3, 0); for (const [i, x] of [41, 45, 49].entries()) g.spike(x, 28 + d, x + s * (i % 2 ? 1 : 0.5), 38 + d, 4, CARVED, hex('#ffe08a')) })
    if (back) { g.layer(g => rootStaff(g, 7, 7 + sink(step), foot)); fist(8, 20 + s * 0.5) }
    else { g.layer(g => rootStaff(g, 7, 7 + sink(step), foot)); g.limb([[18, 22 + d, 4], [13, 20 + d, 3.5]], deep); fist(8, 18 + s * 0.5); gauntlet(25, 36 + d, 13, 32 + s * 0.5); fist(10, 31 + s * 0.5) }
  }, spark(p, view, step) {
    const d = sink(step), n = step % 2
    if (view === 'front') { p.set(47 + n, 23 + d, hex('#fff2b0')); p.set(50 - n, 26 + d, hex('#fff2b0')); p.set(48, 30 + d + n * 2, hex('#fff2b0')) }
  } },
} satisfies Record<string, Beast>
