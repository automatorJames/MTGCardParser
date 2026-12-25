import { hex, lit, mix, type RGB } from '../../art/pixels.ts'
import { COLOR_ACCENT, MOODS } from '../../art/palette.ts'
import { type Area, Barrier, Black, Blue, Colorless, Ground, GROWTH, Red, White } from '../../world/area.ts'
import { fbm, hash2 } from '../../world/rng.ts'
import { SQUARE } from '../../world/systems/chart.ts'

// The land as a mapmaker has it: in color as far as the player has been, and beyond that an ink sketch on bare vellum, washed
// thinly with the colors of whoever is said to have it.

/** Pixels to a tile. */
export const DOTS = 4
export const VELLUM = hex('#dcc99f'), INK = hex('#4a3527')
const DEEP = hex('#cdbd9b'), SHOAL = hex('#c0b08d')
const BARS: Record<number, RGB> = { [Barrier.Cliff]: hex('#6b5c4c'), [Barrier.Gorge]: hex('#2a2038'), [Barrier.Thorn]: hex('#4a2a3e'), [Barrier.Wreck]: hex('#5b4030'), [Barrier.Reef]: hex('#56667c'), [Barrier.Gate]: hex('#3a2a3a') }

/** Little marks for what grows, a row to a string: 1 is its dark side, 2 its light one, and 3 the trunk. */
const GROWN = {
  round: ['.22.', '2221', '2211', '.11.', '.3..'], pine: ['.2..', '221.', '.2..', '2211', '.3..'], peak: ['..2..', '.221.', '.221.', '22111'],
  palm: ['22.22', '.222.', '2.3.2', '..3..'], dead: ['3.3.', '.33.', '.3..', '.3..'], mast: ['.3.', '232', '.3.', '.3.'],
}
const MARKS: Partial<Record<string, { rows: readonly string[]; color: RGB }>> = {
  oak: { rows: GROWN.round, color: hex('#7f9c3f') }, birch: { rows: GROWN.round, color: hex('#a05a90') }, pine: { rows: GROWN.pine, color: hex('#2f7444') }, palm: { rows: GROWN.palm, color: hex('#3f9a72') },
  dead: { rows: GROWN.dead, color: hex('#3a3040') }, peak: { rows: GROWN.peak, color: hex('#a8583c') }, rock: { rows: GROWN.peak, color: hex('#93836f') }, mast: { rows: GROWN.mast, color: hex('#b98a48') }, crystal: { rows: GROWN.pine, color: hex('#7fc4c0') },
}
/** What each land's ground is on paper: its own color, brought nearer to the others'. */
const GROUND = MOODS.map((m, r) => mix(mix(m.ground[1], VELLUM, 0.16), hex(COLOR_ACCENT[r]), r === White || r === Blue || r === Colorless ? 0.14 : 0.1))

/** How many tiles each tile of water is from land, up to 6. */
function offshore(a: Area): Uint8Array {
  const far = new Uint8Array(a.w * a.h).fill(9), todo: number[] = []
  for (let k = 0; k < far.length; k++) if (a.level[k]) { far[k] = 0; todo.push(k) }
  for (let i = 0; i < todo.length; i++) {
    const k = todo[i], x = k % a.w
    if (far[k] >= 6) continue
    for (const o of [x ? k - 1 : -1, x < a.w - 1 ? k + 1 : -1, k - a.w, k + a.w]) if (o >= 0 && o < far.length && far[o] === 9) { far[o] = far[k] + 1; todo.push(o) }
  }
  return far
}

