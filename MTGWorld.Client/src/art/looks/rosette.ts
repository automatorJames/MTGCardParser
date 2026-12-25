import { type Beast, type BeastView, GOLD, INK, sink, WHITE } from '../beasts/tools.ts'
import { beastOf } from '../bestiary.ts'
import { hex, mix, Pixels, type RGB } from '../pixels.ts'
import type { LookArt } from './index.ts'

// What a creature wears that has learned (world/learned.ts): a blue rosette, as for the best marrow of the show. It is pinned to its front
// where there is room, which is looked for in its own picture; from behind there is nothing to be seen but the ends of the ribbon.

const BLUE = hex('#2f6fe0'), DEEP = hex('#1c4296')

/** How far it is moved where it would hang on a face or on what they carry. */
const MOVED: Record<string, Partial<Record<BeastView, [number, number]>>> = {
  hypnoticSpecter: { side: [-3, 10] },
  juggernaut: { front: [11, -5], side: [-20, -6] },
  juzamDjinn: { front: [0, 9], side: [-8, 10] },
  atog: { front: [0, 9], side: [-6, 10] },
  solkanar: { side: [-23, -3] },
  leviathan: { front: [19, 7], side: [-15, 3] },
  uncleIstvan: { side: [-13, -1] },
  orgg: { front: [0, 13], side: [-8, 12] },
}

const spots = new Map<string, [number, number] | null>()

/** The spot for it: a little above the middle of the body, where most around it is body too. */
function spot(look: string, b: Beast, view: BeastView): [number, number] | null {
  const key = `${look}/${view}`
  if (!spots.has(key)) { const at = find(b, view), [x, y] = MOVED[look]?.[view] ?? [0, 0]; spots.set(key, at && [at[0] + x, at[1] + y]) }
  return spots.get(key)!
}
function find(b: Beast, view: BeastView): [number, number] | null {
  const p = new Pixels(b.w, b.h)
  b.paint(p, view, 0)
  let l = b.w, r = 0, t = b.h, d = 0
  for (let y = 0; y < b.h; y++) for (let x = 0; x < b.w; x++) if (p.solid(x, y)) { l = Math.min(l, x); r = Math.max(r, x); t = Math.min(t, y); d = Math.max(d, y) }
  if (r <= l) return null
  // From the side it goes on the shoulder: creatures look to the right.
  const wx = l + (r - l) * (view === 'side' ? 0.62 : 0.57), wy = t + (d - t) * 0.5
  let best: [number, number] | null = null, least = Infinity
  for (let y = t; y <= d; y++) for (let x = l; x <= r; x++) {
    let bare = 0
    for (let v = -4; v <= 4; v++) for (let u = -4; u <= 4; u++) if (!p.solid(x + u, y + v)) bare++
    const off = Math.hypot((x - wx) / (r - l), (y - wy) / (d - t)) * 100 + bare * 1.2
    if (off < least) { least = off; best = [x, y] }
  }
  return best
}

const RING = ['..###..', '.#+#+#.', '#+ooo+#', '##o*o##', '#+ooo+#', '.#+#+#.', '..###..']
function pin(p: Pixels, x: number, y: number, step: number) {
  const dots: [number, number, RGB][] = []
  // The ends swing as it walks.
  const swing = step === 1 ? 1 : step === 3 ? -1 : 0
  for (let v = 3; v < 9; v++) for (const s of [-1, 1]) for (const u of [0, 1]) if (v < 8 || u === (s > 0 ? 1 : 0)) dots.push([x + s * (1 + (v > 5 ? 1 : 0)) + (s > 0 ? u : -u) + (v > 6 ? swing : 0), y + v, u ? DEEP : BLUE])
  RING.forEach((row, v) => [...row].forEach((c, u) => { if (c !== '.') dots.push([x + u - 3, y + v - 3, c === '#' ? BLUE : c === '+' ? mix(BLUE, WHITE, 0.45) : c === 'o' ? WHITE : GOLD]) }))
  for (const [u, v] of dots) for (const [i, j] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(u + i, v + j, INK)
  for (const [u, v, c] of dots) p.set(u, v, c)
}

export function rosetteLook(look: string): LookArt | undefined {
  const plain = look.slice(0, look.indexOf('+')), of = beastOf(plain)
  if (!of) return
  return {
    look, beast: {
      ...of,
      paint(p, view, step) {
        of.paint(p, view, step)
        const at = view === 'back' ? null : spot(plain, of, view)
        if (at) pin(p, at[0], at[1] + (of.flies ? 0 : sink(step)), step)
      },
    },
  }
}
