import { type Rng, rng } from '../world/rng.ts'
import { ISLE, WATER, W as MW, H as MH } from '../world/paintings/moat.ts'
import { onTable, W as OW, H as OH } from '../world/paintings/orb.ts'
import { W as SW, H as SH } from '../world/paintings/stasis.ts'
import { Model } from './models.ts'
import { frameOn } from './pieces/gallery.ts'
import { hex, lit, mix, Pixels, type RGB } from './pixels.ts'

// What the insides of the paintings are made of: floors and skies laid on with a brush, and the few solid things in them.

const cs = (...all: string[]) => all.map(hex)

/** Goes over a stretch of a picture with a loaded brush: so many strokes, each of one of the colors, wherever it is allowed. */
function dabs(p: Pixels, r: Rng, [x, y, w, h]: [number, number, number, number], colors: RGB[], n: number, long = 5, high = 1.4, on: (x: number, y: number) => boolean = () => true) {
  for (let i = 0; i < n; i++) {
    const cx = x + r() * w, cy = y + r() * h
    if (!on(cx, cy)) continue
    const c = lit(colors[Math.floor(r() * colors.length)], 0.94 + r() * 0.14)
    p.ellipse(cx, cy, long * (0.5 + r() * 0.8), high * (0.7 + r() * 0.8), (u, v) => (u >= x && u < x + w && v >= y && v < y + h && on(u, v) ? c : null))
  }
}

const inside = ([a, b, c, d]: readonly number[], x: number, y: number) => x >= a && x < c + 1 && y >= b && y < d + 1

/** The ground of the Moat: gold meadows, blue water that has two pictures, and the castle's yard. */
export function moatFloor(beat: number): Pixels {
  const p = new Pixels(MW * 16, MH * 16), r = rng(5), all: [number, number, number, number] = [0, 0, p.w, p.h]
  const wet = (x: number, y: number) => inside(WATER, x / 16, y / 16) && !inside(ISLE, x / 16, y / 16), dry = (x: number, y: number) => !inside(WATER, x / 16, y / 16), isle = (x: number, y: number) => inside(ISLE, x / 16, y / 16)
  p.rect(0, 0, p.w, p.h, (x, y) => hex(wet(x, y) ? '#2b5890' : isle(x, y) ? '#857f76' : '#c2a04a'))
  dabs(p, r, all, cs('#d9b85a', '#b4913f', '#a3a04a', '#e6cc78', '#8f9a48'), 2600, 6, 1.6, dry)
  dabs(p, r, [0, 0, p.w, p.h], cs('#6f8f45', '#5f7f3f'), 260, 3, 2.6, dry)
  dabs(p, r, all, cs('#8f8a80', '#a39e92', '#78736c'), 700, 4, 2, isle)
  const w = rng(20 + beat)
  dabs(p, r, all, cs('#2f5f96', '#28538a'), 1500, 9, 2, wet); dabs(p, w, all, cs('#3f78b0', '#356aa2', '#5f98c4'), 520, 8, 1.1, wet); dabs(p, w, all, cs('#a9d2e2', '#8cc0dc'), 90, 5, 0.8, wet)
  // The bank, darker on the side that faces the water.
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (wet(x, y) && (!wet(x, y - 3) || !wet(x - 2, y) || !wet(x + 2, y))) p.set(x, y, wet(x, y - 3) ? hex('#1f4470') : hex('#17365c'))
  return p
}

