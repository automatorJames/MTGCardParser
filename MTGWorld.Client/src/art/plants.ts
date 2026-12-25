import { propArt } from './props/index.ts'
import type { PropType } from '../world/area.ts'
import { rng } from '../world/rng.ts'
import { hex, lit, mix, Pixels, type RGB } from './pixels.ts'
import { MOODS } from './palette.ts'

// Upright things that look the same from every side, drawn flat and stood on edge.

export interface Sprite {
  pixels: Pixels
  /** The pixel that stands on the ground. */
  ax: number
  ay: number
}

const VARIANTS = 3
export const variantOf = (v: number) => Math.min(VARIANTS - 1, Math.floor(v * VARIANTS))

const cache = new Map<string, Sprite>()
export function plant(type: PropType, region: number, variant: number): Sprite {
  const key = `${type}/${region}/${variant}`
  let s = cache.get(key)
  if (!s) cache.set(key, (s = paint(type, region, variant)))
  return s
}

function paint(type: PropType, region: number, variant: number): Sprite {
  const mood = MOODS[region]
  const r = rng(variant * 131 + region * 17 + type.length * 7 + type.charCodeAt(0))
  const bark = hex(region === 2 ? '#4a3f48' : '#6b4a30')
  const make = (w: number, h: number) => new Pixels(w, h)
  const done = (p: Pixels, dark = 0.3): Sprite => ({ pixels: p.outline(dark), ax: p.w / 2, ay: p.h - 2 })
  /** A leafy mass lit from the upper left, in clumps. */
  const clump = (p: Pixels, cx: number, cy: number, rx: number, ry: number, leaf: RGB) => {
    p.ellipse(cx, cy, rx, ry, (x, y) => {
      const u = (x - cx) / rx, v = (y - cy) / ry
      const t = -u * 0.5 - v * 0.75 + (r() - 0.5) * 0.45
      return t > 0.45 ? lit(leaf, 1.28) : t > 0.05 ? lit(leaf, 1.08) : t > -0.4 ? lit(leaf, 0.82) : lit(leaf, 0.6)
    })
  }
  switch (type) {
    case 'oak': {
      const p = make(34, 40)
      const leaf = region === 0 ? mix(mood.leaf, hex(['#a8bd4e', '#c9a93f', '#86a848'][variant]), 0.6) : lit(mood.leaf, 0.9 + variant * 0.1)
      p.rect(15, 26, 4, 12, x => lit(bark, x > 17 ? 0.7 : 1))
      p.rect(14, 36, 6, 2, lit(bark, 0.8))
      clump(p, 10, 19, 8, 7, leaf); clump(p, 24, 18, 8, 7, leaf); clump(p, 17, 12, 10, 9, leaf); clump(p, 17, 21, 9, 6, leaf)
      return done(p)
    }
    case 'pine': {
      const p = make(26, 46), leaf = lit(mood.leaf, 0.8 + variant * 0.1)
      p.rect(11, 36, 4, 8, x => lit(bark, x > 12 ? 0.7 : 1))
      for (let i = 0; i < 4; i++) {
        const y = 38 - i * 9, half = 11 - i * 2.2
        p.poly([[13 - half, y], [13 + half, y], [13, y - 14]], (x, yy) => {
          const t = (13 - x) / half + (r() - 0.5) * 0.5
          return yy > y - 2 ? lit(leaf, 0.6) : t > 0.25 ? lit(leaf, 1.2) : t > -0.3 ? leaf : lit(leaf, 0.68)
        })
      }
      return done(p)
    }
    case 'dead': {
      const p = make(32, 38), lean = variant - 1
      const wood = hex(region === 2 ? '#5d5160' : region === 6 ? '#bfb29c' : '#6b4b3c')
      p.poly([[13, 36], [20, 36], [17 + lean, 16], [15 + lean, 16]], x => lit(wood, x > 16 ? 0.7 : 1.05))
      const limb = (x: number, y: number, a: number, len: number, w: number) => {
        const ex = x + Math.cos(a) * len, ey = y + Math.sin(a) * len
        p.line(x, y, ex, ey, lit(wood, w > 1 ? 0.95 : 1.1), w)
        if (len > 4) { limb(ex, ey, a - 0.5 - r() * 0.3, len * 0.6, 1); limb(ex, ey, a + 0.5 + r() * 0.3, len * 0.55, 1) }
      }
      limb(16 + lean, 18, -2.4, 10, 2); limb(16 + lean, 17, -0.8, 10, 2); limb(16 + lean, 16, -1.55, 8, 2)
      return done(p)
    }
    case 'palm': {
      const p = make(32, 38), sway = variant - 1
      for (let i = 0; i < 22; i++) p.rect(14 + Math.round(sway * Math.sin(i / 9) * 3), 35 - i, 3, 1, lit(hex('#a07a4a'), i % 4 === 0 ? 0.7 : 1))
      const tx = 15 + Math.round(sway * Math.sin(22 / 9) * 3), ty = 13, leaf = hex('#4fb06a')
      for (const a of [-2.8, -2.2, -1.5, -0.9, -0.3, 0.25, 2.9])
        for (let i = 0; i < 13; i++) {
          const x = tx + Math.cos(a) * i, y = ty + Math.sin(a) * i * 0.8 + i * i * 0.06
          p.rect(x, y, 2, 2, lit(leaf, i < 4 ? 0.75 : i % 3 ? 1 : 1.25))
        }
      p.rect(tx - 1, ty + 1, 2, 2, hex('#8a5a30')); p.rect(tx + 2, ty + 2, 2, 2, hex('#7a4f2a'))
      return done(p)
    }
    case 'rock': {
      const p = make(22, 18), stone = region === 3 ? hex('#9a5a45') : region === 1 ? hex('#8c9aa3') : region === 6 ? hex('#c9bda9') : hex('#8f8c86')
      const t = 3 + variant
      p.poly([[2, 16], [4, 8], [9, t], [15, t + 1], [19, 9], [20, 16]], (x, y) => (y < 9 - (x - 10) * 0.5 ? lit(stone, 1.15) : x > 12 ? lit(stone, 0.66) : lit(stone, 0.9)))
      return done(p)
    }
    case 'stone': {
      const p = make(18, 10), stone = region === 3 ? hex('#a5634c') : region === 1 ? hex('#98a6ae') : region === 6 ? hex('#d3c8b5') : hex('#9b9891')
      p.poly([[2, 8], [3, 4], [7, 2], [12, 2], [15, 5], [16, 8]], (x, y) => (y < 4 ? lit(stone, 1.15) : x > 11 ? lit(stone, 0.7) : lit(stone, 0.92)))
      return done(p)
    }
    case 'stump': {
      const p = make(16, 11), wood = lit(bark, 1.15)
      p.poly([[2, 9], [4, 3], [12, 3], [14, 9]], x => lit(wood, x > 9 ? 0.7 : 0.95)); p.ellipse(8, 3, 4.5, 1.8, (x, y) => ((x + y) % 3 ? hex('#d9b98a') : hex('#b8935f')))
      return done(p)
    }
    case 'peak': {
      const h = 40 + variant * 6, p = make(44, h + 2), stone = hex('#8a4c3e'), cap = hex('#ffd9b0')
      const tip = 20 + variant * 2
      p.poly([[2, h], [10, h * 0.55], [tip - 3, 3], [tip + 2, 2], [33, h * 0.5], [42, h]], (x, y) => {
        const ridge = tip + Math.sin(y * 0.55) * 2.2 + (y - 2) * 0.12
        if (y < 11 + ((x * 7) % 5)) return x < ridge ? cap : lit(cap, 0.76)
        const band = (y + Math.floor(x / 3)) % 9 === 0 ? 0.88 : 1
        return x < ridge ? lit(stone, 1.12 * band) : lit(stone, 0.6 * band)
      })
      return done(p)
    }
    case 'bush': {
      const p = make(18, 14)
      clump(p, 6, 9, 5, 4, mood.leaf); clump(p, 12, 9, 5, 4, mood.leaf); clump(p, 9, 6, 5, 4, mood.leaf)
      if (variant === 1) for (let i = 0; i < 5; i++) p.set(4 + r() * 10, 4 + r() * 7, hex('#d8424a'))
      return done(p)
    }
    case 'heather': {
      const p = make(18, 14)
      for (let i = 0; i < 9; i++) {
        const x = 1 + i * 2, t = 2 + Math.floor(r() * 4), bloom = lit(hex(['#c46fb0', '#a85fae', '#d88cc0'][Math.floor(r() * 3)]), 0.9 + r() * 0.25)
        p.rect(x, t + 5, 1, 8 - t, hex('#5f6a48')); p.rect(x, t, 1, 6, bloom); p.set(x + 1, t + 2, lit(bloom, 1.3)); p.set(x + 1, t + 5, lit(bloom, 0.8))
      }
      return { pixels: p, ax: 9, ay: 12 }
    }
    case 'birch': {
      const p = make(28, 42), leaf = hex(['#c9cf72', '#d8c45e', '#b3c678'][variant])
      p.rect(12, 16, 4, 24, (x, y) => ((y * 5 + x) % 9 === 0 ? hex('#4a4148') : lit(hex('#ece6dc'), x > 14 ? 0.78 : 1)))
      clump(p, 9, 16, 6, 6, leaf); clump(p, 19, 15, 6, 6, leaf); clump(p, 14, 9, 7, 8, leaf)
      return done(p)
    }
    case 'bones': {
      const p = make(34, 22), bone = hex('#efe6d0')
      for (let i = 0; i < 4; i++) for (let t = 0; t < 1; t += 0.03) p.rect(4 + i * 8 + Math.sin(t * 2.6) * 5, 20 - t * (15 - Math.abs(i - 1.5) * 2), 2, 2, lit(bone, 0.72 + t * 0.4))
      p.rect(2, 19, 30, 2, lit(bone, 0.8))
      return done(p)
    }
    case 'cog': {
      const p = make(30, 22), metal = hex(['#b8743a', '#a8894a', '#8f6a4a'][variant])
      p.poly([[0, 21], [30, 21], [30, 0], [0, 0]], (x, y) => {
        const dx = x - 14.5, dy = y - 17, d = Math.hypot(dx, dy), tooth = Math.sin(Math.atan2(dy, dx) * 10) > 0 ? 14 : 11.5
        return d > tooth || (d < 6 && d > 2.5) ? null : lit(metal, 0.8 - (dx + dy) * 0.018)
      })
      return done(p)
    }
    case 'pillar': {
      const tall = [14, 23, 32][variant], p = make(18, tall + 8), stone = hex('#a9a592')
      p.rect(2, tall + 3, 14, 4, x => lit(stone, x > 10 ? 0.65 : 0.88))
      p.rect(4, 3, 10, tall, (x, y) => lit(stone, (x > 10 ? 0.72 : x < 6 ? 1.12 : 0.98) * (y % 6 === 0 ? 0.85 : 1)))
      if (variant === 2) p.rect(2, 2, 14, 3, lit(stone, 1.1)); else p.poly([[4, 3], [9, 0], [10, 4]], stone)
      for (let i = 0; i < 14; i++) p.rect(3 + r() * 5, 6 + r() * tall, 2, 2, lit(mood.leaf, 0.7 + r() * 0.5))
      return done(p)
    }
    case 'mast': {
      const p = make(28, 42), brass = hex('#b98a48'), leaf = [mood.leaf, hex('#c0874a'), hex('#a9b4c0')][variant]
      p.rect(13, 8, 3, 32, x => lit(brass, x > 14 ? 0.75 : 1.05))
      for (let i = 0; i < 4; i++) { const w = 13 - i * 3; p.rect(14 - w, 30 - i * 7, w * 2, 3, x => lit(leaf, x > 17 ? 0.75 : 1)); p.rect(14 - w, 29 - i * 7, w * 2, 1, lit(leaf, 1.25)) }
      p.ellipse(14, 5, 3, 3, lit(brass, 1.2))
      return done(p)
    }
    case 'crystal': {
      const p = make(22, 28), pale = hex('#bfeaff')
      for (const [x, w, t] of [[3, 5, 13], [13, 6, 10], [7, 7, 1]]) { p.poly([[x, 26], [x + w, 26], [x + w, t + 5], [x + w / 2, t], [x, t + 5]], i => lit(pale, i > x + w / 2 ? 0.72 : 1)) }
      return done(p)
    }
    case 'husk': {
      const p = make(30, 22), metal = hex('#a9b0ba')
      p.ellipse(14, 16, 11, 11, (x, y) => (y > 20 ? null : lit(metal, x > 17 ? 0.75 : 1))); p.rect(8, 11, 4, 3, hex('#2a2f3a')); p.rect(15, 11, 4, 3, hex('#2a2f3a')); p.rect(4, 16, 20, 1, lit(metal, 0.6)); p.rect(25, 12, 4, 8, lit(metal, 0.85))
      return done(p)
    }
    case 'nut': {
      const p = make(18, 11), metal = hex(['#b0b7c1', '#c0914e', '#9aa3ae'][variant])
      p.poly([[1, 5], [5, 1], [13, 1], [17, 5], [13, 10], [5, 10]], (_, y) => lit(metal, y > 6 ? 0.7 : 1.05)); p.ellipse(9, 4, 3, 2, hex('#3a3440'))
      return done(p)
    }
    case 'wires': {
      const p = make(14, 12), copper = hex(['#c98a4a', '#b9793f', '#8fa0a8'][variant])
      for (let i = 0; i < 4; i++) {
        const x = 2 + i * 3, t = 3 + Math.floor(r() * 4), bend = r() < 0.5 ? -1 : 1
        p.line(x, 11, x, t, lit(copper, 0.75 + r() * 0.4)); p.set(x + bend, t, copper); p.set(x + bend * 2, t + 1, copper)
        if (i % 2 === variant % 2) p.rect(x, t - 1, 1, 2, hex('#e9f7ff'))
      }
      return { pixels: p, ax: 7, ay: 11 }
    }
    case 'wheat': {
      const p = make(18, 16)
      for (let i = 0; i < 9; i++) {
        const x = 1 + i * 2, t = 2 + Math.floor(r() * 4)
        p.rect(x, t + 4, 1, 11 - t, hex('#b8933a')); p.rect(x, t, 1, 5, hex(i % 2 ? '#f0cf62' : '#e2b848')); p.set(x + 1, t + 1, hex('#fbe48c'))
      }
      return { pixels: p, ax: 9, ay: 14 }
    }
    case 'flowers': {
      const p = make(14, 9)
      const petals = [['#ffffff', '#ffe066', '#ffb3c7'], ['#ff9fc0', '#ffffff', '#ffd166'], ['#9a7fd0', '#7fd0a0', '#c0c0d0'], ['#ffb347', '#ff704d', '#ffe066'], ['#ffffff', '#c79bff', '#ffd166'], ['#ffffff', '#ffd6f0', '#ffe066'], ['#ffffff', '#ffe9b0', '#bfe8e0'], ['#ff9a5a', '#ffe066', '#ffffff'], ['#d4f1ff', '#ffe2a0', '#ffffff']][region]
      for (let i = 0; i < 5; i++) {
        const x = 1 + Math.floor(r() * 11), y = 2 + Math.floor(r() * 4)
        p.rect(x, y, 1, 8 - y, lit(mood.leaf, 0.8)); p.rect(x - 1, y, 3, 1, hex(petals[variant])); p.rect(x, y - 1, 1, 3, hex(petals[variant])); p.set(x, y, hex('#e8a020'))
      }
      return { pixels: p, ax: 7, ay: 8 }
    }
    case 'reeds': case 'tuft': {
      const p = make(14, 14), leaf = type === 'reeds' ? mix(mood.leaf, hex('#8a9a5a'), 0.4) : lit(mood.ground[1], 0.78)
      const tall = type === 'reeds' ? 10 : 5
      for (let i = 0; i < 6; i++) {
        const x = 2 + i * 2, t = tall - Math.floor(r() * 4)
        p.line(x, 13, x + Math.round((r() - 0.5) * 3), 13 - t, lit(leaf, 0.8 + r() * 0.5))
        if (type === 'reeds' && i % 3 === 0) p.rect(x, 13 - t - 1, 1, 3, hex('#7a5230'))
      }
      return { pixels: p, ax: 7, ay: 13 }
    }
    case 'mushroom': {
      const p = make(12, 11), cap = hex(region === 2 ? '#7fd06a' : '#d8443a')
      p.rect(4, 6, 3, 4, hex('#e8dfc8')); p.ellipse(5.5, 4.5, 4.5, 3, (x, y) => ((x + y) % 4 === 0 ? hex('#fff4d8') : lit(cap, x > 6 ? 0.8 : 1.05)))
      p.rect(9, 8, 1, 2, hex('#e8dfc8')); p.rect(8, 7, 3, 1, cap)
      return { pixels: p.outline(), ax: 6, ay: 9 }
    }
    case 'grave': {
      const p = make(14, 16), stone = hex('#77747f')
      p.rect(3, 4, 8, 11, x => lit(stone, x > 8 ? 0.7 : 1)); p.rect(4, 3, 6, 1, lit(stone, 1.15))
      p.rect(6, 6, 2, 6, lit(stone, 0.55)); p.rect(5, 7, 4, 1, lit(stone, 0.55))
      return done(p)
    }
    case 'well': {
      const p = make(30, 32), stone = hex('#9a958c')
      p.ellipse(15, 24, 11, 6, (x, y) => ((x + (y >> 1) * 3) % 5 === 0 ? lit(stone, 0.65) : lit(stone, x > 17 ? 0.8 : 1)))
      p.ellipse(15, 21, 9, 4, hex('#1d3a4f'))
      p.rect(5, 8, 2, 15, bark); p.rect(23, 8, 2, 15, lit(bark, 0.8))
      p.poly([[2, 11], [28, 11], [22, 3], [8, 3]], (x, y) => (y % 3 === 0 ? hex('#8a3f34') : lit(hex('#b85a44'), x > 17 ? 0.85 : 1)))
      return done(p)
    }
    case 'stall': {
      const p = make(34, 30), cloth = [hex('#d8443a'), hex('#3a7fc0'), hex('#4f9f4a')][variant]
      p.rect(4, 10, 2, 18, bark); p.rect(28, 10, 2, 18, bark); p.rect(3, 18, 28, 9, (_, y) => lit(bark, y === 18 ? 1.3 : y % 3 ? 1 : 0.75))
      for (let i = 0; i < 6; i++) p.rect(6 + i * 4, 15, 3, 3, hex(['#ffd166', '#e85a4f', '#8fd06a'][i % 3]))
      p.poly([[1, 13], [33, 13], [28, 4], [6, 4]], x => (Math.floor(x / 4) % 2 ? cloth : hex('#f3ead0')))
      return done(p)
    }
    case 'board': {
      const p = make(26, 28)
      p.rect(4, 7, 2, 19, bark); p.rect(20, 7, 2, 19, lit(bark, 0.8))
      p.rect(3, 9, 20, 11, (_, y) => lit(bark, y % 4 === 0 ? 0.9 : 1.35)); p.poly([[1, 9], [25, 9], [21, 4], [5, 4]], hex('#8a3f34'))
      p.rect(5, 11, 5, 6, hex('#f3ead0')); p.rect(12, 11, 4, 5, hex('#e8d8a8')); p.rect(17, 12, 4, 6, hex('#fff6dc'))
      for (const [x, y, w] of [[6, 13, 3], [6, 15, 2], [13, 13, 2], [18, 14, 2], [18, 16, 2]]) p.rect(x, y, w, 1, hex('#6a5a50'))
      return done(p)
    }
    case 'lamp': {
      const p = make(12, 30)
      p.rect(5, 9, 2, 19, hex('#3f3a45')); p.rect(3, 27, 6, 1, hex('#3f3a45')); p.rect(3, 3, 6, 6, hex('#ffe08a')); p.rect(4, 4, 3, 3, hex('#fffbe0')); p.rect(2, 2, 8, 1, hex('#3f3a45'))
      return done(p)
    }
    default: {
      const more = propArt(type)?.flat?.(region, variant)
      if (!more) throw new Error(`There is no picture of a ${type} (art/props).`)
      return more
    }
  }
}
