import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD, COLOR_ACCENT, MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// The inside of a cottage, open at the front like a doll's house. Everything is where it stands in the room: x east, z
// south, the floor at 0. Where each piece belongs is in world/rooms/cottage.ts.

type Piece = 'hearth' | 'bed' | 'shelf' | 'kitchen' | 'table' | 'chest' | 'plant' | 'barrel'

const WOOD = hex('#9a6a42'), DARK = hex('#5d3d28'), PALE = hex('#c99a63'), CREAM = hex('#f3e8cd'), IRON = hex('#3b3640'), GOLD = hex('#f0c040')
const CLAY = hex('#b8653f'), GREEN = hex('#5f9a48'), BRICK = hex('#a09488')
type V3 = [number, number, number]

/** The floor, the walls, and the scrap of garden it all stands on. */
/** The room itself. A shop does without the window behind, where its shelves stand. */
export function shellModel(region: number, shop = false): Model {
  const m = new Model(), r = rng(12), wall = mix(hex('#ecd9b4'), BUILD[region].wall, 0.35), accent = hex(COLOR_ACCENT[region])
  const grass = MOODS[region].ground
  // The garden, the footing and the boards.
  m.box(-0.5, -0.75, 0, 12, 0.25, 10.2, lit(grass[1], 0.95))
  for (let i = 0; i < 46; i++) {
    const x = -0.4 + r() * 11.6, z = r() < 0.6 ? 8.6 + r() * 1.4 : r() * 8
    if ((x > 0.4 && x < 10.4 && z < 8.6) || (x > 4.7 && x < 6.3)) continue
    if (i % 3) m.box(x, -0.5, z, 0.05, 0.1 + r() * 0.12, 0.05, lit(grass[2], 0.85 + r() * 0.2))
    else { m.box(x, -0.5, z, 0.03, 0.2, 0.03, GREEN); m.box(x - 0.05, -0.32, z - 0.05, 0.13, 0.08, 0.13, [hex('#ffffff'), hex('#ffb3c7'), accent][i % 9 === 0 ? 2 : i % 2]) }
  }
  for (let i = 0; i < 3; i++) m.box(5.02 + (i % 2) * 0.12, -0.5, 8.45 + i * 0.56, 0.86, 0.06, 0.44, lit(BRICK, 0.95 + i * 0.05))
  m.box(0.6, -0.55, 0.6, 9.8, 0.5, 7.75, BRICK, 'brick'); m.box(4.85, -0.3, 8.3, 1.3, 0.3, 0.3, lit(BRICK, 1.1), 'brick')
  for (let z = 1, row = 0; z < 8.3; z += 0.365, row++)
    for (let x = 1 - (row % 3) * 0.8; x < 10; ) {
      const long = 1.7 + r() * 1.1, a = Math.max(1, x), b = Math.min(10, x + long)
      if (b > a) m.box(a, -0.05, z, b - a - 0.012, 0.05, 0.353, lit(WOOD, 0.86 + r() * 0.26))
      x += long
    }
  // The back wall rises to a gable, framed in timber and boarded below.
  const top = 2.6, peak = 4.3, z0 = 0.72
  m.box(0.75, 0, z0, 9.5, top, 1 - z0, wall)
  m.tri([0.75, top, 1], [10.25, top, 1], [5.5, peak, 1], wall)
  for (const s of [-1, 1]) {
    const e: V3 = [5.5 + s * 4.95, top - 0.08, z0 - 0.02], f: V3 = [e[0], e[1], 1.12], t: V3 = [5.5, peak + 0.1, z0 - 0.02], u: V3 = [5.5, peak + 0.1, 1.12]
    // The cut edge of the roof.
    if (s < 0) { m.quad(f, u, t, e, DARK); m.quad([f[0], f[1] - 0.2, 1.12], [5.5, peak - 0.1, 1.12], u, f, lit(DARK, 1.15)) } else { m.quad(e, t, u, f, DARK); m.quad([5.5, peak - 0.1, 1.12], [f[0], f[1] - 0.2, 1.12], f, u, lit(DARK, 1.15)) }
    m.quad([5.5 + s * 2.6 - 0.07, top, 1.03], [5.5 + s * 2.6 + 0.07, top, 1.03], [5.5 + s * 2.6 + 0.07, 3.32, 1.03], [5.5 + s * 2.6 - 0.07, 3.32, 1.03], DARK)
  }
  m.box(1, top - 0.1, 1, 9, 0.17, 0.09, DARK)
  for (const x of [1, 4.02, 6.86, 9.86]) m.box(x, 0, 1, 0.14, top, 0.07, DARK)
  boards(1, 10, 1, false)
  m.box(1, 0.8, 1, 9, 0.06, 0.07, DARK)
  // The side walls come down towards the front, so as to hide nothing.
  for (const s of [-1, 1]) {
    const inner = s < 0 ? 1 : 10, outer = s < 0 ? 0.75 : 10.25, line: [number, number][] = [[1, top], [5.2, top], [6.4, 1.95], [7.4, 1.1], [8.25, 0.5]]
    for (let i = 0; i < line.length - 1; i++) {
      const [za, ha] = line[i], [zb, hb] = line[i + 1]
      const face = (x: number, flip: boolean, c: RGB) => (flip ? m.quad([x, 0, za], [x, 0, zb], [x, hb, zb], [x, ha, za], c) : m.quad([x, 0, zb], [x, 0, za], [x, ha, za], [x, hb, zb], c))
      face(inner, s < 0, wall); face(outer, s > 0, lit(wall, 0.9))
      const [lo, hi] = [Math.min(inner, outer) - 0.03, Math.max(inner, outer) + 0.03]
      m.quad([lo, hb, zb], [hi, hb, zb], [hi, ha, za], [lo, ha, za], DARK)
    }
    const edge = Math.min(inner, outer)
    m.box(edge, 0, 8.24, 0.25, 0.5, 0.02, DARK)
    boards(1, 7.7, inner, true)
    m.box(s < 0 ? 1 : 9.93, 0.8, 1, 0.07, 0.06, 6.7, DARK)
    m.box(s < 0 ? 1 : 9.9, 0, 5.1, 0.1, top, 0.14, DARK)
  }
  // What is left of the front, with the way out in it.
  for (const [x, w] of [[1, 3.85], [6.15, 3.85]]) { m.box(x, 0, 8.02, w, 0.26, 0.2, wall); m.box(x, 0.26, 8, w, 0.05, 0.25, DARK) }
  for (const x of [4.78, 6.08]) { m.box(x, 0, 7.98, 0.16, 0.62, 0.28, DARK); m.box(x + 0.02, 0.62, 8.06, 0.12, 0.14, 0.12, hex('#ffe6a0'), 'glow'); m.box(x - 0.01, 0.76, 8.03, 0.18, 0.04, 0.18, IRON) }
  m.box(5.02, 0, 7.42, 0.96, 0.025, 0.5, hex('#8a6a45')); m.box(5.08, 0.02, 7.47, 0.84, 0.012, 0.4, hex('#a98556'))
  // Windows: one behind, one over the table and one that lights the chest.
  const pane = hex('#fff3cf'), drape = mix(accent, CREAM, 0.35)
  if (!shop) {
    m.box(7.12, 1.18, 1, 0.86, 0.86, 0.06, DARK); m.box(7.19, 1.25, 1.03, 0.72, 0.72, 0.05, pane, 'glow'); m.box(7.52, 1.25, 1.05, 0.05, 0.72, 0.05, DARK); m.box(7.19, 1.58, 1.05, 0.72, 0.05, 0.05, DARK)
    m.box(7, 1.1, 1, 1.1, 0.08, 0.2, PALE); m.box(6.98, 1.14, 1.06, 0.2, 0.98, 0.07, drape); m.box(7.92, 1.14, 1.06, 0.2, 0.98, 0.07, drape); m.box(6.95, 2.1, 1.06, 1.2, 0.09, 0.09, drape)
  }
  for (const s of [-1, 1]) {
    const x = s < 0 ? 1 : 9.94, z = s < 0 ? 5.45 : 3.95, wide = s < 0 ? 0.95 : 1.05, up = s < 0 ? 0.98 : 1.18, tall = s < 0 ? 0.72 : 0.95
    m.box(x, up, z, 0.06, tall, wide, DARK); m.box(x + (s < 0 ? 0.03 : -0.02), up + 0.07, z + 0.07, 0.05, tall - 0.14, wide - 0.14, pane, 'glow')
    m.box(x + (s < 0 ? 0.05 : -0.04), up + 0.07, z + wide / 2 - 0.02, 0.05, tall - 0.14, 0.05, DARK); m.box(s < 0 ? 1 : 9.8, up - 0.07, z - 0.08, 0.2, 0.07, wide + 0.16, PALE)
    if (s > 0) for (const q of [z - 0.14, z + wide - 0.04]) m.box(9.87, up, q, 0.07, tall + 0.05, 0.18, drape)
  }
  // Bunting along the beam, and a rug braided round and round.
  for (let i = 0; i < 9; i++) for (const x0 of [1.3, 7]) {
    const x = x0 + i * 0.3, sag = 2.44 - Math.sin((i / 8) * Math.PI) * 0.14
    m.tri([x, sag, 1.13], [x + 0.1, sag - 0.22, 1.13], [x + 0.2, sag, 1.13], [accent, CREAM, hex('#d8746a'), hex('#6fa8a0')][i % 4])
  }
  const ring = [mix(accent, DARK, 0.35), CREAM, accent, hex('#d8746a'), CREAM, mix(accent, CREAM, 0.4)]
  ring.forEach((c, i) => oval(m, 5.6, 0.01 + i * 0.007, 4.85, 1.75 - i * 0.27, 1.12 - i * 0.17, c))
  return m

  function boards(from: number, to: number, wallAt: number, side: boolean) {
    const n = Math.round((to - from) / 0.3), w = (to - from) / n
    for (let i = 0; i < n; i++) {
      const c = lit(PALE, 0.8 + r() * 0.16), a = from + i * w
      if (side) m.box(wallAt === 1 ? 1 : 9.96, 0, a, 0.04, a > 7 ? 0.62 : 0.8, w - 0.015, c)
      else m.box(a, 0, 1, w - 0.015, 0.8, 0.04, c)
    }
  }
}