export function paintChart(a: Area, seen: Uint8Array): HTMLCanvasElement {
  const { w, h } = a, W = w * DOTS, H = h * DOTS, canvas = document.createElement('canvas'), wide = Math.ceil(w / SQUARE), tall = Math.ceil(h / SQUARE)
  canvas.width = W
  canvas.height = H
  const g = canvas.getContext('2d')!, img = g.createImageData(W, H), { data } = img, far = offshore(a)
  const set = (i: number, c: RGB) => { data[i] = c[0]; data[i + 1] = c[1]; data[i + 2] = c[2]; data[i + 3] = 255 }
  const known = (x: number, y: number) => (x < 0 || y < 0 || x >= wide || y >= tall ? 0 : seen[y * wide + x])
  /** How well a tile is known, from 0 to 1, with an edge like that of a wash. */
  const sure = new Float32Array(w * h)
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const u = (x + 0.5) / SQUARE - 0.5, v = (y + 0.5) / SQUARE - 0.5, i = Math.floor(u), j = Math.floor(v), s = u - i, t = v - j
    sure[y * w + x] = (known(i, j) * (1 - s) + known(i + 1, j) * s) * (1 - t) + (known(i, j + 1) * (1 - s) + known(i + 1, j + 1) * s) * t + (fbm(x / 5, y / 5, 77, 2) - 0.5) * 0.9
  }
  const own = (x: number, y: number) => (x < 0 || y < 0 || x >= w || y >= h ? 0 : a.territory![y * w + x])
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const k = y * w + x, wet = a.level[k] === 0, bridge = a.ground[k] === Ground.Bridge, road = a.ground[k] === Ground.Road || bridge, r = a.region[k], bar = a.barrier![k], id = a.territory![k]
    const painted = sure[k] > 0.5, edge = !painted && sure[k] > 0.38
    const accent = id ? hex(COLOR_ACCENT[a.territories![id - 1].owner]) : null
    // Which sides are coast, a step in the ground, or a border.
    const sides = [[1, 0], [0, 1], [-1, 0], [0, -1]].map(([u, v]) => {
      const i = x + u, j = y + v
      if (i < 0 || j < 0 || i >= w || j >= h) return 0
      const o = j * w + i
      return (a.level[o] === 0) !== wet ? 1 : !wet && own(i, j) !== id && (id || own(i, j)) ? 2 : !wet && a.level[o] < a.level[k] ? 3 : 0
    })
    for (let q = 0; q < DOTS; q++) for (let p = 0; p < DOTS; p++) {
      const X = x * DOTS + p, Y = y * DOTS + q, n = hash2(X, Y, 3), grain = 0.965 + n * 0.05 + (hash2(X >> 1, Y >> 3, 5) - 0.5) * 0.035
      const at = [p === DOTS - 1 && sides[0], q === DOTS - 1 && sides[1], p === 0 && sides[2], q === 0 && sides[3]], side = at.find(s => s === 1) || at.find(s => s === 2) || at.find(s => s === 3) || 0
      let c: RGB
      if (painted) {
        if (wet && !bridge) {
          c = mix(MOODS[Blue].water, mix(MOODS[r].water, VELLUM, 0.1), 0.45)
          // Rings of light along the coast, and here and there a wave.
          const d = far[k]
          c = d === 1 ? lit(c, 1.3) : d === 3 && (X + Y) % 3 ? lit(c, 1.12) : d >= 5 ? lit(c, 0.93) : c
          if (d > 3 && Y % 9 === 0 && hash2(X >> 3, Y, 8) > 0.86) c = lit(c, 1.25)
        } else {
          // What is nobody's is paler, so that it isn't taken for somebody's.
          c = lit(id ? GROUND[r] : mix(GROUND[r], VELLUM, 0.5), 0.86 + a.level[k] * 0.085)
          if (n > 0.94) c = lit(c, 0.88)
          if (road) c = bridge ? hex('#9a7446') : (p + q) % 7 ? hex('#ecd9ac') : hex('#cdb07a')
          if (bar) c = lit(BARS[bar], ((X >> 1) + Y) % 4 ? 0.9 + n * 0.25 : 1.35)
        }
        if (side === 1) c = wet ? mix(c, INK, 0.25) : mix(c, INK, 0.72)
        else if (side === 3 && !road) c = lit(c, 0.76)
        else if (side === 2 && !bar && !road) c = (X + Y) % 6 < 4 ? (accent ? lit(accent, 0.55) : mix(c, INK, 0.5)) : c
      } else {
        const wash = accent ? mix(VELLUM, accent, 0.2) : VELLUM
        c = wet && !bridge ? (far[k] === 1 || (far[k] === 3 && (X + Y) % 3 === 0) ? SHOAL : DEEP) : wash
        if (bar && !wet) c = mix(c, INK, ((X >> 1) + Y) % 4 ? 0.2 : 0.5)
        if (side === 1 && !wet) c = mix(c, INK, 0.62)
        else if (side === 2 && !bar) c = (X + Y) % 6 < 3 ? mix(c, accent ? lit(accent, 0.5) : INK, 0.5) : c
        // Where the paint ran out.
        if (edge) c = mix(c, INK, n > 0.55 ? 0.2 : 0.06)
      }
      set((Y * W + X) * 4, [c[0] * grain, c[1] * grain, c[2] * grain])
    }
  }
  // What grows, thinned out so that it can be told apart.
  const taken = new Set<number>()
  for (const o of a.props) {
    const k = Math.floor(o.y) * w + Math.floor(o.x), mark = MARKS[o.type]
    if (!mark || a.blocked[k] !== GROWTH || sure[k] <= 0.56) continue
    const cell = Math.floor(o.y / 2) * 1000 + Math.floor(o.x / 2.4)
    if (taken.has(cell)) continue
    taken.add(cell)
    const X = Math.round(o.x * DOTS), Y = Math.round(o.y * DOTS), dark = o.region === Black || o.region === Red ? 0.8 : 0.72
    mark.rows.forEach((row, j) => [...row].forEach((ch, i) => {
      const u = X + i - (row.length >> 1), v = Y + j - mark.rows.length + 1
      if (ch === '.' || u < 0 || v < 0 || u >= W || v >= H) return
      set((v * W + u) * 4, ch === '1' ? lit(mark.color, dark) : ch === '2' ? lit(mark.color, 1.18) : lit(INK, 1.1))
    }))
  }
  g.putImageData(img, 0, 0)
  return canvas
}
