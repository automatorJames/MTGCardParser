import { hex, mix, Pixels, type RGB } from '../../art/pixels.ts'
import { openSleeve, paintSwag, SIZES, SWAG } from '../../art/swag/index.ts'
import { fbm, hash2, rng, type Rng } from '../../world/rng.ts'

// What a card has been through, painted to be laid over it: paper showing at the edges and corners, scratches, grime and
// creases as it wears, the marks of whoever lost badly, and the sleeve it is in. The same copy always has the same marks, and as it
// wears it only gets more of them. A card is 126 by 176 here, with a black border four pixels wide.

export const [W, H] = SIZES.backs
/** A mark somebody left: crease, ring, scorch or bite. */
export type Mark = string

const PAPER = hex('#efe6d2'), FIBER = hex('#cfc0a2'), GRIME = hex('#5a4128'), TEA = hex('#7a4a1e'), SOOT = hex('#1a1012'), EMBER = hex('#8a4a22'), TABLE = hex('#1b1723')
const clamp = (t: number) => Math.min(1, Math.max(0, t))

/** Lays a color over what is there, so much of it from 0 to 1. */
function lay(p: Pixels, x: number, y: number, c: RGB, a: number) {
  x = Math.floor(x); y = Math.floor(y)
  if (x < 0 || y < 0 || x >= p.w || y >= p.h || a <= 0) return
  const k = (y * p.w + x) * 4, was = p.data[k + 3] / 255, all = a + was * (1 - a)
  p.set(x, y, all ? mix([p.data[k], p.data[k + 1], p.data[k + 2]], c, a / all) : c, Math.round(all * 255))
}
/** How far in from the edge a pixel is, and along which: a card's corners are round. */
const deep = (x: number, y: number) => Math.min(x, y, W - 1 - x, H - 1 - y)
const paper = (x: number, y: number, seed: number): RGB => mix(PAPER, FIBER, hash2(x, y, seed) * 0.9)

function edges(p: Pixels, r: Rng, wear: number, seed: number) {
  const round = 2 * (W + H), on = (s: number, d: number): [number, number] => (s < W ? [s, d] : s < W + H ? [W - 1 - d, s - W] : s < 2 * W + H ? [2 * W + H - 1 - s, H - 1 - d] : [d, round - 1 - s])
  // Always as many draws, so that one more point of wear moves nothing that was there.
  for (let i = 0; i < 100; i++) {
    const at = r() * round, long = 2 + r() * (3 + wear * 0.13), far = 1 + (r() < wear / 110 ? 1 : 0) + (r() < (wear - 40) / 90 ? 1 : 0)
    if (i > wear * 1.05 - 4) continue
    for (let s = 0; s < long; s++) { const d = Math.round(far * Math.sin(((s + 0.5) / long) * Math.PI) + (hash2(i, s, seed) - 0.5)); for (let k = 0; k < Math.max(1, d); k++) { const [x, y] = on((at + s) % round, k); lay(p, x, y, paper(x, y, seed), 0.96) } }
  }
}

function corners(p: Pixels, r: Rng, wear: number, seed: number) {
  for (const [cx, cy] of [[0, 0], [W - 1, 0], [0, H - 1], [W - 1, H - 1]]) {
    const soft = 0.55 + r() * 0.75, far = wear < 5 ? 0 : 1.5 + (wear / 100) * 12 * soft
    for (let j = 0; j < 20; j++) for (let i = 0; i < 20; i++) {
      const x = Math.abs(cx - i), y = Math.abs(cy - j), round = 5.5 - Math.hypot(Math.max(0, 5.5 - i), Math.max(0, 5.5 - j)), in_ = Math.min(i + j * 0.35, j + i * 0.35) + Math.max(0, i + j - 14) * 0.4
      const f = far + (hash2(x, y, seed + 3) - 0.5) * 2.4 - in_ - Math.max(0, round) * 0.35
      if (f > 0) lay(p, x, y, f > 2.6 && wear > 45 ? mix(paper(x, y, seed), GRIME, 0.25) : paper(x, y, seed), clamp(0.35 + f * 0.4))
    }
  }
}