function oval(m: Model, x: number, y: number, z: number, rx: number, rz: number, c: RGB) {
  const n = 28, at = (i: number): V3 => [x + Math.cos((i / n) * Math.PI * 2) * rx, y, z + Math.sin((i / n) * Math.PI * 2) * rz]
  for (let i = 0; i < n; i++) m.tri([x, y, z], at(i + 1), at(i), lit(c, i % 2 ? 0.98 : 1.01))
}

export function pieceModel(piece: Piece, region: number): Model {
  const m = new Model(), r = rng(piece.length * 17 + 3), accent = hex(COLOR_ACCENT[region]), rose = hex('#d8746a'), teal = hex('#6fa8a0')
  switch (piece) {
    case 'hearth': {
      const stone = hex('#a89a8c')
      m.box(4.3, 0, 1, 0.52, 1.05, 0.78, stone, 'brick'); m.box(6.18, 0, 1, 0.52, 1.05, 0.78, stone, 'brick'); m.box(4.3, 1.05, 1, 2.4, 0.26, 0.78, lit(stone, 0.95), 'brick')
      m.box(4.82, 0, 1, 1.36, 1.05, 0.08, hex('#2a1c1c')); m.box(4.2, 0, 1.78, 2.6, 0.05, 0.36, lit(stone, 0.85), 'brick')
      m.box(4.12, 1.31, 0.98, 2.76, 0.11, 0.94, DARK); m.box(4.66, 1.42, 1, 1.68, 1.95, 0.5, lit(stone, 1.03), 'brick')
      // Logs, and a pot over them.
      m.tube([5.05, 0.1, 1.42], [5.95, 0.14, 1.5], 0.085, 0.075, 7, DARK); m.tube([5.1, 0.12, 1.6], [5.9, 0.1, 1.38], 0.08, 0.07, 7, lit(DARK, 1.25)); m.tube([5.25, 0.23, 1.52], [5.8, 0.25, 1.46], 0.07, 0.06, 7, DARK)
      m.tube([5.5, 0.66, 1.45], [5.5, 1.05, 1.45], 0.012, 0.012, 4, IRON); m.soft(5.5, 0.62, 1.45, 0.2, 0.15, 0.2, IRON, r, 0); m.tube([5.5, 0.7, 1.45], [5.5, 0.74, 1.45], 0.17, 0.17, 10, lit(IRON, 1.5))
      // On the mantel: candles, a clock, a jar of something, and a picture above.
      for (const [x, h] of [[4.35, 0.2], [4.5, 0.13], [6.6, 0.17]]) { m.tube([x, 1.42, 1.6], [x, 1.42 + h, 1.6], 0.035, 0.035, 6, CREAM); m.box(x - 0.018, 1.44 + h, 1.582, 0.036, 0.07, 0.036, hex('#ffd060'), 'glow') }
      m.box(5.3, 1.42, 1.56, 0.4, 0.3, 0.16, WOOD); m.tube([5.5, 1.6, 1.71], [5.5, 1.6, 1.735], 0.115, 0.115, 12, CREAM); m.box(5.492, 1.6, 1.735, 0.016, 0.08, 0.01, IRON); m.box(5.5, 1.594, 1.735, 0.06, 0.014, 0.01, IRON); m.box(5.26, 1.72, 1.53, 0.48, 0.05, 0.22, DARK)
      m.tube([6.32, 1.42, 1.62], [6.32, 1.6, 1.62], 0.07, 0.08, 8, teal); m.tube([4.78, 1.42, 1.65], [4.78, 1.52, 1.65], 0.055, 0.065, 8, rose)
      m.box(5.02, 1.98, 1.49, 0.96, 0.7, 0.05, DARK); m.box(5.08, 2.04, 1.52, 0.84, 0.58, 0.03, hex('#a9d3e8')); m.box(5.08, 2.04, 1.53, 0.84, 0.2, 0.03, GREEN); m.box(5.24, 2.2, 1.54, 0.2, 0.16, 0.03, CREAM); m.box(5.22, 2.34, 1.545, 0.24, 0.07, 0.03, rose); m.box(5.68, 2.42, 1.54, 0.12, 0.12, 0.03, hex('#ffe08a'))
      break
    }
    case 'bed': {
      for (const [x, z] of [[8.06, 1.06], [9.8, 1.06]]) m.box(x, 0, z, 0.13, 1.15, 0.13, DARK)
      for (const [x, z] of [[8.06, 3.72], [9.8, 3.72]]) m.box(x, 0, z, 0.13, 0.6, 0.13, DARK)
      for (const [x, y, z] of [[8.125, 1.2, 1.125], [9.865, 1.2, 1.125], [8.125, 0.65, 3.785], [9.865, 0.65, 3.785]]) m.soft(x, y, z, 0.085, 0.085, 0.085, WOOD, r, 0)
      m.box(8.15, 0.25, 1.08, 1.7, 0.75, 0.08, WOOD); m.box(8.15, 0.12, 3.75, 1.7, 0.38, 0.08, WOOD); m.box(8.1, 0.14, 1.15, 1.8, 0.16, 2.6, DARK)
      m.box(8.15, 0.3, 1.16, 1.7, 0.2, 2.56, CREAM)
      m.soft(8.58, 0.58, 1.46, 0.36, 0.12, 0.23, hex('#fffaf0'), r, 0.02); m.soft(9.4, 0.58, 1.48, 0.36, 0.12, 0.23, hex('#fff2dc'), r, 0.02)
      // A quilt of patches, hanging over the side.
      const cloth = [accent, CREAM, rose, teal, mix(accent, CREAM, 0.5), hex('#e2b45a')]
      for (let j = 0; j < 7; j++) for (let i = 0; i < 6; i++) m.box(8.09 + i * 0.304, 0.5, 1.92 + j * 0.262, 0.3, 0.045 + r() * 0.012, 0.258, lit(cloth[(i * 2 + j * 3 + (i * j) % 2) % 6], 0.92 + r() * 0.14))
      for (let j = 0; j < 7; j++) m.box(8.06, 0.27, 1.92 + j * 0.262, 0.04, 0.26, 0.258, lit(cloth[(j * 3 + 4) % 6], 0.9))
      m.box(8.08, 0.54, 1.8, 1.84, 0.04, 0.2, hex('#fffaf0'))
      break
    }
    case 'shelf': {
      const x = 2.02, w = 1.86, books = [rose, teal, accent, hex('#7a5a8a'), hex('#c98f3c'), hex('#4f6a8a'), CREAM, hex('#6a8a4a')]
      m.box(x, 0, 1.02, 0.09, 2.2, 0.46, DARK); m.box(x + w - 0.09, 0, 1.02, 0.09, 2.2, 0.46, DARK); m.box(x, 0, 1.02, w, 2.2, 0.05, lit(DARK, 0.8)); m.box(x - 0.05, 2.2, 1, w + 0.1, 0.09, 0.54, WOOD)
      for (let s = 0; s < 4; s++) {
        const y = 0.06 + s * 0.53
        m.box(x + 0.05, y, 1.04, w - 0.1, 0.06, 0.43, WOOD)
        let u = x + 0.13
        while (u < x + w - 0.2) {
          if (r() < 0.13) { u += 0.1 + r() * 0.12; continue }
          const wide = 0.055 + r() * 0.055, tall = 0.26 + r() * 0.14
          m.box(u, y + 0.06, 1.14, wide, tall, 0.28, lit(books[Math.floor(r() * books.length)], 0.85 + r() * 0.25)); m.box(u + 0.008, y + 0.06 + tall * 0.7, 1.415, wide - 0.016, 0.025, 0.01, GOLD)
          u += wide + 0.006
        }
      }
      m.tube([2.4, 2.29, 1.25], [2.4, 2.45, 1.25], 0.09, 0.12, 8, CLAY); for (let i = 0; i < 6; i++) { const a = i * 1.05; m.soft(2.4 + Math.cos(a) * 0.14, 2.5 - (i % 3) * 0.06, 1.27 + Math.sin(a) * 0.12, 0.09, 0.07, 0.09, lit(GREEN, 0.9 + r() * 0.3), r, 0.1) }
      m.box(3.1, 2.29, 1.12, 0.4, 0.09, 0.28, hex('#7a5a8a')); m.box(3.14, 2.38, 1.14, 0.34, 0.07, 0.24, rose)
      break
    }
    case 'kitchen': {
      m.box(1.02, 0, 2.95, 0.76, 0.76, 2.1, PALE); m.box(1, 0.76, 2.9, 0.86, 0.08, 2.2, DARK); m.box(1.02, 0, 2.95, 0.72, 0.07, 2.1, DARK)
      for (let i = 0; i < 3; i++) { m.box(1.78, 0.13, 3.04 + i * 0.68, 0.025, 0.55, 0.58, lit(PALE, 1.14)); m.soft(1.83, 0.5, 3.33 + i * 0.68, 0.03, 0.03, 0.03, IRON, r, 0) }
      // Bread on its board, a jug, a bowl of apples.
      m.box(1.2, 0.84, 3.05, 0.46, 0.035, 0.62, WOOD); m.soft(1.43, 0.95, 3.36, 0.13, 0.1, 0.27, hex('#dcae6c'), r, 0.04); for (let i = 0; i < 3; i++) m.box(1.34, 1.035, 3.22 + i * 0.12, 0.18, 0.014, 0.025, hex('#f0cf92'))
      m.tube([1.42, 0.84, 3.95], [1.42, 1.08, 3.95], 0.1, 0.07, 9, accent); m.tube([1.42, 1.08, 3.95], [1.42, 1.13, 3.95], 0.07, 0.085, 9, lit(accent, 1.1))
      m.tube([1.42, 0.84, 4.5], [1.42, 0.94, 4.5], 0.11, 0.2, 10, CLAY); for (const [x, z] of [[1.35, 4.45], [1.5, 4.5], [1.4, 4.59]]) m.soft(x, 0.98, z, 0.07, 0.07, 0.07, hex('#d8443a'), r, 0)
      // A shelf of cups and plates, and things hung under it to dry.
      m.box(1, 1.62, 2.95, 0.34, 0.06, 2, DARK)
      for (let i = 0; i < 4; i++) m.tube([1.1, 1.82, 3.2 + i * 0.3], [1.13, 1.82, 3.2 + i * 0.3], 0.14, 0.14, 12, i % 2 ? CREAM : mix(accent, CREAM, 0.6))
      for (let i = 0; i < 3; i++) m.tube([1.18, 1.68, 4.42 + i * 0.2], [1.18, 1.8, 4.42 + i * 0.2], 0.06, 0.07, 8, [rose, teal, CREAM][i])
      for (let i = 0; i < 5; i++) { const z = 3.1 + i * 0.4; m.tube([1.2, 1.62, z], [1.2, 1.5, z], 0.008, 0.008, 4, DARK); m.soft(1.2, 1.38, z, 0.07, 0.15, 0.08, [GREEN, hex('#8a9a5a'), hex('#a88ac0')][i % 3], r, 0.16) }
      break
    }
    case 'table': {
      m.tube([3, 0, 6.5], [3, 0.08, 6.5], 0.36, 0.3, 10, DARK); m.tube([3, 0.08, 6.5], [3, 0.6, 6.5], 0.09, 0.11, 8, DARK); m.tube([3, 0.6, 6.5], [3, 0.68, 6.5], 0.86, 0.86, 18, WOOD); m.tube([3, 0.68, 6.5], [3, 0.695, 6.5], 0.6, 0.6, 18, CREAM); m.tube([3, 0.695, 6.5], [3, 0.7, 6.5], 0.5, 0.5, 18, mix(accent, CREAM, 0.45))
      for (const x of [1.72, 4.28]) { for (const [u, w] of [[-0.13, -0.13], [0.13, -0.13], [-0.13, 0.13], [0.13, 0.13]]) m.tube([x + u * 1.3, 0, 6.5 + w * 1.3], [x + u, 0.36, 6.5 + w], 0.03, 0.03, 5, DARK); m.tube([x, 0.36, 6.5], [x, 0.42, 6.5], 0.25, 0.25, 12, WOOD); m.soft(x, 0.45, 6.5, 0.22, 0.06, 0.22, rose, r, 0) }
      // Tea for two, a candle, and the cards they have left lying.
      m.soft(3.02, 0.83, 6.3, 0.15, 0.12, 0.15, teal, r, 0); m.tube([3.14, 0.82, 6.3], [3.27, 0.92, 6.3], 0.03, 0.018, 6, teal); m.soft(3.02, 0.96, 6.3, 0.03, 0.03, 0.03, GOLD, r, 0)
      for (const x of [2.5, 3.5]) { m.tube([x, 0.69, 6.62], [x, 0.71, 6.62], 0.11, 0.12, 10, CREAM); m.tube([x, 0.71, 6.62], [x, 0.8, 6.62], 0.05, 0.065, 8, CREAM); m.tube([x, 0.79, 6.62], [x, 0.802, 6.62], 0.05, 0.05, 8, hex('#a8642e')) }
      m.tube([2.72, 0.7, 6.32], [2.72, 0.88, 6.32], 0.035, 0.035, 6, CREAM); m.box(2.702, 0.9, 6.302, 0.036, 0.07, 0.036, hex('#ffd060'), 'glow')
      ;[[2.72, 6.78, accent], [2.88, 6.84, rose], [3.06, 6.8, teal], [3.24, 6.86, CREAM]].forEach(([x, z, c], i) => { m.box(x as number, 0.7 + i * 0.002, z as number, 0.13, 0.008, 0.18, hex('#2a2030')); m.box((x as number) + 0.015, 0.708 + i * 0.002, (z as number) + 0.015, 0.1, 0.004, 0.15, c as RGB) })
      break
    }
    // These two are placed apart, as they don't stand square to the walls.
    case 'chest': {
      const wood = hex('#8a5530')
      m.box(8.48, 0.06, 5.2, 1.04, 0.05, 0.62, DARK)
      m.box(8.48, 0.06, 5.2, 0.06, 0.4, 0.62, wood); m.box(9.46, 0.06, 5.2, 0.06, 0.4, 0.62, wood); m.box(8.48, 0.06, 5.2, 1.04, 0.4, 0.06, wood); m.box(8.48, 0.06, 5.76, 1.04, 0.4, 0.06, wood)
      for (const y of [0.18, 0.31]) m.box(8.47, y, 5.822, 1.06, 0.012, 0.004, DARK)
      for (const x of [8.44, 8.76, 9.14, 9.46]) m.box(x, 0.04, 5.8, 0.1, 0.43, 0.05, GOLD)
      for (const x of [8.44, 9.46]) m.box(x, 0.04, 5.18, 0.1, 0.43, 0.06, GOLD)
      m.box(8.44, 0.42, 5.8, 1.12, 0.05, 0.05, GOLD); m.box(8.44, 0.04, 5.8, 1.12, 0.05, 0.05, GOLD)
      for (const [x, z] of [[8.46, 5.2], [9.42, 5.2], [8.46, 5.7], [9.42, 5.7]]) m.box(x, 0, z, 0.12, 0.06, 0.12, DARK)
      // What is in it, under the card.
      m.soft(9, 0.2, 5.5, 0.46, 0.15, 0.26, lit(GOLD, 0.95), r, 0.1); for (let i = 0; i < 16; i++) m.tube([8.66 + r() * 0.68, 0.3 + r() * 0.03, 5.32 + r() * 0.34], [8.66 + r() * 0.68, 0.335, 5.32 + r() * 0.34], 0.045, 0.045, 7, lit(GOLD, 0.9 + r() * 0.3))
      break
    }
    case 'plant':
      m.tube([1.5, 0, 7.5], [1.5, 0.34, 7.5], 0.17, 0.24, 10, CLAY); m.tube([1.5, 0.34, 7.5], [1.5, 0.4, 7.5], 0.27, 0.27, 10, lit(CLAY, 1.1)); m.tube([1.5, 0.4, 7.5], [1.5, 0.405, 7.5], 0.22, 0.22, 10, hex('#4a3226'))
      for (let i = 0; i < 9; i++) { const a = i * 2.4, d = 0.1 + (i % 3) * 0.08; m.soft(1.5 + Math.cos(a) * d, 0.62 + (i % 4) * 0.13, 7.5 + Math.sin(a) * d, 0.13, 0.1, 0.13, lit(GREEN, 0.85 + r() * 0.35), r, 0.1) }
      break
    case 'barrel':
      for (let i = 0; i < 4; i++) { const y = i * 0.17, w = [0.27, 0.31, 0.325, 0.31, 0.27]; m.tube([9.4, y, 7.4], [9.4, y + 0.17, 7.4], w[i], w[i + 1], 12, lit(WOOD, i % 2 ? 0.95 : 1.05)) }
      for (const y of [0.12, 0.5]) m.tube([9.4, y, 7.4], [9.4, y + 0.05, 7.4], 0.325, 0.33, 12, IRON)
      for (let i = 0; i < 7; i++) m.soft(9.4 + Math.cos(i * 0.9) * (i ? 0.15 : 0), 0.73 + (i ? 0 : 0.08), 7.4 + Math.sin(i * 0.9) * (i ? 0.15 : 0), 0.085, 0.085, 0.085, i % 3 ? hex('#d8443a') : hex('#e2b45a'), r, 0)
      break
  }
  return m
}

