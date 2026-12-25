import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { hex, lit } from '../pixels.ts'
import type { PieceArt } from './index.ts'

const GILT = hex('#d9a845'), WOOD = hex('#7a5236'), RED = hex('#9c3a3f')
/** How wide and high a picture is in its frame, and how far up it hangs. */
export const PICTURE = { w: 2.05, h: 1.5, up: 0.98 }

/** A gilt frame, with its back to the wall behind it: whatever is in it is hung there by whoever draws it. */
export function frameOn(m: Model, w: number, h: number, up: number, z = 0) {
  const b = 0.13
  for (const [x, y, u, v] of [[-w / 2 - b, up + h, w + b * 2, b], [-w / 2 - b, up - b, w + b * 2, b], [-w / 2 - b, up, b, h], [w / 2, up, b, h]]) m.box(x, y, z, u, v, 0.12, GILT)
  for (const s of [-1, 1]) for (const y of [up - b / 2, up + h + b / 2]) m.box(s * (w / 2 + b / 2) - 0.11, y - 0.11, z - 0.01, 0.22, 0.22, 0.17, lit(GILT, 1.18))
  m.box(-0.16, up + h + b - 0.02, z, 0.32, 0.1, 0.13, lit(GILT, 1.18))
}

export const GALLERY: PieceArt[] = [
  { piece: 'fern', model: () => {
    const m = new Model(), r = rng(129), green = hex('#5f9a48'); m.box(-0.26, 0, -0.26, 0.52, 0.36, 0.52, hex('#9a6a42')); m.box(-0.22, 0.36, -0.22, 0.44, 0.02, 0.44, hex('#4a3226'))
    for (let i = 0; i < 12; i++) { const a = i * 2.4, d = 0.24 + (i % 3) * 0.05, y = 0.72 + (i % 4) * 0.12; m.tube([0, 0.36, 0], [Math.cos(a) * d, y + 0.02, Math.sin(a) * d], 0.03, 0.005, 4, lit(green, 0.8 + r() * 0.4)); m.soft(Math.cos(a) * d, y, Math.sin(a) * d, 0.1, 0.05, 0.1, lit(green, 0.85 + r() * 0.35), r, 0.1) }
    return m } },
  { piece: 'painting', model: () => {
    const m = new Model(), { w, h, up } = PICTURE
    frameOn(m, w, h, up, 0.05)
    m.box(-0.3, up - 0.32, 0.05, 0.6, 0.12, 0.03, hex('#c9b26a')); m.box(-0.24, up - 0.27, 0.075, 0.48, 0.02, 0.01, hex('#4a3a2a'))
    // The mark that so many shoes have left on the wall.
    for (const [x, y] of [[-0.5, 0.42], [0.35, 0.5], [0.6, 0.35]]) m.box(x, y, 0.05, 0.09, 0.16, 0.012, hex('#3a2a24'))
    return m
  } },
  { piece: 'bench', model: () => { const m = new Model(); m.box(-0.9, 0.3, -0.22, 1.8, 0.14, 0.44, RED); m.box(-0.92, 0.24, -0.24, 1.84, 0.07, 0.48, WOOD); for (const x of [-0.8, 0.68]) for (const z of [-0.18, 0.08]) m.box(x, 0, z, 0.12, 0.25, 0.1, lit(WOOD, 0.8)); return m } },
  { piece: 'please', model: () => {
    const m = new Model()
    m.tube([0, 0, 0], [0, 0.06, 0], 0.24, 0.2, 10, hex('#8a6a3a')); m.tube([0, 0.05, 0], [0, 0.95, 0], 0.03, 0.03, 6, GILT)
    m.box(-0.36, 0.8, -0.02, 0.72, 0.52, 0.05, GILT); m.box(-0.32, 0.84, 0.02, 0.64, 0.44, 0.02, hex('#f4ecd8'))
    for (const [y, w, c] of [[1.18, 0.4, '#a8322f'], [1.1, 0.52, '#a8322f'], [1.02, 0.46, '#a8322f'], [0.92, 0.3, '#5a4a4a']] as const) m.box(-w / 2, y, 0.035, w, 0.04, 0.012, hex(c))
    return m
  } },
  { piece: 'attendant', model: () => {
    const m = new Model(), coat = hex('#3f4a72')
    for (const x of [-0.24, 0.18]) for (const z of [-0.24, 0.18]) m.box(x, 0, z, 0.06, 0.44, 0.06, WOOD)
    m.box(-0.28, 0.44, -0.28, 0.56, 0.07, 0.56, lit(WOOD, 1.1)); m.box(-0.28, 0.5, -0.28, 0.06, 0.62, 0.06, WOOD); m.box(0.22, 0.5, -0.28, 0.06, 0.62, 0.06, WOOD); m.box(-0.28, 0.92, -0.28, 0.56, 0.18, 0.06, WOOD)
    // The coat over the back of it, with the buttons still done up, the cap on the seat, and the tea on the floor.
    m.box(-0.33, 0.56, -0.2, 0.66, 0.58, 0.08, coat); m.box(-0.35, 1.08, -0.32, 0.7, 0.08, 0.22, lit(coat, 1.15)); for (const y of [0.66, 0.8, 0.94]) m.box(-0.03, y, -0.13, 0.06, 0.06, 0.03, GILT)
    m.tube([0, 0.51, 0.08], [0, 0.64, 0.08], 0.17, 0.2, 9, coat); m.box(-0.16, 0.51, 0.18, 0.32, 0.03, 0.14, hex('#22243a')); m.box(-0.04, 0.55, 0.25, 0.08, 0.07, 0.03, GILT)
    m.tube([-0.48, 0, 0.25], [-0.48, 0.02, 0.25], 0.13, 0.15, 9, hex('#f0ece0')); m.tube([-0.48, 0.02, 0.25], [-0.48, 0.13, 0.25], 0.06, 0.09, 9, hex('#f0ece0')); m.tube([-0.48, 0.115, 0.25], [-0.48, 0.12, 0.25], 0.075, 0.075, 9, hex('#a0622f'))
    // Shoes, side by side.
    for (const x of [0.34, 0.47]) m.box(x, 0, 0.1, 0.1, 0.09, 0.26, hex('#2a2028'))
    return m
  } },
]