function face(p: Pixels, r: Rng, wear: number, seed: number) {
  // Grime gathers where thumbs go: toward the edges, in patches.
  const dirt = clamp((wear - 12) / 88)
  if (dirt > 0) for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const near = 1 - clamp(deep(x, y) / 34), n = fbm(x / 15, y / 15, seed + 9, 3), a = dirt * (0.08 + near * near * 0.42) * clamp((n - 0.3) * 2.6)
    if (a > 0.02) lay(p, x, y, GRIME, Math.round(a * 14) / 14 * 0.85)
  }
  // Scratches: a light one, with a shade under it.
  for (let i = 0; i < 26; i++) {
    let x = r() * W, y = r() * H; const a = r() * 6.28, long = 8 + r() * (10 + wear * 0.5), bend = (r() - 0.5) * 0.05, light = 0.22 + r() * 0.3
    if (i > (wear - 11) / 3.6) continue
    for (let s = 0, w = a; s < long; s++, w += bend) { x += Math.cos(w); y += Math.sin(w); const f = light * Math.sin(((s + 0.5) / long) * Math.PI); lay(p, x, y, [255, 252, 240], f); lay(p, x + 1, y + 1, [20, 12, 20], f * 0.5) }
  }
}

/** A fold: the ink has cracked off along it, one side catches the light, and the other is in shade. */
function crease(p: Pixels, r: Rng, [ax, ay]: number[], [bx, by]: number[], hard: number, seed: number) {
  const n = Math.ceil(Math.hypot(bx - ax, by - ay)), nx = -(by - ay) / n, ny = (bx - ax) / n, lean = (r() - 0.5) * 7, side = ny > 0 ? 1 : -1
  for (let s = 0; s <= n; s++) {
    const t = s / n, off = Math.sin(t * Math.PI) * lean + (fbm(s / 7, seed % 97, seed, 2) - 0.5) * 3.4, x = ax + (bx - ax) * t + nx * off, y = ay + (by - ay) * t + ny * off
    for (let k = 1; k < 7; k++) { lay(p, x + nx * side * k, y + ny * side * k, [18, 10, 22], hard * 0.34 * (1 - k / 7)); lay(p, x - nx * side * k, y - ny * side * k, [255, 250, 232], hard * 0.24 * (1 - k / 7)) }
    const crack = hash2(s, 5, seed)
    if (crack < 0.35 + hard * 0.6) lay(p, x, y, paper(Math.floor(x), Math.floor(y), seed), 0.95)
    if (crack < hard * 0.42) { const w = crack < hard * 0.12 ? 2 : 1, q = crack * 91 % 1 < 0.5 ? 1 : -1; for (let k = 1; k <= w; k++) lay(p, x + nx * k * q, y + ny * k * q, paper(Math.floor(x), Math.floor(y + k), seed), 0.9) }
  }
}

/** A corner folded over, so that one sees the back of it. */
function dogEar(p: Pixels, r: Rng, seed: number) {
  const right = r() < 0.5, size = 19 + Math.floor(r() * 7)
  for (let j = 0; j <= size + 3; j++) for (let i = 0; i <= size + 3 - j; i++) {
    const x = right ? W - 1 - i : i, y = H - 1 - j, d = size - i - j
    if (d > 0) lay(p, x, y, TABLE, 1); else lay(p, x, y, [10, 6, 14], 0.3)
  }
  for (let j = 0; j <= size; j++) for (let i = size - j; i <= size; i++) {
    const x = right ? W - 1 - i : i, y = H - 1 - j; if (i > size || j > size) continue
    lay(p, x, y, i + j === size ? PAPER : i === size || j === size ? hex('#4a3020') : mix(hex('#8a5a34'), hex('#6b4226'), hash2(x, y, seed)), 1)
  }
}

