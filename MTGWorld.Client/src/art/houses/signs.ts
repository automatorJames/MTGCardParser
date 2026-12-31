import type { StoreSign } from '../../world/shops/names.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { EMBLEMS, type Emblem, TINTS } from './emblems.ts'
import type { Builder, V3 } from './kit.ts'
import { HIGH, lineOf } from './lettering.ts'

// The two signs of every card shop. One is its own: a board with its name, painted pixel by pixel as names.ts says. The other is the same all
// over the world, so that one knows a card shop from across any square: a great hand that holds up a fan of cards, their backs to the street.

/** A painted board: a color to each pixel or none, from its top left; and which of them shine by themselves. */
export interface Painted { w: number; h: number; at: (RGB | null)[]; shines: boolean[] }

/** The words on as many lines as make the board neither long nor high. */
function linesOf(name: string, letters: StoreSign['letters'], most: number): string[] {
  const words = name.split(' '), wide = (l: string[]) => Math.max(...l.map(s => lineOf(s, letters).w))
  const all: string[][] = []
  for (let bits = 0; bits < 1 << (words.length - 1); bits++) { const l = [words[0]]; for (let i = 1; i < words.length; i++) if (bits & (1 << (i - 1))) l.push(words[i]); else l[l.length - 1] += ` ${words[i]}`; if (l.length <= 3) all.push(l) }
  // A line more costs as much as so many pixels in width; and none begins or ends on what belongs to its neighbor.
  const poor = (l: string[]) => l.slice(0, -1).filter(s => /(^| )(THE|A|OF|&)$/i.test(s)).length * 14 - (l.length > 1 && /^the$/i.test(l[0]) ? 8 : 0)
  return all.sort((a, b) => wide(a) + a.length * most + poor(a) - wide(b) - b.length * most - poor(b))[0]
}

