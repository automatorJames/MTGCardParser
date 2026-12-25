import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { COLOR_ACCENT } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// What stands in a card shop, which has the walls of a cottage. Where each piece belongs is in world/rooms/cardshop.ts.

type Piece = 'boxes' | 'counter' | 'landbox' | 'cabinet' | 'duel1' | 'duel2' | 'fern'

const WOOD = hex('#9a6a42'), DARK = hex('#5d3d28'), PALE = hex('#c99a63'), CREAM = hex('#f3e8cd'), GOLD = hex('#f0c040'), GLASS = hex('#bfe3ea'), BACK = hex('#5a3424'), VELVET = hex('#5a2a4a')
/** The five colors and the artifacts, as card frames have them. */
const FRAMES = ['#efe6c8', '#3f86c8', '#3a3342', '#d0503a', '#4a9a52', '#a8aeb8'].map(hex)
/** Booster boxes and deck boxes. */
const PACKS = ['#c0392b', '#2f73c0', '#e0a030', '#4a9a52', '#7a4fa0', '#d8743a', '#2f8f8a'].map(hex)

/** A card lying flat, seen from above: its frame and its picture, or its back. */
function card(m: Model, x: number, y: number, z: number, c: RGB | null, across = false) {
  const w = across ? 0.19 : 0.135, d = across ? 0.135 : 0.19
  m.box(x - w / 2, y, z - d / 2, w, 0.006, d, c ?? BACK)
  m.box(x - w * 0.36, y + 0.006, z - d * (c ? 0.36 : 0.3), w * 0.72, 0.003, d * (c ? 0.4 : 0.6), c ? mix(c, CREAM, 0.55) : hex('#b8803f'))
}

/** A table with a game going on across it, between the west side and the east. */
function duel(m: Model, x: number, z: number, seed: number, cloth: RGB) {
  const r = rng(seed)
  for (const [u, v] of [[-0.82, -0.36], [0.82, -0.36], [-0.82, 0.36], [0.82, 0.36]]) m.tube([x + u, 0, z + v], [x + u * 0.94, 0.62, z + v * 0.94], 0.05, 0.045, 6, DARK)
  m.box(x - 1, 0.6, z - 0.47, 2, 0.08, 0.94, WOOD); m.box(x - 0.92, 0.68, z - 0.41, 1.84, 0.012, 0.82, cloth)
  m.box(x - 0.012, 0.692, z - 0.41, 0.024, 0.003, 0.82, mix(cloth, CREAM, 0.4))
  for (const s of [-1, 1]) {
    // Lands behind, creatures before them, some of them turned; and a deck, a hand laid down, and dice.
    const color = FRAMES[Math.floor(r() * 5)]
    for (let i = 0; i < 4; i++) card(m, x + s * 0.62, 0.694 + i * 0.001, z - 0.24 + i * 0.14, mix(color, hex('#8a7a58'), 0.45), r() < 0.5)
    for (let i = 0; i < 2 + Math.floor(r() * 2); i++) card(m, x + s * 0.24, 0.694, z - 0.22 + i * 0.21, r() < 0.8 ? color : FRAMES[5], r() < 0.3)
    m.box(x + s * 0.8 - 0.07, 0.692, z + 0.2, 0.135, 0.07, 0.19, BACK)
    m.box(x + s * 0.44, 0.692, z + 0.32, 0.045, 0.045, 0.045, r() < 0.5 ? CREAM : hex('#d8443a'))
  }
}

