import { type Area, Ground, REGIONS, tileAt, WATER } from '../area.ts'
import type { Sim } from '../sim.ts'

// Jetties to fish from: a few planks out over the water, near the towns of every land.

/** How long one is, and how much open water there must be past its end; how many there are to a land, and how far apart. */
const LONG = 3, CLEAR = 4, EACH = 2, APART = 45
/** Which way one runs out: south, east or west, never north, or whoever fishes would have their back to the viewer and the water behind the trees. */
export const WAYS = [[0, 1], [1, 0], [-1, 0]] as const

/** Whether one could run out from a tile that way: water all round it as far as the line goes. */
function fits(a: Area, reached: Uint8Array, x: number, y: number, [dx, dy]: readonly [number, number]): boolean {
  const { w, h, level, ground, blocked, hurdle } = a, k = y * w + x, far = LONG + CLEAR
  if (level[k] !== 1 || blocked[k] || hurdle[k] || !reached[k] || ground[k] === Ground.Bridge) return false
  if (x + dx * far < 3 || y + dy * far < 3 || x + dx * far > w - 4 || y + dy * far > h - 4) return false
  for (let i = 1; i <= far; i++) for (let j = -2; j <= 2; j++) {
    if (i === 1 && Math.abs(j) === 2) continue
    const q = (y + dy * i + dx * j) * w + x + dx * i + dy * j
    if (level[q] !== 0 || ground[q] === Ground.Bridge || blocked[q] !== WATER) return false
  }
  return true
}

/** Lays them, once to a world: always in the same places, those nearest to a town first. */
export function layJetties(sim: Sim, begin: (sim: Sim) => void, prompt: string) {
  const a = sim.world, towns = a.sites.filter(s => s.kind === 'town')
  if (a.sites.some(s => s.piece === 'jetty')) return
  const all: { x: number; y: number; way: number; far: number; region: number }[] = []
  for (let y = 4; y < a.h - 4; y++) for (let x = 4; x < a.w - 4; x++) {
    // Most tiles are nowhere near a shore, which is quickly seen.
    if (a.level[y * a.w + x] !== 1) continue
    WAYS.forEach((d, way) => {
      if (a.level[(y + d[1]) * a.w + x + d[0]] || !fits(a, sim.reached, x, y, d)) return
      const far = Math.min(...towns.map(t => Math.hypot(t.x - x, t.y - y)))
      if (far > 7 && !a.sites.some(s => Math.hypot(s.x - x, s.y - y) < 7)) all.push({ x, y, way, far: far + (way ? 4 : 0), region: a.region[y * a.w + x] })
    })
  }
  all.sort((p, q) => p.far - q.far || p.y - q.y || p.x - q.x)
  const laid: { x: number; y: number }[] = []
  let id = Math.max(...a.sites.map(s => s.id)) + 1
  for (let region = 0; region < REGIONS.length; region++) {
    let n = 0
    for (const c of all) {
      if (n === EACH) break
      if (c.region !== region || laid.some(o => Math.hypot(o.x - c.x, o.y - c.y) < APART)) continue
      const [dx, dy] = WAYS[c.way], x = c.x + dx * LONG + 0.5, y = c.y + dy * LONG + 0.5
      for (let i = 1; i <= LONG; i++) { const k = tileAt(a, c.x + dx * i, c.y + dy * i); a.ground[k] = Ground.Bridge; a.blocked[k] = 0; sim.reached[k] = 1 }
      a.sites.push({ id: id++, kind: 'toy', piece: 'jetty', name: 'The Jetty', region, x, y, ex: x, ey: y, v: 0, which: c.way, reach: 0.95, tall: 1.7, act: begin, prompt })
      laid.push(c)
      n++
    }
  }
}
