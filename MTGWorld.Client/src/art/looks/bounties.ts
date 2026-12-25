import type { Mark } from '../../world/bounties/written.ts'
import { type Beast, type BeastView, GOLD, INK, sink, WHITE } from '../beasts/tools.ts'
import { beastOf } from '../bestiary.ts'
import { hex, mix, type Pixels, type RGB } from '../pixels.ts'
import type { LookArt } from './index.ts'

// The creatures that are hunted for a bounty: any of the others with a mark by which to know it, as "atog+gold". Gold and
// ghosts are any creature in other colors. What is worn has to be put where its head is, which is written here for each
// that wears something; and those that are giant or tiny are only larger or smaller, which is for the simulation.

const RED = hex('#e2465c'), DEEP = hex('#9c2038'), GEM = hex('#5fd0e8'), PALE = hex('#d9ecff'), RAW = hex('#ffc2ad'), SORE = hex('#b03a3a')

type At = [x: number, y: number]
/** For each view what is worn is at a spot, or it isn't seen from there: under a crown and how wide that is, the knot of a bow, the lenses and how large they are, or along which points a scar runs. */
type Worn = Partial<Record<BeastView, At[]>> & { size?: number; color?: RGB }

const CROWN: Record<string, Worn> = {
  tradeCaravan: { front: [[32, 15]], side: [[38, 13]], size: 9 },
  stormCrow: { front: [[38, 9]], side: [[48, 9]], back: [[38, 9]], size: 11 },
  lordOfThePit: { front: [[30, 14]], side: [[32, 14]], back: [[30, 14]], size: 13 },
  killerBees: { front: [[31, 12]], side: [[38, 13]], back: [[31, 11]], size: 9 },
}
const BOW: Record<string, Worn> = {
  savannahLions: { front: [[26, 4]], side: [[24, 4]], back: [[12, 4]] },
  phelddagrif: { front: [[40, 20]], side: [[53, 19]], back: [[41, 20]] },
  shivanDragon: { front: [[38, 6]], side: [[59, 7]], back: [[38, 7]] },
  ornithopter: { front: [[32, 10]], side: [[43, 11]], back: [[32, 10]] },
}
const SPECTACLES: Record<string, Worn> = {
  serraAngel: { front: [[23, 21], [26, 21]], side: [[28, 21]], size: 1 },
  nicolBolas: { front: [[30, 15], [38, 15]], side: [[42, 16]], size: 3 },
  twoHeadedGiant: { front: [[16, 16], [19, 16], [28, 17], [31, 17]], side: [[23, 16], [31, 17]], size: 1 },
  giantSpider: { front: [[26, 22], [31, 22]], side: [[40, 22]], size: 2 },
}
const SCAR: Record<string, Worn> = {
  uncleIstvan: { front: [[25, 5], [28, 9], [28, 13]], side: [[26, 6], [29, 13]] },
  moggFanatic: { front: [[32, 9], [28, 14], [27, 18]], side: [[36, 8], [33, 13], [32, 18]] },
  jadeStatue: { front: [[18, 5], [15, 10], [19, 15], [16, 21], [19, 27]], side: [[14, 5], [17, 10], [13, 15], [16, 22]], color: hex('#0e3a31') },
}

/** Paints over what is there, with a dark line round it, as it has to be told from what it is on. */
function on(p: Pixels, dots: [number, number, RGB][]) {
  for (const [x, y] of dots) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, INK)
  for (const [x, y, c] of dots) p.set(x, y, c)
}

function crown(p: Pixels, [cx, y]: At, wide: number) {
  const dots: [number, number, RGB][] = [], l = cx - (wide >> 1)
  for (let i = 0; i < wide; i++) {
    const tall = i % 4 === 0 ? 4 : i % 4 === 2 ? 2 : 3
    for (let v = 0; v < tall; v++) dots.push([l + i, y - v, v === 0 ? mix(GOLD, INK, 0.25) : v === 1 && i % 4 === 2 ? (i % 8 === 2 ? RED : GEM) : i < wide / 3 ? mix(GOLD, WHITE, 0.45) : GOLD])
  }
  on(p, dots)
}

function bow(p: Pixels, [x, y]: At) {
  const dots: [number, number, RGB][] = [[x, y, DEEP], [x, y - 1, DEEP]]
  for (const s of [-1, 1]) for (let i = 1; i <= 3; i++) for (let v = -Math.min(i, 2); v <= Math.min(i, 2) - 1; v++) dots.push([x + s * i, y + v, v < 0 && i > 1 ? mix(RED, WHITE, i === 3 ? 0.4 : 0.2) : RED])
  for (const s of [-1, 1]) dots.push([x + s, y + 1, DEEP], [x + s * 2, y + 2, DEEP], [x + s * 2, y + 3, DEEP])
  on(p, dots)
}

