import { type Area, GROWTH, Ground, type Site, SOLID, tileAt } from '../area.ts'
import { rng } from '../rng.ts'

/** How far the house is from the first town, at the least and at the most, how far one may have to walk between them, and how far it is from any road and any other place. */
const FAR = [16, 40] as const, WALK = 64, OFF_ROAD = 4, APART = 8

/**
 * Raises the little house the player comes from, in their own land and not far from the first town: somewhere out of the way, on level ground, with a
 * way to the town that takes neither jumping nor wading. The trees where it is to stand are cleared. For one world and one town it is always the same
 * place, and everything else is where it was, so that old games have it as well. taken is where something else is to stand that isn't there yet.
 */
export function raiseHome(a: Area, town: Site, taken: () => { x: number; y: number }[] = () => []): Site | null {
  const already = a.sites.find(s => s.kind === 'home' && s.region === town.region)
  if (already) return already
  const others = [...a.sites, ...taken()]
  const { w, h, level, blocked, hurdle, ground, region } = a, tx = Math.floor(town.ex), ty = Math.floor(town.ey) + 1, r = rng(a.seed * 17 + town.region)
  const reach = FAR[1] + 8, x0 = Math.max(8, tx - reach), x1 = Math.min(w - 9, tx + reach), y0 = Math.max(8, ty - reach), y1 = Math.min(h - 9, ty + reach)
  // How many steps every tile about is from the town.
  const steps = new Map<number, number>([[ty * w + tx, 0]])
  for (const k of steps.keys()) {
    const n = steps.get(k)! + 1, x = k % w, y = Math.floor(k / w)
    if (n > WALK || x <= x0 || x >= x1 || y <= y0 || y >= y1) continue
    for (const o of [k - 1, k + 1, k - w, k + w]) if (!steps.has(o) && !blocked[o] && !hurdle[o]) steps.set(o, n)
  }
  /** How many trees would have to go, or null if it can't be there. */
  const trees = (x: number, y: number): number | null => {
    const at = level[y * w + x]
    let n = 0
    for (let v = -2; v <= 3; v++) for (let u = -2; u <= 2; u++) {
      const k = (y + v) * w + x + u
      if (!at || level[k] !== at || a.barrier?.[k] || (blocked[k] && blocked[k] !== GROWTH) || ground[k] !== Ground.Natural || region[k] !== town.region) return null
      if (blocked[k] || hurdle[k]) n++
    }
    return n
  }
  const road = (x: number, y: number): boolean => { for (let v = -OFF_ROAD; v <= OFF_ROAD; v++) for (let u = -OFF_ROAD; u <= OFF_ROAD; u++) if (ground[(y + v) * w + x + u] === Ground.Road) return true; return false }
  /** How many trees stand round about, which it hides among. */
  const hidden = (x: number, y: number): number => { let n = 0; for (let v = -6; v <= 1; v++) for (let u = -6; u <= 6; u++) if (blocked[(y + v) * w + x + u] === GROWTH) n++; return n }
  let best: { x: number; y: number } | null = null, most = -Infinity
  for (let y = y0 + 1; y < y1; y++) for (let x = x0 + 1; x < x1; x++) {
    const far = Math.hypot(x - tx, y - ty)
    // One comes out of the door to the south, and must get on from there.
    if (far < FAR[0] || far > FAR[1] || !steps.has((y + 4) * w + x)) continue
    const n = trees(x, y)
    if (n === null || road(x, y) || others.some(s => Math.hypot(s.x - x, s.y - y) < APART)) continue
    const score = Math.min(16, hidden(x, y)) * 0.6 - n * 0.7 - Math.abs(far - 24) * 0.35 + r() * 2
    if (score > most) { most = score; best = { x, y } }
  }
  if (!best) return null
  const { x, y } = best, about = (u: number, v: number) => u >= x - 2 && u < x + 3 && v >= y - 2 && v < y + 5
  a.props = a.props.filter(p => { if (!about(p.x, p.y)) return true; const k = tileAt(a, p.x, p.y); return !blocked[k] && !hurdle[k] })
  for (let v = -2; v <= 3; v++) for (let u = -2; u <= 2; u++) blocked[(y + v) * w + x + u] = hurdle[(y + v) * w + x + u] = 0
  for (let v = -1; v <= 0; v++) for (let u = -1; u <= 1; u++) blocked[(y + v) * w + x + u] = SOLID
  const site: Site = { id: a.sites.length, kind: 'home', name: 'Home', region: town.region, x: x + 0.5, y: y + 0.2, ex: x + 0.5, ey: y + 1.5, v: 0.5, territory: a.territory?.[y * w + x] || undefined }
  a.sites.push(site)
  return site
}