export function paintSign(sign: StoreSign): Painted {
  const { shape } = sign, board = hex(sign.board), rim = hex(sign.rim), ink = hex(sign.ink), neon = sign.letters === 'neon'
  const tall = shape === 'shield' || shape === 'arch' || shape === 'stone' || shape === 'toadstool', lines = linesOf(sign.name, sign.letters, tall ? 13 : 24).map(l => lineOf(l, sign.letters))
  const art = EMBLEMS[sign.emblem as Emblem].split('/'), aw = Math.max(...art.map(r => r.length)), ah = art.length, step = HIGH + 3
  const tw = Math.max(...lines.map(l => l.w)), th = lines.length * step - 3
  // Room for what the shape takes away: left, right, above, below.
  const [l, r, t, u] = { plank: [4, 4, 4, 4], shield: [9, 9, 4, 9], scroll: [9, 9, 5, 5], stern: [8, 8, 7, 5], oval: [10, 10, 7, 7], arch: [6, 6, 7, 4], coffin: [13, 8, 8, 8], stone: [6, 6, 6, 4], toadstool: [13, 13, 7, 7], leaf: [13, 15, 7, 7], pennant: [5, 14, 4, 4], barrel: [7, 7, 5, 5], cog: [9, 9, 9, 9], neon: [6, 6, 6, 6], ticket: [8, 8, 4, 4], book: [6, 6, 5, 6], fish: [9, 20, 7, 7], bone: [13, 13, 5, 5], saw: [4, 4, 4, 8], cloth: [5, 5, 6, 9], log: [11, 11, 5, 5], arrow: [5, 15, 5, 5], plate: [6, 6, 5, 5], card: [6, 6, 6, 6], wave: [5, 5, 9, 5], anvil: [16, 8, 4, 10] }[shape]
  const inner = tall ? Math.max(aw, tw) : aw + 4 + tw, high = tall ? ah + 3 + th : Math.max(ah, th), w = l + inner + r, h = t + high + u
  const cx = (w - 1) / 2, cy = (h - 1) / 2
  /** Whether the board is at a pixel. */
  const on = (x: number, y: number): boolean => {
    if (x < 0 || y < 0 || x >= w || y >= h) return false
    const dx = Math.min(x, w - 1 - x), dy = Math.min(y, h - 1 - y), a = (x - cx) / (w / 2), b = (y - cy) / (h / 2)
    switch (shape) {
      case 'plank': return dx + dy >= 2
      case 'shield': return y < h * 0.45 ? dx + y >= 2 || y > 1 : Math.abs(a) <= Math.sqrt(1 - ((y - h * 0.45) / (h * 0.56)) ** 2 * 0.86) && y < h - Math.abs(x - cx) * 0.18 * (h / w)
      case 'scroll': return x < 5 || x >= w - 5 ? dx + dy >= 1 : dy >= 2
      case 'stern': return y >= 4 * (1 - Math.cos(a * 2.6)) * 0.9 - 0.5 && dx >= (y / h) * 5
      case 'oval': return Math.abs(a) ** 2.6 + Math.abs(b) ** 2.6 <= 1
      case 'arch': case 'stone': return y > 9 || (a * a + ((9 - y) / 9.5) ** 2 <= 1 + (shape === 'stone' ? 0 : 0.06))
      case 'coffin': return dy >= Math.max(0, x < 11 ? (11 - x) * 0.55 : ((x - 11) / (w - 11)) * 5)
      case 'toadstool': return y > h - 7 ? Math.abs(x - cx) < w / 2 - 9 : a * a + ((h - 7 - y) / (h - 6)) ** 2.2 <= 1
      case 'leaf': return Math.abs(b) <= (1 - Math.abs(a) ** 2.3) ** 0.8 + 0.02 || (dx < 5 && Math.abs(y - cy) < 1)
      case 'pennant': return x < w - 11 || Math.abs(y - cy) >= (x - (w - 11)) * 0.7
      case 'barrel': return dy >= 3 * a * a
      case 'cog': return (dx >= 3 && dy >= 3) || (dx < 3 ? y % 9 > 2 && y % 9 < 8 && dy > 4 : (x + 2) % 9 > 2 && (x + 2) % 9 < 8 && dx > 4)
      case 'neon': return dx + dy >= 4
      case 'ticket': return Math.hypot(dx, y - cy) > 3.4
      case 'book': return y >= 3 - 3 * Math.abs(Math.sin(a * Math.PI)) && y < h - 3 * (1 - Math.abs(Math.sin(a * Math.PI))) - 0.5
      case 'fish': return x < w - 14 ? Math.abs(b) <= Math.sqrt(Math.max(0, 1 - ((x - (w - 14) / 2) / ((w - 14) / 2 + 1.5)) ** 4)) * 1.02 || x > w - 20 && Math.abs(y - cy) < 4 : Math.abs(y - cy) >= (x - w + 6) * 0.9 && Math.abs(y - cy) <= 3 + (x - (w - 14)) * 0.75
      case 'bone': return dx >= 7 ? dy >= 1 : Math.hypot(dx - 6, Math.abs(y - cy) - h * 0.27) <= h * 0.27 + 0.4
      case 'saw': return y < h - 5 || y < h - 5 + (x % 6 < 3 ? (x % 6) * 1.8 : (6 - (x % 6)) * 1.8)
      case 'cloth': return y < h - 6 ? y > 1 || x % 8 < 5 : Math.hypot((x % 9) - 4, y - (h - 6)) <= 4.7
      case 'log': return dx >= 5 ? dy >= 1 : (x < cx ? Math.hypot((x - 5) * 1.5, y - cy) : Math.hypot((x - (w - 6)) * 1.5, y - cy)) <= h / 2
      case 'arrow': return x < w - 12 ? dy >= 2 : Math.abs(y - cy) <= (w - 1 - x) * (h / 2 / 11)
      case 'plate': return dx + dy >= 1
      case 'card': return dx + dy >= 3
      case 'wave': return y >= 3.5 + Math.sin(x * 0.42) * 2.4 + (x % 15 < 2 ? 1 : 0)
      case 'anvil': return y < h - 8 ? (x > 13 ? true : y < h * 0.12 + x * (h * 0.034) + 1 && y >= 1) : y > h - 4 ? dx > 11 || x > 14 && x < w - 5 : x > w * 0.2 && x < w * 0.86
    }
  }
  const at: (RGB | null)[] = Array(w * h).fill(null), shines: boolean[] = Array(w * h).fill(false), set = (x: number, y: number, c: RGB, shine = false) => { x = Math.round(x); y = Math.round(y); if (x >= 0 && y >= 0 && x < w && y < h && at[y * w + x]) { at[y * w + x] = c; shines[y * w + x] = shine } }
  const deep = (x: number, y: number) => { for (let d = 0; d < 3; d++) for (const [i, j] of [[d + 1, 0], [-d - 1, 0], [0, d + 1], [0, -d - 1]]) if (!on(x + i, y + j)) return d; return 3 }
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (!on(x, y)) continue
    const d = deep(x, y), grain = (x * 7 + y * 13 + ((x * y) % 5)) % 11
    let c = board
    if (shape === 'plank' || shape === 'saw' || shape === 'stern' || shape === 'barrel') c = lit(board, y % 7 === 6 ? 0.82 : grain === 3 ? 0.92 : grain === 7 ? 1.07 : 1)
    if (shape === 'stone' || shape === 'anvil' || shape === 'bone') c = lit(board, grain === 2 ? 0.86 : grain === 6 ? 1.08 : 1)
    if (shape === 'log' && x > 9 && x < w - 10) c = lit(board, y < 3 ? 1.12 : y > h - 4 ? 0.78 : grain === 4 ? 0.86 : 1)
    if (shape === 'log' && (x <= 9 || x >= w - 10)) c = Math.floor(Math.hypot((x < cx ? x - 5 : x - w + 6) * 1.5, y - cy)) % 3 ? lit(board, 1.25) : lit(board, 0.8)
    if (shape === 'cloth') c = lit(board, x % 9 < 4 ? 1 : 0.93)
    if (shape === 'scroll' && (x < 5 || x >= w - 5)) c = lit(board, [0.72, 0.92, 1.08, 0.92, 0.72][x < 5 ? x : w - 1 - x])
    if (shape === 'book' && Math.abs(x - cx) < 0.6) c = lit(board, 0.7)
    if (shape === 'leaf' && Math.abs(y - cy) < 0.6 && (x < l - 2 || x > w - r + 1)) c = rim
    if (shape === 'fish' && x > w - 14) c = lit(board, x % 3 ? 1 : 0.8)
    if (shape === 'toadstool' && y > h - 7) c = lit(hex('#efe4cb'), x % 5 ? 1 : 0.9)
    if (shape === 'barrel' && ((x > 2 && x < 5) || (x < w - 3 && x > w - 6))) c = rim
    const edge = shape === 'log' || shape === 'bone' ? null : shape === 'toadstool' && y > h - 7 ? null : d === 0 ? lit(rim, 0.72) : d === 1 ? rim : null
    at[y * w + x] = edge ?? (d === 0 ? lit(board, 0.6) : c)
    if (neon && d === 1) { at[y * w + x] = rim; shines[y * w + x] = true }
  }
  // What only one shape has: nails, spots, an eye.
  const dot = (x: number, y: number, c: RGB) => { if (at[Math.round(y) * w + Math.round(x)]) set(x, y, c) }
  if (shape === 'plate' || shape === 'cog') for (const x of [3, w - 4]) for (const y of [3, h - 4]) dot(shape === 'cog' ? (x < cx ? 6 : w - 7) : x, shape === 'cog' ? (y < cy ? 6 : h - 7) : y, lit(rim, 1.3))
  if (shape === 'plank') for (const x of [3, w - 4]) dot(x, 3, lit(board, 0.5))
  if (shape === 'toadstool') for (const [u, v, s] of [[0.2, 0.32, 2], [0.8, 0.32, 2], [0.07, 0.68, 1.6], [0.93, 0.68, 1.6], [0.32, 0.13, 1.5], [0.68, 0.13, 1.5]]) for (let j = -2; j <= 2; j++) for (let i = -2; i <= 2; i++) if (Math.hypot(i, j) <= s) dot(u * w + i, v * h + j, rim)
  if (shape === 'fish') { for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) dot(4 + i, cy - 3 + j, hex('#ffffff')); dot(4, cy - 3, TINTS.k) }
  // The picture, and beside or beneath it the words.
  const ex = tall ? Math.round(cx - (aw - 1) / 2) : l, ey = Math.round(tall ? t : t + (high - ah) / 2), halo = mix(board, hex('#000000'), 0.32)
  const inked = (x: number, y: number) => (art[y]?.[x] ?? '.') !== '.'
  for (let y = -1; y <= ah; y++) for (let x = -1; x <= aw; x++) if (inked(x, y)) set(ex + x, ey + y, TINTS[art[y][x]], neon); else if (inked(x - 1, y) || inked(x + 1, y) || inked(x, y - 1) || inked(x, y + 1)) set(ex + x, ey + y, halo)
  const x0 = tall ? l : l + aw + 4, wide = inner - (tall ? 0 : aw + 4), y0 = Math.round(tall ? t + ah + 3 : t + (high - th) / 2)
  lines.forEach((line, n) => {
    const x = Math.round(x0 + (wide - line.w) / 2), y = y0 + n * step
    if (sign.letters === 'shadow') for (const [i, j] of line.ink) set(x + i + 1, y + j + 1, mix(board, hex('#000000'), 0.5))
    if (neon) for (const [i, j] of line.ink) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) set(x + i + u, y + j + v, mix(board, ink, 0.28))
    for (const [i, j] of line.ink) set(x + i, y + j, ink, neon)
  })
  return { w, h, at, shines }
}

