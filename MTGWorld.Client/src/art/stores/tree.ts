import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { arch, card, CREAM, disc, FRAMES, game, GOLD, join, lantern, letters, long, some, upright, type V3 } from './kit.ts'

// The store of the green lands: a platform high in a tree, with leaves for walls. Down there somewhere is the ground.

const BARK = hex('#7a5638'), DEEP = hex('#4f3826'), PLANK = hex('#b08650'), MOSS = hex('#6f9a3a'), ROPE = hex('#d8c08a'), HEART = hex('#e2b878')
/** The leaves by the time of year each tree thinks it is, and the lanterns. */
const LEAF: [RGB, RGB, RGB][] = [['#4f8f3a', '#7ab84a', '#ffe28a'], ['#8f9a2e', '#d8b43a', '#ffd06a'], ['#3a7f5a', '#68b88a', '#c8ffb0'], ['#b8602a', '#e89a3a', '#fff0a0'], ['#c8708a', '#f0a8b8', '#ffe8c0'], ['#3f7a34', '#90c850', '#ffb870']].map(([a, b, c]) => [hex(a), hex(b), hex(c)])
export const leaves = (seed: number) => LEAF[seed % LEAF.length]
/** Whether the trunk comes up through the middle, with a wing of floor on either side. */
export const winged = (w: number): boolean => w === 17

/** Whether there is floor at a spot. */
function floored(x: number, z: number, w: number, h: number): boolean {
  const mid = Math.floor(w / 2) + 0.5
  if (winged(w)) {
    if (x > 6 && x < 11 && z < 6.95) return false
    if (z >= 6.4) return ((x - mid) / (mid - 0.75)) ** 4 + ((z - 7.2) / 3.1) ** 4 < 1
    const cx = x < mid ? 3.35 : 13.65; return ((x - cx) / 2.75) ** 4 + ((z - 4.2) / 3.35) ** 4 < 1
  }
  return ((x - mid) / (mid - 0.75)) ** 4 + ((z - (h / 2 + 0.15)) / (h / 2 - 0.75)) ** 4 < 1
}

