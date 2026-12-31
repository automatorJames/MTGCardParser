import { Model } from '../models.ts'
import { hex, lit, type RGB } from '../pixels.ts'
import { disc, INK, letters, long, type V3 } from '../stores/kit.ts'

// What the makers of odd centerpieces share, out on the squares (boasts.ts) and in the shops (stores/rings.ts, stores/odds): parts that move, and the shapes they are made of.

const WHITE = hex('#fbf6ea'), TAU = Math.PI * 2

/** As much of a thing in three dimensions as whatever moves needs. */
export interface Loose { position: { x: number; y: number; z: number }; rotation: { x: number; y: number; z: number }; scale: { x: number; y: number; z: number; set(x: number, y: number, z: number): unknown; setScalar(k: number): unknown }; visible: boolean }
export interface Part { model: Model; at: V3; move(o: Loose, t: number): void; /** To be seen through: how little. */ clear?: number }

export const made = (paint: (m: Model) => void): Model => { const m = new Model(); paint(m); return m }
export const part = (at: V3, paint: (m: Model) => void, move: Part['move'], clear?: number): Part => ({ model: made(paint), at, move, clear })
/** A round step to stand on. */
export const plinth = (m: Model, k: number, h: number, c: RGB, sides = 16) => { m.tube([0, 0, 0], [0, h, 0], k, k * 0.97, sides, c, 'brick'); m.tube([0, h, 0], [0, h + 0.06, 0], k * 1.03, k * 1.03, sides, lit(c, 1.12)) }
/** An eye that looks south. */
export const eye = (m: Model, x: number, y: number, z: number, k: number, iris: RGB = INK) => { disc(m, x, y, z, k, WHITE, undefined, 12); disc(m, x, y, z + k * 0.08, k * 0.62, iris, undefined, 10); disc(m, x + k * 0.22, y + k * 0.24, z + k * 0.16, k * 0.2, WHITE, 'glow', 6) }
export const hoop = (m: Model, x: number, y: number, z: number, k: number, thick: number, c: RGB, flat = false, n = 16) => { for (let i = 0; i < n; i++) { const p = (j: number): V3 => { const a = (j / n) * TAU; return flat ? [x + Math.cos(a) * k, y, z + Math.sin(a) * k] : [x + Math.cos(a) * k, y + Math.sin(a) * k, z] }; m.tube(p(i), p(i + 1), thick, thick, 5, c) } }
/** Something round, told as how wide at how high. */
export const turned = (m: Model, line: [number, number][], c: RGB, sides = 14, x = 0, z = 0) => { for (let i = 1; i < line.length; i++) m.tube([x, line[i - 1][1], z], [x, line[i][1], z], line[i - 1][0], line[i][0], sides, lit(c, i % 2 ? 1 : 1.03)) }
/** A wheel with teeth, that faces south. */
export const wheel = (m: Model, k: number, deep: number, teeth: number, c: RGB, hub: RGB) => {
  hoop(m, 0, 0, 0, k, deep * 0.8, c, false, 20); for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU; m.tube([0, 0, 0], [Math.cos(a) * k, Math.sin(a) * k, 0], deep * 0.5, deep * 0.4, 5, lit(c, 0.92)) } m.tube([0, 0, -deep], [0, 0, deep * 1.5], k * 0.18, k * 0.18, 10, hub)
  for (let i = 0; i < teeth; i++) { const a = (i / teeth) * TAU, u: V3 = [Math.cos(a), Math.sin(a), 0]; m.tube([u[0] * k, u[1] * k, 0], [u[0] * (k + deep * 1.9), u[1] * (k + deep * 1.9), 0], deep * 0.95, deep * 0.6, 4, lit(c, 1.08), 'plain', Math.PI / 4) }
}
/** Puffs that go up one after another, growing, and are gone. */
export const puffs = (n: number, at: V3, up: number, k: number, c: RGB, time = 3, drift = 0.3): Part[] => Array.from({ length: n }, (_, i) => part(at, m => m.soft(0, 0, 0, k, k * 0.85, k, c, () => 0.5), (o, t) => { const u = (t / time + i / n) % 1; o.position.y += u * up; o.position.x += Math.sin(t * 0.7 + i * 2) * drift * u; o.scale.setScalar(0.25 + Math.sin(Math.min(1, u * 1.15) * Math.PI) * 0.95) }))
/** A strip with words on it, by its middle. */
export const boardOf = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB, ink: RGB) => { const w = long(text, k); m.box(x - w / 2 - k * 2, y, z, w + k * 4, k * 9, 0.02, c); letters(m, text, x - w / 2, y + k * 2, z + 0.024, k, ink) }
