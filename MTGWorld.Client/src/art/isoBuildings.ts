import { hash2 } from '../world/rng.ts'
import { type Fill, hex, lit, Pixels, type RGB } from './pixels.ts'
import { BUILD } from './palette.ts'
import type { Sprite } from './plants.ts'

// Buildings for the flat style, painted straight into the 2:1 projection: a tile is 32 by 16 pixels, heights are pixels.

type P2 = [number, number]

class Iso {
  readonly p: Pixels
  private readonly ox: number
  private readonly oy: number
  constructor(w: number, h: number, ox: number, oy: number) { this.p = new Pixels(w, h); this.ox = ox; this.oy = oy }
  at = (x: number, y: number, z: number): P2 => [this.ox + (x - y) * 16, this.oy + (x + y) * 8 - z]

  brick = (c: RGB, f: number): Fill => (x, y) =>
    y % 4 === 0 || (x + (Math.floor(y / 4) % 2) * 4) % 8 === 0 ? lit(c, f * 0.86) : hash2(x >> 2, y >> 2, 3) > 0.85 ? lit(c, f * 1.07) : lit(c, f)
  plain = (c: RGB, f: number): Fill => (x, y) => (hash2(x, y, 1) > 0.9 ? lit(c, f * 0.93) : lit(c, f))
  shingle = (c: RGB, f: number): Fill => (x, y) => (y % 3 === 0 || (x + y) % 6 === 0 ? lit(c, f * 0.82) : lit(c, f))

  box(x: number, y: number, w: number, d: number, z: number, h: number, c: RGB, kind: 'brick' | 'plain' = 'plain') {
    const { at } = this
    this.p.poly([at(x, y + d, z), at(x + w, y + d, z), at(x + w, y + d, z + h), at(x, y + d, z + h)], this[kind](c, 1))
    this.p.poly([at(x + w, y + d, z), at(x + w, y, z), at(x + w, y, z + h), at(x + w, y + d, z + h)], this[kind](c, 0.7))
    this.p.poly([at(x, y, z + h), at(x + w, y, z + h), at(x + w, y + d, z + h), at(x, y + d, z + h)], this.plain(c, 1.16))
  }

  gable(x: number, y: number, w: number, d: number, z: number, rise: number, roof: RGB, wall: RGB) {
    const { at } = this, o = 0.14, m = y + d / 2
    this.p.poly([at(x + w, y + d, z), at(x + w, y, z), at(x + w, m, z + rise)], this.plain(wall, 0.7))
    this.p.poly([at(x - o, y - o, z - 2), at(x + w + o, y - o, z - 2), at(x + w + o, m, z + rise), at(x - o, m, z + rise)], this.shingle(roof, 0.7))
    this.p.poly([at(x - o, y + d + o, z - 2), at(x + w + o, y + d + o, z - 2), at(x + w + o, m, z + rise), at(x - o, m, z + rise)], this.shingle(roof, 1.08))
  }

  spire(x: number, y: number, w: number, d: number, z: number, rise: number, c: RGB) {
    const { at } = this, o = 0.1, tip = at(x + w / 2, y + d / 2, z + rise)
    const a = at(x - o, y + d + o, z), b = at(x + w + o, y + d + o, z), e = at(x + w + o, y - o, z)
    this.p.poly([a, b, tip], this.shingle(c, 1.1))
    this.p.poly([b, e, tip], this.shingle(c, 0.7))
  }

  battlement(x: number, y: number, w: number, d: number, z: number, c: RGB) {
    for (let i = 0; i < w * 4; i += 2) this.box(x + i / 4, y + d - 0.15, 0.25, 0.15, z, 4, c)
    for (let i = 0; i < d * 4; i += 2) this.box(x + w - 0.15, y + i / 4, 0.15, 0.25, z, 4, c)
  }