export function treeShell(_: number, w: number, h: number, seed: number): Model {
  const m = new Model(), r = rng(seed + 61), [leaf, bright] = leaves(seed), mid = Math.floor(w / 2) + 0.5, tuft = (x: number, y: number, z: number, k: number, c = r() < 0.4 ? bright : leaf) => m.soft(x, y, z, k * (0.9 + r() * 0.3), k * (0.6 + r() * 0.25), k * (0.8 + r() * 0.25), lit(c, 0.82 + r() * 0.3), r, 0.12)
  // Planks from side to side, cut to the round of the platform, and beams and boughs that carry them.
  for (let z = 0.75, i = 0; z < h - 0.65; z += 0.3, i++) {
    let from: number | null = null
    for (let x = 0.5; x <= w - 0.45; x += 0.1) {
      const on = floored(x, z + 0.15, w, h)
      if (on && from === null) from = x
      const cut: boolean = from !== null && x - from > 2.4 + ((i * 7) % 5) * 0.4
      if (from !== null && (!on || cut)) { m.box(from, -0.08, z, x - from - (cut ? 0.02 : 0), 0.08, 0.285, lit(mix(PLANK, BARK, r() * 0.35), 0.86 + r() * 0.24)); m.box(from, -0.2, z, x - from, 0.12, 0.285, DEEP); from = cut ? x : null }
    }
  }
  if (winged(w)) for (const s of [-1, 1]) for (let i = 0; i < 6; i++) m.tube([mid + s * 2.4, -0.18, 1.6 + i * 0.8], [mid, -1.6, 3.6], 0.09, 0.14, 6, DEEP)
  // The tops of other trees, below and behind.
  for (let i = 0; i < w * 5; i++) { const x = -1.5 + r() * (w + 3), z = -1.2 + r() * (h + 3.2), out = !floored(Math.max(1, Math.min(w - 1, x)), Math.max(1, Math.min(h - 1, z)), w, h) || x < 0.6 || x > w - 0.6 || z < 0.6 || z > h - 0.6; if (out && !(Math.abs(x - mid) < 1.1 && z > h - 2)) tuft(x, -1.5 + r() * 0.5 - (z > h - 1 ? 0.35 : 0), z, 0.8 + r() * 0.6, mix(leaf, hex('#1f3a24'), 0.35 + r() * 0.2)) }
  // A bank of leaves round the back and the sides, which is all the wall there is; lower towards the front.
  const n = w * 7
  for (let i = 0; i <= n; i++) {
    const a = Math.PI + (i / n) * Math.PI, u = Math.cos(a), v = Math.sin(a), k = Math.abs(u) ** 0.55 * Math.sign(u), q = Math.abs(v) ** 0.55 * Math.sign(v)
    const x = mid + k * (mid - 0.35), back = -q, z = back > 0.1 ? h / 2 + q * (h / 2 - 0.45) : h / 2 + (1 - back * 10) * 1.0
    for (let y = -0.4; y < 0.5 + back * 2.6; y += 0.55) if (r() < 0.9) tuft(x + (r() - 0.5) * 0.4, y + r() * 0.3, z - 0.15 + (r() - 0.5) * 0.35, 0.42 + r() * 0.22)
  }
  for (let i = 0; i < 7; i++) for (const s of [-1, 1]) tuft(mid + s * (mid - 0.45), 0.15 - i * 0.04, h * 0.5 + i * 0.5, 0.4)
  // Flowers and fruit among them.
  for (let i = 0; i < 26; i++) { const x = 1 + r() * (w - 2); m.soft(x, 0.6 + r() * 1.8, 0.95 + r() * 0.15 + (Math.abs(x - mid) > mid - 2.5 ? 0.9 : 0), 0.07, 0.07, 0.07, some(r, [hex('#f8f0d8'), hex('#f0a0b0'), hex('#e8503a'), GOLD]), r) }
  // Boughs that reach over from behind, with lanterns along a rope between them.
  for (const s of [-1, 1]) { const x = mid + s * (mid - 1.2); m.tube([x, -0.6, 1.25], [x - s * 0.3, 2.2, 1.1], 0.24, 0.17, 8, BARK); m.tube([x - s * 0.3, 2.2, 1.1], [x - s * 1.5, 3.2, 1.7], 0.17, 0.08, 7, BARK); m.tube([x - s * 0.3, 2.0, 1.1], [x + s * 0.4, 3.0, 1.6], 0.13, 0.06, 6, BARK); for (let i = 0; i < 9; i++) tuft(x - s * (0.2 + r() * 1.7), 3.0 + r() * 0.5, 1.0 + r() * 0.9, 0.42) }
  const post = (x: number, z: number) => { m.tube([x, -0.2, z], [x, 0.62, z], 0.06, 0.05, 6, BARK); m.soft(x, 0.65, z, 0.07, 0.05, 0.07, MOSS, r) }
  // A rail of branches and rope round the front, open where the ladder comes up.
  const rim: V3[] = []
  for (let i = 0; i <= 26; i++) { const a = (i / 26) * Math.PI, u = Math.cos(a), v = Math.sin(a), x = mid - Math.sign(u) * Math.abs(u) ** 0.5 * (mid - 0.85), z = winged(w) ? 7.2 + Math.abs(v) ** 0.5 * 3.0 : h / 2 + 0.15 + Math.abs(v) ** 0.5 * (h / 2 - 0.85); if (Math.abs(x - mid) > 0.62 && z > h * 0.5) rim.push([x, 0.55, Math.min(z, h - 0.82)]) }
  rim.forEach((p, i) => { if (i % 2 === 0 || (rim[i + 1] && Math.abs(rim[i + 1][0] - p[0]) > 1)) post(p[0], p[2]); const q = rim[i + 1]; if (q && !(p[0] < mid && q[0] > mid)) { m.tube([p[0], 0.52, p[2]], [q[0], 0.5, q[2]], 0.022, 0.022, 4, ROPE); m.tube([p[0], 0.28, p[2]], [q[0], 0.27, q[2]], 0.018, 0.018, 4, ROPE) } })
  for (const s of [-1, 1]) { post(mid + s * 0.62, h - 0.85); lantern(m, mid + s * 0.62, 0.86, h - 0.85, 1.0, DEEP, leaves(seed)[2]) }
  // The ladder.
  for (const s of [-1, 1]) m.tube([mid + s * 0.36, 0.32, h - 0.72], [mid + s * 0.4, -2.2, h + 0.5], 0.045, 0.045, 5, BARK); for (let i = 0; i < 7; i++) m.tube([mid - 0.4, -0.1 - i * 0.32, h - 0.5 + i * 0.155], [mid + 0.4, -0.1 - i * 0.32, h - 0.5 + i * 0.155], 0.03, 0.03, 5, PLANK)
  if (winged(w)) for (const s of [-1, 1]) { for (let z = 1.8; z < 6.6; z += 1.5) post(mid + s * 2.62, z); m.tube([mid + s * 2.62, 0.5, 1.8], [mid + s * 2.62, 0.5, 6.3], 0.022, 0.022, 4, ROPE) }
  // A mat of leaves, and moss between the boards.
  for (let i = 0; i < 9; i++) { const a = (i / 9) * Math.PI * 2; disc(m, mid + Math.cos(a) * 0.26, 0.008 + i * 0.001, h - 1.6 + Math.sin(a) * 0.14, 0.24, lit(i % 2 ? leaf : bright, 0.95), undefined, 7, 0.16) }
  for (let i = 0; i < w * 2; i++) { const x = 1 + r() * (w - 2), z = 1.6 + r() * (h - 3); if (floored(x, z, w, h)) { disc(m, x, 0.005 + i * 0.0003, z, 0.1 + r() * 0.2, lit(MOSS, 0.85 + r() * 0.3), undefined, 8, 0.07 + r() * 0.1); if (r() < 0.3) disc(m, x + 0.2, 0.012 + i * 0.0003, z, 0.07, bright, undefined, 5, 0.045) } }
  return m
}