/** Hangs a painted board up by the middle of its foot, facing south, no wider and no higher than that. Pixels of one color side by side are one face. Says how large it came out. */
export function hangSign(b: Builder, p: Painted, x: number, y: number, z: number, wide: number, high: number): { k: number; w: number; h: number } {
  const k = Math.min(0.064, wide / p.w, high / p.h), X = x - (p.w * k) / 2, back = lit(hex('#6a4a34'), 0.8), done = new Uint8Array(p.w * p.h), same = (a: RGB, c: RGB) => a[0] === c[0] && a[1] === c[1] && a[2] === c[2]
  // As thick as a plank: its edge is what shows of a darker one behind it, a row at a time.
  for (let v = 0; v < p.h; v += 2) { let from = -1; for (let u = 0; u <= p.w; u++) { const on = u < p.w && !!p.at[v * p.w + u]; if (on && from < 0) from = u; if (!on && from >= 0) { const Y = y + (p.h - Math.min(p.h, v + 2)) * k, h = Math.min(2, p.h - v) * k; b.quad([X + u * k, Y, z - 0.07], [X + from * k, Y, z - 0.07], [X + from * k, Y + h, z - 0.07], [X + u * k, Y + h, z - 0.07], back); if (v === 0) b.quad([X + from * k, Y + h, z], [X + u * k, Y + h, z], [X + u * k, Y + h, z - 0.07], [X + from * k, Y + h, z - 0.07], back); for (const [s, a, e] of [[from, z - 0.07, z], [u, z, z - 0.07]]) b.quad([X + s * k, Y, a], [X + s * k, Y, e], [X + s * k, Y + h, e], [X + s * k, Y + h, a], back); from = -1 } } }
  for (let v = 0; v < p.h; v++) for (let u = 0; u < p.w; u++) {
    const c = p.at[v * p.w + u], shine = p.shines[v * p.w + u]
    if (!c || done[v * p.w + u]) continue
    const ok = (i: number, j: number) => { const q = j * p.w + i, d = p.at[q]; return !!d && !done[q] && p.shines[q] === shine && same(d, c) }
    let n = 1, m = 1
    while (u + n < p.w && ok(u + n, v)) n++
    grow: while (v + m < p.h) { for (let i = 0; i < n; i++) if (!ok(u + i, v + m)) break grow; m++ }
    for (let j = 0; j < m; j++) for (let i = 0; i < n; i++) done[(v + j) * p.w + u + i] = 1
    const x0 = X + u * k, x1 = x0 + n * k, y1 = y + (p.h - v) * k, y0 = y1 - m * k
    b.quad([x0, y0, z], [x1, y0, z], [x1, y1, z], [x0, y1, z], c, shine ? 'glow' : 'plain')
  }
  return { k, w: p.w * k, h: p.h * k }
}