export function moatSky(): Pixels {
  const p = new Pixels(MW * 16, 120), r = rng(6)
  for (let y = 0; y < 120; y++) p.rect(0, y, p.w, 1, mix(hex('#6fa0c8'), hex('#f0d8a0'), Math.min(1, y / 84)))
  dabs(p, r, [0, 0, p.w, 90], cs('#86b2d2', '#a8c4cc', '#e8d8b0'), 260, 16, 1.6); dabs(p, r, [0, 14, p.w, 40], cs('#fff4dc', '#f6e2c4'), 130, 15, 3.4)
  for (let i = 0; i < 3; i++) for (let x = 0; x < p.w; x++) { const top = 78 + i * 13 - Math.sin(x / (34 + i * 9) + i * 2) * (9 - i * 2) - Math.sin(x / 13 + i) * 2; p.rect(x, top, 1, 120 - top, lit(cs('#8aa0a0', '#8f9a5f', '#b39a4c')[i], 0.95 + r() * 0.1)) }
  dabs(p, r, [0, 96, p.w, 24], cs('#c9ac56', '#a39748'), 300, 7, 1.5)
  return p
}

/** A tiled square at the end of a blue day, with long shadows that don't move. */
export function stasisFloor(): Pixels {
  const p = new Pixels(SW * 16, SH * 16), r = rng(8)
  for (let y = 0; y < SH; y++) for (let x = 0; x < SW; x++) { const c = (x + y) % 2 ? hex('#5f6fa6') : hex('#8a93bf'); p.rect(x * 16, y * 16, 16, 16, c); dabs(p, r, [x * 16, y * 16, 16, 16], [lit(c, 0.93), lit(c, 1.07), mix(c, hex('#b48ab8'), 0.25)], 9, 5, 1.6) }
  for (let y = 0; y < SH; y++) p.rect(0, y * 16, p.w, 1, hex('#4c5888')); for (let x = 0; x < SW; x++) p.rect(x * 16, 0, 1, p.h, hex('#4c5888'))
  for (const a of [38, 60]) for (let i = 0; i < 360; i++) { const t = (i / 360) * 6.283; p.rect(11 * 16 + Math.cos(t) * a, 8 * 16 + Math.sin(t) * a, 2, 2, hex('#e2c680')) }
  return p
}

/** Clocks, a great many of them, all agreeing. */
export function stasisSky(): Pixels {
  const p = new Pixels(SW * 16, 120), r = rng(9)
  for (let y = 0; y < 120; y++) p.rect(0, y, p.w, 1, mix(hex('#1f2450'), hex('#a86f9c'), Math.min(1, y / 118)))
  dabs(p, r, [0, 0, p.w, 120], cs('#2f3468', '#4a4482', '#7a5a92', '#28305c'), 330, 18, 2)
  for (const [x, y, s] of [[52, 46, 24], [128, 28, 13], [184, 62, 31], [262, 34, 17], [312, 74, 22], [104, 88, 15], [240, 96, 12]]) {
    p.ellipse(x, y, s + 2.5, s + 2.5, hex('#c89a4a')); p.ellipse(x, y, s, s, (u, v) => (u + v > x + y + s * 0.7 ? hex('#d8cfc0') : hex('#f2ead8')))
    for (let i = 0; i < 12; i++) p.rect(x + Math.cos(i * 0.5236) * s * 0.84 - 0.5, y + Math.sin(i * 0.5236) * s * 0.84 - 0.5, i % 3 ? 1 : 2, i % 3 ? 1 : 2, hex('#3a2f40'))
    p.line(x, y, x + s * 0.34, y - s * 0.4, hex('#2a2030'), s > 20 ? 2 : 1); p.line(x, y, x - s * 0.1, y - s * 0.74, hex('#2a2030'), 1); p.rect(x - 1, y - 1, 2, 2, hex('#a8322f'))
  }
  return p
}

