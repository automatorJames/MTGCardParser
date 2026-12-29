import { Black, Blue, Colorless, Green, LANDS, Red, type Territory, White } from '../area.ts'
import { fbm, pick, type Rng } from '../rng.ts'
import type { Cells, Home } from './cells.ts'

// Whose land it is. Each of the six has a heart about its keep, and three patches that belong to its allies, to begin with.

export const HEARTS: Record<number, string> = { [White]: 'The Shining Acres', [Blue]: 'The Long Blue', [Black]: 'Gravemarch', [Red]: 'Cinderreach', [Green]: 'The Green Deep', [Colorless]: 'The Quiet Plate' }
/** What patches are called, by the color they had to begin with. */
const PATCHES: Record<number, readonly string[]> = {
  [White]: ['Halo Acres', 'The Overpolished Meadow', 'Saint Somebody\u2019s Rest', 'The Lawful Downs', 'Primrose Parade'],
  [Blue]: ['The Damp Theorem', 'Second-Guess Shallows', 'The Maybe Isles', 'Lesser Atlantis', 'Undertow-on-Sea'],
  [Black]: ['Grudge Mire', 'Coffinbottom', 'The Unpaid Debt', 'Old Regrets', 'Nether Wallop'],
  [Red]: ['Mount Tantrum', 'Bad Idea Ridge', 'The Hotfoot Hills', 'Goblin Retirement', 'The Smolder'],
  [Green]: ['Too Many Trees', 'The Big Salad', 'Bearminster', 'Elbow Thicket', 'The Mossy Beyond'],
}
export const ALLIES: Record<number, readonly [number, number]> = { [White]: [Blue, Green], [Blue]: [White, Black], [Black]: [Blue, Red], [Red]: [Black, Green], [Green]: [Red, White] }

export interface Patch { land: number; native: number; x: number; y: number; name: string }

/** Finds room for three patches in each land, each on the side of the ally it takes after, and marks them. region is changed to match. */
export function patches(n: number, homes: readonly Home[], { cell }: Cells, region: Uint8Array, territory: Uint8Array, seed: number, r: Rng, land: (x: number, y: number) => number): Patch[] {
  const found: Patch[] = [], used = new Set<string>()
  // Hearts first: whatever has the color of its cell.
  for (let k = 0; k < n * n; k++) if (region[k] === cell[k]) territory[k] = LANDS.indexOf(region[k] as (typeof LANDS)[number]) + 1
  for (const h of homes) {
    const middle = h.region === Colorless, first = Math.floor(r() * 5), colors = middle ? [first, (first + 1 + Math.floor(r() * 2)) % 5, (first + 3 + Math.floor(r() * 2)) % 5] : [...ALLIES[h.region], (h.region + 1) % 5]
    for (const native of colors) {
      const to = homes.find(o => o.region === native)!, way = Math.atan2(to.y - h.y, to.x - h.x), size = middle ? 20 + r() * 3 : 23 + r() * 7
      const mine = LANDS.indexOf(h.region as (typeof LANDS)[number]) + 1
      let best = { x: 0, y: 0, score: -1 }
      for (let i = 0; i < 160; i++) {
        const a = way + (r() - 0.5) * 2, d = size + (middle ? 9 : 12) + r() * (middle ? 28 : 58), x = Math.round(h.x + Math.cos(a) * d), y = Math.round(h.y + Math.sin(a) * d)
        let room = 0
        for (let v = -size; v <= size; v += 3) for (let u = -size; u <= size; u += 3) {
          const p = Math.round(x + u), q = Math.round(y + v)
          if (u * u + v * v < size * size && p > 6 && q > 6 && p < n - 6 && q < n - 6 && territory[q * n + p] === mine && land(p, q) > 0.34) room++
        }
        if (room > best.score) best = { x, y, score: room }
      }
      const id = LANDS.length + found.length + 1
      for (let y = Math.floor(best.y - size * 1.4); y <= best.y + size * 1.4; y++)
        for (let x = Math.floor(best.x - size * 1.4); x <= best.x + size * 1.4; x++) {
          if (x < 0 || y < 0 || x >= n || y >= n || territory[y * n + x] !== mine) continue
          if (Math.hypot(x - best.x, y - best.y) > size * (0.72 + fbm(x / 9, y / 9, seed + 31, 2) * 0.56) || Math.hypot(x - h.x, y - h.y) < 9) continue
          territory[y * n + x] = id
          region[y * n + x] = native
        }
      let name = pick(r, PATCHES[native])
      while (used.has(name)) name = pick(r, PATCHES[native])
      used.add(name)
      found.push({ land: h.region, native, x: best.x, y: best.y, name })
    }
  }
  return found
}

/** The list of them, once it is settled which tile is whose. seats holds the id of the keep or castle of each. */
export function territories(n: number, territory: Uint8Array, level: Uint8Array, found: readonly Patch[], seats: Map<number, number>): Territory[] {
  const list: Territory[] = [
    ...LANDS.map((land, i) => ({ id: i + 1, name: HEARTS[land], land, heart: true, owner: land, native: land })),
    ...found.map((p, i) => ({ id: LANDS.length + i + 1, name: p.name, land: p.land, heart: false, owner: p.native, native: p.native })),
  ].map(t => ({ ...t, seat: seats.get(t.id)!, neighbors: [], size: 0, x: 0, y: 0 }))
  for (let k = 0; k < n * n; k++) {
    const t = list[territory[k] - 1]
    if (t && level[k]) { t.size++; t.x += k % n; t.y += (k / n) | 0 }
  }
  for (const t of list) { t.x = Math.round(t.x / t.size); t.y = Math.round(t.y / t.size) }
  // All spread at once over what is nobody's; those whose spreading meets are neighbors.
  const near = territory.slice(), todo: number[] = [], met = new Map<string, number>()
  for (let k = 0; k < n * n; k++) if (near[k]) todo.push(k)
  for (let i = 0; i < todo.length; i++) {
    const k = todo[i], x = k % n
    for (const o of [x ? k - 1 : -1, x < n - 1 ? k + 1 : -1, k - n, k + n]) {
      if (o < 0 || o >= n * n) continue
      if (!near[o]) { near[o] = near[k]; todo.push(o) }
      else if (near[o] !== near[k]) { const key = `${Math.min(near[k], near[o])}/${Math.max(near[k], near[o])}`; met.set(key, (met.get(key) ?? 0) + 1) }
    }
  }
  // To touch at a corner isn't to border on.
  for (const [key, many] of met) if (many >= 16) { const [a, b] = key.split('/').map(Number); list[a - 1].neighbors.push(b); list[b - 1].neighbors.push(a) }
  return list
}