/** A great trunk with roots, a hollow with a little door in it, and shelves of fungus. */
function trunk(m: Model, k: number, tall: number, seed: number, door: boolean) {
  const r = rng(seed + 3), [leaf, bright, light] = leaves(seed), n = 11, at = (i: number, y: number): V3 => { const a = (i / n) * Math.PI * 2, b = k * (1 + 0.1 * Math.sin(i * 2.4)) * (1 + 0.38 * Math.max(0, 1 - y / 0.7) ** 2 - y * 0.03); return [Math.cos(a) * b, y, Math.sin(a) * b * 0.86] }, ys = [-1.6, 0, 0.3, 0.75, 1.6, 2.5, tall]
  for (let j = 0; j < ys.length - 1; j++) for (let i = 0; i < n; i++) m.quad(at(i + 1, ys[j]), at(i, ys[j]), at(i, ys[j + 1]), at(i + 1, ys[j + 1]), lit(BARK, 0.8 + ((i * 5 + j) % 4) * 0.1))
  for (let i = 0; i < n; i += 2) { const p = at(i, 0.2); m.tube(p, [p[0] * 1.45, 0.02, p[2] * 1.45], 0.17, 0.05, 6, lit(BARK, 0.9)) }
  if (door) { const z = k * 0.99; arch(m, 0, 0.02, z + 0.02, 0.72, 1.2, DEEP); arch(m, 0, 0.02, z + 0.04, 0.56, 1.1, PLANK); for (let i = -1; i < 2; i++) m.box(i * 0.18 - 0.008, 0.05, z + 0.045, 0.016, 0.85, 0.005, DEEP); m.soft(0.18, 0.5, z + 0.08, 0.035, 0.035, 0.035, GOLD, r); disc(m, 0, 0.82, z + 0.05, 0.11, light, 'glow', 10) }
  for (let i = 0; i < 7; i++) { const a = Math.PI * (0.14 + r() * 0.72), y = 0.6 + r() * 1.7; m.soft(Math.cos(a) * k * 1.02, y, Math.sin(a) * k * 0.9, 0.2, 0.05, 0.14, some(r, [hex('#e8a05a'), hex('#d8c8a0'), hex('#c86a4a')]), r) }
  m.box(-0.3, tall * 0.62, k * 0.86, 0.6, 0.32, 0.04, DEEP); const word = 'SWAP'; letters(m, word, -long(word, 0.03) / 2, tall * 0.62 + 0.085, k * 0.86 + 0.045, 0.03, light, 'glow')
  for (const s of [-1, 1]) { m.tube([s * k * 0.6, tall - 0.5, 0.1], [s * k * 1.9, tall + 0.4, 0.3], 0.2, 0.07, 7, BARK); for (let i = 0; i < 6; i++) m.soft(s * k * (1.0 + r() * 1.1), tall + 0.15 + r() * 0.45, 0.0 + r() * 0.5, 0.45, 0.28, 0.4, lit(r() < 0.4 ? bright : leaf, 0.85 + r() * 0.3), r, 0.12) }
}

