import { Barrier, Black, Blue, Colorless, Green, Red, White } from '../area.ts'
import { fbm, hash2 } from '../rng.ts'

// The world is six cells, one about each keep, and between any two that meet runs something that can't be crossed.

export interface Home { x: number; y: number; region: number; reach: number }

/** A gate, before it is a place: the cells to its south and north, its middle tile, and how far the way through reaches east and west, and north and south. */
export interface Gate { joins: [number, number]; which: number; x: number; y: number; half: number; long: number; leads: boolean }

export interface Cells {
  /** For each tile, the land in whose cell it lies, how far it is from being in the next (about twice as many as there are tiles between), and what bars the way there. */
  cell: Uint8Array
  lean: Float32Array
  barrier: Uint8Array
  gates: Gate[]
}

/** What runs between two lands. */
const BETWEEN: Record<string, number> = {
  [`${White}${Blue}`]: Barrier.Cliff, [`${Blue}${Black}`]: Barrier.Gorge, [`${Black}${Red}`]: Barrier.Thorn, [`${Red}${Green}`]: Barrier.Cliff, [`${White}${Green}`]: Barrier.Thorn,
  [`${White}${Colorless}`]: Barrier.Wreck, [`${Blue}${Colorless}`]: Barrier.Gorge, [`${Black}${Colorless}`]: Barrier.Wreck, [`${Red}${Colorless}`]: Barrier.Gorge, [`${Green}${Colorless}`]: Barrier.Wreck,
}
const RING = [[White, Blue], [Blue, Black], [Black, Red], [Red, Green], [White, Green]]
const kindOf = (a: number, b: number): number => BETWEEN[a < b ? `${a}${b}` : `${b}${a}`] ?? Barrier.Cliff
/** How far the way through each design of gate reaches to either side of its middle. */
const HALF = [2, 1, 2, 1, 1, 2, 1, 2]

/**
 * Divides the world among its homes. bend says by how much a point is out of true, which keeps the borders from running
 * straight; land says how far a point is above the sea; first picks which lands have a gate to the middle.
 */
export function divide(...given: Parameters<typeof attempt> extends [...infer G, unknown] ? G : never): Cells {
  // Now and then a gate turns out to open on a dead end or a tunnel, and another place is looked for.
  const bad: { x: number; y: number }[] = []
  for (;;) {
    const cells = attempt(...given, bad), wrong = cells.gates.filter(g => !g.leads)
    if (!wrong.length || bad.length > 24) return cells
    bad.push(...wrong)
  }
}

