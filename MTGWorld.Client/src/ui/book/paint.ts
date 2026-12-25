import { type BeastView, paintBeast } from '../../art/bestiary.ts'
import { MOODS } from '../../art/palette.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../art/pixels.ts'
import { rng } from '../../world/rng.ts'

// What the book is made of, painted like everything else, and kept as pictures for the page's style to use.

const made = new Map<string, { url: string; w: number; h: number }>()
function picture(key: string, paint: () => Pixels) {
  let p = made.get(key)
  if (!p) { const px = paint(); made.set(key, (p = { url: px.canvas().toDataURL(), w: px.w, h: px.h })) }
  return p
}

/** A square of something with a grain, whose edges meet: each pixel is a little lighter or darker, and here and there a fiber runs. */
const grain = (key: string, base: string, by: number, fibers: number, fiber: string) => picture(key, () => {
  const n = 192, p = new Pixels(n, n), r = rng(41), c = hex(base), f = hex(fiber)
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) p.set(x, y, lit(c, 1 + (Math.floor(r() * 4) - 1.5) * by))
  for (let i = 0; i < fibers; i++) {
    let x = r() * n, y = r() * n
    const a = r() * Math.PI, long = 3 + r() * 5
    for (let k = 0; k < long; k++) { p.set((x + n) % n, (y + n) % n, mix(c, f, 0.35 + r() * 0.2)); x += Math.cos(a); y += Math.sin(a) }
  }
  return p
}).url
export const paper = () => grain('paper', '#f0e4c8', 0.011, 34, '#d8c197')
export const leather = () => grain('leather', '#5c3424', 0.045, 600, '#2f1a14')

/** A creature by itself, as it stands or walks. */
export const beastPicture = (look: string, view: BeastView = 'front', step = 0) => picture(`${look}/${view}/${step}`, () => paintBeast(look, view, step))

const W = 150, H = 88
/** The land a creature lives in, as one might paint it from a stool: sky, two rows of hills, and the ground it stands on. */
export const landscape = (region: number) => picture(`land/${region}`, () => {
  const m = MOODS[region] ?? MOODS[0], p = new Pixels(W, H), r = rng(600 + region), foot = H - 24, sky = m.sky, fog = hexed(m.fog)
  // The sky pales toward the hills in steps that are broken up, as washes are.
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const t = Math.min(1, (y + ((x * 7 + y * 5) % 4) * 1.6) / foot), s = Math.round(t * 5) / 5; p.set(x, y, mix(mix(sky, [255, 255, 255], 0.15), mix(fog, [255, 250, 232], 0.45), s)) }
  for (const [up, much, c] of [[22, 9, mix(m.leaf, fog, 0.72)], [9, 7, mix(m.leaf, fog, 0.42)]] as [number, number, RGB][]) {
    const a = r() * 9, b = r() * 9
    for (let x = 0; x < W; x++) { const top = Math.round(foot - up - Math.sin(x / 17 + a) * much * 0.7 - Math.sin(x / 7.3 + b) * much * 0.3); for (let y = top; y < H; y++) p.set(x, y, y === top ? lit(c, 1.12) : c) }
  }
  for (let y = foot; y < H; y++) for (let x = 0; x < W; x++) { const t = r(); p.set(x, y, lit(m.ground[t < 0.18 ? 0 : t > 0.86 ? 2 : 1], 1 - (y - foot) * 0.004)) }
  for (let i = 0; i < 46; i++) { const x = r() * W, y = foot + r() * r() * 22; for (let k = 0; k < 3; k++) p.set(x + (k - 1), y - (k === 1 ? 1 : 0), mix(m.leaf, m.ground[0], 0.4)) }
  return p
}).url
const hexed = (c: RGB | string): RGB => (typeof c === 'string' ? hex(c) : c)