const MARKS: Record<Mark, (p: Pixels, r: Rng, seed: number) => void> = {
  crease: (p, r, seed) => { const up = r() < 0.5, a = 0.25 + r() * 0.3, b = 0.55 + r() * 0.25; crease(p, r, [0, H * (up ? b : a)], [W - 1, H * (up ? a : b)], 1, seed) },
  // Where a cup stood, and who knows of what.
  ring: (p, r, seed) => {
    const cx = W * (0.3 + r() * 0.4), cy = H * (0.35 + r() * 0.35), far = 27 + r() * 7, gap = r() * 6.28
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const d = Math.hypot(x - cx, y - cy) + (fbm(x / 9, y / 9, seed, 2) - 0.5) * 2.4, a = Math.atan2(y - cy, x - cx), thin = 0.45 + 0.55 * Math.abs(Math.sin((a - gap) / 2)), e = Math.abs(d - far)
      if (e < 2.6) lay(p, x, y, TEA, (e < 1.2 ? 0.72 : 0.42) * thin); else if (d < far) lay(p, x, y, TEA, 0.1 * thin); else if (d < far + 6 && fbm(x / 5, y / 5, seed + 4, 2) > 0.62) lay(p, x, y, TEA, 0.3)
    }
    for (let i = 0; i < 4; i++) { const a = r() * 6.28, d = far + 5 + r() * 14, s = 0.8 + r() * 1.8; for (let y = -3; y <= 3; y++) for (let x = -3; x <= 3; x++) if (Math.hypot(x, y) < s) lay(p, cx + Math.cos(a) * d + x, cy + Math.sin(a) * d + y, TEA, 0.55) }
  },
  // Breathed on: a bay burned out of the edge, black, then brown, then only warm.
  scorch: (p, r, seed) => {
    const right = r() < 0.5, cx = right ? W + 3 : -4, cy = H * (0.25 + r() * 0.5), far = 21 + r() * 6
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const d = Math.hypot(x - cx, (y - cy) * 0.8) + (fbm(x / 8, y / 8, seed, 3) - 0.5) * 17 - far
      if (d < 0) lay(p, x, y, TABLE, 1); else if (d < 2.2) lay(p, x, y, hash2(x, y, seed) > 0.75 ? hex('#ff9a4a') : SOOT, 1); else if (d < 7) lay(p, x, y, SOOT, 0.85 - (d - 2.2) * 0.1); else if (d < 22) lay(p, x, y, EMBER, 0.55 * (1 - (d - 7) / 15))
    }
  },
  // Somebody's teeth, along the edge.
  bite: (p, r, seed) => {
    const top = r() < 0.6, along = 0.28 + r() * 0.44, teeth = 5, wide = 8.5
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const s = top ? x - W * along : y - H * along, d = top ? y : W - 1 - x, half = teeth * wide * 0.5; if (Math.abs(s) > half + 5 || d > 34) continue
      const u = clamp((s + half) / (half * 2)), arc = Math.sin(u * Math.PI) * 17 + 3, tooth = Math.abs(Math.sin(((s + half) / wide) * Math.PI)) * 4.5, edge = Math.abs(s) > half ? 0 : arc + tooth
      const e = edge - d + (hash2(x, y, seed) - 0.5) * 0.8
      if (e > 2.4) lay(p, x, y, TABLE, 1); else if (e > -0.6) lay(p, x, y, paper(x, y, seed), 1); else if (e > -3 && edge) lay(p, x, y, [18, 10, 22], 0.3)
    }
    // The other jaw only left dents.
    for (let i = 0; i < teeth; i++) { const u = (i + 0.5) / teeth, s = (u - 0.5) * teeth * wide, d = 28 + Math.sin(u * Math.PI) * 9; for (let y = -2; y <= 2; y++) for (let x = -2; x <= 2; x++) if (Math.hypot(x, y) < 2.3) { const X = top ? W * along + s + x : W - 1 - d - y, Y = top ? d + y : H * along + s + x; lay(p, X, Y, y < 0 ? [18, 10, 22] : PAPER, 0.5) } }
  },
}

