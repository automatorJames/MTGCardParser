import { type Fill, hex, type Pixels, type RGB } from '../pixels.ts'
import { type Beast, EMBER, FLAME, INK, legs, sink, WHITE } from './tools.ts'

type Spot = [number, number]
/** A color with its light and its dark. */
type Tones = [mid: RGB, hi: RGB, lo: RGB]

/** A bent limb: through the points in straight runs, from one thickness to another. */
const rope = (p: Pixels, pts: Spot[], from: number, to: number, f: Fill, du = 0, dv = 0) => {
  const n = 14 * (pts.length - 1)
  for (let i = 0; i <= n; i++) {
    const k = Math.min(pts.length - 2, Math.floor(i / 14)), t = i / 14 - k, [a, b] = [pts[k], pts[k + 1]], r = from + (to - from) * (i / n), x = a[0] + (b[0] - a[0]) * t + du * r, y = a[1] + (b[1] - a[1]) * t + dv * r
    if (r < 1) p.rect(Math.floor(x), Math.floor(y), 1, 1, f); else p.ellipse(x, y, r, r, f)
  }
}
/** The same, round: dark below, and with a light along the top of it. */
const limb = (p: Pixels, pts: Spot[], from: number, to: number, [mid, hi, lo]: Tones) => { rope(p, pts, from, to, lo); rope(p, pts, from * 0.78, to * 0.78, mid, -0.22, -0.3); if (from > 1.4) rope(p, pts, from * 0.3, to * 0.3, hi, -1, -1.3) }
const lump = (p: Pixels, x: number, y: number, rx: number, ry: number, [mid, hi, lo]: Tones) => p.ellipse(x, y, rx, ry, (u, v) => { const t = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.85; return t < -0.5 ? hi : t > 0.4 ? lo : mid })
/** Runs a smooth line through the points, so that a tail or a tentacle curls and doesn't bend. */
const curl = (pts: Spot[], n = 5): Spot[] => pts.slice(1).flatMap((b, i) => {
  const a = pts[i], z = pts[i - 1] ?? a, c = pts[i + 2] ?? b
  return Array.from({ length: n }, (_, k): Spot => { const t = (k + 1) / n, g = (j: 0 | 1) => 0.5 * (2 * a[j] + (b[j] - z[j]) * t + (2 * z[j] - 5 * a[j] + 4 * b[j] - c[j]) * t * t + (3 * a[j] - z[j] - 3 * b[j] + c[j]) * t * t * t); return [g(0), g(1)] })
}).reduce<Spot[]>((l, s) => (l.push(s), l), [pts[0]])

const DUSK: Tones = [hex('#293570'), hex('#6780d6'), hex('#181d47')], PIT = hex('#0d0f26')
const FLESH: Tones = [hex('#a85a63'), hex('#eda184'), hex('#6b3347')], HOLLOW = hex('#2c1220'), CLAW: Tones = [hex('#6b3140'), hex('#b0605c'), hex('#421c2c')]
const JADE: Tones = [hex('#84d0aa'), hex('#dcf9e6'), hex('#4b9c80')], DEEP = hex('#2f7462')
const ROBE: Tones = [hex('#3c5cc4'), hex('#7c9bf2'), hex('#27397f')], LAVA = hex('#e2501e')
const RUST: Tones = [hex('#dc7f2c'), hex('#f8b654'), hex('#a5521f')], PLUM: Tones = [hex('#8f7cae'), hex('#c6b6dc'), hex('#5d4c80')]

