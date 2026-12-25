import { rng } from '../world/rng.ts'
import { COLOR_ACCENT } from './palette.ts'
import { hex, lit, mix, Pixels } from './pixels.ts'

/** The scarecrow face to face, and Martin on his arm, who looks about: beat is whichever of the four pictures of that it is. */
export function paintScarecrow(region: number, beat: number): Pixels {
  const p = new Pixels(58, 62), r = rng(4), coat = mix(hex('#7a5a8a'), hex(COLOR_ACCENT[region] ?? '#b98adf'), 0.35), dark = lit(coat, 0.72), straw = hex('#e0bd62'), sack = hex('#dcc394'), wood = hex('#6b4a32'), ink = hex('#2a1f2c'), crow = hex('#35324a')
  const wisp = (x: number, y: number, a: number, long: number) => p.line(x, y, x + Math.cos(a) * long, y + Math.sin(a) * long, lit(straw, 0.72 + r() * 0.5))
  p.rect(27, 40, 4, 22, x => (x > 29 ? lit(wood, 0.75) : wood)); p.rect(2, 27, 54, 2, wood)
  for (let i = 0; i < 9; i++) { wisp(7, 26 + (i % 5), Math.PI + (r() - 0.5) * 1.5, 3 + r() * 4); wisp(50, 26 + (i % 5), (r() - 0.5) * 1.5, 3 + r() * 4) }
  // Sleeves, coat, a tie somebody thought he should have, and patches.
  p.poly([[20, 23], [7, 24], [7, 32], [20, 33]], (_, y) => (y > 29 ? dark : coat)); p.poly([[38, 23], [51, 24], [51, 32], [38, 33]], (_, y) => (y > 29 ? dark : coat))
  p.poly([[20, 22], [38, 22], [40, 48], [18, 48]], x => (x > 33 ? dark : coat)); for (let i = 0; i < 16; i++) wisp(18 + i * 1.4, 47, 1.57 + (r() - 0.5) * 0.8, 3 + r() * 5)
  p.line(29, 25, 29, 47, dark); p.rect(20, 39, 19, 2, hex('#c89a5e')); p.poly([[29, 24], [31, 27], [29.5, 36], [27, 27]], hex('#c8573f')); p.rect(21, 42, 5, 5, hex('#5f9a4c')); p.rect(33, 32, 5, 4, hex('#d08a3c')); for (const [x, y] of [[21, 41], [25, 47], [33, 31], [37, 36]]) p.set(x, y, sack)
  // The face: one eye is a button. The other one is another button.
  p.ellipse(29, 15, 8, 8.5, x => (x > 33 ? lit(sack, 0.82) : sack)); for (let i = 0; i < 7; i++) wisp(23 + i * 2, 22, 1.57 + (r() - 0.5), 2)
  p.ellipse(26, 14, 2, 2, ink); p.ellipse(32.5, 14.5, 1.6, 1.6, hex('#4d6fae')); p.set(25, 13, sack); p.poly([[29, 15.5], [31, 18], [28, 18]], hex('#d8763f'))
  for (let i = 0; i < 9; i++) { const y = 19.5 + Math.sin((i / 8) * Math.PI) * 1.6; p.set(25 + i, y, ink); if (i % 2) { p.set(25 + i, y - 1, ink); p.set(25 + i, y + 1, ink) } }
  p.rect(16, 7, 26, 2, straw); p.rect(17, 9, 24, 1, lit(straw, 0.7)); p.poly([[21, 8], [24, -1], [32, 1], [37, 8]], x => (x > 32 ? lit(straw, 0.8) : straw)); p.rect(21, 5, 15, 2, hex('#c8573f')); wisp(33, 1, -1, 4)
  // Martin.
  const up = beat === 2 ? -1 : 0, left = beat === 1 || beat === 2
  p.ellipse(12, 20 + up, 4.5, 3.4, crow); p.poly([[8, 19 + up], [3, 22 + up], [9, 22 + up]], lit(crow, 0.7)); p.ellipse(left ? 11 : 15, 15.5 + up, 2.6, 2.6, lit(crow, 1.12)); p.poly(left ? [[9, 14 + up], [5, 16 + up], [9, 17 + up]] : [[17, 14 + up], [21, 16 + up], [17, 17 + up]], hex('#e0a03c'))
  if (beat !== 3) p.set(left ? 10 : 16, 14 + up, hex('#ffffff'))
  p.rect(11, 23, 1, 2 + up, hex('#e0a03c')); p.rect(13, 23, 1, 2 + up, hex('#e0a03c'))
  return p.outline(0.35)
}