/** An armchair with wings, standing at the origin and facing south. */
export function armchairModel(): Model {
  const m = new Model(), r = rng(6), c = hex('#3f8a80'), d = lit(c, 0.8), rose = hex('#d8746a')
  for (const x of [-0.36, 0.3]) for (const z of [-0.3, 0.3]) m.box(x, 0, z, 0.07, 0.15, 0.07, DARK)
  m.box(-0.4, 0.14, -0.34, 0.8, 0.2, 0.72, d)
  m.soft(0, 0.38, 0.08, 0.33, 0.12, 0.36, lit(c, 1.12), r, 0)
  for (const s of [-1, 1]) {
    m.box(s * 0.4 - 0.08, 0.14, -0.3, 0.16, 0.42, 0.68, c); m.tube([s * 0.4, 0.57, -0.3], [s * 0.4, 0.57, 0.41], 0.11, 0.11, 9, lit(c, 1.08))
    m.soft(s * 0.38, 0.86, -0.22, 0.09, 0.27, 0.16, c, r, 0)
  }
  m.box(-0.4, 0.14, -0.42, 0.8, 0.75, 0.16, d); m.soft(0, 0.8, -0.29, 0.4, 0.45, 0.13, lit(c, 1.04), r, 0)
  for (const [x, y] of [[-0.15, 0.92], [0.15, 0.92], [0, 0.78]]) m.soft(x, y, -0.165, 0.022, 0.022, 0.015, GOLD, r, 0)
  m.soft(-0.14, 0.58, -0.08, 0.17, 0.16, 0.08, rose, r, 0)
  // A blanket over one arm.
  for (let i = 0; i < 5; i++) { m.box(0.505, 0.2 + (i % 2) * 0.02, -0.12 + i * 0.075, 0.025, 0.4, 0.073, i % 2 ? CREAM : rose); m.box(0.3, 0.675, -0.12 + i * 0.075, 0.225, 0.025, 0.073, i % 2 ? CREAM : rose) }
  return m
}

