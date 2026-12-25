import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

type At = [number, number]

/** Something long and round that bends and thins: an arm, a plume, a tail. Gives where its end is. */
function limb(p: Pixels, [a, b, c, d]: [At, At, At, At], r0: number, r1: number, f: RGB, each?: (x: number, y: number, r: number, i: number) => void) {
  const n = Math.ceil((Math.hypot(b[0] - a[0], b[1] - a[1]) + Math.hypot(c[0] - b[0], c[1] - b[1]) + Math.hypot(d[0] - c[0], d[1] - c[1])) * 0.9), lo = lit(f, 0.68), hi = lit(f, 1.2)
  const at = (i: number): [number, number, number] => { const t = i / n, u = 1 - t, k = [u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t]; return [k[0] * a[0] + k[1] * b[0] + k[2] * c[0] + k[3] * d[0], k[0] * a[1] + k[1] * b[1] + k[2] * c[1] + k[3] * d[1], r0 + (r1 - r0) * t] }
  for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); p.ellipse(x, y, r, r, lo) }
  for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); p.ellipse(x - r * 0.18, y - r * 0.22, r * 0.78, r * 0.78, f) }
  if (r0 > 2) for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); if (r > 1.6) p.ellipse(x - r * 0.35, y - r * 0.42, r * 0.36, r * 0.36, hi) }
  if (each) for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); each(x, y, r, i) }
  return d
}

/** A long feather that bends: thin at its root, broad past the middle, and pointed. */
function plume(p: Pixels, a: At, b: At, c: At, r: number, f: RGB) {
  const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) + Math.hypot(c[0] - b[0], c[1] - b[1])), lo = lit(f, 0.66), hi = lit(f, 1.3)
  const at = (i: number): [number, number, number] => { const t = i / n, u = 1 - t; return [u * u * a[0] + 2 * u * t * b[0] + t * t * c[0], u * u * a[1] + 2 * u * t * b[1] + t * t * c[1], Math.max(0.8, r * Math.sin(Math.PI * Math.pow(t, 0.8) * 0.96 + 0.1))] }
  for (let i = 0; i <= n; i++) { const [x, y, k] = at(i); p.ellipse(x, y, k, k, lo) }
  for (let i = 0; i <= n; i++) { const [x, y, k] = at(i); if (k > 1.2) p.ellipse(x - 0.5, y - 0.6, k - 0.9, k - 0.9, f) }
  for (let i = 0; i < n - 3; i++) { const [x, y] = at(i); p.set(x, y, hi) }
}
/** A bugle with its bell up and out one way. */
function bugle(p: Pixels, x: number, y: number, d: number) {
  const g = lit(GOLD, 1.12), lo = lit(GOLD, 0.62)
  p.line(x - d * 5, y + 6, x + d * 4, y - 6, GOLD, 3); p.line(x - d * 5, y + 8, x + d * 4, y - 4, lo, 1); p.ellipse(x - d * 1, y + 1, 5, 4, lo); p.ellipse(x - d * 1, y + 1, 4, 3, g); p.ellipse(x - d * 1, y + 1, 2, 1.4, lo)
  p.poly([[x + d * 2, y - 7], [x + d * 1, y - 14], [x + d * 13, y - 8], [x + d * 6, y - 3]], g); p.ellipse(x + d * 7, y - 11.5, 5.4, 4.2, lit(GOLD, 1.4)); p.ellipse(x + d * 7.4, y - 11.8, 3.6, 2.6, hex('#7a4a1c'))
}

const IVORY = hex('#f6efdc'), CREAM = hex('#ecd08c'), CRIMSON = hex('#c2323a'), COMB = hex('#e23b3b'), BEAK = hex('#f0a52c'), ROYAL = hex('#3a5fae')
const SEA = hex('#5a63c4'), PALE = hex('#c9b8ee'), BONE = hex('#ece4cb'), PLUM = hex('#5c2a56'), ERMINE = hex('#f4f0e6'), SCARF = hex('#5f9a5a')
const BASALT = hex('#4d4759'), LAVA = hex('#ff6a22'), SMOKE = hex('#8d8490')
const NUT = hex('#c98a46'), CAP = hex('#7a5232'), LEAF = hex('#6fb244'), MOSS = hex('#3f7a43')
const BRASS = hex('#c9963c'), COPPER = hex('#b3643a'), VERDIGRIS = hex('#5fa58c'), GLASS = hex('#24343c')

/** A toothed wheel, turned so far. */
function cog(p: Pixels, x: number, y: number, r: number, f: RGB, turn: number) {
  const n = Math.max(6, Math.round(r * 1.7)); for (let i = 0; i < n; i++) { const a = (i + turn) * Math.PI * 2 / n; p.rect(x + Math.cos(a) * r - 1, y + Math.sin(a) * r - 1, 2, 2, lit(f, 0.85)) }
  p.ellipse(x, y, r * 0.9, r * 0.9, ball(f, x, y, r, r)); p.ellipse(x, y, r * 0.35, r * 0.35, INK)
}

