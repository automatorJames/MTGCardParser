import { Model } from '../models.ts'
import { hex, lit } from '../pixels.ts'
import type { PieceArt } from './index.ts'

/** A shelf at an inn, of things that have turned up: cards, a boot, a clock, and a sign on a string. */
export const KEPTSHELF: PieceArt = {
  piece: 'keptshelf',
  model: () => {
    const m = new Model(), wood = hex('#7a5238'), many = ['#d8573f', '#3f8fb0', '#e5b83f', '#5f9a4c', '#8d5fb5'].map(hex)
    m.box(-0.62, 0, -0.42, 1.24, 1.5, 0.05, lit(wood, 0.6)); for (const x of [-0.66, 0.6]) m.box(x, 0, -0.42, 0.06, 1.56, 0.36, wood)
    for (const y of [0.06, 0.52, 0.98, 1.5]) m.box(-0.62, y, -0.4, 1.24, 0.05, 0.34, lit(wood, 1.2))
    for (let i = 0; i < 6; i++) { const x = -0.46 + (i % 3) * 0.32, y = i < 3 ? 0.57 : 1.03; m.box(x, y, -0.3, 0.2, 0.3, 0.03, hex('#2b2233')); m.box(x + 0.025, y + 0.11, -0.27, 0.15, 0.15, 0.015, many[(i * 2) % 5]) }
    // One boot. The other is on the curtain of Room Two.
    m.box(-0.45, 0.11, -0.3, 0.13, 0.28, 0.14, hex('#5a3a2a')); m.box(-0.45, 0.11, -0.18, 0.13, 0.11, 0.12, hex('#5a3a2a')); m.box(0.05, 0.11, -0.28, 0.4, 0.2, 0.18, hex('#a08c6c'))
    m.tube([0.3, 1.55, -0.24], [0.3, 1.78, -0.24], 0.1, 0.1, 9, hex('#d9a441')); m.box(-0.4, 1.55, -0.2, 0.4, 0.16, 0.03, hex('#f3ead2'))
    return m
  },
}