export function shopPiece(piece: Piece, region: number): Model {
  const m = new Model(), r = rng(piece.length * 31 + 5), accent = hex(COLOR_ACCENT[region])
  switch (piece) {
    case 'boxes': {
      // Shelves of boxes along the back wall, with a banner over them.
      const x = 3.02, w = 4.96
      for (const u of [0, w / 2 - 0.04, w - 0.08]) m.box(x + u, 0, 1.02, 0.08, 1.9, 0.42, DARK)
      m.box(x, 0, 1.02, w, 1.9, 0.04, lit(DARK, 0.75)); m.box(x - 0.04, 1.9, 1, w + 0.08, 0.07, 0.5, WOOD)
      for (let s = 0; s < 4; s++) {
        const y = 0.08 + s * 0.46
        m.box(x + 0.04, y, 1.04, w - 0.08, 0.05, 0.4, WOOD)
        for (let u = x + 0.12; u < x + w - 0.3; ) {
          if (Math.abs(u - x - w / 2 + 0.1) < 0.2) { u += 0.2; continue }
          const wide = 0.18 + r() * 0.12, tall = 0.18 + r() * 0.14, c = PACKS[Math.floor(r() * PACKS.length)]
          m.box(u, y + 0.05, 1.1, wide, tall, 0.28, lit(c, 0.85 + r() * 0.25)); m.box(u + wide * 0.2, y + 0.05 + tall * 0.3, 1.382, wide * 0.6, tall * 0.35, 0.006, mix(c, CREAM, 0.7))
          u += wide + (r() < 0.15 ? 0.12 : 0.02)
        }
      }
      // The sign: five colored gems on a board.
      m.box(4.3, 2.12, 1.02, 2.4, 0.52, 0.09, DARK); m.box(4.36, 2.18, 1.09, 2.28, 0.4, 0.03, mix(accent, CREAM, 0.25))
      FRAMES.slice(0, 5).forEach((c, i) => { m.box(4.62 + i * 0.4, 2.27, 1.115, 0.22, 0.22, 0.03, DARK); m.box(4.65 + i * 0.4, 2.3, 1.13, 0.16, 0.16, 0.03, lit(c, 1.1), 'glow') })
      // Posters, a little crooked, either side.
      for (const [u, c] of [[2.28, FRAMES[3]], [8.32, FRAMES[1]]] as [number, RGB][]) { m.box(u - 0.27, 1.12, 1.05, 0.56, 0.78, 0.02, CREAM); m.box(u - 0.22, 1.42, 1.065, 0.46, 0.42, 0.015, c); m.soft(u, 1.58, 1.08, 0.13, 0.15, 0.02, mix(c, hex('#ffffff'), 0.6), r, 0.2); m.box(u - 0.2, 1.22, 1.065, 0.4, 0.04, 0.015, DARK); m.box(u - 0.14, 1.3, 1.065, 0.28, 0.05, 0.015, DARK) }
      break
    }
    case 'counter': {
      // A case with a glass top, the cards laid out under it, and what stands on it.
      m.box(3.05, 0, 3.02, 4.9, 0.66, 0.78, WOOD); m.box(3.05, 0, 3.8, 4.9, 0.08, 0.04, DARK)
      for (let i = 0; i < 6; i++) { m.box(3.15 + i * 0.8, 0.14, 3.8, 0.7, 0.42, 0.03, PALE); m.box(3.21 + i * 0.8, 0.2, 3.82, 0.58, 0.3, 0.02, lit(PALE, 0.88)) }
      m.box(3, 0.66, 2.97, 5, 0.07, 0.9, DARK); m.box(3.1, 0.73, 3.06, 4.8, 0.012, 0.72, VELVET)
      for (let i = 0; i < 17; i++) for (let j = 0; j < 2; j++) if (r() < 0.86 && !(i > 13 && j === 0)) card(m, 3.28 + i * 0.27, 0.744, 3.24 + j * 0.3, FRAMES[Math.floor(r() * 6)])
      for (const [u, v, w, d] of [[3, 2.97, 5, 0.06], [3, 3.81, 5, 0.06], [3, 2.97, 0.06, 0.9], [7.94, 2.97, 0.06, 0.9]]) m.box(u, 0.73, v, w, 0.12, d, GOLD)
      m.box(7.1, 0.73, 3.08, 0.52, 0.28, 0.32, DARK); m.box(7.14, 1.01, 3.1, 0.44, 0.14, 0.2, GOLD); m.box(7.18, 0.9, 3.4, 0.36, 0.08, 0.05, CREAM)
      // A bell, and a jar of dice.
      m.tube([4.4, 0.74, 3.62], [4.4, 0.78, 3.62], 0.09, 0.09, 10, DARK); m.soft(4.4, 0.8, 3.62, 0.075, 0.06, 0.075, GOLD, r, 0)
      m.tube([3.42, 0.74, 3.2], [3.42, 1.02, 3.2], 0.13, 0.13, 10, mix(GLASS, CREAM, 0.3)); for (let i = 0; i < 8; i++) m.box(3.34 + r() * 0.12, 1 + r() * 0.05, 3.12 + r() * 0.12, 0.05, 0.05, 0.05, PACKS[i % PACKS.length])
      // Lamps over it, on chains.
      for (const x of [4, 7]) { m.tube([x, 1.98, 3.4], [x, 2.75, 3.4], 0.012, 0.012, 4, DARK); m.tube([x, 1.82, 3.4], [x, 2, 3.4], 0.2, 0.06, 10, accent); m.soft(x, 1.8, 3.4, 0.09, 0.07, 0.09, hex('#ffe6a0'), r, 0) }
      break
    }
    case 'landbox': {
      // Long boxes on trestles, of lands standing on edge, one color to a box.
      m.box(1.05, 0, 1.15, 0.86, 0.42, 1.75, DARK); m.box(1.02, 0.42, 1.1, 0.94, 0.05, 1.85, WOOD)
      for (let i = 0; i < 5; i++) {
        const z = 1.16 + i * 0.35
        m.box(1.08, 0.47, z, 0.82, 0.2, 0.3, PALE)
        for (let u = 0; u < 17; u++) m.box(1.13 + u * 0.043, 0.5, z + 0.04, 0.03, 0.24 + r() * 0.03, 0.22, r() < 0.2 ? CREAM : lit(FRAMES[i], 0.85 + r() * 0.25))
        m.box(1.9, 0.53, z + 0.09, 0.015, 0.09, 0.12, FRAMES[i])
      }
      m.box(1.04, 0.9, 1.05, 0.05, 0.62, 0.9, CREAM); m.box(1.09, 1.3, 1.15, 0.01, 0.1, 0.7, DARK); m.box(1.09, 1.1, 1.2, 0.01, 0.06, 0.6, hex('#d8443a'))
      break
    }
    case 'cabinet': {
      const x = 9.08, z = 1.2
      m.box(x, 0, z, 0.86, 0.62, 1.8, DARK); m.box(x - 0.02, 0.62, z - 0.02, 0.9, 0.06, 1.84, GOLD); m.box(x, 1.95, z, 0.86, 0.12, 1.8, DARK); m.box(x - 0.03, 2.07, z - 0.03, 0.92, 0.05, 1.86, GOLD)
      for (const [u, v] of [[x, z], [x, z + 1.74], [x + 0.8, z], [x + 0.8, z + 1.74]]) m.box(u, 0.68, v, 0.06, 1.27, 0.06, GOLD)
      m.box(x + 0.82, 0.68, z, 0.04, 1.27, 1.8, VELVET)
      m.soft(x + 0.42, 0.78, z + 0.9, 0.3, 0.12, 0.42, VELVET, r, 0.02)
      // The card itself, leaning back, in a light of its own.
      m.box(x + 0.34, 0.86, z + 0.68, 0.03, 0.62, 0.44, GOLD); m.box(x + 0.32, 0.9, z + 0.71, 0.03, 0.54, 0.38, hex('#2a2030')); m.box(x + 0.305, 1.15, z + 0.75, 0.02, 0.25, 0.3, hex('#ffd98a'), 'glow'); m.box(x + 0.305, 0.94, z + 0.75, 0.02, 0.15, 0.3, CREAM)
      m.box(x + 0.3, 1.9, z + 0.7, 0.2, 0.05, 0.4, hex('#fff3cf'), 'glow')
      m.box(x - 0.012, 0.3, z + 0.6, 0.02, 0.16, 0.6, CREAM)
      break
    }
    case 'duel1': duel(m, 3, 5.5, 3, hex('#3f6a58')); break
    case 'duel2': duel(m, 8, 6.5, 11, hex('#46567a')); break
    case 'fern':
      m.box(1.24, 0, 7.24, 0.52, 0.36, 0.52, WOOD); m.box(1.28, 0.36, 7.28, 0.44, 0.02, 0.44, hex('#4a3226'))
      for (let i = 0; i < 12; i++) { const a = i * 2.4, d = 0.24 + (i % 3) * 0.05; m.tube([1.5, 0.36, 7.5], [1.5 + Math.cos(a) * d, 0.74 + (i % 4) * 0.12, 7.5 + Math.sin(a) * d], 0.03, 0.005, 4, lit(hex('#5f9a48'), 0.8 + r() * 0.4)); m.soft(1.5 + Math.cos(a) * d, 0.72 + (i % 4) * 0.12, 7.5 + Math.sin(a) * d, 0.1, 0.05, 0.1, lit(hex('#5f9a48'), 0.85 + r() * 0.35), r, 0.1) }
      break
  }
  return m
}