/** All that is to be seen of a copy's life, or null if it has led a quiet one. */
export function paintWear(id: number, wear: number, marks: readonly Mark[] = []): Pixels | null {
  if (wear < 3 && !marks.length) return null
  const p = new Pixels(W, H), seed = (id * 7919) % 100003, on = (n: number) => rng(seed + n * 131)
  face(p, on(1), wear, seed)
  for (const [i, m] of marks.entries()) if (m !== 'scorch' && m !== 'bite') MARKS[m]?.(p, on(20 + i), seed + i)
  const r = on(2), a = r(), b = r()
  if (wear >= 50) crease(p, r, a < 0.5 ? [0, 28 + b * 46] : [W - 1, 28 + b * 46], a < 0.5 ? [30 + b * 40, 0] : [W - 31 - b * 40, 0], clamp((wear - 40) / 40), seed)
  if (wear >= 65) crease(p, r, [0, H * (0.62 + a * 0.2)], [W - 1, H * (0.55 + b * 0.25)], clamp((wear - 45) / 50), seed + 7)
  corners(p, on(3), wear, seed); edges(p, on(4), wear, seed)
  if (wear >= 75) dogEar(p, on(5), seed)
  for (const [i, m] of marks.entries()) if (m === 'scorch' || m === 'bite') MARKS[m](p, on(20 + i), seed + i)
  // The card's own corners are round: nothing is laid beyond them.
  for (let j = 0; j < 6; j++) for (let i = 0; i < 6 - j; i++) if (Math.hypot(5.5 - i, 5.5 - j) > 6) for (const [x, y] of [[i, j], [W - 1 - i, j], [i, H - 1 - j], [W - 1 - i, H - 1 - j]]) p.data[(y * W + x) * 4 + 3] = 0
  return p
}

/** The front of a sleeve by its kind, with the card's window clear: penny, good, fine, and then the painted ones in their order. Null for none. */
export function paintSleeve(kind: number): Pixels | null {
  if (kind > 3) { const s = SWAG.sleeves[kind - 4], back = s && paintSwag('sleeves', s.key); return back ? openSleeve(back) : null }
  if (kind < 1) return null
  const [w, h] = SIZES.sleeves, p = new Pixels(w, h), rim = [0, 5, 7, 7][kind], [out, line, in_] = [[], [hex('#e8f2fa'), hex('#ffffff'), hex('#a9bccb')], [hex('#23283a'), hex('#56607c'), hex('#12141f')], [hex('#2a1538'), hex('#e0b048'), hex('#6a4a1c')]][kind]
  p.rect(0, 0, w, h, (x, y) => {
    const d = Math.min(x, y, w - 1 - x, h - 1 - y), g = x + y * 0.62
    if (d < rim) { const a = kind === 1 ? (d === 0 ? 210 : d === rim - 1 ? 120 : 70) : 255; p.set(x, y, d === 0 ? line : d === rim - 1 ? in_ : d === rim - 2 && kind === 3 ? line : kind === 2 && (x + y) % 3 === 0 ? mix(out, line, 0.25) : out, a); return null }
    // A gleam across it; a cheap one is a little cloudy as well, and wrinkled where it is opened.
    const gleam = (g > 60 && g < 74) || (g > 80 && g < 84), dull = kind === 1 ? 16 + (y < 26 && Math.abs((x * 0.4 + y + Math.sin(x / 9) * 4) % 13) < 1.4 ? 60 : 0) : 0
    p.set(x, y, [255, 255, 255], gleam ? [0, 42, 30, 46][kind] + dull : dull); return null
  })
  return p
}