function attempt(n: number, homes: readonly Home[], seed: number, first: number, bend: (x: number, y: number) => readonly [number, number], land: (x: number, y: number) => number, bad: readonly { x: number; y: number }[]): Cells {
  const cell = new Uint8Array(n * n), other = new Uint8Array(n * n), lean = new Float32Array(n * n), third = new Float32Array(n * n), barrier = new Uint8Array(n * n)
  for (let y = 0; y < n; y++)
    for (let x = 0; x < n; x++) {
      const [wx, wy] = bend(x, y), k = y * n + x
      let a = Infinity, b = Infinity, c = Infinity, at = 0, next = 0
      for (const h of homes) {
        const d = Math.hypot(h.x - wx, h.y - wy) - h.reach
        if (d < a) { c = b; b = a; next = at; a = d; at = h.region } else if (d < b) { c = b; b = d; next = h.region } else if (d < c) c = d
      }
      cell[k] = at; other[k] = next; lean[k] = b - a; third[k] = c - b
    }

  // Five gates in the ring, and three ways to the middle, from two lands side by side and one across.
  const turn = first, ring = [White, Blue, Black, Red, Green]
  const wanted = [...RING, ...[0, 1, 3].map(i => [ring[(i + turn) % 5], Colorless])]
  const gates: Gate[] = []
  wanted.forEach(([a, b], which) => {
    const g = place(a, b, which)
    if (g) { gates.push(g); level(g) }
  })
  whole()
  for (let y = 0; y < n; y++)
    for (let x = 0; x < n; x++) {
      const k = y * n + x, kind = kindOf(cell[k], other[k])
      let edge = lean[k] < 5.5 + fbm(x / 9, y / 9, seed + 21, 2) * 5 + (kind === Barrier.Gorge ? 1.5 : 0)
      // However thin it gets, there is no slipping through, not even by a corner.
      for (let v = -1; v <= 1 && !edge; v++) for (let u = -1; u <= 1; u++) {
        const i = x + u, j = y + v
        if (i >= 0 && j >= 0 && i < n && j < n && cell[j * n + i] !== cell[k]) { edge = true; break }
      }
      if (edge) barrier[k] = kind
    }
  gates.forEach(carve)
  pockets()
  for (const g of gates) g.leads = g.long < 10 && [-1, 1].every(s => [1, 2, 3].every(o => { const k = (g.y + s * (g.long + o)) * n + g.x; return !barrier[k] && cell[k] === g.joins[s > 0 ? 0 : 1] }))
  return { cell, lean, barrier, gates }

  /** Finds a place for a gate where only these two lands meet, on dry land, and as nearly as can be where the border runs east to west. */
  function place(a: number, b: number, which: number): Gate | null {
    let best: Gate | null = null, most = -Infinity
    for (const [clear, dry, apart] of [[30, 0.46, 52], [16, 0.4, 48], [6, 0.34, 34], [2, 0.3, 26]]) {
      for (let y = 34; y < n - 34; y++)
        for (let x = 34; x < n - 34; x++) {
          const k = y * n + x
          if (lean[k] > 1.4 || third[k] < clear || !((cell[k] === a && other[k] === b) || (cell[k] === b && other[k] === a))) continue
          if (land(x, y) < dry || gates.some(g => Math.hypot(g.x - x, g.y - y) < apart) || bad.some(g => Math.hypot(g.x - x, g.y - y) < 9)) continue
          const side = (o: number) => (cell[o] === a ? lean[o] : -lean[o]), dx = side(k + 4) - side(k - 4), dy = side(k + 4 * n) - side(k - 4 * n)
          const score = Math.abs(dy) / (Math.hypot(dx, dy) || 1) + hash2(x, y, seed + 22) * 0.7
          if (score > most) { most = score; best = { joins: dy >= 0 ? [a, b] : [b, a], which, x, y, half: HALF[which], long: 0, leads: false } }
        }
      if (best) return best
    }
    return best
  }

  /** Turns the border about a gate to run east to west, so that one always goes through it northward or southward, as it is seen best. */
  function level({ joins: [south, north], x: gx, y: gy }: Gate) {
    const far = 27
    for (let y = gy - far; y <= gy + far; y++)
      for (let x = gx - far; x <= gx + far; x++) {
        if (x < 0 || y < 0 || x >= n || y >= n) continue
        const k = y * n + x, d = Math.hypot(x - gx, y - gy)
        if (d > far || !((cell[k] === south && other[k] === north) || (cell[k] === north && other[k] === south))) continue
        const t = Math.max(0, Math.min(1, (far - d) / (far - 11))), w = t * t * (3 - 2 * t)
        const s = (cell[k] === south ? lean[k] : -lean[k]) * (1 - w) + ((y - gy) * 2 + 0.5) * w
        cell[k] = s >= 0 ? south : north
        other[k] = s >= 0 ? north : south
        lean[k] = Math.abs(s)
      }
  }

  /** Gives what is cut off from the rest of its cell to whoever lies about it. */
  function whole() {
    for (const { part, most } of parts(() => true)) {
      if (most) continue
      for (const k of part) { cell[k] = other[k]; lean[k] = 0 }
    }
  }

  /** Every piece of every cell, among the tiles that count, and whether it is the largest of its cell. */
  function parts(counts: (k: number) => boolean): { part: number[]; most: boolean }[] {
    const seen = new Uint8Array(n * n), found: { part: number[]; most: boolean }[] = []
    for (let k = 0; k < n * n; k++) {
      if (seen[k] || !counts(k)) continue
      const part = [k], mine = cell[k]
      seen[k] = 1
      for (let i = 0; i < part.length; i++) {
        const x = part[i] % n
        for (const o of [x ? part[i] - 1 : -1, x < n - 1 ? part[i] + 1 : -1, part[i] - n, part[i] + n])
          if (o >= 0 && o < n * n && !seen[o] && cell[o] === mine && counts(o)) { seen[o] = 1; part.push(o) }
      }
      found.push({ part, most: false })
    }
    for (const h of homes) found.filter(p => cell[p.part[0]] === h.region).sort((p, q) => q.part.length - p.part.length)[0].most = true
    return found
  }

  /** The way through, and the masonry about it. */
  function carve(g: Gate) {
    const { x, y, half } = g
    // It is done where the whole width of it has come out on both sides.
    let long = 3
    const out = (v: number) => { for (let i = 0; i < 3; i++) for (let u = -half; u <= half; u++) if (barrier[(y + v + Math.sign(v) * i) * n + x + u]) return false; return true }
    while (long < 16 && !(out(long) && out(-long))) long++
    g.long = long
    for (let v = -long; v <= long; v++) for (let u = -half; u <= half; u++) barrier[(y + v) * n + x + u] = 0
    for (let v = -1; v <= 1; v++) for (const s of [-1, 1]) for (let u = half + 1; u <= half + 2; u++) barrier[(y + v) * n + x + s * u] = Barrier.Gate
  }

  /** Fills in whatever the barrier has cut off from the rest of its cell. */
  function pockets() {
    for (const { part, most } of parts(k => !barrier[k])) if (!most) for (const k of part) barrier[k] = kindOf(cell[k], other[k])
  }
}
