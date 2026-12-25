import { type Area, Barrier, Colorless, Ground, type Site, SOLID, tileAt } from '../area.ts'
import { rng } from '../rng.ts'

/** Raises the hive's hill in the land of no color, on clear ground that one can get to from a road, once all else is where it is, so that nothing is moved by it. */
export function raiseHive(a: Area): Site | null {
  const { w, h, level, blocked, hurdle, ground, region } = a, r = rng(a.seed * 31 + 11), roads = new Int32Array(w * h).fill(-1)
  // How far everything is from a road, for whoever has neither jumped nor waded.
  const todo: number[] = []
  for (let k = 0; k < w * h; k++) if (ground[k] === Ground.Road && region[k] === Colorless) { roads[k] = 0; todo.push(k) }
  for (const k of todo) for (const n of [k - 1, k + 1, k - w, k + w]) if (roads[n] === -1 && !blocked[n] && !hurdle[n] && level[n] === level[k]) { roads[n] = roads[k] + 1; todo.push(n) }
  const clear = (x: number, y: number): boolean => {
    const at = level[y * w + x]
    for (let v = -3; v <= 3; v++) for (let u = -3; u <= 3; u++) { const k = (y + v) * w + x + u; if (!level[k] || level[k] !== at || ground[k] === Ground.Road || ground[k] === Ground.Bridge || blocked[k] === SOLID || region[k] !== Colorless || (a.barrier && a.barrier[k] !== Barrier.None)) return false }
    return true
  }
  let best: { x: number; y: number } | null = null, most = -Infinity
  for (let y = 12; y < h - 12; y++) for (let x = 12; x < w - 12; x++) {
    const far = roads[(y + 2) * w + x]
    if (region[y * w + x] !== Colorless || far < 4 || far > 40 || !clear(x, y)) continue
    const near = Math.min(...a.sites.map(s => Math.hypot(s.x - x, s.y - y)))
    if (near < 8) continue
    const score = Math.min(near, 22) + r() * 6 - far * 0.1
    if (score > most) { most = score; best = { x, y } }
  }
  if (!best) return null
  const { x, y } = best, about = (u: number, v: number) => Math.abs(u - x - 0.5) < 2.6 && v > y - 1.6 && v < y + 3.6
  a.props = a.props.filter(p => { if (!about(p.x, p.y)) return true; const k = tileAt(a, p.x, p.y); if (blocked[k] !== SOLID) blocked[k] = 0; hurdle[k] = 0; return false })
  for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) blocked[(y + v) * w + x + u] = SOLID
  const site: Site = { id: a.sites.length, kind: 'hive', name: 'The Humming Hill', region: Colorless, x: x + 0.5, y: y + 0.5, ex: x + 0.5, ey: y + 2.5, v: 0.5, territory: a.territory?.[y * w + x] || undefined }
  a.sites.push(site)
  return site
}