const DARK = hex('#2a1c18'), BACK = hex('#8f5a34'), OVAL = hex('#e8c078'), HEART = hex('#5e3322'), PIPS = ['#fff6c8', '#5ab0ff', '#7a6a8a', '#ff6a4a', '#6fd06a'].map(hex)
/** The back of a card, both ways about, standing on its foot with its middle at the origin: dark edge, brown field, a pale oval, and five colors in a ring, which shine. */
function back(b: Builder, w: number, h: number) {
  b.box(-w / 2, 0, -0.025, w, h, 0.05, DARK)
  for (const s of [1, -1]) {
    const flat = (r: number, up: number, z: number, c: RGB, n: number, skin: 'plain' | 'glow' = 'plain') => { for (let i = 0; i < n; i++) { const p = (k: number): V3 => { const a = (k / n) * Math.PI * 2; return [Math.cos(a) * r * s, h / 2 + Math.sin(a) * r * up, z * s] }; b.tri([0, h / 2, z * s], p(i), p(i + 1), c, skin) } }
    const q = (m: number, z: number, c: RGB) => b.quad([(-w / 2 + m) * s, m, z * s], [(w / 2 - m) * s, m, z * s], [(w / 2 - m) * s, h - m, z * s], [(-w / 2 + m) * s, h - m, z * s], c)
    q(w * 0.03, 0.027, OVAL); q(w * 0.07, 0.029, BACK); flat(w * 0.4, 1.36, 0.034, OVAL, 12); flat(w * 0.33, 1.36, 0.037, HEART, 12)
    for (let i = 0; i < 5; i++) { const a = Math.PI / 2 - (i * Math.PI * 2) / 5, x = Math.cos(a) * w * 0.19 * s, y = h / 2 + Math.sin(a) * w * 0.27, r = w * 0.095, z = 0.041 * s; for (let k = 0; k < 6; k++) { const c = (n: number): V3 => [x + Math.cos((n * Math.PI) / 3) * r * s, y + Math.sin((n * Math.PI) / 3) * r, z]; b.tri([x, y, z], c(k), c(k + 1), PIPS[i], 'glow') } }
  }
}