function lens(p: Pixels, [cx, cy]: At, r: number) {
  for (let v = -r; v <= r; v++) for (let u = -r; u <= r; u++) {
    if (r > 1 && Math.abs(u) === r && Math.abs(v) === r) continue
    if (Math.max(Math.abs(u), Math.abs(v)) === r) p.set(cx + u, cy + v, r > 1 ? INK : GOLD)
    // The eye is seen through it, with a glint.
    else if (r === 1 || (u === -r + 1 && v === -r + 1)) p.set(cx + u, cy + v, r > 1 ? WHITE : hex('#5a86c8'))
  }
}
function spectacles(p: Pixels, at: At[], r: number) {
  for (const o of at) lens(p, o, r)
  for (let i = 0; i + 1 < at.length; i += 2) if (at[i + 1][0] - at[i][0] < 5 * r + 3) p.line(at[i][0] + r, at[i][1], at[i + 1][0] - r, at[i + 1][1], INK)
  // Seen from the side, it goes back to the ear.
  if (at.length === 1) p.line(at[0][0] - r - 3 * r, at[0][1] - 1, at[0][0] - r, at[0][1], r > 1 ? INK : GOLD)
}

function scar(p: Pixels, at: At[], color: RGB | undefined) {
  let n = 0
  for (let i = 0; i + 1 < at.length; i++) {
    const [ax, ay] = at[i], [bx, by] = at[i + 1]
    p.line(ax, ay, bx, by, color ?? RAW)
    if (color) continue
    // Stitches, every fourth pixel of the way down.
    for (let y = ay; y < by; y++, n++) if (n % 4 === 1) { const x = Math.round(ax + ((bx - ax) * (y - ay)) / (by - ay)); p.set(x - 1, y, SORE); p.set(x + 1, y, SORE) }
  }
}

const light = (d: Uint8ClampedArray, k: number) => (d[k] * 0.3 + d[k + 1] * 0.59 + d[k + 2] * 0.11) / 255
/** The shades of gold, from dark to light. */
const GILT = ['#5a3312', '#95591a', '#cf8f22', '#f1c23a', '#ffe67a', '#fff8d2'].map(hex), SHADE = ['#3b4a78', '#6076ad', '#8fa9d6', '#bcd3f2', '#e6f3ff'].map(hex)
function recolor(p: Pixels, ramp: RGB[], bright: number) {
  for (let k = 0; k < p.data.length; k += 4) {
    if (!p.data[k + 3]) continue
    const t = Math.min(ramp.length - 1.001, Math.pow(light(p.data, k), bright) * (ramp.length - 1)), i = Math.floor(t), c = mix(ramp[i], ramp[i + 1], Math.round((t - i) * 2) / 2)
    p.data[k] = c[0]; p.data[k + 1] = c[1]; p.data[k + 2] = c[2]
  }
}

function marked(of: Beast, look: string, mark: Mark): Beast {
  const paint = (put: (p: Pixels, view: BeastView, step: number) => void): Beast => ({ ...of, paint(p, view, step) { of.paint(p, view, step); put(p, view, step) } })
  const worn = (all: Record<string, Worn>, put: (p: Pixels, at: At[], w: Worn) => void) => {
    const w = all[look]
    return w ? paint((p, view, step) => { const at = w[view], down = of.flies ? 0 : sink(step); if (at) put(p, at.map(([x, y]): At => [x, y + down]), w) }) : of
  }
  switch (mark) {
    case 'crown': return worn(CROWN, (p, at, w) => { for (const o of at) crown(p, o, w.size!) })
    case 'bow': return worn(BOW, (p, at) => { for (const o of at) bow(p, o) })
    case 'spectacles': return worn(SPECTACLES, (p, at, w) => spectacles(p, at, w.size!))
    case 'scar': return worn(SCAR, (p, at, w) => scar(p, at, w.color))
    case 'gold': return {
      ...paint(p => recolor(p, GILT, 0.8)), glow: Math.max(of.glow ?? 0, 0.3),
      spark(p, view, step) {
        of.spark?.(p, view, step)
        // It glitters, here and there, at each step elsewhere.
        for (let n = 0, y = 3 + step * 2; y < p.h && n < 3; y += 7) for (let x = (y * 5 + step * 11) % 9; x < p.w; x += 13) if (p.solid(x, y) && n++ < 3) { p.set(x, y, WHITE); for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, GILT[5]) }
      },
    }
    // Through a ghost one sees what is behind it, the more so the further down.
    case 'ghost': return {
      ...paint((p) => {
        recolor(p, SHADE, 0.7)
        for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) {
          const down = y / p.h
          if ((down > 0.62 && (x + y) % 2) || (down > 0.8 && x % 2) || (down > 0.92 && (x + (y >> 1)) % 4)) p.data[(y * p.w + x) * 4 + 3] = 0
        }
      }), glow: 0.45, flies: true,
      spark(p) {
        for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) { const k = (y * p.w + x) * 4; if (p.data[k + 3] && light(p.data, k) < 0.25) { const c = mix(SHADE[1], PALE, 0.15); p.data[k] = c[0]; p.data[k + 1] = c[1]; p.data[k + 2] = c[2] } }
      },
    }
    default: return of
  }
}

/** A creature with a mark, by its look and the mark, with a plus between them. */
export function markedLook(look: string): LookArt | undefined {
  const at = look.indexOf('+'), of = at > 0 ? beastOf(look.slice(0, at)) : null
  return of ? { look, beast: marked(of, look.slice(0, at), look.slice(at + 1) as Mark) } : undefined
}