/** Torment. */
export const TORMENT = {
  /** A mantis made of darkness: white slanting eyes in a long skull, teeth like a comb, folded scythes for arms, and from the waist down only smoke. */
  nantukoShade: { w: 58, h: 60, body: 38, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : 29, foot = 56, s = legs(step), dip = sink(step), top = 26 + dip
    // The smoke it stands on: tongues of it that curl the other way at each step.
    const wisp = (u: number, k: number, tall: number, f: RGB) => { const d = side ? -1 : Math.sign(u), x = cx + u; rope(p, curl([[cx + u * 0.2, 43], [cx + u * 0.6 + s * k, 48], [x, foot - 2], [x + d * 5, foot - 2 - (s * k > 0 ? 1 : 0)], [x + d * 7, foot - 5 - tall], [x + d * (4 + s * k), foot - 7 - tall]]), 3.2, 0.8, f) }
    p.ellipse(cx, foot - 1, 9, 1.8, PIT); wisp(side ? -5 : -8, 1, 3, PIT); wisp(8, -1, 1, side ? DUSK[2] : PIT); wisp(-4, -1, 0, DUSK[2]); wisp(4, 1, 0, DUSK[2])
    const arm = (x: number, d: number, up: number, near: boolean) => {
      const t: Tones = near ? DUSK : [DUSK[2], DUSK[0], PIT], e: Spot = [x + d * 9, top + 13 + up], w: Spot = [x + d * 13, top - 1 + up], c: Spot = [x + d * 9, top + 19 + up]
      limb(p, [[x, top + 3], e], 3.2, 2.4, t); limb(p, [e, w], 2.4, 2, t)
      // The scythe, folded back down from the wrist, with its teeth inward.
      p.poly([[w[0] - 2, w[1] - 2], [w[0] + 3, w[1]], [w[0] + d * 3 + 1, w[1] + 9], [c[0] + d * 5, c[1] - 3], [c[0] + d, c[1] + 4], [c[0] + d * 3, c[1] - 6]], t[0])
      p.line(w[0] + d * 3, w[1] + 2, w[0] + d * 3, w[1] + 11, t[1]); p.line(w[0] + d * 3, w[1] + 11, c[0] + d, c[1] + 3, t[1])
      for (let i = 0; i < 4; i++) p.rect(w[0] - d * (2.5 - i * 0.2) - (d < 0 ? 0 : 1), w[1] + 2 + i * 3, 2, 1, t[1])
    }
    if (side) {
      arm(cx + 8, 1, -s * 1.5 + 2, false)
      limb(p, curl([[cx + 1, 50], [cx + 2, 45], [cx - 3, 39], [cx - 1, top + 5]]), 2.4, 6.4, DUSK); lump(p, cx - 1, top + 4, 8, 7, DUSK)
      for (let i = 0; i < 4; i++) p.line(cx - 8 + i * 0.6, top + 4 + i * 5, cx - 12 + i, top + 1 + i * 5, DUSK[0], 2)
      limb(p, [[cx + 2, top + 1], [cx + 5, top - 7]], 3, 2.6, DUSK)
      arm(cx + 3, 1, s * 1.5 + 5, true)
    } else {
      limb(p, curl([[cx + s, 51], [cx - s, 46], [cx, 38]]), 2, 4.6, DUSK); lump(p, cx, top + 7, 7, 9, DUSK)
      if (back) { p.line(cx, top + 1, cx, 44, DUSK[1]); for (const y of [4, 9, 14]) { p.line(cx - 4, top + y - 2, cx, top + y, DUSK[2]); p.line(cx + 4, top + y - 2, cx + 1, top + y, DUSK[2]) } }
      else for (const y of [7, 10, 13]) { p.line(cx - 4, top + y - 1, cx - 1, top + y, DUSK[2]); p.line(cx + 3, top + y - 1, cx + 1, top + y, DUSK[2]) }
      limb(p, [[cx - 10, top + 3], [cx, top + 1], [cx + 10, top + 3]], 4, 4, DUSK); limb(p, [[cx, top + 1], [cx, top - 5]], 2.6, 2.6, DUSK)
      arm(cx - 10, -1, s * 1.5, true); arm(cx + 10, 1, -s * 1.5, true)
    }
    // The head: a tall crown, ears like fins, and the feelers that hang beside the jaw.
    const hx = side ? cx + 6 : cx, hy = top - 15
    const hang = (x: number, long: number, d: number) => rope(p, curl([[x, hy + 6], [x + d, hy + 10], [x + d - s, hy + 6 + long]]), 1.2, 0.8, DUSK[2])
    if (side) {
      p.poly([[hx - 4, hy], [hx - 14, hy - 5], [hx - 5, hy + 6]], DUSK[2]); hang(hx - 6, 15, -1); hang(hx - 4, 12, 0)
      lump(p, hx, hy, 8.5, 8, DUSK)
      p.poly([[hx - 2, hy + 3], [hx + 8, hy], [hx + 11, hy + 9], [hx + 7, hy + 15 + dip], [hx + 3, hy + 14 + dip], [hx - 1, hy + 9]], DUSK[0]); p.poly([[hx + 4, hy + 8], [hx + 10, hy + 7], [hx + 9, hy + 12 + dip], [hx + 5, hy + 13 + dip]], PIT)
      for (const u of [5, 7, 9]) { p.rect(hx + u, hy + 7, 1, 2, WHITE); p.rect(hx + u, hy + 11 + dip, 1, 1, WHITE) }
      p.poly([[hx + 1, hy - 3], [hx + 9, hy + 1], [hx + 7, hy + 5], [hx + 2, hy + 3]], PIT)
    } else {
      for (const d of [-1, 1]) { p.poly([[hx + d * 5, hy - 1], [hx + d * 13, hy - 7], [hx + d * 11, hy + 1], [hx + d * 6, hy + 6]], d < 0 ? DUSK[0] : DUSK[2]); p.line(hx + d * 6, hy + 1, hx + d * 11, hy - 4, DUSK[1]); hang(hx + d * 7, 15, d); hang(hx + d * 5, 12, d) }
      lump(p, hx, hy, 8.5, 8.5, DUSK)
      if (back) { for (const y of [-4, 0, 4]) p.line(hx - 4, hy + y, hx + 4, hy + y, DUSK[2]); p.line(hx, hy - 7, hx, hy + 8, DUSK[1]) }
      else {
        p.poly([[hx - 6, hy + 3], [hx + 6, hy + 3], [hx + 4, hy + 14 + dip], [hx + 2, hy + 16 + dip], [hx - 2, hy + 16 + dip], [hx - 4, hy + 14 + dip]], DUSK[0]); p.poly([[hx - 3, hy + 8], [hx + 3, hy + 8], [hx + 2, hy + 14 + dip], [hx - 2, hy + 14 + dip]], PIT)
        for (const u of [-3, -1, 1]) { p.rect(hx + u, hy + 8, 1, 2, WHITE); p.rect(hx + u, hy + 12 + dip, 1, 2, hex('#b9c6ee')) } p.rect(hx + 2, hy + 8, 1, 2, WHITE)
        for (const d of [-1, 1]) p.poly([[hx + d * 1, hy + 4], [hx + d * 8, hy - 3], [hx + d * 8, hy + 2], [hx + d * 4, hy + 6]], PIT)
        p.line(hx - 4, hy - 5, hx - 1, hy - 2, DUSK[2]); p.line(hx + 3, hy - 5, hx, hy - 2, DUSK[2])
      }
    }
  }, spark(p, view, step) {
    const dip = sink(step), cx = view === 'side' ? 31 : 29, hy = 11 + dip, eye = hex('#f6f9ff')
    if (view === 'side') p.poly([[cx + 2, hy - 1], [cx + 8, hy + 1.6], [cx + 6, hy + 4], [cx + 3, hy + 2]], eye)
    else if (view === 'front') for (const d of [-1, 1]) p.poly([[cx + d * 1.6, hy + 3.6], [cx + d * 7, hy - 1.6], [cx + d * 7.4, hy + 1.4], [cx + d * 4, hy + 4.8]], eye)
    // Motes of blue that fall upward.
    for (let i = 0; i < 9; i++) { const x = (i * 23 + 5) % 54 + 2, y = 54 - ((i * 17 + step * 4) % 48); if (!p.solid(x, y)) p.set(x, y, i % 3 ? hex('#4460d0') : hex('#9db4ff')) }
  } },

  /** A horror with a hole where a head would be, on four legs like a spider's: one arm is a ragged cleaver held high, the other three long claws. */
  facelessButcher: { w: 74, h: 60, body: 38, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 35 : 37, foot = 57, s = legs(step), dip = sink(step), top = 19 + dip, hip = 41 + dip
    const leg = (x: number, d: number, out: number, up: number, near: boolean) => { const t: Tones = near ? FLESH : CLAW, k: Spot = [x + d * out * 0.6, hip - 6 - up], f: Spot = [x + d * out, foot - up]; limb(p, [[x, hip], k], 2.4, 1.8, t); p.poly([[k[0] - 2, k[1] - 1], [k[0] + 2, k[1] - 2], [f[0] + d, f[1]], [f[0], f[1] + 1]], CLAW[near ? 0 : 2]); p.line(k[0], k[1], f[0], f[1], near ? CLAW[1] : CLAW[0]) }
    // The arm that is a cleaver: up from the shoulder, and hanging from the wrist a blade with a torn back edge.
    const chop = (x: number, y: number, d: number, lift: number) => {
      const e: Spot = [x + d * 9, y + 1 - lift * 0.4], w: Spot = [x + d * 14, y - 10 - lift]
      limb(p, [[x, y], e], 3.6, 2.6, FLESH); limb(p, [e, w], 2.8, 2.4, FLESH)
      const at = (u: number, v: number): Spot => [w[0] + d * u, w[1] + v]
      p.poly([at(-2, -3), at(4, -4), at(11, -1), at(12, 21), at(9, 27), at(7, 21), at(4, 25), at(3, 17), at(0, 19), at(0, 8)], CLAW[0]); p.poly([at(9, -2), at(11, -1), at(12, 21), at(9, 27), at(8.4, 21)], hex('#f0c9b0'))
      p.line(...at(3, 6), ...at(5, 19), CLAW[2]); p.line(...at(6, 9), ...at(7, 17), CLAW[2]); p.line(...at(2, 7), ...at(3, 14), CLAW[1]); p.ellipse(...at(6, 3), 1.7, 1.7, HOLLOW)
      lump(p, w[0], w[1], 3, 2.8, FLESH)
    }
    const grab = (x: number, y: number, d: number, sway: number, near: boolean) => {
      const t: Tones = near ? FLESH : [FLESH[2], FLESH[0], CLAW[2]], e: Spot = [x + d * 9, y + 1], w: Spot = [x + d * 15, y - 6 + sway]
      limb(p, [[x, y], e], 3.4, 2.4, t); limb(p, [e, w], 2.4, 2.4, t)
      for (const [u, v, a, b] of [[-4, 7, -5, 17], [1, 9, 2, 21], [6, 6, 9, 16]]) { const k: Spot = [w[0] + d * u, w[1] + v]; rope(p, [w, k], 1.7, 1.3, t[0]); p.poly([[k[0] - 1.6, k[1] - 1], [k[0] + 1.6, k[1] - 1], [w[0] + d * a, w[1] + b]], CLAW[near ? 0 : 2]); p.set(k[0], k[1], t[1]) }
      p.line(w[0], w[1], w[0] + d * 6, w[1] - 6, CLAW[0], 2)
    }
    const hole = (x: number, y: number, rx: number, ry: number) => { p.ellipse(x, y, rx, ry, FLESH[1]); p.ellipse(x + 0.4, y + 0.4, rx - 0.9, ry - 0.9, HOLLOW) }
    if (side) {
      grab(cx - 3, top + 1, -1, s, false)
      leg(cx - 8, -1, 13, s > 0 ? 2 : 0, false); leg(cx + 1, 1, 14, s < 0 ? 2 : 0, false)
      const spine = curl([[cx - 9, hip - 2], [cx + 1, hip - 1], [cx + 5, hip - 8], [cx, top + 4]])
      for (let i = 0; i < 4; i++) { const [x, y] = [[cx - 13, hip - 5], [cx - 3, hip - 7], [cx - 2, hip - 13], [cx - 6, top + 5]][i]; p.poly([[x + 1, y + 4], [x - 4, y - 2], [x + 5, y + 1]], CLAW[0]) }
      limb(p, spine, 5, 5.2, FLESH);
      leg(cx - 7, -1, 7, s < 0 ? 2 : 0, true); leg(cx, 1, 7, s > 0 ? 2 : 0, true)
      hole(cx - 3, hip, 2.9, 2.5); hole(cx + 4, hip - 6, 2.9, 2.9)
      lump(p, cx + 1, top + 2, 8, 8, FLESH); p.poly([[cx - 5, top - 1], [cx - 4, top - 9], [cx, top - 6], [cx + 2, top - 10], [cx + 8, top - 1]], FLESH[0]); p.line(cx - 4, top - 8, cx - 1, top - 5, FLESH[1]); p.line(cx, top - 6, cx + 2, top - 9, FLESH[1])
      hole(cx + 5, top - 2, 4, 4.6); for (const y of [4, 6, 8]) p.line(cx + 1, top + y, cx + 6, top + y - 1, FLESH[2])
      chop(cx + 5, top + 3, 1, s * 1.5)
    } else {
      const e = back ? 1 : -1
      for (const d of [-1, 1]) leg(cx + d * 4, d, 20, d * s > 0 ? 2 : 0, false)
      if (!back) { limb(p, [[cx, hip], [cx, top + 6]], 5.4, 5, FLESH); for (const y of [0, -6, -12]) hole(cx, hip + y, 2.6, 2.2) }
      else { limb(p, [[cx, hip], [cx, top + 6]], 5.4, 5, FLESH); for (const y of [0, -5, -10, -15]) p.poly([[cx - 3, hip + y - 2], [cx + 3, hip + y - 2], [cx, hip + y + 4]], CLAW[0]) }
      for (const d of [-1, 1]) leg(cx + d * 3, d, 11, d * s < 0 ? 2 : 0, true)
      lump(p, cx, hip + 1, 6, 4, FLESH); if (!back) hole(cx, hip, 2.6, 2.1)
      grab(cx - e * 8, top + 1, -e, -s, true); chop(cx + e * 8, top + 1, e, s * 1.5)
      lump(p, cx, top + 3, 11, 8, FLESH)
      // A collar of torn hide, and in it nothing at all.
      p.poly([[cx - 8, top + 1], [cx - 7, top - 7], [cx - 3, top - 5], [cx, top - 10], [cx + 3, top - 5], [cx + 7, top - 8], [cx + 8, top + 1]], back ? FLESH[0] : FLESH[2])
      if (back) { p.line(cx - 6, top - 6, cx - 3, top - 4, FLESH[1]); p.line(cx - 3, top - 5, cx, top - 9, FLESH[1]); p.line(cx + 3, top - 4, cx + 6, top - 6, FLESH[1]); p.line(cx, top - 6, cx, top + 10, FLESH[2]); for (const d of [-1, 1]) p.line(cx + d * 3, top + 7, cx + d * 7, top + 1, FLESH[2]) }
      else { hole(cx, top - 1, 6, 5.6); for (const d of [-1, 1]) for (const y of [7, 9]) p.line(cx + d * 2, top + y, cx + d * 7, top + y - 2, FLESH[2]) }
    }
  } },

  /** A hill of pale green water that has gone for a walk: folds down its sides, two feelers that curl from its back, a sleepy eye, a mouth that drips, and a fish that lives in it. */
  aquamoeba: { w: 68, h: 50, body: 33, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 29 : 34, foot = 47, s = legs(step), dip = sink(step), y = 25 + dip
    p.ellipse(cx + (side ? 3 : 0), foot - 1, side ? 27 : 26, 2.4, DEEP); p.ellipse(cx + (side ? 2 : 0) - s, foot - 1.5, side ? 24 : 23, 1.6, JADE[2])
    const leg = (x: number, out: number, up: number, t = JADE) => { limb(p, [[x, y + 6], [x + out, foot - 4 - up]], 5, 4, t); if (!up) p.poly([[x + out - 4, foot - 6], [x + out + 4, foot - 6], [x + out + 7, foot], [x + out - 7, foot]], t[0]); else { p.rect(x + out - 1, foot - 2, 1, 2, t[0]) } p.line(x + out - 2, y + 10, x + out - 2, foot - 4 - up, t[1]) }
    const FAR: Tones = [JADE[2], JADE[0], DEEP]
    const feeler = (pts: Spot[], t = JADE) => limb(p, curl(pts), 3.2, 1.1, t)
    const fish = (x: number, v: number, d: number) => { p.ellipse(x, v, 3, 2, hex('#ff9d4a')); p.poly([[x - d * 2, v], [x - d * 6, v - 3], [x - d * 6, v + 3]], hex('#e9762c')); p.set(x + d * 1.6, v - 0.6, INK) }
    const eye = (x: number, v: number) => { p.ellipse(x, v, 2.9, 2.9, JADE[2]); p.ellipse(x, v, 2.1, 2.1, WHITE); p.rect(x - (step === 2 ? 1 : 0), v - 0.5, 2, 2, hex('#1d3f3a')); p.rect(x - 2, v - 2.4, 4, 1.4, JADE[0]) }
    const drip = (x: number, v: number, long: number) => { p.rect(x, v, 1, long, JADE[1]); p.rect(x - 0.5, v + long - 1, 2, 2, JADE[0]) }
    if (side) {
      leg(cx - 9, -s * 3 + 2, s < 0 ? 3 : 0, FAR); leg(cx + 10, s * 3, s > 0 ? 3 : 0, FAR)
      feeler([[cx + 4, y - 11], [cx + 9, y - 19], [cx + 17, y - 20 + s], [cx + 20, y - 14 + s], [cx + 16, y - 12 + s]], FAR)
      lump(p, cx - 3, y, 20, 15, JADE); lump(p, cx - 7, y - 5, 12, 10, JADE)
      for (const [u, w] of [[-13, 4], [-7, 5], [-1, 5], [6, 4]]) { const f = curl([[cx + u, y - 11 + Math.abs(u + 4) * 0.4], [cx + u - w, y - 3], [cx + u - w + 1, y + 8]]); f.slice(1).forEach((b, i) => p.line(f[i][0], f[i][1], b[0], b[1], JADE[2])); f.slice(2).forEach((b, i) => p.line(f[i + 1][0] + 1, f[i + 1][1], b[0] + 1, b[1], JADE[1])) }
      leg(cx - 14, s * 3, s > 0 ? 3 : 0); leg(cx + 5, -s * 3, s < 0 ? 3 : 0)
      feeler([[cx - 13, y - 9], [cx - 18, y - 17], [cx - 23, y - 14 - s], [cx - 20, y - 9 - s]])
      fish(cx - 3 + step, y - 3 - (step % 2), 1)
      // The head hangs low, and its lip with it.
      limb(p, curl([[cx + 13, y - 1], [cx + 11, y - 7], [cx + 14, y - 10 + s]]), 2, 0.9, JADE)
      lump(p, cx + 18, y + 7, 13, 10, JADE); lump(p, cx + 25, y + 11, 7.5, 6.5, JADE)
      p.poly([[cx + 20, y + 13], [cx + 33, y + 10], [cx + 32, y + 15 + dip], [cx + 24, y + 17 + dip]], DEEP); p.line(cx + 20, y + 12, cx + 32, y + 9, JADE[1]); rope(p, [[cx + 22, y + 17 + dip], [cx + 31, y + 16 + dip]], 1.4, 1.4, JADE[0])
      drip(cx + 24, y + 13, 5 + dip); drip(cx + 28, y + 11, 8 + dip); drip(cx + 31, y + 11, 5)
      eye(cx + 18, y + 4); p.line(cx + 12, y + 1, cx + 14, y + 11, JADE[2])
    } else {
      for (const d of [-1, 1]) leg(cx + d * 13, d * 4, d * s > 0 ? 3 : 0, FAR)
      for (const d of [-1, 1]) feeler([[cx + d * 12, y - 8], [cx + d * 17, y - 18], [cx + d * 25, y - 16 + d * s], [cx + d * 26, y - 9 + d * s], [cx + d * 22, y - 9 + d * s]], (d < 0) === back ? FAR : JADE)
      lump(p, cx, y, 20, 15, JADE); lump(p, cx, y - 5, 14, 11, JADE)
      for (const u of back ? [-13, -8, -3, 3, 8, 13] : [-13, -8, 8, 13]) { const f = curl([[cx + u * 0.5, y - 12 + Math.abs(u) * 0.2], [cx + u, y - 3], [cx + u * 1.15, y + 10]]); f.slice(1).forEach((b, i) => p.line(f[i][0], f[i][1], b[0], b[1], JADE[2])); if (u < 0) f.slice(2).forEach((b, i) => p.line(f[i + 1][0] + 1, f[i + 1][1], b[0] + 1, b[1], JADE[1])) }
      if (back) fish(cx - 1 - step, y + 1 - (step % 2), -1); else fish(cx - 3 + step, y - 8 - (step % 2), 1)
      for (const d of [-1, 1]) leg(cx + d * 11, d * 1, d * s < 0 ? 3 : 0)
      if (back) limb(p, curl([[cx, y + 9], [cx + s, foot - 7], [cx + 4 * (s || 1), foot - 4]]), 3.4, 1.2, JADE)
      else {
        for (const d of [-1, 1]) limb(p, curl([[cx + d * 9, y], [cx + d * 13, y - 4], [cx + d * 12, y - 8 + d * s]]), 2, 0.9, JADE)
        lump(p, cx, y + 8, 14, 10.5, JADE); lump(p, cx, y + 12, 10, 7, JADE)
        p.ellipse(cx, y + 14 + dip * 0.5, 7, 3 + dip, DEEP); p.line(cx - 7, y + 11, cx + 6, y + 11, JADE[1])
        drip(cx - 4, y + 12, 6 + dip); drip(cx - 1, y + 12, 4); drip(cx + 3, y + 12, 7 + dip)
        eye(cx - 8, y + 5); eye(cx + 8, y + 5); p.set(cx - 2, y + 7, JADE[2]); p.set(cx + 1, y + 7, JADE[2])
      }
    }
    p.rect(cx - 8, y - 13, 5, 1, WHITE); p.rect(cx - 11, y - 11, 2, 2, WHITE)
  } },

  /** A sour face in a deep blue hood, a thorny lizard over one shoulder, and lava that rises out of the ground to loop about the hands. */
  grimLavamancer: { w: 64, h: 58, body: 36, glow: 0.22, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 28 : 32, foot = 54, s = legs(step), dip = sink(step), top = foot - 23 + dip, hy = top - 12
    const skin: Tones = [hex('#c98452'), hex('#f0b478'), hex('#8a4f36')], scale: Tones = [hex('#3f8f86'), hex('#86cfae'), hex('#23575e')]
    const flow = (pts: Spot[], r0: number, r1: number) => { const c = curl(pts); rope(p, c, r0, r1, LAVA); rope(p, c, r0 * 0.7, r1 * 0.7, EMBER, -0.15, -0.2); rope(p, c, r0 * 0.3, r1 * 0.35, FLAME, -0.3, -0.5) }
    const ring = (x: number, y: number, rx: number, ry: number, from: number) => { const c = Array.from({ length: 9 }, (_, i): Spot => { const a = from + (i / 8) * 5.2; return [x + Math.cos(a) * rx, y + Math.sin(a) * ry] }); rope(p, c, 1.9, 1.2, LAVA); rope(p, c, 1.3, 0.8, EMBER, -0.2, -0.3); rope(p, c, 0.6, 0.6, FLAME) }
    const turn = step * 1.57
    // The pool, and what rises from it behind.
    const m = back ? -1 : 1, blob = (x: number, y: number, r: number) => { p.ellipse(x, y, r, r * 1.2, LAVA); p.rect(x - 0.5, y - r - 2, 1, 3, LAVA); p.ellipse(x - 0.4, y - 0.2, r * 0.6, r * 0.7, EMBER); p.rect(x - 1, y - 1, 1, 1, FLAME) }
    p.ellipse(cx + m * 2, foot - 0.5, 15 + dip, 2.6, LAVA); p.ellipse(cx + m * 2, foot - 0.8, 13, 1.6, EMBER)
    const arm = (x: number, d: number, up: number, near: boolean): Spot => {
      const e: Spot = [x + d * 7, top + 7 - up * 0.5], h: Spot = [x + d * 11, top - 1 - up], t: Tones = near ? ROBE : [ROBE[2], ROBE[0], hex('#1a2658')]
      p.poly([[x - 2, top + 1], [x + 3, top + 2], [h[0] + 1, h[1] + 3], [h[0] + d * 2, h[1] + 9], [e[0], e[1] + 8], [x - d, top + 9]], t[2]); limb(p, [[x, top + 4], e, [h[0], h[1] + 4]], 3.4, 2.6, t)
      p.ellipse(h[0], h[1] + 1, 2.5, 2.3, skin[0]); for (const u of [-2, 0, 2]) p.line(h[0] + u, h[1], h[0] + u * 1.4 + d, h[1] - 4 + Math.abs(u) * 0.5, near ? skin[1] : skin[0])
      return h
    }
    const hem = side ? 9 : 11, sway = s * 1.5
    if (side) { const h = arm(cx + 7, 1, 3 - s * 1.5, false); flow([[cx + 12, foot], [cx + 20, foot - 6], [cx + 16, foot - 13], [cx + 23, foot - 20], [h[0] + 4, h[1] + 2]], 2.6, 1.2); ring(h[0] + 3, h[1] - 9, 5.4, 4.4, turn) }
    p.poly([[cx - (side ? 6 : 8), top], [cx + (side ? 6 : 8), top], [cx + hem + sway, foot], [cx - hem + sway, foot]], (x, y) => { const u = (x - cx - (sway * (y - top)) / 21) / (6 + ((y - top) / 21) * 5); return u < -0.72 ? ROBE[1] : u > 0.55 || (Math.abs(u + 0.25) < 0.08 && y > top + 9) || (Math.abs(u - 0.22) < 0.08 && y > top + 11) ? ROBE[2] : ROBE[0] })
    p.poly([[cx - 6, top + 11], [cx + 6, top + 11], [cx + 6, top + 13], [cx - 6, top + 13]], hex('#6a3a22')); if (!back) p.rect(side ? cx + 3 : cx - 1, top + 10, 3, 4, hex('#e5b83f'))
    if (!back) { const x = side ? cx + 4 : cx - 1; p.line(x, top + 14, x + sway, foot - 3, EMBER, side ? 1 : 2) }
    for (let i = 0; i < hem * 2; i++) p.rect(cx - hem + sway + i, foot - 1 - ((i + step) % 4 === 1 ? 2 : (i + step) % 4 % 2), 1, 3, (i + step) % 4 === 1 ? FLAME : EMBER)
    // The hood, and the face as far back in it as it will go.
    if (side) {
      p.poly([[cx - 7, top + 4], [cx - 9, hy + 5], [cx - 6, hy - 2], [cx, hy - 4], [cx + 6, hy - 1], [cx + 7, hy + 4], [cx + 5, top + 4]], ROBE[0]); p.poly([[cx - 8, hy + 6], [cx - 6, hy - 1], [cx, hy - 3], [cx + 3, hy - 2], [cx - 3, hy + 1], [cx - 6, hy + 8]], ROBE[1])
      p.poly([[cx + 1, hy + 2], [cx + 7, hy + 1], [cx + 7, hy + 11], [cx + 3, hy + 13]], hex('#1a2658')); p.rect(cx + 3, hy + 3, 5, 8, skin[0]); p.rect(cx + 3, hy + 3, 2, 8, skin[2]); p.poly([[cx + 7, hy + 5], [cx + 11, hy + 8], [cx + 7, hy + 9]], skin[1]); p.rect(cx + 4, hy + 11, 4, 2, skin[0])
      p.line(cx + 5, hy + 3, cx + 9, hy + 5, INK); p.rect(cx + 6, hy + 5, 2, 1, FLAME); p.rect(cx + 6, hy + 10, 3, 1, hex('#5a2c20'))
      p.line(cx + 1, hy + 1, cx + 7, hy, ROBE[1])
    } else {
      p.poly([[cx - 9, top + 4], [cx - 9, hy + 5], [cx - 6, hy - 1], [cx, hy - 5], [cx + 6, hy - 1], [cx + 9, hy + 5], [cx + 9, top + 4], [cx, top + 7]], (x) => (x < cx - 6 ? ROBE[1] : x > cx + 4 ? ROBE[2] : ROBE[0])); p.line(cx - 6, hy, cx - 1, hy - 4, ROBE[1], 2)
      if (back) { p.line(cx, hy - 3, cx, top + 5, ROBE[2]); p.poly([[cx - 4, top + 4], [cx + 5, top + 4], [cx + 1, top + 10]], ROBE[2]) }
      else {
        p.poly([[cx - 6, hy + 5], [cx - 4, hy + 1], [cx, hy - 1], [cx + 4, hy + 1], [cx + 6, hy + 5], [cx + 5, hy + 12], [cx, hy + 15], [cx - 5, hy + 12]], hex('#1a2658')); p.rect(cx - 4, hy + 3, 8, 8, skin[0]); p.rect(cx - 3, hy + 11, 6, 2, skin[0]); p.rect(cx + 2, hy + 3, 2, 8, skin[2])
        p.line(cx - 5, hy + 3, cx - 1, hy + 6, INK); p.line(cx + 4, hy + 3, cx, hy + 6, INK); p.rect(cx - 4, hy + 6, 2, 1, FLAME); p.rect(cx + 2, hy + 6, 2, 1, FLAME); p.rect(cx - 1, hy + 6, 2, 4, skin[1])
        p.line(cx - 2, hy + 11, cx + 1, hy + 11, hex('#5a2c20')); p.set(cx - 3, hy + 12, hex('#5a2c20')); p.set(cx + 2, hy + 12, hex('#5a2c20'))
      }
    }
    // One hand is up, with a ring of lava turning over it; from the other it drips upward.
    if (!side) { const h = arm(cx + m * 7, m, 3 - s * 1.5, !back); flow([[cx + m * 14, foot], [cx + m * 21, foot - 6], [cx + m * 16, foot - 14], [cx + m * 22, foot - 20], [h[0] + m * 4, h[1] + 2]], 2.6, 1.2); ring(h[0] + m * 2, h[1] - 9, 5.4, 4.4, m * turn) }
    const low = side ? arm(cx, 1, s * 1.5 - 10, true) : arm(cx - m * 7, -m, s * 1.5 - 7, true), out = side ? 1 : -m
    blob(low[0] + out * 3, low[1] - 5 - dip, 2.2); if (!side) { blob(low[0] + out * 6, low[1] - 13 + dip, 1.6) } p.ellipse(low[0] + out * 2, low[1] + 1, 2.4, 1.4, EMBER)
    // The lizard, whose tail beats time and whose thorns stand up. It rides on the right shoulder.
    const lx = side ? cx - 5 : cx - m * 10, ly = top - (side ? 0 : 1), d = side ? -1 : -m
    limb(p, curl([[lx - d * 3, ly + 2], [lx - d * 4, ly + 8], [lx - d * 1, ly + 13], [lx + d * (1 + s), ly + 17]]), 2.6, 0.9, scale); for (const v of [6, 9, 12]) p.rect(lx - d * 3, ly + v, 1, 1, scale[1])
    for (const [u, v] of [[-5, 4], [-2, 6], [1, 7], [4, 6]]) p.poly([[lx + d * u - 1.6, ly - 1], [lx + d * (u - 1.6), ly - 1 - v], [lx + d * u + 1.6, ly - 1]], scale[1])
    lump(p, lx - d * 1, ly + 1, 5, 3.6, scale); lump(p, lx + d * 5, ly - 1, 4, 3.4, scale); p.poly([[lx + d * 5, ly - 3], [lx + d * 11, ly - 1], [lx + d * 11, ly + 1], [lx + d * 5, ly + 2]], scale[0]); p.poly([[lx + d * 5, ly + 2], [lx + d * 10, ly + 2 + dip], [lx + d * 5, ly + 4]], scale[2])
    if (!back) { p.rect(lx + d * 6 - 0.5, ly - 2, 2, 2, FLAME); p.rect(lx + d * 6 + (d > 0 ? 0.5 : -0.5), ly - 2, 1, 2, INK) }
    p.rect(lx, ly + 4, 1, 3, scale[0]); p.rect(lx + d * 2, ly + 4, 1, 3, scale[0])
  }, spark(p, _view, step) {
    for (let i = 0; i < 9; i++) { const x = (i * 19 + 7) % 58 + 3, y = 52 - ((i * 13 + step * 5) % 46); if (!p.solid(x, y)) { p.set(x, y, i % 2 ? EMBER : FLAME); if (i % 3 === 0 && !p.solid(x, y + 1)) p.set(x, y + 1, LAVA) } }
  } },

  /** A lizard the color of rust with lilac legs and throat, its chin up to the sun and its tail curled over its back like the handle of a cup. */
  baskingRootwalla: { w: 66, h: 46, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 32 : 33, foot = 43, s = legs(step), dip = sink(step), y = 29 + dip, FAR: Tones = [PLUM[2], PLUM[0], hex('#43365f')]
    const leg = (a: Spot, k: Spot, x: number, up: number, d: number, t = PLUM) => { limb(p, [a, k], 3, 2.4, t); limb(p, [k, [x, foot - 2 - up]], 2.4, 1.7, t); for (const u of [-1, 1, 3]) p.line(x, foot - 1 - up, x + d * u * 1.6, foot - up - (u === 3 ? 1 : 0), t[1], 1); p.rect(x - 1, foot - 2 - up, 3, 2, t[0]) }
    const speck = (x: number, v: number) => p.set(x, v, RUST[1])
    if (side) {
      const blink = step === 2, neck = curl([[cx + 7, y - 1], [cx + 12, y - 6], [cx + 13, y - 14]])
      leg([cx - 10, y + 2], [cx - 5, y + 6], cx - 7 - s * 3, s < 0 ? 2 : 0, 1, FAR); leg([cx + 8, y + 1], [cx + 14, y + 5], cx + 13 + s * 3, s > 0 ? 2 : 0, 1, FAR)
      limb(p, curl([[cx - 10, y], [cx - 21, y - 3], [cx - 26, y - 13], [cx - 20, y - 22], [cx - 11, y - 23 + s], [cx - 7, y - 19 + s]], 4), 4.6, 0.9, RUST); for (const [u, v] of [[-19, -3], [-23, -8], [-23, -14], [-20, -18]]) p.rect(cx + u, y + v, 2, 1, RUST[2])
      lump(p, cx - 2, y, 14, 6.6, RUST); p.poly([[cx - 11, y + 4], [cx + 8, y + 3], [cx + 5, y + 6], [cx - 7, y + 7]], hex('#eec183')); for (const [u, v] of [[-10, -3], [-6, -4], [-2, -3], [2, -4], [-8, 0], [-3, 1], [3, 0]]) speck(cx + u, y + v)
      for (let i = 0; i < 6; i++) p.poly([[cx - 11 + i * 3.4, y - 5], [cx - 11 + i * 3.4, y - 8], [cx - 8 + i * 3.4, y - 5]], RUST[2])
      rope(p, neck, 6, 4.6, PLUM[2], 0.1, 0.1); rope(p, neck, 5, 3.8, PLUM[0]); rope(p, neck, 3, 2.4, RUST[0], -0.9, -0.3); for (const v of [-10, -6, -2]) p.line(cx + 12 - (v + 10) * 0.2, y + v, cx + 16 - (v + 10) * 0.2, y + v - 2, PLUM[2])
      // The head: tipped back, with a smile that goes most of the way round.
      const hx = cx + 14, hy = y - 18
      lump(p, hx, hy, 6.8, 5.4, RUST); p.poly([[hx + 1, hy - 4], [hx + 12, hy - 3], [hx + 13, hy], [hx + 1, hy + 2]], RUST[0]); p.poly([[hx - 3, hy + 2], [hx + 13, hy + (dip ? 2 : 1)], [hx + 11, hy + 4 + dip], [hx + 1, hy + 6]], PLUM[0]); p.line(hx, hy + 2, hx + 12, hy, INK); p.line(hx - 2, hy, hx - 1, hy + 1, INK); p.rect(hx + 11, hy - 3, 1, 1, RUST[2]); p.line(hx + 1, hy - 5, hx + 9, hy - 4, RUST[1])
      if (dip) { p.line(hx + 12, hy + 1, hx + 15, hy + 1 + s, hex('#e8588a')); } 
      if (blink) p.line(hx + 1, hy - 2, hx + 4, hy - 2, INK); else { p.ellipse(hx + 3, hy - 2, 2.6, 2.6, hex('#ffe9a8')); p.rect(hx + 2, hy - 3, 2, 3, INK); p.set(hx + 2, hy - 3, WHITE) }
      leg([cx - 11, y + 1], [cx - 16, y + 6], cx - 14 + s * 3, s > 0 ? 2 : 0, 1); leg([cx + 6, y + 1], [cx + 3, y + 6], cx + 6 - s * 3, s < 0 ? 2 : 0, 1)
      return
    }
    const e = back ? -1 : 1, tail = (): void => { limb(p, curl([[cx + e * 2, y + 2], [cx + e * 14, y + 3], [cx + e * 23, y - 6], [cx + e * 21, y - 17 + s], [cx + e * 13, y - 18 + s], [cx + e * 12, y - 13 + s]], 4), 4.2, 0.9, RUST); for (const [u, v] of [[18, -1], [21, -6], [21, -11]]) p.rect(cx + e * u - 1, y + v, 2, 1, RUST[2]) }
    if (!back) tail()
    for (const d of [-1, 1]) leg([cx + d * 6, y + 4], [cx + d * 13, y + 4], cx + d * 13, d * s < 0 ? 2 : 0, d, FAR)
    if (back) {
      const hy = y - 17; rope(p, [[cx, y - 4], [cx, hy + 3]], 6, 5, PLUM[2]); rope(p, [[cx, y - 4], [cx, hy + 3]], 4, 3.4, RUST[0]); p.poly([[cx - 4, hy - 3], [cx + 4, hy - 3], [cx + 2, hy - 7], [cx - 2, hy - 7]], RUST[0]); for (const d of [-1, 1]) { p.ellipse(cx + d * 7, hy - 2, 2.6, 2.8, hex('#ffe9a8')); p.ellipse(cx + d * 6, hy - 2, 2.6, 3, RUST[d < 0 ? 1 : 0]) } lump(p, cx, hy, 8, 5, RUST)
      for (const d of [-1, 1]) leg([cx + d * 6, y], [cx + d * 12, y + 5], cx + d * 10, d * s > 0 ? 2 : 0, d)
      lump(p, cx, y + 1, 10, 9, RUST); for (let i = 0; i < 6; i++) p.poly([[cx - 2, y - 14 + i * 4], [cx + 2, y - 14 + i * 4], [cx, y - 18 + i * 4]], RUST[2]); for (const [u, v] of [[-6, -1], [5, -2], [-4, 4], [6, 3], [-7, 3]]) speck(cx + u, y + v)
      tail()
    } else {
      lump(p, cx, y + 1, 10, 9, RUST); lump(p, cx, y + 2, 7, 8, PLUM); for (const v of [3, 6]) p.line(cx - 4, y + v, cx + 3, y + v, PLUM[2])
      limb(p, [[cx, y - 2], [cx, y - 12]], 5.4, 5, PLUM); for (const v of [-9, -6, -3]) { p.line(cx - 3, y + v - 1, cx, y + v, PLUM[2]); p.line(cx + 2, y + v - 1, cx, y + v, PLUM[2]) }
      for (const d of [-1, 1]) leg([cx + d * 7, y], [cx + d * 11, y + 5], cx + d * 8, d * s > 0 ? 2 : 0, d)
      const hy = y - 17
      lump(p, cx, hy, 8.6, 6, RUST); p.poly([[cx - 8, hy + 1], [cx + 8, hy + 1], [cx + 5, hy + 6 + dip], [cx - 5, hy + 6 + dip]], PLUM[0]); p.line(cx - 6, hy + 2, cx + 5, hy + 2, INK); p.line(cx - 8, hy, cx - 7, hy + 1, INK); p.line(cx + 6, hy + 1, cx + 7, hy, INK)
      p.set(cx - 2, hy, RUST[2]); p.set(cx + 1, hy, RUST[2]); if (dip) p.rect(cx - 1 + (s < 0 ? 1 : 0), hy + 2, 2, 4, hex('#e8588a'))
      for (const d of [-1, 1]) { const x = cx + d * 6; p.ellipse(x, hy - 3, 3, 3, step === 2 ? RUST[0] : hex('#ffe9a8')); if (step === 2) p.rect(x - 2, hy - 3, 4, 1, INK); else { p.rect(x - 1, hy - 4, 2, 3, INK); p.set(x - 1, hy - 4, WHITE) } }
    }
  } },
} satisfies Record<string, Beast>