/** The cat, asleep on its cushion, about where it lies on the floor: apart from the rest, as it breathes. */
export function catModel(): { cushion: Model; cat: Model } {
  const cushion = new Model(), cat = new Model(), r = rng(4), fur = hex('#e0954a'), pale = hex('#fbe6c4')
  cushion.soft(0, 0.06, 0, 0.4, 0.09, 0.34, hex('#7a8fc0'), r, 0)
  cat.soft(0.02, 0.13, 0, 0.28, 0.16, 0.22, fur, r, 0)
  for (let i = 0; i < 3; i++) cat.soft(0.1 - i * 0.12, 0.225, -0.02, 0.028, 0.075, 0.17, lit(fur, 0.72), r, 0)
  // The head is laid on the paws, and the tail comes round to meet it.
  cat.soft(-0.23, 0.12, 0.12, 0.125, 0.105, 0.115, lit(fur, 1.05), r, 0); cat.soft(-0.27, 0.085, 0.19, 0.055, 0.04, 0.045, pale, r, 0)
  for (const x of [-0.31, -0.18]) cat.tube([x, 0.19, 0.1], [x + (x < -0.25 ? -0.02 : 0.02), 0.3, 0.09], 0.045, 0, 4, fur)
  for (const x of [-0.3, -0.21]) cat.box(x, 0.135, 0.228, 0.045, 0.012, 0.01, hex('#3a2420'))
  cat.box(-0.278, 0.108, 0.238, 0.022, 0.016, 0.01, hex('#d8746a'))
  let last: V3 = [0.27, 0.08, 0.05]
  for (let i = 1; i <= 7; i++) { const a = 0.1 + i * 0.27, p: V3 = [Math.cos(a) * 0.29, 0.07, Math.sin(a) * 0.25 + 0.04]; cat.tube(last, p, 0.055, 0.053, 6, i > 5 ? pale : fur); last = p }
  return { cushion, cat }
}

