import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import { hex, lit, mix } from '../pixels.ts'

/** A scarecrow with his arms held out, and on one of them Martin, a crow, who isn't scared. */
export function scarecrowModel(region: number): Model {
  const m = new Model(), r = rng(12), straw = hex('#e0bd62'), coat = mix(hex('#7a5a8a'), hex(COLOR_ACCENT[region] ?? '#b98adf'), 0.35), wood = hex('#6b4a32'), sack = hex('#d9bd8c'), ink = hex('#2a1f2c'), crow = hex('#2c2a3c')
  m.box(-0.05, 0, -0.05, 0.1, 1.5, 0.1, wood); m.box(-0.86, 1.16, -0.045, 1.72, 0.09, 0.09, wood)
  // The coat, the sleeves, a patch, and straw out of every end of it.
  m.tube([0, 0.5, 0], [0, 1.3, 0], 0.34, 0.2, 9, coat); m.tube([0, 1.2, 0], [-0.68, 1.2, 0], 0.15, 0.13, 7, coat); m.tube([0, 1.2, 0], [0.68, 1.2, 0], 0.15, 0.13, 7, lit(coat, 0.92))
  m.box(-0.2, 0.7, 0.27, 0.15, 0.15, 0.03, hex('#c8573f')); m.box(0.06, 0.92, 0.23, 0.13, 0.12, 0.03, hex('#5f9a4c')); m.box(-0.24, 0.98, 0.19, 0.46, 0.05, 0.06, hex('#c89a5e'))
  for (const s of [-1, 1]) for (let i = 0; i < 6; i++) m.tube([s * 0.64, 1.2, 0], [s * (0.86 + r() * 0.08), 1.2 + (r() - 0.55) * 0.32, (r() - 0.5) * 0.3], 0.03, 0, 4, lit(straw, 0.85 + r() * 0.3))
  for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.28; m.tube([Math.cos(a) * 0.26, 0.54, Math.sin(a) * 0.26], [Math.cos(a) * 0.4, 0.28 + r() * 0.1, Math.sin(a) * 0.4], 0.035, 0, 4, lit(straw, 0.8 + r() * 0.35)) }
  // A face somebody painted who had once been told about faces.
  m.soft(0, 1.55, 0, 0.23, 0.25, 0.21, sack, r)
  m.box(-0.13, 1.57, 0.18, 0.06, 0.08, 0.04, ink); m.box(0.06, 1.6, 0.18, 0.08, 0.05, 0.04, ink); for (let i = 0; i < 5; i++) m.box(-0.12 + i * 0.05, 1.46 - Math.sin((i / 4) * Math.PI) * 0.03, 0.18, 0.03, 0.05, 0.035, ink)
  m.tube([0, 1.72, 0], [0, 1.75, 0], 0.4, 0.38, 10, straw); m.tube([0, 1.74, 0], [0.05, 2.02, -0.03], 0.22, 0.13, 9, straw); m.tube([0, 1.75, 0], [0.01, 1.8, 0], 0.228, 0.215, 9, hex('#c8573f'))
  // Martin.
  m.soft(-0.5, 1.45, 0, 0.17, 0.12, 0.11, crow, r); m.soft(-0.38, 1.58, 0.02, 0.09, 0.09, 0.085, lit(crow, 1.15), r); m.tube([-0.31, 1.57, 0.04], [-0.17, 1.54, 0.07], 0.035, 0, 5, hex('#e0a03c')); m.box(-0.36, 1.6, 0.09, 0.03, 0.03, 0.02, hex('#ffffff')); m.tube([-0.62, 1.46, 0], [-0.84, 1.4, 0], 0.06, 0.02, 4, crow); m.box(-0.5, 1.28, 0, 0.02, 0.08, 0.02, hex('#e0a03c')); m.box(-0.44, 1.28, 0.03, 0.02, 0.08, 0.02, hex('#e0a03c'))
  return m
}
