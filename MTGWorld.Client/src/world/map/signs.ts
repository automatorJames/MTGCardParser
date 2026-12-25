import { type Area, Ground, type Site } from '../area.ts'

// Signposts, where roads fork, and what they say.

const WAYS = ['east', 'south', 'west', 'north']
/** What is worth a line on a sign. */
const NAMED = new Set<Site['kind']>(['town', 'keep', 'castle', 'pass', 'dungeon', 'shrine'])

/** Finds the forks worth a sign, a spot beside each, and the nearest place along each road from it. apart is how far one sign must be from the next. */
export function signs(a: Area, free: (k: number) => boolean, apart = 11): Pick<Site, 'x' | 'y' | 'ways' | 'region'>[] {
  const { w, h, ground } = a, side = [1, w, -1, -w], road = (k: number) => ground[k] === Ground.Road || ground[k] === Ground.Bridge
  const stops = new Map<number, Site>(), found: ReturnType<typeof signs> = []
  for (const s of a.sites) if (NAMED.has(s.kind)) for (const [x, y] of s.pass ? [[s.x, s.y]] : [[s.ex, s.ey]]) stops.set(Math.floor(y) * w + Math.floor(x), s)
  const from = new Int8Array(w * h)
  for (let k = w * 4; k < w * (h - 4); k++) {
    if (ground[k] !== Ground.Road) continue
    const arms = side.filter(d => road(k + d))
    // A broad patch of road isn't a fork.
    if (arms.length < 3 || [1, -1].some(u => [w, -w].some(v => road(k + u) && road(k + v) && road(k + u + v)))) continue
    const x = k % w, y = (k / w) | 0
    if (found.some(s => Math.hypot(s.x - x, s.y - y) < apart) || a.sites.some(s => Math.hypot(s.x - x, s.y - y) < 5)) continue
    const post = [-w - 1, -w + 1, w + 1, w - 1].map(d => k + d).find(free)
    if (post === undefined) continue
    const ways: { to: string; way: string }[] = []
    from.fill(0)
    from[k] = 9
    const todo: number[] = []
    for (const d of arms) { from[k + d] = side.indexOf(d) + 1; todo.push(k + d) }
    const told = new Set<number>()
    for (let i = 0; i < todo.length && told.size < arms.length; i++) {
      const at = todo[i], way = from[at], stop = stops.get(at)
      if (told.has(way)) continue
      if (stop && !ways.some(o => o.to === stop.name)) { told.add(way); ways.push({ to: stop.name, way: WAYS[way - 1] }); continue }
      for (const d of side) if (road(at + d) && !from[at + d]) { from[at + d] = way; todo.push(at + d) }
    }
    if (ways.length > 1) found.push({ x: (post % w) + 0.5, y: Math.floor(post / w) + 0.5, region: a.region[post], ways })
  }
  return found
}
