import { Model } from './models.ts'
import { hex, lit } from './pixels.ts'
import { rng } from '../world/rng.ts'

const CLAY = hex('#a8683f'), DARK = hex('#2a1526'), BONE = hex('#f1e2bc'), GLOW = hex('#ffb84a'), SHELL = hex('#8d4a86')

/** The hive from outside: a hill of clay in rings, with a mouth to the south and windows that shine. Its lid is by itself (render/shows/hive.ts). */
export function hillModel(): Model {
  const m = new Model(), r = rng(5)
  for (const [y, up, a, b, t] of [[0, 0.55, 1.62, 1.5, 0.82], [0.55, 0.5, 1.46, 1.26, 0.94], [1.05, 0.5, 1.2, 0.98, 1], [1.55, 0.45, 0.94, 0.72, 1.08]]) { m.tube([0, y, 0], [0, y + up, 0], a, b, 11, lit(CLAY, t)); m.tube([0, y + up - 0.06, 0], [0, y + up, 0], b + 0.08, b + 0.05, 11, lit(CLAY, t * 0.72)) }
  m.tube([0, 1.98, 0], [0, 2.02, 0], 0.6, 0.6, 11, DARK)
  // The way in, between two scythes.
  m.box(-0.42, 0, 1.2, 0.84, 1.02, 0.4, DARK); m.box(-0.3, 0.06, 1.57, 0.6, 0.72, 0.05, lit(GLOW, 0.5), 'glow')
  for (const s of [-1, 1]) { m.tube([s * 0.62, 0, 1.6], [s * 0.72, 0.75, 1.72], 0.13, 0.1, 7, SHELL); m.tube([s * 0.72, 0.75, 1.72], [s * 0.08, 1.38, 1.78], 0.11, 0.015, 7, BONE) }
  for (const [a, y, q] of [[-0.9, 0.8, 1.4], [0.95, 0.85, 1.4], [-0.35, 1.32, 1.14], [0.5, 1.36, 1.12], [1.5, 1.3, 1.12], [-1.5, 1.28, 1.14]]) m.soft(Math.sin(a) * q, y, Math.cos(a) * q, 0.1, 0.13, 0.1, GLOW, r)
  for (let i = 0; i < 9; i++) { const a = i * 0.7 + 1.1; if (Math.cos(a) > 0.6) continue; m.soft(Math.sin(a) * 1.75, 0.12, Math.cos(a) * 1.75, 0.2 + r() * 0.12, 0.2, 0.2, lit(CLAY, 0.7 + r() * 0.3), r, 0.3) }
  return m
}
/** Its lid: a shell with a knob on it, lying on the ground at its rim. */
export function lidModel(): Model {
  const m = new Model(), r = rng(8)
  m.tube([0, 0, 0], [0, 0.1, 0], 0.76, 0.74, 11, lit(SHELL, 0.8)); m.soft(0, 0.12, 0, 0.7, 0.3, 0.7, SHELL, r); m.soft(0, 0.5, 0, 0.13, 0.15, 0.13, BONE, r)
  for (let i = 0; i < 6; i++) { const a = (i / 6) * 6.283; m.tube([Math.cos(a) * 0.66, 0.1, Math.sin(a) * 0.66], [Math.cos(a) * 0.14, 0.45, Math.sin(a) * 0.14], 0.045, 0.03, 5, BONE) }
  return m
}