/** The floor about the table the orb falls on, which itself is made of tiles and so is left out. */
export function orbFloor(): Pixels {
  const p = new Pixels(OW * 16, OH * 16), r = rng(10), on = (x: number, y: number) => !onTable(Math.floor(x / 16), Math.floor(y / 16))
  p.rect(0, 0, p.w, p.h, (x, y) => (on(x, y) ? hex('#5a6660') : null))
  dabs(p, r, [0, 0, p.w, p.h], cs('#66746c', '#4e5a55', '#7a8478', '#5f6a70'), 1500, 6, 1.6, on)
  return p
}
/** What is under it: nothing much, slowly going round. */
export function voidBelow(): Pixels {
  const p = new Pixels(160, 160)
  for (let y = 0; y < 160; y++) for (let x = 0; x < 160; x++) { const u = x - 80, v = y - 80, d = Math.hypot(u, v), s = Math.sin(Math.atan2(v, u) * 3 + d * 0.13) + Math.sin(d * 0.4) * 0.3; p.set(x, y, s > 0.75 ? hex('#6a4a9a') : s > 0.2 ? hex('#3a2c62') : s > -0.5 ? hex('#1d1a38') : hex('#110f22')) }
  const r = rng(3); for (let i = 0; i < 80; i++) p.set(r() * 160, r() * 160, hex('#e8e0ff'))
  return p
}
export function orbSky(): Pixels {
  const p = new Pixels(OW * 16, 120), r = rng(11)
  for (let y = 0; y < 120; y++) p.rect(0, y, p.w, 1, mix(hex('#23302e'), hex('#93a596'), Math.min(1, y / 118)))
  dabs(p, r, [0, 0, p.w, 120], cs('#3d4c48', '#5a6c62', '#7a8a7c', '#2c3a38', '#a4b09c'), 420, 14, 2.4)
  // Hands, letting go.
  for (const [x, flip] of [[70, 1], [202, -1]]) { const c = hex('#c8a888'); p.poly([[x - 26 * flip, 0], [x - 4 * flip, 0], [x + 6 * flip, 22], [x - 16 * flip, 26]], c); p.ellipse(x - 4 * flip, 28, 13, 10, c); for (let i = 0; i < 4; i++) p.line(x - 12 * flip + i * 6 * flip, 34, x - 9 * flip + i * 7.5 * flip, 47 - Math.abs(i - 1.5) * 3, lit(c, 1 - i * 0.05), 4) }
  return p
}

/** The orb itself, as it might be in a painting of it: there is none to be had. */
export function orbPicture(): Pixels {
  const p = new Pixels(180, 132), r = rng(12)
  for (let y = 0; y < 132; y++) p.rect(0, y, 180, 1, mix(hex('#2a3440'), hex('#7f8a70'), y / 132))
  dabs(p, r, [0, 0, 180, 132], cs('#3a4650', '#566258', '#74806a', '#28303c', '#93987a'), 420, 13, 2)
  p.ellipse(95, 112, 56, 9, hex('#20252c'))
  p.ellipse(90, 62, 47, 47, (x, y) => { const d = Math.hypot(x - 74, y - 44) / 72; return lit(mix(hex('#c9c4a4'), hex('#3d4a48'), Math.min(1, d)), 0.95 + r() * 0.08) })
  for (const [x, y, a] of [[78, 40, 9], [106, 52, 11], [70, 70, 12], [100, 84, 9], [120, 74, 6], [92, 22, 5], [54, 52, 6], [84, 98, 5]]) { p.ellipse(x, y, a, a * 0.9, hex('#161a20')); p.ellipse(x + 1.5, y + 1.5, a * 0.7, a * 0.6, hex('#8a3f6a')); p.ellipse(x + 2, y + 2, a * 0.35, a * 0.3, hex('#f0b0d0')) }
  return p
}

/** The back of the picture one came in by, seen from within: a frame standing in the grass, and the gallery in it. */
export function wayOut(): Model { const m = new Model(); frameOn(m, 1.5, 1.9, 0.16); m.box(-0.8, 0, -0.1, 1.6, 0.06, 0.4, hex('#8a6a3a')); m.box(-0.77, 0.14, -0.03, 1.54, 1.94, 0.05, hex('#6b4a32')); return m }
export function galleryView(): Pixels {
  const p = new Pixels(30, 38)
  p.rect(0, 0, 30, 38, hex('#e8cfa0')); p.rect(0, 21, 30, 5, hex('#9a6a42')); p.rect(0, 26, 30, 12, (x, y) => ((x + (y % 2) * 5) % 9 ? hex('#b07a4c') : hex('#8a5a38')))
  for (const [x, c] of [[3, '#5a8fd0'], [12, '#7a6ab0'], [21, '#6a7a6c']] as const) { p.rect(x - 1, 7, 8, 9, hex('#d9a845')); p.rect(x, 8, 6, 7, hex(c)) }
  p.rect(9, 28, 12, 3, hex('#9c3a3f'))
  return p
}

