import { hex, lit, type RGB } from '../pixels.ts'
import { Model } from '../models.ts'
import type { PieceArt } from './index.ts'

const WOOD = hex('#7a5034'), DARK = hex('#4c3024'), LEATHER = hex('#6e3528'), PAPER = hex('#f3e8cc'), CARDS: RGB[] = ['#efe6c8', '#6bb0e4', '#8d8196', '#ea7d60', '#74bd77', '#e3bf5c'].map(hex)

/** A reading stand with a ring binder open on it, tipped toward whoever stands before it: three steps of a slope, with cards in the pockets. */
export const bookstand: PieceArt = {
  piece: 'bookstand',
  model: () => {
    const m = new Model()
    m.box(-0.3, 0, -0.26, 0.6, 0.07, 0.52, DARK); m.box(-0.08, 0.07, -0.08, 0.16, 0.78, 0.16, WOOD); m.box(-0.13, 0.07, -0.13, 0.26, 0.08, 0.26, WOOD)
    for (let i = 0; i < 4; i++) {
      const y = 0.98 - i * 0.05, z = -0.28 + i * 0.14
      m.box(-0.45, y - 0.13, z, 0.9, 0.1, 0.14, i % 2 ? WOOD : lit(WOOD, 0.93))
      m.box(-0.42, y - 0.03, z, 0.84, 0.03, 0.14, LEATHER)
      for (const s of [-1, 1]) m.box(s < 0 ? -0.39 : 0.015, y, z, 0.375, 0.03, 0.14, PAPER)
      if (i < 3) for (let c = 0; c < 6; c++) if ((c * 5 + i * 3) % 7) m.box(-0.365 + c * 0.125 + (c > 2 ? 0.03 : 0), y + 0.03, z + 0.03, 0.09, 0.012, 0.1, CARDS[(c * 2 + i) % 6])
      m.box(-0.02, y + 0.02, z + 0.04, 0.04, 0.03, 0.05, hex('#c9ccd4'))
    }
    // The lip that keeps it from sliding off.
    m.box(-0.45, 0.72, 0.28, 0.9, 0.16, 0.04, DARK)
    return m
  },
}