export const GUARDIANS_KEEPS = {
  /** A colossal rooster in gilded plate, the sun he raises set up behind his head, with a bugle in case anyone slept through him. */
  reveille: { w: 92, h: 96, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 44 : 46, foot = 93, puff = [0, 1, 2, 1][step], crow = step === 2, tap = step === 3 ? 2 : 0
    const plumes: [RGB, number][] = [[ROYAL, 0], [hex('#2f8a8a'), 1], [GOLD, 2], [hex('#2f8a8a'), 3], [CREAM, 4]]
    const toes = (x: number, up: number, d = 0) => {
      p.rect(x - 2, 76, 5, 14 - up, slab(GOLD, x - 2, 5)); p.rect(x - 3, 80 - up * 0.5, 7, 2, lit(GOLD, 0.7)); orb(p, x + 0.5, 78 - up * 0.5, 4, 3.4, GOLD)
      const y = foot - 3 - up; for (const t of d ? [-4, 3, 8] : [-6, 0, 6]) { p.line(x, y, x + t, y + 2, BEAK, 3); p.rect(x + t + (d ? 2 : t > 0 ? 2 : 0), y + 3, 1, 1, INK) }
    }
    const comb = (x: number, y: number, d: number) => { const n = 5; for (let i = 0; i < n; i++) { const a = (i / (n - 1) - 0.5) * 1.9 + d * 0.12, tall = 9.5 - Math.abs(i - 2) * 1.1 + ((i + step) % 2) * 0.6, u = x + Math.sin(a) * 7.5, v = y + 1; p.line(u, v, x + Math.sin(a) * 11, y - Math.cos(a) * tall + 1, i > 2 ? lit(COMB, 0.78) : COMB, 3); p.ellipse(x + Math.sin(a) * 11 + 1, y - Math.cos(a) * tall + 1, 2, 2.2, i > 2 ? lit(COMB, 0.9) : lit(COMB, 1.18)) } p.rect(x - 7, y + 1, 15, 3, COMB) }
    if (side) {
      plumes.forEach(([f, i]) => plume(p, [cx - 11, 57], [cx - 30 + i * 3, 12 + (4 - i) * 5 - puff], [cx - 41 + i * 2.5, 62 - i * 11 + ((step + i) % 2) * 2], 5.4, f))
      p.poly([[cx - 4, 36], [cx - 12, 46], [cx - 27 - puff, 84], [cx - 12, 87], [cx + 2, 60]], (x, y) => ((x * 2 + y) % 11 < 4 ? lit(CRIMSON, 0.74) : CRIMSON)); p.line(cx - 27 - puff, 84, cx - 12, 87, GOLD, 2)
      toes(cx + 8, tap, 1); toes(cx - 4, 0, 1); orb(p, cx + 7, 70, 7, 8, lit(IVORY, 0.8)); orb(p, cx - 3, 70, 8, 9, IVORY)
      p.poly([[cx - 16, 50], [cx - 6, 40], [cx + 12, 36], [cx + 20 + puff, 48], [cx + 16, 64], [cx, 72], [cx - 12, 66]], ball(IVORY, cx + 2, 54, 18, 18))
      // The breastplate, and the wing over it.
      p.poly([[cx + 6, 44], [cx + 19 + puff, 45], [cx + 21 + puff, 54], [cx + 15, 66], [cx + 4, 71]], ball(GOLD, cx + 13, 56, 11, 14)); p.line(cx + 19 + puff, 45, cx + 6, 44, lit(GOLD, 1.3)); for (const y of [55, 61, 66]) p.line(cx + 5, y, cx + 19 - (y - 55) * 0.4, y - 1, lit(GOLD, 0.7))
      limb(p, [[cx + 3, 46], [cx + 12, 52], [cx + 20, 54], [cx + 25, 50 - (crow ? 5 : 0)]], 4, 2.6, lit(IVORY, 0.93))
      for (let i = 0; i < 6; i++) p.line(cx - 2 - i * 1.6, 48 + i * 2, cx + 7 - i * 4.4, 63 + i * 1.6 + (step % 2), i % 2 ? CREAM : lit(IVORY, 0.86), 4)
      orb(p, cx + 1, 47, 8, 6, GOLD); p.rect(cx - 5, 50, 12, 1, lit(GOLD, 0.65))
      for (let i = 0; i < 9; i++) p.line(cx + 7 + i * 0.9 + puff * 0.4, 22, cx - 3 + i * 2.7, 41 + (i % 2) * 3, i % 2 ? CREAM : i > 6 ? lit(IVORY, 0.85) : IVORY, 3)
      const hx = cx + 12 + puff * 0.5, hy = 22 - (crow ? 1 : 0); orb(p, hx, hy, 9, 8.5, IVORY); comb(hx - 1, hy - 9, -1)
      if (crow) { p.poly([[hx + 6, hy - 3], [hx + 20, hy - 7], [hx + 8, hy + 1]], BEAK); p.poly([[hx + 6, hy + 2], [hx + 17, hy + 6], [hx + 5, hy + 6]], lit(BEAK, 0.8)); p.poly([[hx + 7, hy], [hx + 13, hy + 1], [hx + 7, hy + 3]], hex('#8c1f2e')) }
      else { p.poly([[hx + 6, hy - 3], [hx + 14, hy - 1], [hx + 19, hy + 3], [hx + 7, hy + 4]], BEAK); p.line(hx + 7, hy + 2, hx + 17, hy + 2, lit(BEAK, 0.62)) }
      p.ellipse(hx + 5, hy + 9 + (step % 2), 3, 5, COMB); p.ellipse(hx + 4, hy + 8 + (step % 2), 1, 3, lit(COMB, 1.25))
      p.ellipse(hx + 3, hy - 1, 3, 2.6, WHITE); p.rect(hx + 3, hy - 2, 2, 3, INK); p.line(hx - 1, hy - 5, hx + 6, hy - 3, INK, 1)
      bugle(p, cx + 28, 49 - (crow ? 5 : 0), 1)
      return
    }
    const tail = () => plumes.forEach(([f, i]) => { for (const d of [-1, 1]) plume(p, [cx + d * 5, 62], [cx + d * (31 - i * 3), 8 + (4 - i) * 5 - puff], [cx + d * (42.5 - i * 4), 66 - i * 11 + ((step + i + (d > 0 ? 1 : 0)) % 2) * 2], 5.6, d > 0 ? lit(f, 0.86) : f) })
    const cape = () => { p.poly([[cx - 14, 38], [cx + 14, 38], [cx + 23 + puff, 84], [cx - 23 - puff, 84]], x => ((x - cx + 60) % 9 < 3 ? lit(CRIMSON, 0.74) : CRIMSON)); p.rect(cx - 22 - puff, 83, 44 + puff * 2, 2, GOLD) }
    if (!back) { tail(); cape() }
    toes(cx - 9, tap); toes(cx + 9, 0); orb(p, cx - 9, 70, 8, 8, IVORY); orb(p, cx + 9, 70, 8, 8, lit(IVORY, 0.85))
    orb(p, cx, 55, 18 + puff * 0.6, 19, IVORY)
    if (!back) {
      p.poly([[cx - 14 - puff * 0.5, 46], [cx + 14 + puff * 0.5, 46], [cx + 15 + puff * 0.5, 56], [cx + 9, 68], [cx, 73], [cx - 9, 68], [cx - 15 - puff * 0.5, 56]], ball(GOLD, cx, 57, 15, 14))
      const sun = lit(GOLD, 1.45); for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4; p.line(cx + Math.cos(a) * 4, 57 + Math.sin(a) * 4, cx + Math.cos(a) * 8, 57 + Math.sin(a) * 8, sun, 1) } p.ellipse(cx + 0.5, 57.5, 4, 4, CRIMSON); p.ellipse(cx, 57, 2, 2, lit(CRIMSON, 1.3))
    }
    // Wings for arms: one on the hip, the other with the bugle.
    const wing = (d: number, f: RGB) => { for (let i = 0; i < 6; i++) p.line(cx + d * (17 + i * 1.4), 46 + i * 2.4, cx + d * (25 - i * 2), 62 + i * 2.6 + (step % 2), i % 2 ? lit(f, 0.86) : f, 4) }
    const raised = back ? 1 : -1, by = 48 - (crow ? 5 : 0)
    wing(-raised, IVORY)
    limb(p, [[cx + raised * 15, 47], [cx + raised * 23, 58], [cx + raised * 28, 58], [cx + raised * 31, by]], 4.6, 3, lit(IVORY, 0.94))
    bugle(p, cx + raised * 30, by - 1, raised)
    for (const d of [-1, 1]) { orb(p, cx + d * 16, 45, 6.5, 5.4, d < 0 ? GOLD : lit(GOLD, 0.85)); p.rect(cx + d * 16 - 5, 48, 10, 1, lit(GOLD, 0.6)) }
    if (back) { cape(); tail() }
    for (let i = 0; i < 13; i++) { const u = i - 6; p.line(cx - 1 + u * 1.1, 22, cx - 1 + u * 2.3, 43 + (i % 2) * 3 - Math.abs(u) * 0.6, i % 2 ? CREAM : u > 3 ? lit(IVORY, 0.84) : IVORY, 3) }
    const hy = 22 - (crow ? 1 : 0); if (!back) comb(cx, hy - 9, 0); orb(p, cx, hy, 9.5, 9, IVORY)
    if (back) { comb(cx, hy - 9, 0); for (let i = 0; i < 4; i++) p.line(cx - 5 + i * 3, hy - 2, cx - 6 + i * 4, hy + 8, lit(IVORY, 0.85)); return }
    for (const d of [-1, 1]) { p.ellipse(cx + d * 5.5, hy - 1, 2.8, 2.8, WHITE); p.rect(cx + d * 5 - 1, hy - 2, 2, 3, INK); p.line(cx + d * 2.4, hy - 3, cx + d * 9, hy - 6, INK, 1) }
    p.ellipse(cx - 3, hy + 12 + (step % 2), 2.6, 4.6, COMB); p.ellipse(cx + 3.4, hy + 12 + (step % 2), 2.6, 4.6, lit(COMB, 0.8))
    if (crow) { p.poly([[cx - 5, hy + 1], [cx + 5, hy + 1], [cx, hy - 3]], BEAK); p.poly([[cx - 4, hy + 1], [cx + 5, hy + 1], [cx + 3, hy + 9], [cx - 2, hy + 9]], hex('#8c1f2e')); p.poly([[cx - 4, hy + 7], [cx + 5, hy + 7], [cx + 0.5, hy + 12]], lit(BEAK, 0.85)) }
    else { p.poly([[cx - 5, hy + 1], [cx + 0.5, hy - 3], [cx + 6, hy + 1], [cx + 0.5, hy + 9]], ball(BEAK, cx, hy + 2, 5, 5)); p.line(cx - 3, hy + 3, cx + 3, hy + 3, lit(BEAK, 0.6)) }
  }, spark(p, view, step) {
    // The sun, only where nothing of him is.
    const cx = view === 'side' ? 50 : 46, cy = 23, f = hex('#ffe48a'); const put = (x: number, y: number, c: RGB) => { if (x > 0 && y > 0 && x < p.w - 1 && !p.solid(x, y)) p.set(x, y, c) }
    for (let y = 1; y < 46; y++) for (let x = cx - 23; x <= cx + 23; x++) { const r = Math.hypot(x - cx, y - cy), a = Math.atan2(y - cy, x - cx); if (r > 14.2 && r < 16.4) put(x, y, f); else if (r >= 16.4 && r < 21.5 && Math.cos((a + step * 0.13) * 12) > 0.15 + (r - 16.4) * 0.15) put(x, y, r > 19 ? hex('#ffc94a') : f) }
  } },

  /** An octopus under a judge's wig, with a monocle, a lace collar, and all eight arms busy. */
  quorum: { w: 96, h: 86, body: 33, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 46 : 48, w = (i: number) => Math.round(Math.sin(step * 1.57 + i * 1.3) * 2), bang = step === 1 ? 6 : 0
    const cup = (x: number, y: number, r: number, i: number) => { if (i % 5 === 2 && r > 1.3) p.ellipse(x + 0.5, y + r * 0.55, Math.min(1.6, r * 0.45), Math.min(1.4, r * 0.4), PALE) }
    const arm = (a: At, b: At, c: At, d: At, r = 5.5, dim = 1) => limb(p, [a, b, c, d], r, 1.5, dim === 1 ? SEA : lit(SEA, dim), back ? undefined : cup)
    const m = back ? -1 : 1, X = (x: number) => cx + m * x
    const gavel = ([x, y]: At, d: number) => { p.line(x - d * 2, y + 3, x + d * 6, y - 5, WOOD, 2); p.poly([[x + d * 2, y - 9], [x + d * 7, y - 12], [x + d * 12, y - 4], [x + d * 7, y - 1]], ball(lit(WOOD, 1.1), x + d * 7, y - 6, 6, 6)); p.line(x + d * 3, y - 7, x + d * 7, y - 2, GOLD, 1) }
    const paddle = ([x, y]: At, yes: boolean) => { p.rect(x, y - 6, 2, 9, WOOD); p.ellipse(x + 1, y - 11, 6, 6, yes ? hex('#4fae5a') : COMB); if (back) return; if (yes) { p.line(x - 2, y - 11, x, y - 9, WHITE, 2); p.line(x, y - 9, x + 3, y - 14, WHITE, 2) } else { p.line(x - 2, y - 14, x + 3, y - 9, WHITE, 2); p.line(x + 3, y - 14, x - 2, y - 9, WHITE, 2) } }
    const tea = ([x, y]: At) => { p.rect(x - 3, y - 7, 8, 5, WHITE); p.rect(x - 2, y - 2, 6, 1, lit(WHITE, 0.8)); p.rect(x + 5, y - 6, 2, 3, lit(WHITE, 0.85)); p.rect(x - 3, y - 5, 8, 1, ROYAL); p.rect(x - 5, y - 1, 12, 1, lit(WHITE, 0.92)) }
    const cards = ([x, y]: At) => { for (let i = 0; i < 4; i++) p.poly([[x - 1 + i, y], [x - 8 + i * 5, y - 9 - (i === 1 || i === 2 ? 2 : 0)], [x - 3 + i * 5, y - 11 - (i === 1 || i === 2 ? 2 : 0)], [x + 3 + i, y]], back ? (i % 2 ? hex('#8c5a34') : hex('#a86c3e')) : i % 2 ? IVORY : CREAM) }
    const quill = ([x, y]: At, d: number) => { p.line(x - d * 2, y + 4, x + d * 2, y - 4, INK, 1); p.poly([[x + d, y - 3], [x + d * 2, y - 12], [x + d * 8, y - 19], [x + d * 10, y - 11], [x + d * 6, y - 5]], IVORY); p.line(x + d, y - 3, x + d * 8, y - 18, lit(IVORY, 0.68)); p.line(x + d * 6, y - 8, x + d * 9, y - 9, lit(IVORY, 0.8)) }
    const rolls = (x: number, y: number, n: number, dim = 1) => { for (let i = 0; i < n; i++) { p.ellipse(x, y + i * 5, 4.6, 3, lit(WHITE, 0.78 * dim)); p.ellipse(x - 0.5, y - 0.6 + i * 5, 3.6, 2, lit(WHITE, 0.98 * dim)); p.rect(x - 1, y + i * 5 - 1, 2, 1, lit(WHITE, 0.7 * dim)) } }
    if (side) {
      paddle(arm([cx - 6, 56], [cx - 24, 58], [cx - 34, 46], [cx - 30, 30 + w(1)], 5, 0.75), step !== 3); arm([cx + 2, 60], [cx + 18, 66], [cx + 26, 76], [cx + 36, 81 + Math.min(0, w(2))], 5, 0.72); quill(arm([cx + 6, 56], [cx + 20, 50], [cx + 30, 46], [cx + 32, 36 + w(3)], 4.6, 0.75), 1)
      arm([cx - 4, 62], [cx - 16, 74], [cx - 26, 72], [cx - 40, 81 + Math.min(0, w(4))]); arm([cx + 4, 64], [cx + 12, 78], [cx + 22, 86], [cx + 26, 74 + w(5)]); arm([cx - 2, 64], [cx - 8, 82], [cx - 16, 86], [cx - 20, 76 + w(6)])
      orb(p, cx - 4, 24, 19, 21 + (step % 2) * 0.5, SEA); orb(p, cx + 3, 44, 15, 12, SEA); orb(p, cx, 58, 13, 9, SEA)
      for (const [x, y, r] of [[-15, 22, 2.4], [-19, 30, 1.6], [-10, 32, 1.4]]) p.ellipse(cx + x, y, r, r, lit(SEA, 1.35))
      p.ellipse(cx - 4, 13, 19.5, 11, lit(WHITE, 0.95)); p.poly([[cx - 23, 14], [cx - 24, 40], [cx - 8, 44], [cx, 26], [cx + 13, 14]], lit(WHITE, 0.92)); for (let j = 0; j < 7; j++) p.line(cx - 22, 14 + j * 4, cx - 3 + (j < 3 ? 6 - j * 3 : -j), 13 + j * 4, lit(WHITE, 0.74)); rolls(cx - 6, 32, 4)
      
      p.ellipse(cx + 9, 38, 5, 5, FLAME); p.rect(cx + 8, 37, 5, 2, INK); p.rect(cx + 4, step === 2 ? 34 : 33, 11, step === 2 ? 4 : 2, lit(SEA, 0.72)); p.line(cx + 12, 48, cx + 16, 47, lit(SEA, 0.5), 1)
      gavel(arm([cx + 4, 58], [cx + 16, 66], [cx + 30, 68], [cx + 34, 58 + bang]), 1); p.poly([[cx + 1, 52], [cx + 15, 50], [cx + 17, 54], [cx + 3, 57]], WHITE); p.poly([[cx + 9, 55], [cx + 18, 53], [cx + 20, 61], [cx + 14, 63]], lit(WHITE, 0.93)); for (const x of [5, 9, 13]) p.set(cx + x, 54, lit(WHITE, 0.7)); return
    }
    paddle(arm([X(-8), 54], [X(-26), 52], [X(-38), 44], [X(-36), 28 + w(1)], 5, 0.86), step !== 3); quill(arm([X(9), 54], [X(28), 54], [X(38), 44], [X(35), 32 + w(3)], 5, 0.78), m)
    arm([X(-6), 62], [X(-20), 72], [X(-30), 76], [X(-43), 81 + Math.min(0, w(4))]); arm([X(8), 62], [X(20), 72], [X(30), 76], [X(43), 81 + Math.min(0, w(2))], 5.5, 0.84)
    if (back) { cards(arm([X(11), 58], [X(24), 64], [X(28), 66], [X(27), 58 + w(5)])); gavel(arm([X(-9), 58], [X(-24), 66], [X(-32), 68], [X(-33), 60 + bang]), 1) }
    orb(p, cx, 25, 21, 22 + (step % 2) * 0.5, SEA); orb(p, cx, 44, 17, 12, SEA); orb(p, cx, 58, 15, 9, SEA)
    if (!back) {
      for (const [x, y, r] of [[-5, 11, 2.4], [3, 7, 1.5], [8, 12, 1.8]]) p.ellipse(cx + x, y, r, r, lit(SEA, 1.35))
      p.poly([[cx - 21, 28], [cx - 19, 12], [cx - 9, 4], [cx, 2], [cx + 9, 4], [cx + 19, 12], [cx + 21, 28], [cx + 13, 28], [cx + 11, 17], [cx, 13], [cx - 11, 17], [cx - 13, 28]], (x, y) => ((x + (y % 4 < 2 ? 2 : 0)) % 6 < 2 ? lit(WHITE, 0.76) : lit(WHITE, 0.96))); rolls(cx - 18, 28, 5); rolls(cx + 18, 28, 5, 0.9)
      for (const d of [-1, 1]) { p.ellipse(cx + d * 7.5, 34, 5, 5, FLAME); p.rect(cx + d * 7.5 - 3, 34, 7, 2, INK); p.rect(cx + d * 7.5 - 5, 28, 11, step === 2 && d < 0 ? 6 : 3, lit(SEA, 0.72)) }
      for (let a = 0; a < 24; a++) p.set(cx + 7.5 + Math.cos(a * 0.262) * 6.4, 34.5 + Math.sin(a * 0.262) * 6.4, GOLD); p.line(cx + 14, 37, cx + 16, 50, GOLD)
      p.poly([[cx - 5, 44], [cx + 5, 44], [cx + 3, 47], [cx - 3, 47]], lit(SEA, 0.5)); p.rect(cx - 2, 44, 4, 1, PALE)
      p.poly([[cx - 12, 51], [cx + 12, 51], [cx + 9, 56], [cx - 9, 56]], WHITE); for (let j = 0; j < 3; j++) p.poly([[cx - 6 + j, 55 + j * 4], [cx + 6 - j, 55 + j * 4], [cx + 4 - j, 61 + j * 4], [cx - 4 + j, 61 + j * 4]], lit(WHITE, 1 - j * 0.08)); for (const x of [-8, -4, 0, 4, 8]) p.set(cx + x, 54, lit(WHITE, 0.7))
    } else {
      p.poly([[cx - 23, 30], [cx - 21, 12], [cx - 9, 4], [cx, 2], [cx + 9, 4], [cx + 21, 12], [cx + 23, 30], [cx + 14, 46], [cx - 14, 46]], (x, y) => (y % 5 === 0 ? lit(WHITE, 0.74) : x > cx + 9 ? lit(WHITE, 0.86) : lit(WHITE, 0.96))); for (const x of [-14, -5, 5, 14]) rolls(cx + x, 38, 3, x > 0 ? 0.92 : 1); p.rect(cx - 2, 50, 4, 9, INK); p.poly([[cx - 7, 49], [cx, 52], [cx + 7, 49], [cx + 7, 56], [cx, 53], [cx - 7, 56]], INK)
    }
    arm([X(-3), 62], [X(-6), 78], [X(-18), 87], [X(-22), 75 + w(6)]); tea(arm([X(5), 62], [X(8), 78], [X(20), 86], [X(23), 74 + Math.min(0, w(7))], 5.5, 0.92))
    if (!back) { cards(arm([X(12), 57], [X(26), 64], [X(34), 66], [X(33), 57 + w(5)], 5, 0.95)); gavel(arm([X(-11), 57], [X(-24), 66], [X(-32), 68], [X(-33), 59 + bang]), -1) }
  } },

  /** A skeleton three times a man's height in a robe grown much too large: rouge on the cheekbones, a warm scarf, and a thermometer. */
  ossric: { w: 72, h: 96, body: 31, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 36, foot = 94, d = sink(step), dim = lit(BONE, 0.72), shiver = step === 3 ? 1 : 0, gem = hex('#4fc3d8')
    const spots = (x: number, y: number, w: number, h: number) => { p.rect(x, y, w, h, ERMINE); for (let i = 0; i < w * h / 14; i++) p.rect(x + 1 + (i * 5) % Math.max(1, w - 1), y + 1 + (i * 3) % Math.max(1, h - 2), 1, 2, INK) }
    const velvet = (x: number, y: number): RGB => { const t = (x - cx + 80 + Math.floor(y / 26)) % 8; return t < 2 ? lit(PLUM, 0.66) : t > 6 ? lit(PLUM, 1.25) : PLUM }
    const hand = (x: number, y: number, s: number) => { p.rect(x - 2, y, 5, 4, BONE); for (const u of [-2, 0, 2]) p.rect(x + u, y + 4, 1, 3, BONE); p.rect(x + s * 3, y + 1, 1, 3, dim) }
    const crown = (x: number, y: number, tip: number) => {
      const lift = (u: number) => -Math.round(u * tip); for (let u = -10; u <= 10; u++) { p.rect(x + u, y + lift(u), 1, 6, u < -4 ? lit(GOLD, 1.2) : u > 4 ? lit(GOLD, 0.75) : GOLD); p.set(x + u, y + 5 + lift(u), lit(GOLD, 0.6)) }
      for (const u of [-9, -4.5, 0, 4.5, 9]) { p.poly([[x + u - 2.4, y + 1 + lift(u)], [x + u, y - 6 + lift(u)], [x + u + 2.6, y + 1 + lift(u)]], u > 3 ? lit(GOLD, 0.8) : GOLD); p.rect(x + u - 1, y - 7 + lift(u), 2, 2, u === 0 ? COMB : gem) } p.rect(x - 1, y + 2, 3, 2, COMB); p.rect(x - 7, y + 2 + lift(-7), 2, 2, gem); p.rect(x + 6, y + 2 + lift(6), 2, 2, gem)
    }
    // The robe down to the ground, with its train.
    if (side) {
      p.poly([[cx - 8, 36 + d], [cx + 6, 36 + d], [cx + 10, 60], [cx + 13, foot - 1], [cx - 27, foot - 1], [cx - 18, 72]], velvet); spots(cx - 27, foot - 5, 41, 5); p.poly([[cx + 5, 42 + d], [cx + 9, 42 + d], [cx + 14, foot - 1], [cx + 9, foot - 1]], ERMINE); for (let y = 48; y < foot - 4; y += 8) p.rect(cx + 8 + (y - 48) / 14, y, 1, 3, INK)
      p.rect(cx + 6, foot - 3, 10, 4, lit(CRIMSON, 0.8)); p.ellipse(cx + 15, foot - 3, 2.5, 2.5, CRIMSON)
    } else {
      p.poly([[cx - 13, 38 + d], [cx + 13, 38 + d], [cx + 19, 66], [cx + 27, foot - 1], [cx - 27, foot - 1], [cx - 19, 66]], velvet); spots(cx - 27, foot - 5, 54, 5)
      if (!back) {
        // It hangs open on ribs, and someone small lives there.
        p.poly([[cx - 7, 42], [cx + 7, 42], [cx + 9, foot - 5], [cx - 9, foot - 5]], hex('#241a2c')); p.rect(cx - 1, 42 + d, 3, 28, dim); for (let i = 0; i < 5; i++) { const y = 45 + i * 4 + d, r = 7 - Math.abs(i - 1.5) * 0.7; p.rect(cx - r, y, r * 2 + 1, 2, BONE); p.rect(cx + r - 2, y, 2, 2, dim); p.rect(cx - r, y + 2, 1, 1, dim) }
        p.poly([[cx - 7, 68 + d], [cx + 8, 68 + d], [cx + 5, 74 + d], [cx - 4, 74 + d]], BONE); p.rect(cx - 2, 70 + d, 5, 2, INK); for (const [u, k] of [[-5, 0], [3, 0]]) { p.rect(cx + u, 74 + k, 3, foot - 78, BONE); p.rect(cx + u + 2, 74 + k, 1, foot - 78, dim); p.rect(cx + u - 1, 80, 5, 3, BONE) } p.rect(cx - 8, foot - 4, 7, 4, CRIMSON); p.rect(cx + 2, foot - 4, 7, 4, lit(CRIMSON, 0.85)); p.ellipse(cx - 5, foot - 4, 2, 2, ERMINE); p.ellipse(cx + 6, foot - 4, 2, 2, ERMINE)
        p.ellipse(cx + 1, 57 + d, 3, 3.4, hex('#7a5c8c')); p.rect(cx - 2, 53 + d, 2, 2, hex('#7a5c8c')); p.rect(cx + 2, 53 + d, 2, 2, hex('#7a5c8c')); if (step !== 2) { p.set(cx, 56 + d, FLAME); p.set(cx + 2, 56 + d, FLAME) }
        for (const u of [-1, 1]) p.poly([[cx + u * 7, 40 + d], [cx + u * 12, 40 + d], [cx + u * 14, foot - 2], [cx + u * 9, foot - 2]], ERMINE); for (let y = 48; y < foot - 6; y += 8) for (const u of [-1, 1]) p.rect(cx + u * (9.5 + (y - 48) / 24), y + (u > 0 ? 4 : 0), 1, 3, INK)
      }
    }
    // Sleeves far too wide for what is in them.
    const cuff = (x: number, y: number, dx: number, len: number, f: number) => { p.poly([[x - 4, y], [x + 4, y], [x + dx + 6, y + len], [x + dx - 6, y + len]], (a, b) => lit(velvet(a, b), f)); p.rect(x + dx - 6, y + len - 1, 13, 3, ERMINE); p.set(x + dx - 3, y + len, INK); p.set(x + dx + 3, y + len, INK) }
    const scepter = (x: number, y: number) => { p.rect(x, y - 24, 2, foot - y + 24, slab(GOLD, x, 2)); p.ellipse(x + 1, y - 27, 4.6, 4.6, ball(gem, x + 1, y - 27, 4, 4)); p.rect(x - 3, y - 22, 8, 2, GOLD); for (const u of [-4, 5]) p.line(x + u, y - 30, x + 1 + u * 0.6, y - 22, GOLD) }
    const hanky = (x: number, y: number) => { p.poly([[x - 3, y + 2], [x + 4, y + 2], [x + 6, y + 9 + (step % 2)], [x + 1, y + 7], [x - 4, y + 11 - (step % 2)]], hex('#d8ecf4')); p.rect(x - 2, y + 5, 1, 3, lit(WHITE, 0.75)) }
    if (side) { scepter(cx + 26, 60 + d); cuff(cx + 1, 40 + d, 15, 18, 1); p.line(cx + 18, 57 + d, cx + 25, 57 + d, BONE, 2); hand(cx + 27, 56 + d, 1) }
    else { const g = back ? 1 : -1; scepter(cx + g * 25 - 1, 58 + d); cuff(cx + g * 13, 40 + d, g * 9, 18, g < 0 ? 1.08 : 0.9); hand(cx + g * 24, 58 + d, g); cuff(cx - g * 13, 40 + d, -g * 6, 20, g < 0 ? 0.88 : 1.05); hand(cx - g * 20, 61 + d, -g); if (!back) hanky(cx - g * 20, 66 + d) }
    // Ermine about the shoulders, then the scarf.
    if (side) { p.ellipse(cx - 1, 41 + d, 11, 6, ERMINE); for (const [x, y] of [[-8, 41], [-3, 44], [3, 42], [-4, 39]]) p.rect(cx + x, y + d, 1, 2, INK) }
    else { p.ellipse(cx, 41 + d, 18, 6.5, ERMINE); for (const [x, y] of [[-14, 41], [-9, 44], [-4, 45], [4, 45], [9, 44], [14, 41]]) p.rect(cx + x, y + d, 1, 2, INK) }
    const wool = (x: number, y: number) => ((x + y) % 6 < 2 ? lit(SCARF, 1.3) : y % 3 ? SCARF : lit(SCARF, 0.75)), sw = [0, 1, 2, -1][step]
    p.ellipse(side ? cx + 1 : cx, 36 + d, side ? 8 : 10, 4.6, wool); if (side) p.poly([[cx - 7, 37 + d], [cx - 2, 37 + d], [cx - 13 - sw * 2, 62], [cx - 19 - sw * 2, 60]], wool); else { const x = back ? cx + 5 : cx + 4; p.poly([[x, 37 + d], [x + 6, 37 + d], [x + 8 + sw, 62 + d], [x + 2 + sw, 62 + d]], wool); for (const u of [2, 4, 6]) p.rect(x + u + sw, 62 + d, 1, 3, SCARF) }
    const hx = cx + (side ? 3 : 0) + shiver, hy = 21 + d
    orb(p, hx, hy, side ? 10 : 10.5, 10, BONE)
    if (back) { p.line(hx - 3, hy - 2, hx + 1, hy + 4, dim); p.line(hx + 1, hy + 4, hx - 1, hy + 8, dim); crown(hx, 11 + d - shiver, 0.18); return }
    if (side) {
      p.rect(hx - 1, hy + 6, 10, 6, BONE); p.rect(hx + 1, hy + 8, 8, 1, INK); for (const u of [2, 4, 6, 8]) p.rect(hx + u, hy + 7, 1, 3, INK); p.ellipse(hx + 6, hy + 1, 3.2, 3.6, INK); p.rect(hx + 8, hy + 4, 2, 2, INK); p.set(hx + 7, hy + 1, step === 2 ? INK : gem); p.set(hx + 7, hy + 2, step === 2 ? INK : gem); p.ellipse(hx + 2, hy + 5, 2.4, 1.8, hex('#ee8a94'))
      p.line(hx + 9, hy + 8, hx + 17, hy + 5, hex('#dff4ff'), 2); p.rect(hx + 16, hy + 4, 3, 3, COMB); crown(hx - 1, 11 + d - shiver, -0.16); return
    }
    p.rect(hx - 6, hy + 7, 13, 6, BONE); p.rect(hx + 4, hy + 8, 3, 5, dim); p.rect(hx - 5, hy + 9, 11, 1, INK); for (const u of [-4, -2, 0, 2, 4]) p.rect(hx + u, hy + 8, 1, 3, INK)
    for (const u of [-1, 1]) { p.ellipse(hx + u * 4.6, hy + 1, 3.4, 3.8, INK); p.ellipse(hx + u * 7.4, hy + 6, 2.4, 1.8, hex('#ee8a94')); if (step !== 2) p.rect(hx + u * 4.6 - 0.5, hy + 1, 2, 2, gem) } p.poly([[hx - 1, hy + 6], [hx + 0.5, hy + 3], [hx + 2, hy + 6]], INK)
    p.line(hx + 3, hy + 10, hx + 12, hy + 14, hex('#dff4ff'), 2); p.rect(hx + 11, hy + 13, 3, 3, COMB); crown(hx, 11 + d - shiver, 0.18)
  } },

  /** A mountain in a ball gown, holding a very small teacup very carefully, while the rest of her smokes. */
  simmer: { w: 96, h: 96, body: 29, glow: 0.22, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 46 : 48, foot = 94, up = [0, -1, -2, -1][step], hot = [LAVA, lit(LAVA, 1.2), FLAME, lit(LAVA, 1.2)][step], dark = lit(BASALT, 0.66), rock = (x: number, y: number): RGB => { const t = (Math.floor((x + y * 0.5) / 7) * 5 + Math.floor((y - x * 0.3) / 6) * 3) % 7; return t < 2 ? dark : t > 5 ? lit(BASALT, 1.22) : BASALT }
    const crack = (pts: At[], wide = 1) => { for (let i = 1; i < pts.length; i++) { p.line(...pts[i - 1], ...pts[i], lit(LAVA, 0.62), wide + 1) } for (let i = 1; i < pts.length; i++) p.line(...pts[i - 1], ...pts[i], hot, wide) }
    const l = side ? 0.86 : 1, G = (u: number) => cx + u * l
    // The gown: slopes, with rivers down the pleats and a hem of embers.
    p.poly([[G(-12), 54], [G(12), 54], [G(20), 64], [G(30), 78], [G(43), foot], [G(-43), foot], [G(-31), 77], [G(-20), 63]], rock)
    for (const u of [-34, -22, -10, 3, 15, 27]) p.poly([[G(u), foot], [G(u + 6), foot - 7 - (Math.abs(u) % 3)], [G(u + 12), foot]], dark)
    crack([[G(-9), 57], [G(-13), 66], [G(-20), 74], [G(-23), 84], [G(-31), foot - 2]], 2); crack([[G(9), 57], [G(12), 68], [G(20), 76], [G(23), 86], [G(30), foot - 2]], 2); crack([[G(-1), 60], [G(-4), 70], [G(2), 79], [G(-2), foot - 2]], 2); crack([[G(-20), 74], [G(-29), 80], [G(-35), 88]]); crack([[G(2), 79], [G(9), 85], [G(11), foot - 2]])
    p.poly([[G(-18), 66], [G(-24), 71], [G(-28), 77], [G(-22), 74]], lit(BASALT, 1.35))
    // Shoulders like boulders, a waist, a neck.
    const arms = (d: number, f: number, tea: boolean) => {
      const x = cx + d * (side ? 2 : 20), y = 43 + up; const F = (a: number, b: number) => lit(rock(a, b), f)
      if (tea) { p.poly([[x - d * 4, y], [x + d * 5, y], [x + d * 14, y + 14], [x + d * 8, y + 19]], F); p.poly([[x + d * 6, y + 16], [x + d * 9, y + 20], [x + d * 15, y + 17], [x + d * 21, y + 2], [x + d * 13, y]], F); p.ellipse(x + d * 17, y - 1, 5, 4.6, ball(lit(BASALT, f * 1.15), x + d * 17, y - 1, 5, 5)); crack([[x, y + 6], [x + d * 6, y + 15]]); const tx = x + d * 17 + (step === 2 ? 1 : 0), ty = y - 6 - (step === 2 ? 1 : 0); p.rect(tx - 3, ty - 4, 7, 4, WHITE); p.rect(tx - 2, ty, 5, 1, lit(WHITE, 0.8)); p.rect(tx + (d > 0 ? 4 : -5), ty - 3, 2, 2, WHITE); p.rect(tx - 3, ty - 3, 7, 1, hex('#e58aa0')); p.rect(tx + d * 5, y - 7, 2, 4, lit(BASALT, f * 1.1)) }
      else { const fx = x + d * (side ? -9 : 7); p.poly([[x - 5, y], [x + 5, y], [fx + 5, y + 21], [fx - 4, y + 21]], F); orb(p, fx, y + 24, 6, 5.5 + (step === 2 ? 0.8 : 0), lit(BASALT, f * 1.1)); for (const u of [-3, 0, 3]) p.rect(fx + u, y + 25, 1, 3, step === 2 ? hot : dark); crack([[x + d, y + 8], [fx, y + 18]]) }
    }
    const g = back ? -1 : 1
    if (!side) arms(-g, back ? 0.85 : 1.08, false)
    p.poly(side ? [[cx - 11, 36 + up], [cx + 9, 34 + up], [cx + 14, 44 + up], [cx + 9, 56], [cx - 9, 56]] : [[cx - 20, 37 + up], [cx + 20, 37 + up], [cx + 16, 48 + up], [cx + 11, 57], [cx - 11, 57], [cx - 16, 48 + up]], rock)
    if (!side) for (const d of [-1, 1]) orb(p, cx + d * 20, 41 + up, 7.5, 6.5, d < 0 ? lit(BASALT, 1.08) : lit(BASALT, 0.88)); else orb(p, cx - 1, 42 + up, 8, 7, BASALT)
    p.rect(G(-11), 55, 22 * l, 3, hex('#8c2436')); if (back) { p.poly([[cx - 8, 52], [cx, 56], [cx + 8, 52], [cx + 8, 61], [cx, 57], [cx - 8, 61]], hex('#b03348')); p.rect(cx - 2, 55, 4, 4, hex('#8c2436')) } else p.rect(side ? cx + 6 : cx - 2, 54, 5, 5, GOLD)
    if (!side && !back) { crack([[cx - 9, 45 + up], [cx - 3, 49 + up], [cx - 5, 54]]); crack([[cx + 12, 42 + up], [cx + 7, 48 + up]]) } if (back) crack([[cx - 1, 38 + up], [cx + 3, 45 + up], [cx - 2, 53]], 2)
    if (side) arms(1, 1.1, true); else arms(g, back ? 1.05 : 0.88, true)
    // A string of pearls, a face held very still, and a crater for a hairdo.
    const hx = cx + (side ? 4 : 0), hy = 27 + up; p.rect(side ? hx - 9 : hx - 5, hy + 4, side ? 13 : 10, 10, lit(BASALT, 0.85)); for (let i = -5; i <= 5; i++) { const b = (side ? cx + 3 : cx) + i * (side ? 1.4 : 2), y = 40 + up - Math.abs(i) * 0.5; p.ellipse(b, y, 1.5, 1.5, i % 2 ? hex('#fff0d8') : lit(hex('#fff0d8'), 0.75)) }
    const peak = (x: number, y: number): RGB => ((x - hx + 40 + Math.floor((y - hy + 40) * (x < hx ? -0.45 : 0.45))) % 5 === 0 ? dark : x < hx - 2 ? lit(BASALT, 1.15) : x > hx + 5 ? lit(BASALT, 0.8) : BASALT)
    p.poly([[hx - 14, hy + 5], [hx - 13, hy - 2], [hx - 8, hy - 9], [hx - 5, hy - 19], [hx + 5, hy - 19], [hx + 8, hy - 9], [hx + 13, hy - 2], [hx + 14, hy + 5]], peak); p.ellipse(hx, hy - 18, 6, 2.4, hot); p.ellipse(hx, hy - 18, 3.6, 1.2, FLAME)
    for (const [u, k] of [[-4, 8], [0, 5], [3, 11]]) { p.rect(hx + u, hy - 17, 2, k + (step + u + 6) % 3, LAVA); p.rect(hx + u, hy - 17, 1, k - 2, FLAME) }
    if (back) { crack([[hx + 4, hy - 7], [hx + 8, hy + 1]]); orb(p, hx, hy + 5, 6, 4, lit(BASALT, 0.9)); return }
    // Skin of pale ash, warm underneath.
    const face = hex('#a9a3b4'), wake = step === 2; p.ellipse(hx + (side ? 4 : 0), hy + 3, side ? 8 : 9.5, 9, ball(face, hx, hy + 3, 9, 9))
    if (side) {
      p.poly([[hx + 11, hy], [hx + 15, hy + 5], [hx + 11, hy + 6]], face); p.line(hx + 6, hy - 3, hx + 10, hy - 2, INK); if (wake) { p.rect(hx + 7, hy, 4, 3, FLAME); p.rect(hx + 9, hy, 1, 3, INK) } else p.rect(hx + 6, hy + 2, 5, 1, INK)
      p.rect(hx + 8, hy + 8, 3, 1, INK); p.set(hx + 7, hy + 7, INK); p.ellipse(hx + 5.5, hy + 6, 2, 1.5, LAVA)
    } else {
      for (const d of [-1, 1]) { p.line(hx + d * 3, hy - 2 - (wake && d > 0 ? 2 : 0), hx + d * 7, hy - 4, INK); p.rect(hx + d * 4.5 - 2, hy + 2, 5, 1, INK); p.set(hx + d * 4.5 + (d < 0 ? -3 : 3), hy + 1, INK); p.ellipse(hx + d * 6.5, hy + 6, 2, 1.5, LAVA) }
      if (wake) { p.rect(hx + 2, hy - 1, 6, 5, FLAME); p.rect(hx + 4, hy + 1, 2, 2, INK) } p.rect(hx - 3, hy + 8, 7, 1, INK); p.set(hx - 4, hy + 7, INK); p.set(hx + 4, hy + 7, INK); p.rect(hx, hy + 4, 1, 2, lit(face, 0.7)); p.line(hx - 3, hy - 5, hx - 1, hy - 3, hot)
    }
    p.rect(side ? hx : hx - 11, hy + 6, 2, 3, FLAME); if (!side) p.rect(hx + 10, hy + 6, 2, 3, FLAME)
  }, spark(p, view, step) {
    const cx = view === 'side' ? 50 : 48, soft = (x: number, y: number, r: number, f: RGB) => { for (let j = -r; j <= r; j++) for (let i = -r; i <= r; i++) if (i * i + j * j <= r * r + 0.5 && x + i > 0 && y + j > 0 && !p.solid(x + i, y + j)) p.set(x + i, y + j, i + j < 0 ? lit(f, 1.2) : f, 230) }
    if (step === 2) for (const [u, v] of [[-7, 4], [0, 2], [8, 5], [-12, 9], [13, 10], [3, 6]]) p.rect(cx + u, v, 2, 2, v % 2 ? FLAME : EMBER)
    for (const [i, u] of [[0, -3], [1, 5], [2, -8]]) { const t = (step + i * 1.4) % 4; soft(Math.round(cx + u * 0.7 - t * 3), Math.round(8 - t * 1.3 + i), 2 + Math.floor(t / 2), SMOKE) }
  } },

  /** An acorn. He has a crown, a cape cut for later, and a scepter that is a twig. */
  quercus: { w: 38, h: 42, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 19, foot = 40, s = legs(step), d = sink(step), y = 26 + d
    const cape = () => { p.poly(side ? [[cx - 3, 20 + d], [cx + 1, 20 + d], [cx - 1, foot], [cx - 15, foot]] : [[cx - 6, 20 + d], [cx + 6, 20 + d], [cx + 13, foot], [cx - 13, foot]], x => ((x + 40) % 5 < 1 ? lit(CRIMSON, 0.72) : CRIMSON)); p.rect(side ? cx - 15 : cx - 13, foot - 1, side ? 14 : 26, 2, ERMINE); for (let u = side ? -13 : -11; u < (side ? -2 : 13); u += 4) p.set(cx + u, foot - 1, INK) }
    if (!back) cape()
    for (const u of side ? [-1, 1] : [-3, 3]) { const lift = u * s > 0 ? 2 : 0; p.rect(cx + u - 1, 34, 2, 6 - lift, CAP); p.rect(cx + u - (side ? 1 : 2), 39 - lift, 4, 2, lit(CAP, 0.7)) }
    p.poly([[cx - 8, y - 5], [cx + 8, y - 5], [cx + 7, y + 3], [cx + 3, y + 8], [cx, y + 10], [cx - 3, y + 8], [cx - 7, y + 3]], ball(NUT, cx, y + 1, 8, 8)); p.rect(cx - 6, y - 2, 1, 4, lit(NUT, 1.4))
    if (!back) {
      const e = side ? [4] : [-4, 3]; for (const u of e) { p.rect(cx + u, y - 1, 2, step === 2 ? 1 : 3, INK); if (step !== 2) p.set(cx + u, y - 1, WHITE) }
      if (side) { p.line(cx + 2, y - 3, cx + 6, y - 2, INK); p.rect(cx + 3, y + 4, 3, 1, INK); p.set(cx + 2, y + 5, INK); p.set(cx + 1, y + 2, hex('#e58a6a')) } else { p.line(cx - 6, y - 3, cx - 2, y - 2, INK); p.line(cx + 5, y - 3, cx + 2, y - 2, INK); p.rect(cx - 2, y + 4, 4, 1, INK); p.set(cx - 3, y + 5, INK); p.set(cx + 2, y + 5, INK); p.set(cx - 6, y + 2, hex('#e58a6a')); p.set(cx + 6, y + 2, hex('#e58a6a')) }
    }
    if (back) cape()
    // The cap of scales, and everything he has so far grown.
    p.ellipse(cx, y - 6, 10, 6, (u, v) => (v > y - 4 ? null : (u + (Math.floor(v / 2) % 2) * 2) % 4 === 0 || v % 2 === 0 && (u + v) % 4 === 1 ? lit(CAP, 0.7) : u < cx - 3 ? lit(CAP, 1.25) : CAP)); p.rect(cx - 10, y - 5, 20, 2, lit(CAP, 0.85)); if (!back) p.rect(cx - 7, y - 3, 14, 1, lit(NUT, 0.7))
    const ty = y - 12, perk = step === 2 ? 1 : 0; p.rect(cx - 5, ty - 1, 10, 3, slab(GOLD, cx - 5, 10)); for (const u of [-5, -1, 3]) p.rect(cx + u, ty - 3, 2, 2, u > 0 ? lit(GOLD, 0.8) : lit(GOLD, 1.15)); p.set(cx - 1, ty, COMB); p.set(cx, ty, COMB)
    const sway = [0, 1, 0, -1][step]; p.line(cx - 1, ty - 1, cx - 1 + sway, ty - 7, MOSS, 2); p.poly([[cx + sway, ty - 6], [cx + 4 + sway, ty - 10], [cx + 9 + sway, ty - 9 + (step % 2) - perk], [cx + 5 + sway, ty - 5]], LEAF); p.line(cx + 1 + sway, ty - 7, cx + 7 + sway, ty - 8, lit(LEAF, 0.7)); p.poly([[cx - 1 + sway, ty - 5], [cx - 5 + sway, ty - 8], [cx - 9 + sway, ty - 6 - (step % 2) - perk], [cx - 4 + sway, ty - 3]], lit(LEAF, 1.15))
    const g = back ? 1 : -1, ax = side ? cx + 8 : cx + g * 9, ay = y + 2 - (step === 1 ? 2 : 0); p.line(side ? cx + 1 : cx + g * 7, y + (side ? 7 : 2), ax + (side ? 3 : g * 3), ay + (side ? 3 : 0), CAP, 2); const tx = ax + (side ? 4 : g * 4); p.line(tx, ay + 9, tx, ay - 8, WOOD, 1); p.line(tx, ay - 4, tx + g * 2, ay - 6, WOOD); p.rect(tx - 1, ay - 10, 3, 3, GOLD)
    if (!side && !back) p.line(cx - g * 7, y + 2, cx - g * 10, y + 5 + s, CAP, 2)
  } },

  /** A tyrant lizard of brass, with works behind glass in its belly and a great key in its back, where its arms will never reach. */
  rexTacet: { w: 96, h: 92, body: 33, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 44 : 48, foot = 90, s = legs(step), d = sink(step), dim = lit(BRASS, 0.7), turn = step / 4, plate = (x: number, y: number, r: number, i: number) => { if (i % 6 === 0) p.rect(x - r * 0.2, y - r, 1, r * 2, dim) }
    const rivets = (pts: At[]) => { for (const [x, y] of pts) { p.set(x, y, lit(BRASS, 1.5)); p.set(x + 1, y + 1, lit(BRASS, 0.55)) } }
    const rust = (x: number, y: number, r: number) => p.ellipse(x, y, r, r * 0.6, VERDIGRIS)
    const crown = (x: number, y: number) => { p.rect(x - 5, y, 11, 3, slab(STEEL, x - 5, 11)); for (const u of [-5, -1, 4]) p.rect(x + u, y - 3, 2, 3, STEEL); p.rect(x, y + 1, 2, 1, CRIMSON) }
    if (side) {
      // The key, out behind the shoulders, and turning.
      const kx = cx - 13, ky = 32 + d, wide = [9, 6, 2, 6][step]; p.line(kx + 8, ky + 8, kx - 6, ky - 4, STEEL, 4); p.line(kx + 8, ky + 10, kx - 6, ky - 2, lit(STEEL, 0.65), 2)
      for (const u of [-1, 1]) { const x = kx - 10 + u * wide * 0.65, y = ky - 8 - u * wide * 0.75; p.ellipse(x, y, Math.max(3, wide * 0.75), Math.max(3.4, wide * 0.8), ball(COMB, x, y, 7, 7)); if (wide > 4) p.ellipse(x, y, wide * 0.3, wide * 0.34, hex('#5a1620')) } p.ellipse(kx - 9, ky - 7, 3.4, 3.4, lit(COMB, 0.8))
      limb(p, [[cx - 8, 56 + d], [cx - 22, 60], [cx - 32, 68], [cx - 41, 58 + s * 2]], 9, 2, BRASS, plate)
      const leg = (x: number, k: number, f: number) => { const c = lit(BRASS, f); orb(p, x, 62 + d, 9.5, 11, c); p.line(x - 3, 70, x + 2 + k, 80, lit(COPPER, f), 6); p.line(x + 3 + k, 78, x - 2 + k, foot - 5, c, 6); p.rect(x - 4 + k, foot - 5, 15, 5, slab(c, x - 4 + k, 15)); for (const u of [2, 6, 10]) p.rect(x - 1 + k + u, foot - 2, 2, 3, STEEL); p.ellipse(x + 3 + k, 79, 3.4, 3.4, lit(STEEL, f * 0.8)); p.set(x + 3 + k, 79, INK) }
      leg(cx + 8, s * 2, 0.66)
      limb(p, [[cx - 6, 56 + d], [cx + 2, 46 + d], [cx + 10, 38 + d], [cx + 15, 26 + d]], 15, 9.5, BRASS); for (const t of [0, 1, 2, 3]) p.line(cx - 14 + t * 7, 47 - t * 7 + d, cx - 4 + t * 7, 59 - t * 6 + d, dim)
      p.ellipse(cx + 4, 53 + d, 9, 9, lit(COPPER, 0.9)); p.ellipse(cx + 4, 53 + d, 7.4, 7.4, GLASS); cog(p, cx + 2, 51 + d, 4, GOLD, turn); cog(p, cx + 7, 56 + d, 3, STEEL, -turn); p.line(cx, 47 + d, cx + 3, 46 + d, WHITE)
      leg(cx - 8, -s * 2, 1); rivets([[cx - 14, 58], [cx - 5, 66], [cx - 10, 70]]); rust(cx - 24, 60, 3); rust(cx + 9, 34 + d, 2.6)
      const hx = cx + 24, hy = 19 + d, open = step === 2 ? 3 : 0
      p.poly([[hx - 8, hy + 5], [hx + 20, hy + 8 + open], [hx + 19, hy + 13 + open], [hx - 4, hy + 13]], lit(COPPER, 0.95)); p.poly([[hx - 14, hy - 6], [hx - 6, hy - 12], [hx + 5, hy - 11], [hx + 10, hy - 6], [hx + 22, hy - 3], [hx + 23, hy + 5], [hx - 2, hy + 6], [hx - 13, hy + 9]], ball(BRASS, hx + 3, hy - 2, 18, 9))
      for (let u = 0; u < 7; u++) { p.poly([[hx + 1 + u * 3, hy + 5], [hx + 4 + u * 3, hy + 5], [hx + 2.5 + u * 3, hy + 9]], STEEL); if (u < 6) p.poly([[hx + 3 + u * 3, hy + 10 + open], [hx + 4.5 + u * 3, hy + 7 + open], [hx + 6 + u * 3, hy + 10 + open]], lit(STEEL, 0.8)) }
      p.ellipse(hx, hy - 4, 4, 4, dim); p.ellipse(hx, hy - 4, 2.6, 2.6, INK); p.rect(hx + 19, hy - 1, 2, 1, INK); p.ellipse(hx - 8, hy + 5, 3, 3, STEEL); p.set(hx - 8, hy + 5, INK); rivets([[hx + 8, hy - 2], [hx + 14, hy], [hx - 8, hy - 5]]); crown(hx - 3, hy - 14)
      const ax = cx + 20, ay = 42 + d; p.line(cx + 14, 41 + d, ax, ay + 3, COPPER, 3); p.line(ax, ay + 3, ax + 4 + (step % 2), ay, BRASS, 2); p.rect(ax + 5 + (step % 2), ay - 2, 1, 2, STEEL); p.rect(ax + 6 + (step % 2), ay, 2, 1, STEEL); return
    }
    const key = () => { const a = step * Math.PI / 4 + (back ? 0 : 0.4), kx = cx, ky = back ? 40 + d : 30 + d, r = back ? 9 : 17; for (const u of [-1, 1]) { const x = kx + Math.cos(a) * r * u, y = ky + Math.sin(a) * r * u * (back ? 1 : 0.55); p.ellipse(x, y, 8, 8, ball(COMB, x, y, 8, 8)); p.ellipse(x, y, 3.2, 3.2, hex('#5a1620')) } p.ellipse(kx, ky, 4.4, 4.4, ball(STEEL, kx, ky, 4, 4)); p.ellipse(kx, ky, 1.5, 1.5, INK) }
    const tail = () => limb(p, back ? [[cx, 62], [cx - 2, 72], [cx + 4 + s * 3, 80], [cx + 16 + s * 3, 86]] : [[cx + 6, 64], [cx + 22, 66], [cx + 34, 74], [cx + 40, 62 + s * 2]], back ? 9 : 7, 2, back ? BRASS : dim, plate)
    if (!back) { key(); tail() }
    for (const u of [-1, 1]) { const f = u < 0 ? 1 : 0.8, c = lit(BRASS, f), lift = u === s ? 2 : 0, x = cx + u * 13; p.rect(x - 4, 68, 8, 18 - lift, slab(lit(COPPER, f), x - 4, 8)); orb(p, x, 63 + d, 9, 11, c); p.ellipse(x, 77 - lift, 4, 3.4, lit(STEEL, f * 0.8)); p.rect(x - 7, foot - 5 - lift, 15, 5, slab(c, x - 7, 15)); if (!back) for (const v of [-6, -1, 4]) p.rect(x + v, foot - 2 - lift, 3, 3, STEEL) }
    orb(p, cx, 52 + d, 17, 17, BRASS); orb(p, cx, 36 + d, 12, 12, BRASS)
    if (back) { for (const y of [46, 54, 61]) p.rect(cx - 14, y + d, 28, 1, dim); rust(cx - 9, 57 + d, 3); rivets([[cx - 12, 50], [cx + 10, 50], [cx + 11, 58]]); p.ellipse(cx, 40 + d, 5, 5, lit(COPPER, 0.7)); tail() }
    else {
      p.ellipse(cx, 54 + d, 12, 12, lit(COPPER, 0.95)); p.ellipse(cx, 54 + d, 10, 10, GLASS); cog(p, cx - 3, 51 + d, 5.4, GOLD, turn); cog(p, cx + 5, 58 + d, 4, STEEL, -turn); cog(p, cx - 5, 60 + d, 2.6, COPPER, turn); p.line(cx - 7, 47 + d, cx - 3, 45 + d, WHITE); p.line(cx + 5, 47 + d, cx + 7, 49 + d, lit(GLASS, 1.6)); rivets([[cx - 11, 46 + d], [cx + 10, 46 + d], [cx - 11, 62 + d], [cx + 10, 62 + d]])
      for (const u of [-1, 1]) { const w = step % 2 && u > 0 ? 1 : 0; const x = cx + u * 13; p.line(x, 39 + d, x + u * 6, 43 + d, lit(COPPER, 0.62), 4); p.line(x, 38 + d, x + u * 6, 42 + d, COPPER, 3); p.line(x + u * 6, 43 + d, x + u * 3, 48 + d - w * 2, lit(BRASS, 1.2), 3); for (const v of [0, 2]) p.rect(x + u * 3 + v, 50 + d - w * 2, 1, 3, WHITE) }
    }
    const hy = 20 + d, open = step === 2 ? 3 : 0
    if (back) { orb(p, cx, hy, 11.5, 10, BRASS); p.rect(cx - 1, hy - 8, 2, 16, dim); rivets([[cx - 6, hy - 3], [cx + 5, hy - 3], [cx - 6, hy + 4], [cx + 5, hy + 4]]); key(); crown(cx, hy - 14); return }
    p.poly([[cx - 10, hy + 8], [cx + 10, hy + 8], [cx + 8, hy + 16 + open], [cx - 8, hy + 16 + open]], ball(COPPER, cx, hy + 11, 9, 6)); if (open) p.rect(cx - 8, hy + 10, 16, 4, hex('#4a1a20')); for (let u = -3; u < 3; u++) p.poly([[cx + u * 3 + 0.5, hy + 13 + open], [cx + u * 3 + 2, hy + 10 + open], [cx + u * 3 + 3.5, hy + 13 + open]], lit(STEEL, 0.8))
    orb(p, cx, hy - 2, 13, 9.5, BRASS); p.poly([[cx - 10, hy], [cx + 10, hy], [cx + 11, hy + 9], [cx - 11, hy + 9]], ball(BRASS, cx, hy + 3, 11, 7)); for (let u = -4; u < 4; u++) p.poly([[cx + u * 2.7, hy + 9], [cx + u * 2.7 + 2.8, hy + 9], [cx + u * 2.7 + 1.4, hy + 13]], STEEL)
    for (const u of [-1, 1]) { p.ellipse(cx + u * 9, hy - 3, 4, 4, dim); p.ellipse(cx + u * 9, hy - 3, 2.6, 2.6, INK); p.rect(cx + u * 3 - 1, hy + 4, 2, 2, INK) } rust(cx + 5, hy - 8, 2.4); rivets([[cx - 8, hy + 5], [cx + 7, hy + 5], [cx, hy - 6]]); crown(cx, hy - 14)
  }, spark(p, view, step) {
    if (view === 'back') return
    const eye = hex('#8ff0d8'), y = (view === 'side' ? 15 : 17) + sink(step), dim = step === 3
    for (const x of view === 'side' ? [67] : [38, 56]) p.rect(x, y - 1, 2, dim ? 1 : 2, dim ? lit(eye, 0.6) : eye)
  } },
} satisfies Record<string, Beast>