  /** An opening in the south wall, or the east. */
  hole(x: number, y: number, z: number, w: number, h: number, c: RGB, east = false) {
    const { at } = this
    this.p.poly(east ? [at(x, y + w, z), at(x, y, z), at(x, y, z + h), at(x, y + w, z + h)] : [at(x, y, z), at(x + w, y, z), at(x + w, y, z + h), at(x, y, z + h)], c)
  }

  flag(x: number, y: number, z: number, c: RGB) {
    const [u, v] = this.at(x, y, z)
    this.p.rect(Math.round(u), Math.round(v) - 10, 1, 10, hex('#4a3a30'))
    this.p.poly([[u + 1, v - 10], [u + 9, v - 7], [u + 1, v - 4]], c)
  }
}

const cache = new Map<string, Sprite>()
const keep = (key: string, make: () => Sprite) => {
  let s = cache.get(key)
  if (!s) cache.set(key, (s = make()))
  return s
}

const DARK = hex('#33263a')

/** A town on the overworld: a few small houses round a taller one. The anchor is the middle of its ground. */
export const townSprite = (region: number, v: number): Sprite => keep(`town${region}/${v > 0.5}`, () => {
  const c = BUILD[region], s = new Iso(110, 112, 55, 74)
  const hut = (x: number, y: number, w: number, d: number, h: number, rise: number, roof = c.roof) => {
    s.box(x, y, w, d, 0, h, c.wall)
    s.hole(x + w * 0.38, y + d, 0, w * 0.24, 6, DARK)
    s.hole(x + w, y + d * 0.35, 4, d * 0.3, 4, c.glow, true)
    s.gable(x, y, w, d, h, rise, roof, c.wall)
  }
  hut(-1.35, -1.3, 0.85, 0.8, 11, 9)
  hut(0.35, -1.35, 0.9, 0.8, 11, 9, lit(c.roof, 0.85))
  s.box(-0.45, -0.75, 0.85, 0.85, 0, 27, c.stone, 'brick')
  s.hole(-0.15, 0.1, 15, 0.24, 6, c.glow)
  s.hole(0.4, -0.45, 15, 0.24, 6, c.glow, true)
  s.spire(-0.45, -0.75, 0.85, 0.85, 27, 20, c.spire)
  s.flag(-0.02, -0.32, 46, c.spire)
  hut(-1.4, 0.25, 0.95, 0.8, 11, 9, lit(c.roof, v > 0.5 ? 1.12 : 0.92))
  hut(0.45, 0.2, 0.95, 0.85, 11, 9)
  return { pixels: s.p.outline(), ax: 55, ay: 74 }
})

export const keepSprite = (region: number): Sprite => keep(`keep${region}`, () => {
  const c = BUILD[region], s = new Iso(180, 214, 90, 158)
  const tower = (x: number, y: number, h: number, w = 0.95) => {
    s.box(x - w / 2, y - w / 2, w, w, 0, h, c.stone, 'brick')
    s.hole(x - 0.1, y + w / 2, h - 13, 0.2, 7, c.glow)
    s.hole(x + w / 2, y - 0.1, h - 13, 0.2, 7, c.glow, true)
    s.spire(x - w / 2, y - w / 2, w, w, h, region === 1 ? 34 : region === 3 ? 17 : 25, c.spire)
  }
  const tall = [0, 14, 8, -4, 4][region]
  tower(-1.8, -1.8, 46 + tall)
  s.box(-1.4, -2, 2.8, 0.4, 0, 26, c.stone, 'brick')
  s.box(-2, -1.4, 0.4, 2.8, 0, 26, c.stone, 'brick')
  tower(1.8, -1.8, 46)
  s.box(-1, -1, 2, 2, 0, 54 + tall, c.wall, 'brick')
  for (const z of [28, 42]) for (const u of [-0.6, 0, 0.45]) { s.hole(u, 1, z, 0.18, 7, c.glow); s.hole(1, u, z, 0.18, 7, c.glow, true) }
  s.battlement(-1, -1, 2, 2, 54 + tall, c.wall)
  s.box(-0.45, -0.45, 0.9, 0.9, 54 + tall, 20 + tall, c.stone, 'brick')
  s.spire(-0.45, -0.45, 0.9, 0.9, 74 + tall * 2, 30, c.spire)
  s.flag(0, 0, 103 + tall * 2, c.spire)
  tower(-1.8, 1.8, 46)
  s.box(-1.4, 1.6, 2.8, 0.4, 0, 26, c.stone, 'brick')
  s.box(1.6, -1.4, 0.4, 2.8, 0, 26, c.stone, 'brick')
  s.battlement(-1.4, 1.6, 2.8, 0.4, 26, c.stone)
  s.hole(-0.4, 2, 0, 0.8, 18, DARK)
  s.hole(-0.3, 2, 0, 0.6, 15, hex('#6b4a30'))
  tower(1.8, 1.8, 46)
  return { pixels: s.p.outline(), ax: 90, ay: 158 }
})

