import { type Area, Barrier, Black, Blue, Colorless, Ground, inside, Red, White } from '../world/area.ts'
import { fbm, hash2 } from '../world/rng.ts'
import type { Model } from './models.ts'
import { MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// What stands between the lands, drawn tile by tile: crags, a gorge, briars as thick as a leg, and what is left of machines
// the size of a town. All of it but the gorge is one rough surface, higher the further it is from open ground to its north,
// so that it hides next to nothing of whoever walks behind it.

type V3 = [number, number, number]
const STEP = 0.5, DEEP = -6.5

const CHALK: RGB[] = [hex('#a79c8c'), hex('#cdc3ae'), hex('#efe8d6')], RUST: RGB[] = [hex('#6d3428'), hex('#9c4f35'), hex('#c47a4c')], REEF: RGB[] = [hex('#454c60'), hex('#687084'), hex('#98a1ae')]
const BRIAR: RGB[] = [hex('#1f3a24'), hex('#2f5430'), hex('#47733a')], GLOOM: RGB[] = [hex('#231a2c'), hex('#382842'), hex('#523a55')], SCRAP: RGB[] = [hex('#4a4038'), hex('#7a5a3e'), hex('#9b8a72')]
const BRASS = hex('#c9954a'), STEEL = hex('#8b919c'), PETAL = [hex('#e2566a'), hex('#f3e6dc'), hex('#d8404f')]

const at = (of: Uint8Array | undefined, a: Area, i: number, j: number) => (of && inside(a, i, j) ? of[j * a.w + i] : 0)
const high = (kind: number) => kind > 0 && kind !== Barrier.Gorge && kind !== Barrier.Gate

/** The land across the border from here. */
function across(a: Area, i: number, j: number): number {
  const mine = at(a.cell, a, i, j)
  for (let d = 1; d < 12; d++) for (const [u, v] of [[d, 0], [-d, 0], [0, d], [0, -d]]) if (inside(a, i + u, j + v)) { const o = at(a.cell, a, i + u, j + v); if (o !== mine) return o }
  return mine
}

/** How far the barrier goes on to the north of a corner, in tiles. */
function depth(a: Area, x: number, y: number): number {
  let n = 0
  while (n < 6 && high(at(a.barrier, a, x - 1, y - 1 - n)) && high(at(a.barrier, a, x, y - 1 - n))) n++
  return n
}

const wetAt = (a: Area, i: number, j: number) => at(a.level, a, i, j) === 0
const groundOf = (a: Area, i: number, j: number) => (wetAt(a, i, j) ? -0.15 : at(a.level, a, i, j) * STEP)

/** Where a corner of the surface is, and how high. */
function corner(a: Area, x: number, y: number, kind: number): V3 {
  const n = fbm(x / 4.5, y / 4.5, a.seed + 41, 2), h = hash2(x, y, 42)
  const tall = kind === Barrier.Cliff ? 1.9 + Math.round((n * 4.4 + h * 0.7) / 0.7) * 0.7 : kind === Barrier.Reef ? 0.5 + n * 2 + h * 0.9 : kind === Barrier.Thorn ? 0.9 + n * 1.3 + h * 0.55 : 0.8 + Math.round((n * 1.6 + h * 0.9) / 0.4) * 0.4
  const top = Math.min(tall, (kind === Barrier.Reef ? 0.9 : 1.15) + depth(a, x, y) * 0.78 + h * 0.2), base = Math.max(groundOf(a, x, y), groundOf(a, x - 1, y - 1), groundOf(a, x - 1, y), groundOf(a, x, y - 1))
  return [x + (hash2(x, y, 43) - 0.5) * 0.34, base + top, y + (hash2(x, y, 44) - 0.5) * 0.34]
}

/** Draws what bars the way on a tile. Says whether that is all there is to see there, with no ground to be drawn. */
export function addBarrier(m: Model, a: Area, i: number, j: number): boolean {
  const k = j * a.w + i, kind = a.barrier?.[k] ?? 0
  if (!kind) { if (a.ground[k] === Ground.Bridge) under(m, a, i, j); return false }
  if (kind === Barrier.Gate) return false
  if (kind === Barrier.Gorge) { gorge(m, a, i, j); return true }
  const far = across(a, i, j), near = a.cell![k], pair = (c: number) => c === far || c === near
  const shades = kind === Barrier.Cliff ? (pair(White) || pair(Blue) ? CHALK : RUST) : kind === Barrier.Reef ? REEF : kind === Barrier.Thorn ? (pair(Black) ? GLOOM : BRIAR) : SCRAP
  surface(m, a, i, j, kind, shades)
  if (kind === Barrier.Thorn) thorns(m, a, i, j, pair(Black))
  else if (kind === Barrier.Wreck) wreckage(m, a, i, j)
  else if (kind === Barrier.Reef && hash2(i, j, 51) > 0.8) { const c = corner(a, i, j, kind); m.tube([c[0], c[1] - 0.4, c[2]], [c[0] + hash2(i, j, 52) * 0.5 - 0.25, c[1] + 0.5 + hash2(i, j, 53) * 0.8, c[2]], 0.5, 0, 5, shades[2]) }
  return kind !== Barrier.Reef || wetAt(a, i, j)
}

/** The rough top of it over one tile, and a sheer face wherever it ends. */
function surface(m: Model, a: Area, i: number, j: number, kind: number, [dark, plain, pale]: RGB[]) {
  const [p, q, r, s] = [corner(a, i, j, kind), corner(a, i, j + 1, kind), corner(a, i + 1, j + 1, kind), corner(a, i + 1, j, kind)]
  const grass = MOODS[a.region[j * a.w + i]].ground[1]
  const facet = (u: V3, v: V3, w: V3, n: number) => {
    const slope = Math.max(u[1], v[1], w[1]) - Math.min(u[1], v[1], w[1]), shade = 0.92 + hash2(i, j, 45 + n) * 0.16
    // Where a crag has a flat top, something has got a hold there.
    const c = kind === Barrier.Cliff && slope < 0.35 ? mix(grass, pale, 0.25) : slope < 0.5 ? pale : slope < 1.1 ? plain : mix(plain, dark, 0.5)
    m.tri(u, v, w, lit(kind === Barrier.Wreck && hash2(i, j, 47 + n) > 0.7 ? STEEL : c, shade))
  }
  if ((i + j) % 2) { facet(p, q, r, 0); facet(p, r, s, 1) } else { facet(p, q, s, 0); facet(q, r, s, 1) }
  for (const [di, dj, u, v] of [[0, 1, q, r], [1, 0, r, s], [-1, 0, p, q], [0, -1, s, p]] as [number, number, V3, V3][]) {
    if (high(at(a.barrier, a, i + di, j + dj))) continue
    const low = Math.min(...[-1, 0, 1].flatMap(y => [-1, 0, 1].map(x => (inside(a, i + x, j + y) ? groundOf(a, i + x, j + y) : 0.5)))) - 0.1
    // In bands, each standing out or back a little from the last.
    const bands = kind === Barrier.Cliff ? 4 : 2, on = (c: V3, t: number): V3 => {
      const h = (n: number) => (t === 0 || t === bands ? 0 : (hash2(Math.round(c[0] * 8) + n, Math.round(c[2] * 8) + t * 7, 48) - 0.5) * 0.26)
      return [c[0] + h(0), low + (c[1] - low) * (t / bands), c[2] + h(99)]
    }
    for (let t = 0; t < bands; t++) m.quad(on(u, t), on(v, t), on(v, t + 1), on(u, t + 1), lit(t % 2 ? plain : mix(plain, dark, 0.55), 0.9 + hash2(i * 4 + t, j, 49) * 0.2), kind === Barrier.Wreck ? 'brick' : 'plain')
  }
}

/** A great cane arching up out of the mass and down into it again, set with thorns, and here and there a rose. */
function thorns(m: Model, a: Area, i: number, j: number, black: boolean) {
  if (hash2(i, j, 61) > 0.3) return
  const turn = hash2(i, j, 62) * Math.PI * 2, far = 2 + hash2(i, j, 63) * 2.6, x = i + 0.5, z = j + 0.5, X = x + Math.cos(turn) * far, Z = z + Math.sin(turn) * far
  if (!high(at(a.barrier, a, Math.floor(X), Math.floor(Z)))) return
  const base = groundOf(a, i, j) + 0.3, up = Math.min(3.4, 1.5 + depth(a, i, j) * 0.75, 1.5 + depth(a, Math.floor(X), Math.floor(Z)) * 0.75) + hash2(i, j, 64) * 0.6, n = 7
  const skin = black ? hex('#4b2f4f') : hex('#5d6b34'), tip = black ? hex('#b9e07a') : hex('#d9c08a')
  const on = (t: number): V3 => [x + (X - x) * t + Math.sin(t * 5 + turn) * 0.25, base + Math.sin(t * Math.PI) * up, z + (Z - z) * t]
  for (let s = 0; s < n; s++) {
    const t = s / n, p = on(t), q = on(t + 1 / n), r = 0.24 - t * 0.12
    m.tube(p, q, r, r - 0.017, 5, lit(skin, 0.88 + (s % 2) * 0.18))
    if (s === 0) continue
    const w = hash2(i * 9 + s, j, 65) * Math.PI * 2
    m.tube(p, [p[0] + Math.cos(w) * 0.5, p[1] + 0.22, p[2] + Math.sin(w) * 0.5], 0.1, 0, 4, tip)
    if (s === 3 || s === 5) m.tube(p, [p[0] - Math.cos(w) * 0.3, p[1] + 0.45, p[2] - Math.sin(w) * 0.3], 0.1, 0, 4, tip)
  }
  if (!black) for (const t of [0.3, 0.55, 0.8]) { const p = on(t); m.tube([p[0], p[1] + 0.12, p[2] + 0.1], [p[0], p[1] + 0.36, p[2] + 0.18], 0.06, 0.22, 6, PETAL[(i + j) % 3]) }
}

/** Wheels as tall as a house, half sunk, and leaning stacks, girders and pipes; a few lamps in it still burn, and nobody knows on what. */
function wreckage(m: Model, a: Area, i: number, j: number) {
  const t = hash2(i, j, 71), v = hash2(i, j, 72), x = i + 0.5, z = j + 0.5, back = depth(a, i, j), base = groundOf(a, i, j) + 0.5
  if (t < 0.05 && back >= 1) {
    const r = Math.min(2.1, 0.9 + back * 0.36) * (0.8 + v * 0.25), lean = (v - 0.5) * 0.7, c = v > 0.5 ? BRASS : hex('#8f5a3a'), y = base + r * 0.45
    const f: V3 = [x, y, z], b: V3 = [x + lean * 0.4, y + 0.1, z + 0.38], n = Math.round(6 + r * 4)
    m.tube(f, b, r, r, 14, c); m.tube(b, [b[0], b[1], b[2] + 0.03], r * 0.72, r * 0.68, 14, lit(c, 0.62)); m.tube(b, [b[0], b[1], b[2] + 0.14], r * 0.26, r * 0.22, 8, lit(c, 1.15))
    for (let s = 0; s < 4; s++) { const w = v * 3 + (s * Math.PI) / 2; m.tube([b[0], b[1], b[2] + 0.06], [b[0] + Math.cos(w) * r * 0.85, b[1] + Math.sin(w) * r * 0.85, b[2] + 0.06], 0.1, 0.1, 4, lit(c, 1.1)) }
    for (let s = 0; s < n; s++) { const w = v * 6 + (s / n) * Math.PI * 2, C = Math.cos(w), S = Math.sin(w); if (S > -0.55) m.tube([x + lean * 0.2 + C * r * 0.95, y + S * r * 0.95, z + 0.19], [x + lean * 0.2 + C * r * 1.17, y + S * r * 1.17, z + 0.19], 0.2, 0.15, 4, lit(c, 0.92)) }
  } else if (t < 0.085 && back >= 2) {
    const top: V3 = [x + (v - 0.5) * 1.4, base + 1.8 + back * 0.3, z - 0.2]
    m.tube([x, base - 0.3, z], top, 0.42, 0.34, 8, lit(SCRAP[1], 0.95), 'brick'); m.tube(top, [top[0], top[1] + 0.14, top[2]], 0.42, 0.42, 8, lit(BRASS, 0.85)); m.tube([top[0], top[1] + 0.14, top[2]], [top[0], top[1] + 0.17, top[2]], 0.27, 0.27, 8, hex('#ffb35a'), 'glow')
  } else if (t < 0.16) {
    const w = v * Math.PI * 2, y = base + 0.6
    m.tube([x - Math.cos(w) * 1.1, y - 0.3, z - Math.sin(w) * 0.7], [x + Math.cos(w) * 1.1, y + 0.5 + Math.min(1, back * 0.3), z + Math.sin(w) * 0.7], 0.13, 0.13, v > 0.5 ? 4 : 7, v > 0.5 ? STEEL : lit(BRASS, 0.8))
  } else if (t < 0.19) {
    const c = corner(a, i, j, Barrier.Wreck)
    m.box(c[0] - 0.14, c[1] - 0.1, c[2] - 0.1, 0.28, 0.34, 0.28, lit(STEEL, 0.7)); m.box(c[0] - 0.09, c[1] - 0.03, c[2] + 0.17, 0.18, 0.18, 0.04, hex('#ffcf7a'), 'glow')
  }
}

/** The walls of the gorge, going down band by band into the dark, and whatever is at the bottom. */
function gorge(m: Model, a: Area, i: number, j: number) {
  const k = j * a.w + i, fire = a.cell![k] === Red || across(a, i, j) === Red
  walls(m, a, i, j, fire, (u, v) => { const n = v * a.w + u; return !inside(a, u, v) || a.barrier![n] === Barrier.Gorge || (!a.barrier![n] && a.ground[n] === Ground.Bridge) }, groundOf(a, i, j))
  // Needles of rock stand in it, none of them near enough to be any use.
  if (hash2(i, j, 81) > 0.9) { const t = hash2(i, j, 82), top = -0.9 - t * 2.6, c = lit(MOODS[a.region[k]].earth, 0.6 - t * 0.2); m.tube([i + 0.5, DEEP, j + 0.5], [i + 0.5 + (t - 0.5) * 0.5, top, j + 0.5], 0.75, 0.42, 6, c); m.tube([i + 0.5 + (t - 0.5) * 0.5, top, j + 0.5], [i + 0.5 + (t - 0.5) * 0.5, top + 0.25, j + 0.5], 0.42, 0.2, 6, lit(MOODS[a.region[k]].ground[0], 0.8)) }
  // The rails of a bridge across it.
  for (const s of [-1, 1]) {
    const n = k + s
    if (!inside(a, i + s, j) || a.barrier![n] || a.ground[n] !== Ground.Bridge) continue
    const x = s > 0 ? i + 0.86 : i, wood = hex('#8a6238'), y = groundOf(a, i + s, j)
    m.box(x, y - 0.3, j, 0.14, 0.3, 1, lit(wood, 0.7)); m.box(x + 0.02, y, j + 0.42, 0.11, 0.62, 0.13, wood); m.box(x + 0.035, y + 0.5, j, 0.08, 0.08, 1, lit(wood, 1.2))
  }
}

/** Under a bridge over a gorge the walls and the bottom go on. */
function under(m: Model, a: Area, i: number, j: number) {
  const over = (u: number, v: number) => { const n = v * a.w + u; return inside(a, u, v) && (a.barrier![n] === Barrier.Gorge || (!a.barrier![n] && a.ground[n] === Ground.Bridge)) }
  let far = 1
  while (far < 4 && a.barrier?.[j * a.w + i - far] !== Barrier.Gorge && a.barrier?.[j * a.w + i + far] !== Barrier.Gorge) far++
  if (far < 4) walls(m, a, i, j, across(a, i, j) === Red || a.cell![j * a.w + i] === Red, over, STEP - 0.2)
}

function walls(m: Model, a: Area, i: number, j: number, fire: boolean, open: (i: number, j: number) => boolean, top: number) {
  const earth = MOODS[a.region[j * a.w + i]].earth, end: RGB = fire ? [122, 34, 20] : a.cell![j * a.w + i] === Colorless || a.region[j * a.w + i] === 6 ? [30, 52, 84] : [34, 28, 62]
  m.quad([i, DEEP, j + 1], [i + 1, DEEP, j + 1], [i + 1, DEEP, j], [i, DEEP, j], fire ? [255, 128 + hash2(i, j, 83) * 60, 40] : lit([58, 78, 124], 0.85 + hash2(i, j, 83) * 0.25), 'glow')
  for (const [di, dj, x, z, X, Z] of [[0, -1, i, j, i + 1, j], [0, 1, i + 1, j + 1, i, j + 1], [-1, 0, i, j + 1, i, j], [1, 0, i + 1, j, i + 1, j + 1]]) {
    if (open(i + di, j + dj)) continue
    const tops = [Math.max(top, groundOf(a, i + di, j + dj)), -0.35, -1.4, -2.8, -4.6, DEEP]
    const on = (x: number, z: number, t: number): V3 => { const h = (n: number) => (t === 0 || t === 5 ? 0 : (hash2(x * 3 + t, z * 5 + n, 84) - 0.5) * 0.6); return [x + h(0), tops[t], z + h(99)] }
    for (let t = 0; t < 5; t++) m.quad(on(x, z, t + 1), on(X, Z, t + 1), on(X, Z, t), on(x, z, t), lit(mix(earth, end, t / 4), (1 - t * 0.09) * (0.88 + hash2(i * 7 + t, j, 85) * 0.24)), t < 2 ? 'brick' : 'plain')
  }
}
