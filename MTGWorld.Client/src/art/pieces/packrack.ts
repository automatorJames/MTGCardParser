import { FOILS } from '../draftposter.ts'
import { Model } from '../models.ts'
import { hex, lit } from '../pixels.ts'
import type { PieceArt } from './index.ts'

/** A rack that turns, with packs hanging all about it. */
export const PACKRACK: PieceArt = {
  piece: 'packrack',
  model: () => {
    const m = new Model(), iron = hex('#8d8798'), wood = hex('#6b4630')
    m.tube([0, 0, 0], [0, 0.07, 0], 0.34, 0.3, 12, wood); m.tube([0, 0.07, 0], [0, 1.62, 0], 0.035, 0.035, 6, iron)
    m.tube([0, 1.62, 0], [0, 1.72, 0], 0.09, 0, 6, hex('#ffd98a'))
    let n = 0
    for (const [y, r] of [[0.24, 0.3], [0.7, 0.3], [1.16, 0.28]]) {
      m.tube([0, y + 0.37, 0], [0, y + 0.39, 0], r - 0.02, r - 0.02, 12, iron)
      for (let i = 0; i < 8; i++) {
        const a = (i / 8) * Math.PI * 2 + y, c = FOILS[(n++ * 3 + i) % FOILS.length], u = [Math.cos(a), Math.sin(a)], v = [-u[1], u[0]], w = 0.095
        // Each hangs flat to the rack, leaning out a little at the foot.
        const at = (s: number, h: number, out: number): [number, number, number] => [u[0] * (r + out) + v[0] * s * w, y + h, u[1] * (r + out) + v[1] * s * w]
        const face = (s0: number, s1: number, h0: number, h1: number, out: number, f: typeof c) => m.quad(at(s1, h0, out + 0.03 * (1 - h0 / 0.36)), at(s0, h0, out + 0.03 * (1 - h0 / 0.36)), at(s0, h1, out), at(s1, h1, out), f)
        face(-1, 1, 0, 0.36, 0, c); face(-1, 1, 0.31, 0.36, 0.006, lit(c, 1.35)); face(-0.62, 0.62, 0.11, 0.24, 0.008, lit(c, 0.6)); face(-0.35, 0.35, 0.04, 0.08, 0.008, hex('#fff1c4'))
      }
    }
    return m
  },
}