export const TREE: PieceArt[] = [
  { piece: 'tree counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 2), wide = seed % 2 === 0, k = wide ? 2.35 : 1.85, [, , light] = leaves(seed)
    if (wide) { const back = new Model(); trunk(back, 1.05, 3.0, seed, false); join(m, back, 0, 0, -1.95) }
    // Half a log with its flat side up, on crooked legs; the grain shows at the ends.
    for (const x of [-k * 0.7, k * 0.7]) for (const s of [-1, 1]) m.tube([x + s * 0.12, 0, s * 0.3], [x, 0.5, s * 0.12], 0.07, 0.09, 6, DEEP)
    const n = 8; for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI, b = ((i + 1) / n) * Math.PI, p = (a: number, x: number): V3 => [x, 0.72 - Math.sin(a) * 0.4, Math.cos(a) * 0.46]; m.quad(p(b, k), p(b, -k), p(a, -k), p(a, k), lit(BARK, 0.85 + (i % 2) * 0.16)); m.tri([k, 0.72, 0], p(b, k), p(a, k), HEART); m.tri([-k, 0.72, 0], p(a, -k), p(b, -k), HEART) }
    m.box(-k, 0.71, -0.45, k * 2, 0.03, 0.9, HEART); for (let i = 0; i < 4; i++) m.box(-k + 0.05, 0.742, -0.35 + i * 0.22, k * 2 - 0.1, 0.003, 0.012, lit(HEART, 0.8))
    for (let i = 0; i < Math.floor(k * 3.6); i++) for (let j = 0; j < 2; j++) { const x = -k + 0.3 + i * 0.29; if (Math.abs(x) > 0.55 && r() < 0.82) card(m, x, 0.745, -0.16 + j * 0.32, r() < 0.45 ? FRAMES[4] : some(r, FRAMES), r() < 0.12) }
    // The scales that everything here is settled by: two leaves on a forked twig.
    const sc = new Model(); sc.tube([0, 0.74, 0], [0, 1.42, 0], 0.045, 0.03, 6, BARK); sc.tube([0, 0.74, 0], [0, 0.79, 0], 0.18, 0.12, 9, DEEP); sc.tube([-0.42, 1.32, 0], [0.42, 1.46, 0], 0.025, 0.02, 5, BARK); sc.soft(0, 1.46, 0, 0.055, 0.055, 0.055, GOLD, r)
    for (const [s, y] of [[-1, 1.32], [1, 1.46]]) { for (const t of [-0.12, 0.12]) sc.tube([s * 0.42, y, 0], [s * 0.42 + t, y - 0.34, 0], 0.006, 0.006, 3, ROPE); sc.tube([s * 0.42, y - 0.38, 0], [s * 0.42, y - 0.34, 0], 0.1, 0.17, 9, MOSS); card(sc, s * 0.42, y - 0.335, 0, s < 0 ? FRAMES[4] : FRAMES[1]) }
    join(m, sc, -k * 0.46, 0, -0.2)
    m.soft(k - 0.4, 0.8, 0.12, 0.09, 0.08, 0.09, hex('#c88a4a'), r); m.soft(k - 0.4, 0.87, 0.12, 0.095, 0.04, 0.095, DEEP, r); m.soft(k - 0.22, 0.79, 0.2, 0.07, 0.065, 0.07, hex('#c88a4a'), r)
    for (const s of [-1, 1]) lantern(m, s * k * 0.62, 1.85, 0, 3.1, DEEP, light)
    return m } },
  { piece: 'tree trunk', model: (_, seed) => { const m = new Model(); trunk(m, 1.85, 3.5, seed, true); return m } },
  { piece: 'tree stump', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 19)
    m.tube([0, 0, 0], [0, 0.14, 0], 0.86, 0.7, 11, lit(BARK, 0.85)); m.tube([0, 0.14, 0], [0, 0.62, 0], 0.7, 0.78, 11, BARK); m.tube([0, 0.62, 0], [0, 0.66, 0], 0.8, 0.8, 14, DEEP); for (let i = 0; i < 6; i++) disc(m, 0, 0.665 + i * 0.002, 0, 0.77 - i * 0.12, lit(HEART, i % 2 ? 0.88 : 1.02), undefined, 16, 0.77 - i * 0.12)
    game(m, 0, 0.68, 0, r, true)
    for (const [x, z, k, c] of [[0.86, 0.5, 1, '#d8483a'], [1.02, 0.3, 0.7, '#d8483a'], [-0.8, 0.62, 0.8, '#e8b04a']] as [number, number, number, string][]) { m.tube([x, 0, z], [x, 0.2 * k, z], 0.05 * k, 0.04 * k, 6, CREAM); m.soft(x, 0.22 * k, z, 0.13 * k, 0.09 * k, 0.13 * k, hex(c), r); for (let i = 0; i < 3; i++) m.soft(x + Math.cos(i * 2.1) * 0.07 * k, 0.285 * k, z + Math.sin(i * 2.1) * 0.07 * k, 0.022, 0.015, 0.022, CREAM, r) }
    for (const s of [-1, 1]) { m.tube([s * 1.25, 0, 0], [s * 1.25, 0.32, 0], 0.22, 0.2, 9, BARK); disc(m, s * 1.25, 0.325, 0, 0.2, HEART, undefined, 10, 0.2) }
    return m } },
  { piece: 'tree nest', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 23)
    m.tube([0, 0, 0], [0.04, 0.5, 0], 0.13, 0.1, 7, BARK); for (let i = 0; i < 5; i++) { const a = i * 1.257; m.tube([0.03, 0.42, 0], [Math.cos(a) * 0.42, 0.72, Math.sin(a) * 0.42], 0.055, 0.03, 5, BARK) }
    for (let i = 0; i < 70; i++) { const a = r() * 6.28, b = a + 0.5 + r() * 0.4, k = 0.4 + r() * 0.14, y = 0.66 + r() * 0.24; m.tube([Math.cos(a) * k, y, Math.sin(a) * k], [Math.cos(b) * k, y + (r() - 0.5) * 0.1, Math.sin(b) * k], 0.018, 0.012, 3, lit(some(r, [ROPE, BARK, HEART]), 0.8 + r() * 0.3)) }
    disc(m, 0, 0.72, 0, 0.42, DEEP, undefined, 12, 0.42); for (const [x, z] of [[-0.12, 0.05], [0.1, 0.12], [0.02, -0.12]]) m.soft(x, 0.8, z, 0.1, 0.13, 0.1, hex('#a8d8c8'), r); upright(m, 0.26, 0.74, 0.02, FRAMES[4], 1.2)
    return m } },
  { piece: 'tree hammock', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 29), [leaf] = leaves(seed), n = 8, at = (i: number, s: number): V3 => { const t = i / n; return [-1.1 + t * 2.2, 1.15 - Math.sin(t * Math.PI) * 0.62, s * 0.34 * Math.sin(Math.min(1, Math.min(t, 1 - t) * 5) * 1.57)] }
    for (const s of [-1, 1]) { m.tube([s * 1.3, 0, 0], [s * 1.25, 1.55, 0], 0.09, 0.06, 6, BARK); m.soft(s * 1.25, 1.6, 0, 0.26, 0.17, 0.24, leaf, r, 0.1); m.tube([s * 1.26, 1.25, 0], [s * 1.1, 1.15, 0], 0.02, 0.02, 4, ROPE) }
    for (let i = 0; i < n; i++) { const c = i % 2 ? CREAM : hex('#d8704a'); m.quad(at(i, 1), at(i + 1, 1), at(i + 1, -1), at(i, -1), c); m.quad(at(i, -1), at(i + 1, -1), at(i + 1, 1), at(i, 1), lit(c, 0.7)) }
    // Whoever is in it, with a book over their face.
    m.soft(0.1, 0.68, 0, 0.55, 0.16, 0.24, hex('#5a7a9a'), r); m.soft(-0.55, 0.86, 0, 0.17, 0.16, 0.17, hex('#c98f63'), r); m.box(-0.7, 0.98, -0.15, 0.3, 0.04, 0.3, hex('#8a3a42')); m.tube([0.6, 0.76, 0.1], [0.85, 0.9, 0.12], 0.07, 0.06, 6, DEEP); m.tube([0.05, 0.62, 0.3], [0.02, 0.24, 0.38], 0.05, 0.04, 5, hex('#5a7a9a')); m.soft(0.02, 0.22, 0.38, 0.05, 0.05, 0.05, hex('#c98f63'), r)
    return m } },
]
