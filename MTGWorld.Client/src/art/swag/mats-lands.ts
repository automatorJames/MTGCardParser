import { GUARDIANS_KEEPS as KEEPS } from '../beasts/guardians-keeps.ts'
import { GUARDIANS_PASSES as PASSES } from '../beasts/guardians-passes.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { hash2, rng } from '../../world/rng.ts'
import { all, along, centered, clamp, cloudy, colors, creature, curve, frame, leaf, limb, piece, ramp, stamp, star, strewn, type Swag, TAU, text, tint, under, weave } from './kit.ts'

// The first ten playmats: the six lands and those who hold them. Cards lie on them, so the middle is always something wide and still, and what there is to see happens round the edge.

const INK = hex('#1c1526'), CREAM = hex('#f7eed8')
/** How far out from the middle of a mat: 0 in the middle, 1 at the edge of the still part, more beyond. */
const out = (x: number, y: number) => Math.hypot((x - 192) / 192, (y - 108) / 108)

export const MATS_LANDS: Swag[] = [
  // The sun behind the Dawn Citadel, and the one who says he did it.
  { key: 'matDawn', name: 'First Light at the Citadel', price: 260, from: 'guardian', blurb: 'Marshal Reveille raised this sun himself. Ask him. Don\u2019t ask him.', paint(p) {
    const sky = colors('8a4a6e c0657a e08d7c f0b088 f6c998 f9d9a8'), sun = [192, 176]
    all(p, (x, y) => {
      const d = Math.hypot(x - sun[0], y - sun[1]), ray = Math.floor((Math.atan2(y - sun[1], x - sun[0]) / TAU) * 32 + 64) % 2
      return ramp(sky, 1.12 - d / 250 + (ray ? 0.035 : 0) , x, y, 0.35)
    })
    const disc = colors('fbe3b0 fdedc4')
    p.ellipse(sun[0], sun[1], 62, 62, (x, y) => ramp(disc, (y - 112) / 74, x, y, 0.3))
    // Long clouds, flat below.
    for (const [x, y, w] of [[36, 22, 62], [96, 34, 46], [340, 20, 58], [288, 32, 40], [16, 62, 34], [372, 66, 36]]) { p.ellipse(x, y, w, 4, hex('#fbe3b0')); p.ellipse(x + 8, y - 4, w * 0.5, 4, hex('#fdedc4')); p.rect(x - w, y + 2, w * 2, 6, (u, v) => (v < y + 4 && under(p, u, v)[0] > 248 ? hex('#eeb48c') : null)) }
    const ridge = (base: number, amp: number, seed: number, f: RGB) => { for (let x = 0; x < p.w; x++) { const e = Math.abs(x - 192) / 192, h = base - e * e * amp - cloudy(x, 0, 34, seed) * 12; for (let y = Math.floor(h); y < p.h; y++) p.set(x, y, y - h < 1.5 ? lit(f, 1.16) : f) } }
    ridge(196, 26, 4, hex('#c97a72')); ridge(208, 34, 9, hex('#97506a'))
    // The citadel, swept every morning.
    const wall = hex('#5e3558'), shade = hex('#47274a'), edge = hex('#f0b088'), roof = hex('#33203f')
    const tower = (x: number, w: number, top: number, cone = 0) => {
      p.rect(x, top, w, 216 - top, u => (u < x + 2 ? edge : u > x + w * 0.6 ? shade : wall)); if (cone) { p.rect(x - 2, top - 2, w + 4, 3, shade); p.poly([[x - 3, top - 2], [x + w + 3, top - 2], [x + w / 2, top - 2 - cone]], u => (u < x + w * 0.36 ? hex('#7a4468') : roof)); p.line(x + w / 2, top - cone - 1, x + w / 2, top - cone - 12, roof); p.poly([[x + w / 2 + 1, top - cone - 12], [x + w / 2 + 10, top - cone - 9], [x + w / 2 + 1, top - cone - 6]], hex('#fdedc4')) }
      else for (let i = 0; i < w; i += 6) p.rect(x + i, top - 4, 3, 4, i ? wall : edge)
      for (let y = top + 10; y < 205; y += 19) p.rect(x + w / 2 - 1, y, 3, 6, hex('#ffd98a'))
    }
    tower(300, 90, 176); tower(368, 24, 118, 34); tower(318, 18, 142, 26); tower(342, 22, 92, 40)
    tower(-4, 82, 178); tower(74, 14, 168, 20)
    stamp(p, creature(KEEPS.reveille, 'side'), -2, 79)
    for (const [x, y] of [[262, 44], [272, 40], [283, 47]]) { p.line(x - 4, y - 2, x, y, hex('#8a4a6e')); p.line(x, y, x + 4, y - 3, hex('#8a4a6e')) }
  } },

  // Madam Quorum from below: all eight arms, each with its own opinion.
  { key: 'matQuorum', name: 'The Motion Is Carried', price: 320, from: 'guardian', blurb: 'Eight arms, eight votes. Arm Five has asked to see your hand.', paint(p) {
    const sea = colors('16244f 1c3164 244179 2d538c 38679d'), arm = colors('151238 3a3f94 5a63c4 8790e6'), pale = hex('#d9c9f2')
    all(p, (x, y) => { const shaft = Math.sin((x + y * 0.55) / 21) + Math.sin((x + y * 0.55) / 9.3) * 0.4; return ramp(sea, 0.98 - y / 240 - Math.max(0, out(x, y) - 0.7) * 0.2 + (shaft > 0.8 ? 0.1 * (1 - y / 216) : 0), x, y, 0.4) })
    const arms: [number, number][][] = [
      [[-14, 150], [22, 128], [34, 92], [22, 62], [38, 46]], [[60, 232], [66, 196], [36, 180], [28, 196], [40, 206]], [[150, 236], [140, 204], [112, 192], [96, 176]], [[-12, 18], [30, 24], [66, 12], [92, 24]],
      [[398, 150], [360, 130], [348, 96], [364, 64], [348, 44]], [[330, 234], [318, 200], [344, 180], [356, 192], [346, 204]], [[236, 236], [246, 206], [270, 194], [286, 178]], [[396, 14], [352, 26], [320, 12], [292, 24]]]
    const ends = arms.map((a, n) => {
      const c = curve(a), side = n < 4 ? 1 : -1
      piece(p, q => {
        limb(q, c, 13, 3, arm)
        for (let i = 6, k = 0; i < c.length - 5; k++) { const r = 13 - 10 * (i / c.length), [u, v] = along(c, i), s = r * 0.62 * side; q.ellipse(c[i][0] - v * s, c[i][1] + u * s, r * 0.24 + 0.6, r * 0.24 + 0.6, pale); if (r > 6) q.set(c[i][0] - v * s, c[i][1] + u * s, arm[1]); i += Math.round(r * 1.1 + 4) }
      })
      return c[c.length - 1]
    })
    const vote = ([x, y]: number[], yes: boolean) => piece(p, q => { q.rect(x - 1, y - 6, 3, 14, hex('#8a5f38')); q.ellipse(x, y - 13, 9, 9, yes ? hex('#36a860') : hex('#d8483f')); if (yes) { q.line(x - 5, y - 13, x - 2, y - 10, CREAM, 2); q.line(x - 2, y - 10, x + 3, y - 17, CREAM, 2) } else { q.line(x - 4, y - 17, x + 3, y - 10, CREAM, 2); q.line(x + 3, y - 17, x - 4, y - 10, CREAM, 2) } })
    vote(ends[0], true); vote(ends[4], true); vote(ends[2], true); vote(ends[7].map((n, i) => n + (i ? 8 : 0)), false)
    piece(p, q => { const [x, y] = ends[6]; q.line(x - 4, y + 8, x + 12, y - 12, hex('#a8794a'), 3); q.poly([[x + 2, y - 18], [x + 9, y - 25], [x + 24, y - 11], [x + 17, y - 4]], (u, v) => (u - v > x - y + 20 ? hex('#c99a62') : hex('#8a5f38'))); q.line(x + 6, y - 20, x + 20, y - 7, hex('#f0c84a')) })
    piece(p, q => { const [x, y] = ends[3]; q.poly([[x - 2, y + 4], [x + 6, y - 6], [x + 26, y - 14], [x + 20, y - 2], [x + 8, y + 4]], (u, v) => ((u + v) % 5 ? CREAM : hex('#cfc4b4'))); q.line(x - 6, y + 9, x + 22, y - 11, hex('#a89a8a')) })
    piece(p, q => { const [x, y] = ends[1]; q.rect(x + 2, y - 12, 14, 9, CREAM); q.rect(x + 16, y - 10, 4, 5, CREAM); q.rect(x + 16, y - 9, 2, 3, sea[0]); q.rect(x + 2, y - 9, 14, 2, hex('#e58aa8')); q.rect(x - 1, y - 3, 20, 2, hex('#d8cdbc')) })
    piece(p, q => { const [x, y] = ends[5]; q.poly([[x - 18, y - 12], [x - 6, y - 17], [x + 2, y + 2], [x - 10, y + 7]], hex('#8a3a44')); q.poly([[x - 16, y - 11], [x - 7, y - 15], [x, y + 1], [x - 9, y + 5]], (u, v) => ((u + v) % 6 < 3 ? hex('#c75a5a') : hex('#a84a50'))) })
    for (const [x, y, r] of [[118, 60, 2], [122, 50, 1], [114, 41, 3], [276, 72, 2], [280, 62, 1], [180, 200, 3], [186, 190, 1], [204, 196, 2], [54, 104, 2], [326, 112, 2]]) { p.ellipse(x, y, r + 1, r + 1, sea[4]); p.ellipse(x + 0.5, y + 0.5, r, r, under(p, x + r + 4, y)); p.set(x - 1, y - 1, CREAM) }
  } },

  // Fog before the Bone Keep.
  { key: 'matBone', name: 'A Slight Chill', price: 280, from: 'guardian', blurb: 'The Bone Keep by moonlight. The king is quite well and has asked us to say so.', paint(p) {
    const sky = colors('2a2140 372c52 463a64 574a76 6a5c88'), fog = colors('6a5c88 7a6c98 8b7da6'), glow = hex('#b6f07a')
    all(p, (x, y) => ramp(sky, y / 190 + cloudy(x, y * 3, 90, 5) * 0.24 - 0.12, x, y, 0.4))
    for (const [x, y] of strewn(8, 34, 384, 80, 20, (x, y) => out(x, y) > 0.8)) star(p, x, y, x % 5 ? 0 : 1, hex('#cfc3e4'))
    const mx = 300, my = 34
    p.ellipse(mx, my, 34, 34, tint(p, hex('#8b7da6'), 0.35)); p.ellipse(mx, my, 26, 26, hex('#e9dfe6')); p.ellipse(mx + 5, my + 4, 21, 21, hex('#f6efe6')); for (const [x, y, r] of [[-9, -6, 5], [6, 8, 4], [10, -10, 3], [-6, 12, 3]]) p.ellipse(mx + x, my + y, r, r, hex('#d9cdd8'))
    for (const [x, y, w] of [[272, 45, 34], [322, 52, 30]]) { p.ellipse(x, y, w, 4, sky[3]); p.ellipse(x + 6, y - 3, w * 0.5, 4, sky[4]); p.ellipse(x - 2, y - 1, w * 0.8, 2, sky[4]) }
    // Towers that lean on nobody.
    const tower = (x: number, w: number, top: number, lean: number, f: RGB, spire: number) => {
      const at = (y: number) => ((216 - y) / 216) * lean
      p.poly([[x, 216], [x + at(top), top], [x + w + at(top), top], [x + w + 4, 216]], (u, v) => { const k = u - x - at(v); return k < 2 ? lit(f, 1.5) : k > w * 0.62 ? lit(f, 0.76) : (Math.floor(v / 5) * 7 + Math.floor(k / 6)) % 9 ? f : lit(f, 0.86) })
      p.poly([[x + at(top) - 5, top + 1], [x + w + at(top) + 5, top + 1], [x + w / 2 + at(top) + lean * 0.5, top - spire]], (u, v) => (u < x + w * 0.4 + at(top) + (top - v) * 0.12 ? lit(f, 1.3) : lit(f, 0.7)))
      for (let y = top + 9; y < 190; y += 27) { const k = x + at(y) + w / 2 - 2; p.rect(k - 1, y - 1, 6, 11, lit(f, 0.55)); p.rect(k, y, 4, 9, glow); p.rect(k, y + 4, 4, 1, lit(f, 0.55)) }
    }
    const far = hex('#4a3d68'), near = hex('#2b2142')
    tower(72, 18, 96, 6, far, 34); tower(6, 34, 66, 8, near, 46); tower(50, 24, 122, -6, near, 36); tower(346, 26, 96, -7, far, 40)
    for (let k = 0; k < 3; k++) for (let x = 0; x < 384; x++) { const h = 158 + k * 15 + Math.sin(x / 41 + k * 2) * 5 + cloudy(x, k * 9, 26, 3 + k) * 8; for (let y = Math.floor(h); y < 216; y++) if (weave(x, y) < 0.35 + (y - h) / 14) p.set(x, y, fog[k]) }
    // Railings, stones, and a king who has come out to wave.
    for (let x = 0; x < 292; x += 9) { const h = x % 27 ? 24 : 32; p.rect(x, 216 - h, 2, h, near); p.poly([[x - 2, 216 - h], [x + 4, 216 - h], [x + 1, 211 - h - 1]], near) }
    p.rect(0, 197, 292, 2, near); p.rect(0, 209, 292, 2, near)
    const grave = (x: number, y: number, w: number, h: number, a: string, b: string) => piece(p, q => { q.ellipse(x + w / 2, y, w / 2, 8, hex('#a79cb4')); q.rect(x, y, w, h, u => (u > x + w - 5 ? hex('#857a96') : hex('#a79cb4'))); centered(q, a, x + w / 2, y + 1, near); centered(q, b, x + w / 2, y + 8, near) })
    grave(101, 186, 31, 30, 'BACK', 'AT 5'); grave(216, 190, 33, 26, 'GONE', 'OUT')
    stamp(p, creature(KEEPS.ossric, 'front'), 308, 119)
    for (const [x, y, s] of [[126, 30, 6], [146, 42, 4], [246, 22, 5], [100, 52, 4]]) { p.poly([[x, y], [x - s, y - s * 0.7], [x - s * 1.9, y + 1], [x - s, y]], INK); p.poly([[x, y], [x + s, y - s * 0.7], [x + s * 1.9, y + 1], [x + s, y]], INK); p.rect(x - 1, y - 2, 3, 4, INK) }
  } },

  // A floor that has nearly set.
  { key: 'matCinder', name: 'Perfectly Calm', price: 300, from: 'guardian', blurb: 'Only the edges are still molten. The Duchess is counting to ten.', paint(p) {
    const seeds = strewn(21, 150, 384, 216, 25), rock = colors('2b2630 332d39 3b3441'), heat = colors('7a2320 c8401e f27a24 ffc24a fff0a8')
    all(p, (x, y) => {
      let a = 1e9, b = 1e9, n = 0, w = Math.sin(y / 7) * 1.5, v = Math.cos(x / 8) * 1.5
      seeds.forEach(([u, s], i) => { const d = Math.hypot(u - x - w, s - y - v); if (d < a) { b = a; a = d; n = i } else if (d < b) b = d })
      const hot = clamp((out(x, y) - 0.72) * 1.7), gap = b - a, face = rock[Math.floor(hash2(n, 3) * 3)], [u, s] = seeds[n]
      if (gap < 1.1 + hot * 2.4) return hot > 0.04 ? ramp(heat, hot * 0.72 + (1 - gap / 3.5) * 0.35, x, y, 0.4) : hex('#1d1822')
      if (gap < 2.6 + hot * 2.4) return y < s && x < u + 5 ? lit(face, 1.17) : hot > 0.3 ? mix(face, heat[0], 0.55) : lit(face, 0.86)
      return hot > 0.45 && gap < 7 && weave(x, y) < 0.4 ? mix(face, heat[0], 0.35) : hash2(x, y, n) > 0.985 ? lit(face, 1.12) : face
    })
    // She was asked to count. There is no seven.
    piece(p, q => { q.poly([[26, 176], [70, 166], [150, 170], [212, 164], [226, 184], [208, 206], [120, 203], [42, 208], [20, 196]], (x, y) => (y < 172 + Math.sin(x / 9) ? hex('#5a5160') : y > 200 ? hex('#393242') : hex('#474050'))) })
    for (const [n, f] of [[1, hex('#26202c')], [0, hex('#cbb9b4')]] as [number, RGB][]) { text(p, '1 2 3 4 5 6', 38, 182 + n, f, 2); text(p, '8 9 10', 158, 182 + n, f, 2) }
    // Her cup, set down very carefully.
    piece(p, q => {
      q.ellipse(338, 176, 34, 21, hex('#cbb9b4')); q.ellipse(337, 174, 32, 19, CREAM); q.ellipse(338, 175, 23, 13, hex('#e6d6cc'))
      q.ellipse(362, 166, 9, 7, CREAM); q.ellipse(362, 166, 5, 4, hex('#e6d6cc'))
      q.poly([[317, 156], [359, 156], [352, 176], [345, 182], [331, 182], [324, 176]], u => (u < 326 ? hex('#fffaf0') : u > 346 ? hex('#cbb9b4') : CREAM)); q.ellipse(338, 156, 21, 8, hex('#fffaf0')); q.ellipse(338, 157, 18, 6, hex('#8f3f22')); q.ellipse(335, 156, 9, 2, hex('#c8683a'))
      q.rect(320, 166, 36, 2, u => ((u >> 1) % 2 ? hex('#e58a9a') : null))
      for (const x of [328, 338, 348]) { q.rect(x - 1, 170, 3, 3, hex('#e2596a')); q.set(x + 2, 173, hex('#5f9a58')) }
    })
    for (const [x, f] of [[330, 0], [341, 2]]) for (let i = 0; i < 30; i++) if (weave(x + i, i) < 1 - i / 34) { const u = x + Math.sin(i / 5 + f) * 4; p.set(u, 148 - i, hex('#a89aa6')); p.set(u + 1, 148 - i, hex('#7a6d7a')) }
  } },

  // An acorn, and what he will be.
  { key: 'matOak', name: 'The Shade of the King', price: 300, from: 'guardian', blurb: 'The oak is due in four hundred years. The shade has been sent on ahead.', paint(p) {
    const grass = colors('7fae4e 8bb957 97c360'), shade = colors('4c8046 548a4a 5c934e'), r = rng(6)
    const crown: number[][] = [[192, 74, 74, 50], [120, 84, 50, 36], [264, 84, 52, 36], [152, 44, 52, 32], [236, 42, 54, 32], [96, 112, 34, 22], [290, 112, 34, 22], [192, 30, 50, 24], [160, 110, 44, 24], [228, 110, 44, 24]]
    const inside = (x: number, y: number) => { const w = (cloudy(x, y, 11, 8, 2) - 0.5) * 11; if (crown.some(([cx, cy, a, b]) => Math.hypot((x - cx + w) / a, (y - cy + w) / b) < 1)) return true; const t = (y - 118) / 82; return t > 0 && t < 1 && Math.abs(x - 192 - (1 - t) * Math.sin(y / 14) * 2) < 13 - t * 5 + Math.pow(1 - t, 6) * 26 }
    all(p, (x, y) => { const dark = inside(x, y), t = cloudy(x, y, 44, 2); return ramp(dark ? shade : grass, t * 1.3 - 0.15, x, y, 0.3) })
    // Light through the leaves he hasn't got.
    for (const [x, y] of strewn(17, 26, 384, 130, 17, (x, y) => inside(x, y) && inside(x - 6, y - 4) && inside(x + 6, y + 4))) p.ellipse(x, y, 2 + r() * 2.5, 1.5 + r() * 1.5, hex('#67a056'))
    for (const [x, y] of strewn(30, 190, 384, 212, 9)) { const s = inside(x, y), f = s ? shade[0] : hex('#6d9c44'), h = s ? hex('#67a056') : hex('#b2d873'); p.line(x, y + 2, x - 1, y, f); p.set(x + 1, y + 1, h); p.set(x + 2, y, h) }
    const petals = colors('fff6e0 f7c948 ee8fa8 b79be6')
    for (const [x, y] of strewn(44, 120, 382, 214, 9, (x, y) => !inside(x, y) && out(x, y) > 0.86)) { const f = petals[Math.floor(r() * 4)]; for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, f); p.set(x, y, f === petals[1] ? hex('#b5702c') : petals[1]); p.set(x, y + 2, hex('#5d8c3e')) }
    const him = creature(KEEPS.quercus, 'front')
    p.ellipse(192, 211, 17, 3, shade[0]); stamp(p, him, 173, 171)
    // There is always a squirrel.
    piece(p, q => {
      const fur = hex('#b8683a'), light = hex('#d98a50')
      q.ellipse(338, 184, 9, 13, fur); q.ellipse(333, 173, 7, 7, light); q.ellipse(337, 175, 4, 4, fur); q.ellipse(322, 194, 8, 10, light); q.ellipse(319, 197, 4, 6, CREAM); q.ellipse(314, 181, 7, 6, light); q.rect(315, 173, 3, 4, fur); q.rect(311, 174, 2, 3, fur)
      q.rect(311, 180, 2, 2, INK); q.set(307, 183, INK); q.rect(311, 191, 5, 2, fur); q.rect(316, 203, 9, 2, fur)
    })
    for (const [x, y, f] of [[52, 40, 'f7c948'], [346, 58, 'ee8fa8'], [40, 150, 'fff6e0']] as [number, number, string][]) { const c = hex('#' + f); p.ellipse(x - 3, y, 3, 4, c); p.ellipse(x + 4, y - 1, 3, 4, c); p.ellipse(x - 2, y + 4, 2, 2, lit(c, 0.8)); p.ellipse(x + 3, y + 4, 2, 2, lit(c, 0.8)); p.rect(x, y - 3, 1, 8, INK) }
  } },

  // The plans of the Quiet King, by somebody who then left.
  { key: 'matPlans', name: 'Plans for a Quiet King', price: 340, from: 'guardian', blurb: 'Sheet 9 of 10. Sheet 10 explains how one is to wind him.', paint(p) {
    const blue = hex('#23518c'), line = hex('#2c5e9c'), chalk = hex('#dcebfa'), soft = hex('#86add8')
    all(p, (x, y) => (x % 12 === 0 || y % 12 === 0 ? line : cloudy(x, y, 50, 3) > 0.55 && weave(x, y) < 0.2 ? line : blue))
    frame(p, 5, 5, 374, 206, soft); frame(p, 8, 8, 368, 200, chalk)
    // His outline, taken from the life.
    const trace = (b: typeof KEEPS.rexTacet, view: 'front' | 'side', x: number, y: number) => {
      const s = creature(b, view), v = (u: number, w: number) => (s.solid(u, w) ? under(s, u, w).reduce((a, c) => a + c, 0) : -400)
      for (let j = 0; j < s.h; j++) for (let i = 0; i < s.w; i++) { const o = v(i, j), a = Math.max(Math.abs(o - v(i + 1, j)), Math.abs(o - v(i, j + 1))), edge = s.solid(i, j) !== s.solid(i + 1, j) || s.solid(i, j) !== s.solid(i, j + 1); if (edge) p.set(x + i, y + j, chalk); else if (s.solid(i, j) && a > 150 && weave(i, j) < 0.8) p.set(x + i, y + j, soft) }
    }
    trace(KEEPS.rexTacet, 'side', 16, 82); trace(KEEPS.rexTacet, 'front', 282, 24)
    const arrow = (x0: number, y0: number, x1: number, y1: number) => { p.line(x0, y0, x1, y1, chalk); const a = Math.atan2(y0 - y1, x0 - x1); for (const d of [-0.5, 0.5]) p.line(x1, y1, x1 + Math.cos(a + d) * 5, y1 + Math.sin(a + d) * 5, chalk) }
    text(p, 'KEY (LARGE)', 18, 62, chalk); arrow(38, 70, 34, 86); text(p, 'ARMS (REGRETTED)', 82, 198, chalk); arrow(116, 194, 82, 156)
    p.line(14, 182, 108, 182, soft); p.line(14, 179, 14, 185, soft); p.line(108, 179, 108, 185, soft); text(p, 'ONE KING', 36, 187, soft)
    text(p, 'TICK', 262, 78, soft); text(p, 'TOCK', 258, 90, soft); text(p, 'FACE: FIERCE, IF POSSIBLE', 272, 122, chalk)
    // Wheels, for those who like wheels.
    const wheel = (cx: number, cy: number, r: number, n: number) => { for (let i = 0; i < 720; i++) { const a = (i / 720) * TAU, R = r + (Math.floor((a / TAU) * n * 2) % 2 ? 3 : 0); p.set(cx + Math.cos(a) * R, cy + Math.sin(a) * R, chalk); p.set(cx + Math.cos(a) * r * 0.72, cy + Math.sin(a) * r * 0.72, soft); p.set(cx + Math.cos(a) * r * 0.22, cy + Math.sin(a) * r * 0.22, chalk) } for (let i = 0; i < n; i++) { const a = (i / n) * TAU, R = r + 1.5; p.line(cx + Math.cos(a) * r, cy + Math.sin(a) * r, cx + Math.cos(a) * (R + 1.5), cy + Math.sin(a) * (R + 1.5), chalk) } for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU + n; p.line(cx + Math.cos(a) * r * 0.22, cy + Math.sin(a) * r * 0.22, cx + Math.cos(a) * r * 0.72, cy + Math.sin(a) * r * 0.72, soft) } }
    wheel(36, 34, 17, 14); wheel(67, 22, 9, 8); wheel(228, 184, 15, 12); wheel(203, 194, 8, 7)
    p.rect(262, 158, 112, 48, blue); frame(p, 262, 158, 113, 49, chalk); p.line(262, 174, 374, 174, chalk); p.line(262, 190, 374, 190, chalk)
    text(p, 'THE QUIET ENGINE', 268, 164, chalk); text(p, 'SCALE: LIFE, SADLY', 268, 180, chalk); text(p, 'CHECKED BY: NOBODY', 268, 196, chalk)
    // Somebody stood a mug on it.
    const stain = tint(p, hex('#b58a5a'), 0.72) as (x: number, y: number) => RGB, at: Record<string, RGB> = {}
    for (let i = 0; i < 420; i++) { const a = (i / 420) * TAU; if (Math.sin(a * 2 + 1) > -0.82) for (const r of [12, 13]) { const x = Math.floor(352 + Math.cos(a) * r), y = Math.floor(142 + Math.sin(a) * r); p.set(x, y, at[`${x} ${y}`] ??= stain(x, y)) } }
  } },

  // Gregory at his full size. One plays on his waistcoat, or would, if he had one.
  { key: 'matGregory', name: 'Gregory Looms', price: 240, from: 'guardian', blurb: 'You\u2019re playing on his stomach. He says he doesn\u2019t mind. He says it slowly.', paint(p) {
    const wall = colors('8f7fc0 a294d0 b6a9de'), body = colors('231a42 2a204d 312659'), rim = hex('#6a58a8'), eye = hex('#fff3b0')
    all(p, (x, y) => ramp(wall, 0.9 - y / 230 + (Math.floor(x / 16) % 2 ? 0.06 : 0), x, y, 0.3))
    const edge = (y: number) => 30 + Math.sin(y / 17) * 5 + Math.sin(y / 5) * 2 + (y > 150 ? (y - 150) * 0.1 : 0)
    for (let y = 0; y < 216; y++) for (let x = Math.floor(edge(y)); x < 384 - edge(y + 40); x++) { const e = Math.min(x - edge(y), 384 - edge(y + 40) - x); p.set(x, y, e < 2 ? rim : ramp(body, 0.62 - (y / 216) * 0.55 + Math.sin(x * 0.12 + Math.sin(y * 0.04) * 2) * 0.16, x, y, 0.35)) }
    // The smile, which goes nearly all the way round.
    for (const s of [-1, 1]) { const x = 192 + s * 62; p.ellipse(x, 14, 27, 18, eye); p.ellipse(x, 14, 27, 18, (u, v) => (v < 3 + Math.abs(u - 192) * 0.03 ? body[2] : v < 5 ? rim : eye)); p.ellipse(x - s * 6, 21, 7, 8, INK); p.rect(x - s * 6 - 4, 15, 3, 3, CREAM) }
    const lip = (x: number) => 47 - Math.pow(Math.abs(x - 192) / 92, 2) * 24
    for (let x = 100; x <= 284; x++) { const h = 15 * Math.sqrt(1 - Math.pow((x - 192) / 93, 2)); for (let y = lip(x) - h * 0.3; y < lip(x) + h; y++) p.set(x, y, (x - 100) % 13 === 0 || Math.abs(y - lip(x) - h * 0.36) < 0.8 ? body[0] : eye) }
    // And he has hold of both ends of the mat.
    for (const s of [0, 1]) piece(p, q => {
      const X = (n: number) => (s ? 384 - n : n), dir = s ? -1 : 1
      for (const y0 of [74]) {
        q.poly([[X(-2), y0 + 74], [X(-2), y0 + 2], [X(26), y0 - 2], [X(38), y0 + 16], [X(38), y0 + 56], [X(22), y0 + 78]], (x, y) => ((x * dir + y) % 7 ? body[2] : hex('#3b2f69')))
        for (let i = 0; i < 4; i++) { const y = y0 + 4 + i * 18, c = curve([[X(26), y + 4], [X(44), y - 1], [X(58), y + 7]]); limb(q, c, 8, 5, [INK, body[1], hex('#3b2f69'), hex('#54458c')]); q.poly([[X(56), y + 1], [X(74), y + 11], [X(55), y + 12]], (_x, v) => (v < y + 7 ? eye : hex('#d8b878'))) }
      }
    })
    // The bottom of him, and the whole of Percival.
    for (let x = 0; x < 384; x++) { const h = Math.abs(((x + 9) % 26) - 13) * 1.1 + (Math.floor((x + 9) / 26) % 2) * 5; for (let y = 216 - h - 3; y < 216; y++) p.set(x, y, y < 214 - h ? rim : ramp(wall, 0.25, x, y)) }
    const small = creature(PASSES.percival, 'front')
    p.ellipse(192, 209, 26, 5, body[0]); stamp(p, small, 148, 122, { ink: (c, u, v) => (v < 55 || u < 26 || u > 60 || (c[2] > c[1] + 22 && c[0] < 112 && c[2] > 52) ? null : c) })
  } },

  // The soup, from above.
  { key: 'matSoup', name: 'Soup of the Day', price: 180, from: 'guardian', blurb: 'It\u2019s been on since spring. Please don\u2019t stir it. It gets ideas.', paint(p) {
    const soup = colors('6f8a2c 7a9632 859f39'), cx = 192, cy = 108
    all(p, (x, y) => { return (Math.floor(x / 12) + Math.floor(y / 12)) % 2 ? hex('#2f3a62') : hex('#eee6d2') })
    const ring = (rx: number, ry: number, f: Parameters<typeof p.ellipse>[4], dx = 0, dy = 0) => p.ellipse(cx + dx, cy + dy, rx, ry, f)
    ring(190, 113, tint(p, INK, 0.4), 3, 5); ring(186, 111, hex('#8f7f70')); ring(185, 110, (x, y) => (x + y * 1.6 < 330 ? hex('#fff8e6') : hex('#e2d4ba'))); ring(178, 104, (x, y) => { const a = Math.floor(((Math.atan2((y - cy) * 1.7, x - cx) + Math.PI) / TAU) * 96); return a % 4 < 2 ? hex('#c8463a') : hex('#f3e6c9') }); ring(174, 101, hex('#e2d4ba')); ring(171, 99, hex('#a3957f')); ring(168, 97, hex('#4d5f22'))
    ring(167, 95, (x, y) => { const u = x - cx, v = (y - cy) * 1.7, d = Math.hypot(u, v), a = Math.atan2(v, u), t = Math.sin(a * 2 + d / 24 + cloudy(x, y, 40, 5) * 3); return ramp(soup, 0.5 + t * 0.42, x, y, 0.3) }, 0, 2)
    const r = rng(12), rim = (a: number, k: number): [number, number] => [cx + Math.cos(a) * 167 * k, cy + 2 + Math.sin(a) * 95 * k]
    const float = (draw: (q: typeof p) => void) => piece(p, draw, 0.4)
    for (const [a, k] of [[0.35, 0.86], [2.5, 0.84], [3.5, 0.88], [5.75, 0.84], [1.3, 0.86]]) { const [x, y] = rim(a, k); float(q => { q.ellipse(x, y, 9, 7, hex('#e07b2c')); q.ellipse(x - 1, y - 1, 7, 5, hex('#f49a42')); q.ellipse(x - 1, y - 1, 3, 2, hex('#e07b2c')) }) }
    for (const [a, k] of [[0.8, 0.82], [2.85, 0.8], [4.05, 0.84], [5.3, 0.86], [1.85, 0.87]]) { const [x, y] = rim(a, k); float(q => { q.poly([[x - 7, y - 3], [x + 2, y - 8], [x + 8, y + 1], [x - 1, y + 6]], (u, v) => (hash2(u, v, 4) > 0.86 ? hex('#a8702e') : v < y - 2 ? hex('#ecc278') : hex('#d6a154'))) }) }
    // Bubbles, some of which are looking.
    for (let i = 0; i < 26; i++) { const [x, y] = rim(r() * TAU, 0.72 + r() * 0.22), s = 1.5 + r() * 3; p.ellipse(x, y, s, s, hex('#a8c25a')); p.ellipse(x + 0.6, y + 0.6, s - 0.8, s - 0.8, hex('#93ad47')); p.set(x - 1, y - 1, CREAM) }
    for (const [x, y] of [[92, 42], [109, 37]]) { p.ellipse(x, y, 9, 8, hex('#4d5f22')); p.ellipse(x, y - 0.5, 8, 7, CREAM); p.ellipse(x + 3, y + 2, 3.5, 3.5, hex('#c8463a')); p.ellipse(x + 3, y + 2, 1.8, 2, INK) }
    // A tail, which the menu doesn't mention.
    piece(p, q => { limb(q, curve([[238, 36], [246, 27], [260, 32], [264, 43], [277, 46]]), 7, 2, colors('2c3a14 5c7a4e 7fa36a a8c88e')); q.ellipse(237, 39, 11, 3, hex('#4d5f22')) }, 0.2)
    // The spoon has been in there for some time. The end is gone.
    piece(p, q => { limb(q, curve([[270, 160], [318, 180], [392, 214]]), 4, 7, colors('4a2c1c 8a5634 b87c48 dca868')); q.ellipse(360, 199, 2.5, 2.5, hex('#4a2c1c')); for (const [x, y, s] of [[266, 156, 6], [264, 164, 4], [273, 166, 5], [272, 155, 4]]) { q.ellipse(x, y, s, s, hex('#93ad47')); q.ellipse(x - 1, y - 1, s * 0.5, s * 0.5, hex('#a8c25a')) } })
    piece(p, q => { q.poly([[-4, 182], [30, 170], [52, 220], [-4, 224]], (x, y) => ((x + y * 2) % 13 < 2 ? hex('#e58a7a') : CREAM)); q.line(0, 190, 40, 214, hex('#d8cdb4')) })
  } },

  // Four hundred yards of it, and this is the bit that came out flat.
  { key: 'matKnit', name: 'One of Nana\u2019s Flat Ones', price: 220, from: 'guardian', blurb: 'It was going to be a scarf for a grandchild. The grandchild is this shape.', paint(p) {
    const yarn = colors('34506e f3ead6 cf4b45 e8b13f 5f9a78'), W = 64, H = 44, chart = Array.from({ length: H }, () => Array<number>(W).fill(0))
    const put = (x: number, y: number, rows: string[], c: number, flip = false) => rows.forEach((row, j) => [...row].forEach((b, i) => { if (b !== '.' && y + j >= 0 && y + j < H) chart[y + j][(x + (flip ? row.length - 1 - i : i) + W) % W] = b === '#' ? c : +b }))
    const moose = ['#.#.#.#....', '.#####.....', '...#.......', '.###.......', '####......#', '..#########', '...########', '...########', '...#.#.#.#.', '...#.#.#.#.', '...#.#.#.#.'], heart = ['.#...#.', '#######', '#######', '.#####.', '..###..', '...#...'], flake = ['..#..', '.#.#.', '#.3.#', '.#.#.', '..#..']
    const row = (y: number, f: (x: number) => number) => { for (let x = 0; x < W; x++) chart[y][x] = f(x) }
    for (const [a, b] of [[0, 1], [H - 1, H - 2]]) { row(a, () => 2); row(b, x => (x % 4 < 2 ? 3 : 2)) }
    row(13, x => (x % 4 === 0 ? 1 : x % 4 === 2 ? 2 : 0)); row(14, x => (x % 4 === 0 ? 2 : 0)); row(H - 10, x => (x % 4 === 0 ? 2 : 0)); row(H - 9, x => (x % 4 === 0 ? 1 : x % 4 === 2 ? 2 : 0))
    for (const x of [0, 32]) { put(x + 2, 2, moose, 1, true); put(x + 14, 4, heart, 2); put(x + 22, 2, moose, 1) }
    for (let i = 0; i < 8; i++) put(1 + i * 8, H - 7, flake, i % 2 ? 1 : 4)
    for (let y = 16; y < H - 11; y++) for (const x of [0, 1, 62, 63]) chart[y][x] = (y + x) % 4 < 2 ? 2 : (x + y) % 4 === 2 ? 1 : 3
    all(p, (x, y) => {
      const u = x % 6, side = u < 3 ? u : 5 - u, n = y - side + 3, row = clamp(Math.floor(n / 5), 0, H - 1), v = ((n % 5) + 5) % 5, c = yarn[chart[row][Math.floor(x / 6)]], still = c === yarn[0]
      return v === 4 ? lit(c, still ? 0.86 : 0.74) : u === 0 || u === 5 ? lit(c, still ? 0.93 : 0.86) : v === 0 ? lit(c, still ? 1.05 : 1.12) : c
    })
    // It isn't finished.
    piece(p, q => {
      limb(q, curve([[384, 150], [352, 163], [360, 180], [330, 186], [322, 204], [300, 218]]), 1.2, 1.2, colors('5a1f28 a83a3c cf4b45 e8756a'))
      for (const [a, b, c, d] of [[300, 210, 372, 122], [292, 132, 370, 206]]) { q.line(a, b, c, d, hex('#c3cad6'), 3); q.line(a, b, c, d, hex('#ffffff'), 1) } q.ellipse(373, 120, 6, 6, hex('#cf4b45')); q.ellipse(371, 118, 2, 2, hex('#f6a090')); q.ellipse(289, 130, 6, 6, hex('#cf4b45')); q.ellipse(287, 128, 2, 2, hex('#f6a090'))
      q.ellipse(338, 176, 20, 19, (x, y) => { const t = Math.floor((x * 0.8 + Math.sin(y / 9) * 6 + y * (x > 338 ? 0.9 : -0.5)) / 2.6) % 3; return t === 0 ? hex('#c78f28') : (x - 338) * 0.6 + (y - 176) > 9 ? hex('#d69c33') : t === 1 ? hex('#e8b13f') : hex('#f6cf6e') })
    })
  } },

  // What has grown round Sir Oswin while he waited.
  { key: 'matOswin', name: 'The Long Wait', price: 250, from: 'guardian', blurb: 'He put his sword down for a moment. That was two kings ago.', paint(p) {
    const slab = colors('8f9a92 97a299 9faaa0'), joint = hex('#74885f'), moss = colors('4f7a35 639044 7fae4e')
    all(p, (x, y) => {
      const row = Math.floor((y + 14) / 46), off = [10, 46, 22, 60, 34][row], col = Math.floor((x + off) / 74), u = (x + off) % 74, v = (y + 14) % 46, w = cloudy(x, y, 9, 4, 2) * 3, f = slab[Math.floor(hash2(col, row, 7) * 3)]
      if (u < 1 + w || v < 1 + w) return weave(x, y) < 0.35 ? moss[0] : joint
      if (u < 3 + w || v < 3 + w) return lit(f, 1.1)
      return cloudy(x, y, 30, 11) > 0.62 && weave(x, y) < 0.4 ? lit(f, 0.93) : f
    })
    // Moss from the edges in.
    for (let y = 0; y < 216; y++) for (let x = 0; x < 384; x++) { const t = Math.max(Math.abs(x - 192) / 192, Math.abs(y - 108) / 108 - 0.02) + (cloudy(x, y, 26, 6) - 0.5) * 0.42; if (t > 0.9) p.set(x, y, t < 0.925 ? moss[0] : ramp(moss, (cloudy(x, y, 7, 9, 2) - 0.2) * 1.5, x, y, 0.5)) }
    // The sword along the bottom, and the ivy that has it now.
    piece(p, q => {
      q.poly([[92, 184], [330, 184], [348, 189], [330, 194], [92, 194]], (_x, y) => (y < 187 ? hex('#eef3f6') : y < 190 ? hex('#c3ced2') : hex('#93a2aa'))); q.rect(104, 188, 190, 2, hex('#aab8be'))
      q.rect(84, 168, 9, 42, (x, y) => (x < 87 ? hex('#f6d36a') : y > 200 ? hex('#a87a28') : hex('#d8a83a'))); q.rect(46, 184, 38, 10, x => ((x >> 2) % 2 ? hex('#7a4a34') : hex('#94603f'))); q.ellipse(41, 189, 8, 8, hex('#d8a83a')); q.ellipse(39, 187, 4, 4, hex('#f6d36a'))
    })
    const ivy = (pts: [number, number][], seed: number) => { const c = curve(pts), r = rng(seed); limb(p, c, 1.2, 0.6, colors('2c4a24 3d6630 4f7a35 639044')); piece(p, q => { for (let i = 4; i < c.length; i += 9) { const [u, v] = along(c, i), s = (i / 9) % 2 < 1 ? 1 : -1; leaf(q, c[i][0], c[i][1], Math.atan2(v, u) + s * (0.9 + r() * 0.5), 7 + r() * 4, 3 + r(), r() > 0.4 ? hex('#4f8f3c') : hex('#6cab48')) } }) }
    ivy([[120, 216], [130, 186], [160, 196], [184, 178], [214, 197], [240, 182], [262, 192]], 3); ivy([[384, 60], [360, 50], [350, 26], [318, 22], [296, 8]], 5); ivy([[0, 70], [20, 54], [26, 30], [58, 24], [84, 6]], 8); ivy([[0, 128], [16, 144], [12, 170], [30, 190], [60, 178]], 11); ivy([[384, 118], [366, 134], [370, 160], [350, 180], [318, 176]], 14)
    const bloom = (x: number, y: number, f: RGB) => piece(p, q => { for (let i = 0; i < 5; i++) q.ellipse(x + Math.cos((i / 5) * TAU) * 3, y + Math.sin((i / 5) * TAU) * 3, 2.3, 2.3, i > 2 ? lit(f, 1.2) : f); q.ellipse(x, y, 1.6, 1.6, hex('#f7c948')) })
    for (const [x, y, f] of [[34, 18, 0], [66, 12, 1], [12, 92, 1], [370, 88, 0], [330, 10, 1], [362, 24, 0], [150, 204, 0], [276, 205, 1], [14, 206, 0], [240, 8, 1], [138, 9, 0]]) bloom(x, y, f ? hex('#f3ead6') : hex('#ee8fa8'))
    piece(p, q => { for (const [x, y, s] of [[338, 200, 8], [354, 206, 5], [369, 196, 10]]) { q.rect(x - s * 0.3, y, s * 0.7, s * 1.2, CREAM); q.ellipse(x, y, s, s * 0.7, (_u, v) => (v < y + 1 ? hex('#d8483f') : null)); q.rect(x - s * 0.5, y - s * 0.4, 2, 2, CREAM); q.rect(x + s * 0.3, y - s * 0.3, 2, 2, CREAM); q.set(x - 1, y - 1, CREAM) } })
    // The wren, who is in charge.
    piece(p, q => { q.ellipse(108, 176, 8, 7, hex('#a86a3c')); q.ellipse(106, 179, 5, 4, hex('#ecd3a8')); q.ellipse(101, 170, 5, 5, hex('#b87a48')); q.poly([[113, 172], [122, 162], [119, 176]], hex('#7a4a2c')); q.poly([[97, 169], [92, 171], [97, 172]], hex('#e8a83a')); q.rect(99, 168, 2, 2, INK); q.line(98, 166, 103, 166, hex('#ecd3a8')) })
  } },
]