export const dungeonSprite = (region: number): Sprite => keep(`dungeon${region}`, () => {
  const c = BUILD[region], s = new Iso(70, 66, 35, 46), stone = lit(c.stone, 0.8)
  s.box(-0.85, -0.7, 1.7, 1.2, 0, 16, stone, 'brick')
  s.box(-0.6, -0.55, 1.2, 0.9, 16, 7, stone, 'brick')
  s.hole(-0.4, 0.5, 0, 0.8, 13, hex('#0f0a16'))
  s.hole(-0.2, 0.5, 2, 0.12, 3, c.glow); s.hole(0.1, 0.5, 2, 0.12, 3, c.glow)
  s.box(-0.85, 0.5, 0.25, 0.3, 0, 22, stone); s.box(0.6, 0.5, 0.25, 0.3, 0, 22, stone)
  return { pixels: s.p.outline(), ax: 35, ay: 46 }
})

/** A house in a town. The anchor is its north-west ground corner. */
export const houseSprite = (region: number, w: number, d: number, floors: number, v: number): Sprite =>
  keep(`house${region}/${w}/${d}/${floors}/${Math.floor(v * 3)}`, () => {
    const c = BUILD[region], h = floors * 24 + 6, ox = d * 16 + 8, oy = h + d * 8 + 26
    const s = new Iso((w + d) * 16 + 16, oy + (w + d) * 8 + 8, ox, oy)
    const wall = lit(c.wall, 0.94 + Math.floor(v * 3) * 0.06), roof = lit(c.roof, 0.9 + Math.floor(v * 3) * 0.12), b = 0.15
    s.box(b, b, w - 2 * b, d - 2 * b, 0, h, wall)
    s.box(b, b, w - 2 * b, d - 2 * b, 0, 5, c.stone, 'brick')
    const front = d - b, right = w - b
    for (let f = 0; f < floors; f++) {
      const z = f * 24 + 11
      // Beams between the floors.
      s.hole(b, front, f * 24 + 28, w - 2 * b, 2, c.trim); s.hole(right, b, f * 24 + 28, d - 2 * b, 2, c.trim, true)
      for (let i = 0; i < w; i++) {
        if (f === 0 && Math.abs(i + 0.5 - w / 2) < 0.8) continue
        s.hole(i + 0.27, front, z - 1, 0.46, 12, c.trim); s.hole(i + 0.34, front, z, 0.32, 10, c.glow)
      }
      for (let j = 0; j < d; j++) { s.hole(right, j + 0.27, z - 1, 0.46, 12, c.trim, true); s.hole(right, j + 0.34, z, 0.32, 10, lit(c.glow, 0.85), true) }
    }
    s.hole(w / 2 - 0.38, front, 0, 0.76, 24, c.trim); s.hole(w / 2 - 0.29, front, 0, 0.58, 21, hex('#6b3f26')); s.hole(w / 2 + 0.12, front, 10, 0.08, 2, c.glow)
    s.gable(b, b, w - 2 * b, d - 2 * b, h, 30, roof, wall)
    return { pixels: s.p.outline(), ax: ox, ay: oy }
  })
