import { Model } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import { hex, lit, mix } from '../pixels.ts'

const WOOD = hex('#7a5136'), DARK = hex('#45302a'), IRON = hex('#8e98a8'), STEEL = hex('#c9d3dc'), BRASS = hex('#d9a441'), INK = hex('#2b2233'), CREAM = hex('#f3e6c4'), LEATHER = hex('#9a5f38')

/** The outfitter's cart: weapons and shields hung up behind the counter, a helm and a few things that glow on it, a suit of armor beside it, and a great shield on the roof. */
export function outfitterModel(region: number): Model {
  const m = new Model(), own = hex(COLOR_ACCENT[region] ?? '#b98adf'), cloth = mix(own, hex('#3f4f73'), 0.5)
  /** A sword or a staff, upright. */
  const blade = (x: number, y: number, z: number, long: number) => { m.box(x - 0.025, y + 0.2, z, 0.05, long, 0.025, STEEL); m.box(x - 0.09, y + 0.17, z - 0.01, 0.18, 0.04, 0.045, BRASS); m.box(x - 0.02, y, z, 0.04, 0.17, 0.03, LEATHER) }
  const shield = (x: number, y: number, z: number, r: number, c = cloth) => { m.tube([x, y, z], [x, y, z + 0.05], r, r, 14, IRON); m.tube([x, y, z + 0.045], [x, y, z + 0.07], r * 0.82, r * 0.82, 14, c); m.tube([x, y, z + 0.065], [x, y, z + 0.12], r * 0.26, r * 0.14, 10, BRASS) }
  // The cart, on wheels.
  m.box(-1.25, 0.32, -0.3, 2.5, 0.5, 0.75, WOOD); m.box(-1.32, 0.8, -0.36, 2.64, 0.08, 0.88, lit(WOOD, 1.25))
  for (let i = 0; i < 4; i++) m.box(-1.17 + i * 0.6, 0.39, 0.44, 0.52, 0.36, 0.03, lit(WOOD, 0.8))
  for (const x of [-0.85, 0.85]) { m.tube([x, 0.32, 0.48], [x, 0.32, 0.58], 0.32, 0.32, 12, DARK); m.tube([x, 0.32, 0.57], [x, 0.32, 0.62], 0.22, 0.22, 12, WOOD); m.tube([x, 0.32, 0.61], [x, 0.32, 0.66], 0.07, 0.07, 8, IRON) }
  // Posts, and the board that things hang on.
  for (const x of [-1.22, 1.14]) { m.box(x, 0.88, -0.32, 0.08, 1.5, 0.08, DARK); m.box(x, 0.88, -0.02, 0.08, 1.35, 0.08, DARK) }
  m.box(-1.2, 0.88, -0.36, 2.4, 1.3, 0.05, lit(WOOD, 0.62))
  blade(-0.96, 1.02, -0.29, 0.72); blade(-0.7, 1.08, -0.29, 0.56); shield(-0.22, 1.5, -0.3, 0.28); shield(0.94, 1.46, -0.3, 0.21, hex('#a8433a'))
  // An axe, and a bow with its string.
  m.box(0.3, 1.02, -0.29, 0.045, 0.86, 0.03, LEATHER); m.box(0.17, 1.62, -0.3, 0.13, 0.24, 0.04, STEEL); m.box(0.345, 1.66, -0.3, 0.1, 0.16, 0.04, STEEL)
  m.tube([0.58, 1.06, -0.27], [0.68, 1.46, -0.27], 0.02, 0.025, 6, LEATHER); m.tube([0.68, 1.46, -0.27], [0.58, 1.86, -0.27], 0.025, 0.02, 6, LEATHER); m.tube([0.58, 1.06, -0.27], [0.58, 1.86, -0.27], 0.007, 0.007, 4, CREAM)
  // On the counter: a helm, a goblet, an orb on its stand, and a box of rings.
  m.tube([-0.85, 0.88, 0.14], [-0.85, 1.06, 0.14], 0.17, 0.17, 12, STEEL); m.tube([-0.85, 1.06, 0.14], [-0.85, 1.2, 0.14], 0.17, 0.05, 12, STEEL); m.box(-0.96, 0.98, 0.3, 0.22, 0.035, 0.02, INK); m.box(-0.865, 0.88, 0.3, 0.03, 0.2, 0.03, BRASS)
  m.tube([-0.38, 0.88, 0.2], [-0.38, 0.99, 0.2], 0.08, 0.03, 10, BRASS); m.tube([-0.38, 0.99, 0.2], [-0.38, 1.13, 0.2], 0.05, 0.1, 10, BRASS)
  m.tube([0.1, 0.88, 0.14], [0.1, 0.95, 0.14], 0.11, 0.07, 10, DARK); for (const [y, a, b] of [[0.94, 0.06, 0.12], [1.0, 0.12, 0.12], [1.08, 0.12, 0.05]] as const) m.tube([0.1, y, 0.14], [0.1, y + 0.08, 0.14], a, b, 12, hex('#8fd4ef'), 'glow')
  m.box(0.45, 0.88, 0.08, 0.34, 0.1, 0.24, LEATHER); m.box(0.48, 0.97, 0.11, 0.28, 0.02, 0.18, hex('#6b2f4a')); for (const x of [0.53, 0.62, 0.71]) m.box(x, 0.985, 0.18, 0.035, 0.03, 0.035, x === 0.62 ? hex('#ff8f6a') : BRASS, x === 0.62 ? 'glow' : undefined)
  // The awning, which stands well back: one looks down on the cart, and is to see what is on it.
  for (let i = 0; i < 8; i++) {
    const x = -1.4 + i * 0.35, X = x + 0.35, c = i % 2 ? CREAM : cloth
    m.quad([x, 2.24, 0.06], [X, 2.24, 0.06], [X, 2.44, -0.44], [x, 2.44, -0.44], c); m.quad([X, 2.22, 0.06], [x, 2.22, 0.06], [x, 2.42, -0.44], [X, 2.42, -0.44], lit(c, 0.6))
    m.box(x, 2.1, 0.05, 0.35, 0.15, 0.03, lit(c, 0.92))
  }
  // More of it hangs on the front.
  shield(-0.42, 0.55, 0.47, 0.24, hex('#a8433a')); shield(0.42, 0.55, 0.47, 0.24)
  m.tube([-0.16, 0.36, 0.5], [0.14, 0.76, 0.5], 0.03, 0.018, 6, STEEL); m.tube([0.16, 0.36, 0.5], [-0.14, 0.76, 0.5], 0.03, 0.018, 6, STEEL)
  // The sign on the roof: a shield, and two swords crossed behind it.
  for (const d of [-1, 1]) { m.tube([d * 0.5, 2.36, -0.2], [-d * 0.36, 3.06, -0.2], 0.035, 0.02, 6, STEEL); m.tube([d * 0.62, 2.62, -0.2], [d * 0.36, 2.34, -0.2], 0.025, 0.025, 6, BRASS) }
  m.box(-0.28, 2.6, -0.14, 0.56, 0.3, 0.07, IRON); m.tri([-0.28, 2.6, -0.07], [0, 2.26, -0.09], [0.28, 2.6, -0.07], IRON); m.box(-0.22, 2.62, -0.08, 0.44, 0.23, 0.03, own); m.tri([-0.22, 2.62, -0.05], [0, 2.34, -0.06], [0.22, 2.62, -0.05], own); m.box(-0.03, 2.42, -0.055, 0.06, 0.4, 0.02, CREAM)
  return m
}