/** A great gilt frame about the whole of a place, lying on its back. */
export function aroundIt(w: number, h: number): Model {
  const m = new Model(), g = hex('#d9a845'), d = lit(g, 0.78)
  for (const [x, z, u, v] of [[-0.9, -0.3, 0.95, h + 1.2], [w - 0.05, -0.3, 0.95, h + 1.2], [-0.9, h - 0.05, w + 1.8, 0.95]]) { m.box(x, -0.6, z, u, 0.86, v, g); const long = u > v; m.box(x + (long ? 0 : 0.28), 0.26, z + (long ? 0.28 : 0), long ? u : 0.3, 0.07, long ? 0.3 : v, d) }
  for (const x of [-0.45, w + 0.45]) m.soft(x, 0.25, h + 0.45, 0.62, 0.3, 0.62, lit(g, 1.15), rng(2))
  return m
}

export function moatCastle(): Model {
  const m = new Model(), wall = hex('#cfc2a4'), roof = hex('#b8543f'), [x0, z0, x1, z1] = [ISLE[0], ISLE[1], ISLE[2] + 1, ISLE[3] + 1]
  const run = (x: number, z: number, w: number, d: number, h: number) => { m.box(x, 0, z, w, h, d, wall, 'brick'); const long = w > d, n = Math.floor((long ? w : d) / 0.5); for (let i = 0; i < n; i += 2) m.box(long ? x + i * 0.5 : x, h, long ? z : z + i * 0.5, long ? 0.5 : w, 0.2, long ? d : 0.5, lit(wall, 1.05)) }
  run(x0 + 0.3, z0 + 0.25, x1 - x0 - 0.6, 0.45, 1.7); run(x0 + 0.25, z0 + 0.3, 0.45, z1 - z0 - 0.6, 1.1); run(x1 - 0.7, z0 + 0.3, 0.45, z1 - z0 - 0.6, 1.1); run(x0 + 4, z1 - 0.7, x1 - x0 - 4.3, 0.45, 0.6)
  for (const [x, z, h] of [[x0 + 0.5, z0 + 0.5, 2.7], [x1 - 0.5, z0 + 0.5, 2.7], [x0 + 0.5, z1 - 0.5, 1.5], [x1 - 0.5, z1 - 0.5, 1.5]]) {
    m.tube([x, 0, z], [x, h, z], 0.56, 0.5, 10, wall, 'brick'); m.tube([x, h, z], [x, h + 0.2, z], 0.62, 0.62, 10, lit(wall, 1.08)); m.tube([x, h + 0.2, z], [x, h + 1.15, z], 0.64, 0, 10, roof, 'roof')
    m.box(x - 0.015, h + 1.1, z, 0.03, 0.5, 0.03, hex('#5d3d28')); m.box(x, h + 1.35, z, 0.42, 0.22, 0.03, hex('#4d6fae')); m.box(x - 0.09, h * 0.62, z + 0.5, 0.18, 0.34, 0.06, hex('#3a2f40'))
  }
  // The bridge, which is up.
  m.box(x0 + 1, 0.05, z1 - 0.12, 3, 0.05, 0.3, hex('#7a5236'))
  return m
}

export function duck(): Pixels {
  const p = new Pixels(16, 13)
  p.ellipse(7, 9, 6, 3.2, hex('#f4efe0')); p.poly([[1, 8], [0, 4], [5, 7]], hex('#f4efe0')); p.ellipse(7, 9, 3, 1.6, hex('#d8d0bc')); p.ellipse(11, 4.5, 2.8, 2.8, hex('#3f7a4c')); p.rect(13, 4, 3, 2, hex('#e8a03c')); p.set(11, 3, hex('#111018'))
  return p.outline()
}