/** Whose hand it is that holds them, in the order of the lands: a gauntlet, an octopus's arm, bones, a claw, a paw, a mitten, a frog's, brass, and a white glove. */
const HANDS = [['#c4ccd6', '#8f9aa8'], ['#9462cc', '#f0b8d8'], ['#f3ead4', '#cfc2a0'], ['#c8402f', '#f4e0b0'], ['#7a5232', '#3a2618'], ['#b05a7a', '#f0dce8'], ['#6fae5a', '#d8e8a0'], ['#c9954a', '#6a4a24'], ['#f6f2ea', '#c8c2d8']]

/** The sign of every card shop: a fan of so many cards in a hand, by where the wrist comes out, leaning back a little so that it is seen from above. k is how large. */
export function cardFan(b: Builder, region: number, x: number, y: number, z: number, k: number, many: number, turn = 0) {
  const [skin, other] = HANDS[region].map(c => hex(c)), w = 0.82, h = 1.16, spread = many > 5 ? 0.31 : many > 3 ? 0.36 : 0.42, lean = -0.09
  b.moved(() => {
    for (let i = 0; i < many; i++) {
      const a = (i - (many - 1) / 2) * spread, s = Math.sin(a), c = Math.cos(a)
      b.moved(() => back(b, w, h), ([u, v, o]) => { const V = v + 0.36; return [u * c + V * s, 0.42 + V * c - u * s, o - i * 0.06 + many * 0.03] })
    }
    // The hand: a wrist, a palm behind them and fingers before them.
    const front = many * 0.03 + 0.08
    if (region === 1) {
      // An arm with suckers, which goes round.
      const p = (t: number): V3 => [Math.sin(t * 6.6) * (0.36 - t * 0.12), t * 1.25 - 0.35, Math.cos(t * 6.6) * 0.27]
      for (let i = 0; i < 16; i++) { b.tube(p(i / 16), p((i + 1) / 16), 0.2 - i * 0.008, 0.192 - i * 0.008, 7, i % 2 ? skin : lit(skin, 1.08)); const q = p((i + 0.5) / 16); if (q[2] > 0.05 && i % 2) b.ball(q[0], q[1], q[2] + 0.17, 0.055, other, 0.8) }
      return
    }
    b.tube([0, -0.45, 0], [0, 0.3, 0], 0.21, 0.25, 8, region === 5 ? other : skin)
    if (region === 0 || region === 7 || region === 8) { b.tube([0, -0.45, 0], [0, -0.05, 0], 0.27, 0.36, 8, region === 8 ? hex('#3a3a4a') : skin); b.tube([0, -0.08, 0], [0, 0.0, 0], 0.38, 0.38, 8, region === 0 ? hex('#e6b94c') : other) }
    if (region === 5) for (let i = 0; i < 3; i++) b.tube([0, -0.4 + i * 0.16, 0], [0, -0.28 + i * 0.16, 0], 0.28, 0.28, 8, i % 2 ? other : skin)
    b.ball(0, 0.42, -0.1, 0.36, skin, 0.95)
    const web = region === 6 ? 1.75 : 0.92, wide = region === 2 || region === 6 ? 0.07 : region === 5 ? 0.16 : 0.105
    for (let i = 0; i < (region === 5 ? 1 : 4); i++) {
      const u = region === 5 ? 0 : -0.27 + i * 0.18, up = (web > 1 ? 0.8 : 0.7) + (i === 1 || i === 2 ? 0.1 : 0)
      if (region === 5) { b.ball(0, 0.56, front + 0.05, 0.27, skin, 1.2); continue }
      b.tube([u, 0.3, 0.1], [u, 0.42, front + 0.05], wide, wide, 6, lit(skin, 0.94)); b.tube([u, 0.4, front + 0.05], [u * web, up, front + 0.04], wide, wide * 0.8, 6, skin); b.ball(u * web, up, front + 0.04, region === 6 ? 0.14 : region === 2 ? 0.09 : wide * 0.86, region === 6 ? other : skin)
      if (region === 3 || region === 4) b.tube([u * web, up, front + 0.09], [u * web, up + 0.17, front + 0.12], 0.07, 0, 5, other)
      if (region === 0 || region === 7) b.box(u - 0.1, 0.5, front + 0.09, 0.2, 0.05, 0.08, other)
    }
    b.tube([0.3, 0.3, 0.02], [web > 1 ? 0.66 : 0.45, web > 1 ? 0.5 : 0.66, front], wide * 1.1, wide * 0.9, 6, skin); b.ball(web > 1 ? 0.68 : 0.45, web > 1 ? 0.52 : 0.68, front, region === 6 ? 0.14 : wide, region === 6 ? other : skin)
  }, ([u, v, o]) => { const c = Math.cos(lean), s = Math.sin(lean), V = v * c - o * s, O = v * s + o * c, p = Math.cos(turn), q = Math.sin(turn); return [x + (u * p + O * q) * k, y + V * k, z + (O * p - u * q) * k] })
}