/** The lid of the chest, its hinge along the origin. */
export function lidModel(): Model {
  const m = new Model(), wood = hex('#8a5530'), n = 7, deep = 0.62
  const at = (i: number, r: number, x: number): V3 => { const a = Math.PI - (i / n) * Math.PI; return [x, Math.sin(a) * r * 0.86, deep / 2 + Math.cos(a) * r] }
  const span = (x0: number, x1: number, r: number, c: RGB) => {
    for (let i = 0; i < n; i++) {
      m.quad(at(i, r, x1), at(i, r, x0), at(i + 1, r, x0), at(i + 1, r, x1), lit(c, 0.9 + (i % 2) * 0.12)); m.quad(at(i, r - 0.04, x0), at(i, r - 0.04, x1), at(i + 1, r - 0.04, x1), at(i + 1, r - 0.04, x0), lit(c, 0.55))
      m.tri([x0, 0, deep / 2], at(i + 1, r, x0), at(i, r, x0), lit(c, 0.92)); m.tri([x1, 0, deep / 2], at(i, r, x1), at(i + 1, r, x1), lit(c, 0.92))
    }
  }
  span(-0.52, 0.52, 0.31, wood)
  for (const x of [-0.56, -0.24, 0.14, 0.46]) span(x, x + 0.1, 0.335, GOLD)
  m.box(-0.09, -0.12, deep - 0.01, 0.18, 0.2, 0.05, GOLD); m.box(-0.02, -0.07, deep + 0.035, 0.04, 0.07, 0.01, hex('#3a2420'))
  return m
}