export function fountainModel(): Model {
  const m = new Model(), stone = hex('#b8b4cc'), r = rng(7)
  m.tube([0, 0, 0], [0, 0.42, 0], 0.98, 1.02, 14, stone); m.tube([0, 0.4, 0], [0, 0.43, 0], 0.86, 0.86, 14, hex('#6fb4de')); m.tube([0, 0, 0], [0, 1.2, 0], 0.16, 0.12, 8, lit(stone, 0.9)); m.tube([0, 1.12, 0], [0, 1.28, 0], 0.18, 0.5, 12, stone); m.tube([0, 1.27, 0], [0, 1.29, 0], 0.42, 0.42, 12, hex('#8cc8ea')); m.soft(0, 1.42, 0, 0.12, 0.16, 0.12, lit(stone, 1.1), r)
  return m
}

/** The orb, about its own middle. */
export function orbModel(): Model {
  const m = new Model(), r = rng(14), c = hex('#a8b09a')
  m.soft(0, 0, 0, 0.72, 0.72, 0.72, c, r)
  for (let i = 0; i < 16; i++) { const y = 1 - ((i + 0.5) / 16) * 2, a = i * 2.4, s = Math.sqrt(1 - y * y), d: [number, number, number] = [Math.cos(a) * s, y, Math.sin(a) * s]; m.tube([d[0] * 0.55, d[1] * 0.55, d[2] * 0.55], [d[0] * 0.745, d[1] * 0.745, d[2] * 0.745], 0.13 + (i % 3) * 0.03, 0.14 + (i % 3) * 0.035, 8, hex('#1a1d24')); m.tube([d[0] * 0.6, d[1] * 0.6, d[2] * 0.6], [d[0] * 0.752, d[1] * 0.752, d[2] * 0.752], 0.06, 0.07, 7, hex('#d870a8'), 'glow') }
  return m
}

export function noticeModel(): Model { const m = new Model(), w = hex('#8a6242'); for (const x of [-0.4, 0.32]) m.box(x, 0, 0, 0.08, 0.95, 0.08, lit(w, 0.8)); m.box(-0.55, 0.5, 0.06, 1.1, 0.62, 0.05, w); m.box(-0.47, 0.57, 0.11, 0.94, 0.48, 0.015, hex('#f0e6c8')); for (const [y, l] of [[0.95, 0.7], [0.85, 0.8], [0.75, 0.55], [0.65, 0.64]]) m.box(-l / 2, y, 0.12, l, 0.035, 0.012, hex('#5a4038')); return m }

/** The back of a card with nothing to say whose it is. */
export function loose(): Pixels { const p = new Pixels(13, 18); p.rect(0, 0, 13, 18, hex('#2a1c30')); p.rect(1, 1, 11, 16, hex('#a8703c')); p.ellipse(6.5, 9, 4, 6, hex('#e8c878')); p.ellipse(6.5, 9, 2.6, 4.2, hex('#6a86c0')); return p }
export function gull(): Pixels { const p = new Pixels(17, 8); p.line(0, 1, 5, 4, hex('#f4f0ff'), 2); p.line(16, 1, 10, 4, hex('#f4f0ff'), 2); p.ellipse(8, 5, 3.4, 2, hex('#f4f0ff')); p.rect(11, 5, 2, 1, hex('#e8a03c')); return p.outline() }
/** A dust sheet over a picture that isn't to be seen yet. */
export function cloth(): Pixels { const p = new Pixels(68, 58), c = hex('#d8d2c4'); p.rect(0, 0, 68, 58, (x, y) => (y > 54 - Math.sin(x * 0.4) * 2.5 ? null : lit(c, 0.86 + Math.sin(x * 0.55 + y * 0.03) * 0.1 + Math.sin(x * 0.21) * 0.06 - (y < 3 ? 0.1 : 0)))); return p }
