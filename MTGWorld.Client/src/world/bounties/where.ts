import { type Area, Ground, type Site, tileAt } from '../area.ts'
import { restingPlaces } from '../dungeons/index.ts'
import { pick, rng } from '../rng.ts'
import { besideNooks, withoutNooks } from '../nooks/lay.ts'
import type { Sim } from '../sim.ts'
import type { Where } from './written.ts'

// Where the hunted roam and lost things lie. Nothing else knows: a new sort of place (the deeper dungeons, a wreck one
// can go into) is a line in whereLies, and what lies inside a place finds a corner of it by itself (cornerOf).

/** What has to be known of a bounty to say where it is. Its key and its town settle it, so that it is always the same place. */
export interface Sought { key: string; town: number; kind: 'hunt' | 'fetch' | 'collect'; where?: Where; /** Where exactly, if the bounty says: dungeon/21, house/12/6, near/124, patch/7, or way/12/14 for by the road between two towns. */ at?: string }

export interface Spot {
  /** The way to the place it is inside of, as Sim.where has it (dungeon/21, town/12/door/6), or nothing if it is out in the open. */
  inside: string
  /** Where it is in the overworld, or where the place is that it is inside of. */
  x: number
  y: number
  /** What stands about it, if anything does. */
  about?: 'wreck'
}

export const seedOf = (text: string): number => { let h = 2166136261; for (let i = 0; i < text.length; i++) h = Math.imul(h ^ text.charCodeAt(i), 16777619); return h >>> 0 }

/** How far from the town it is, in tiles: a walk, and not a journey. */
const NEAR = 20, FAR = 58

export function whereLies(sim: Sim, b: Sought): Spot {
  const a = withoutNooks(sim.world), r = rng(seedOf(`${b.key}/${b.town}`)), town = a.sites.find(s => s.kind === 'town' && s.id === b.town) ?? { x: sim.home.x, y: sim.home.y, id: -1, kind: 'town' }
  const cell = a.cell?.[tileAt(a, town.x, town.y)]
  const here = (s: { x: number; y: number }) => a.cell?.[tileAt(a, s.x, s.y)] === cell, far = (s: { x: number; y: number }) => Math.hypot(s.x - town.x, s.y - town.y)
  /** One of the nearest places of a kind in the same land behind the same gates. */
  const place = (kind: string, of = 2) => { const all = a.sites.filter(s => s.kind === kind && s.id !== (kind === 'town' ? town.id : -1) && here(s) && reachable(sim, s)).sort((p, q) => far(p) - far(q)).slice(0, of); return all.length ? pick(r, all) : undefined }
  const open = (at: { x: number; y: number }, least: number, most: number) => openGround(sim, r, at, least, most, here) ?? openGround(sim, r, at, 6, most * 2, here) ?? { x: sim.home.x, y: sim.home.y }
  const [how, one, two] = b.at?.split('/') ?? [], site = (id: string) => a.sites.find(s => s.id === Number(id))
  switch (how) {
    case 'dungeon': case 'house': { const s = site(one); if (s) return { inside: how === 'house' ? `town/${one}/door/${two}` : b.at!, x: s.x, y: s.y }; break }
    case 'near': { const s = site(one), at = s && (openGround(sim, r, s, 4, 11, here) ?? openGround(sim, r, s, 4, 24, here)); if (at) return { inside: '', ...at }; break }
    case 'patch': { const id = Number(one), t = a.territories?.[id - 1], at = t && openGround(sim, r, t, 0, Math.sqrt(t.size), s => a.territory![tileAt(a, s.x, s.y)] === id); if (at) return { inside: '', ...at }; break }
    // A third of the way, and not so far that it is more the other town's affair.
    case 'way': { const s = site(two), way = s && Math.min(0.4, 46 / Math.max(1, far(s))), at = s && openGround(sim, r, { x: town.x + (s.x - town.x) * way!, y: town.y + (s.y - town.y) * way! }, 0, 15, o => here(o) && far(o) > 14); if (at) return { inside: '', ...at }; break }
  }
  if (b.kind === 'fetch') switch (b.where) {
    case 'dungeon': { const s = place('dungeon', 1); if (s) return { inside: `dungeon/${s.id}`, x: s.x, y: s.y }; break }
    // The last two doors of every town are cottages.
    case 'house': { const s = place('town') ?? (town.id >= 0 ? town : null); if (s) return { inside: `town/${s.id}/door/${r() < 0.5 ? 6 : 7}`, x: s.x, y: s.y }; break }
    case 'wreck': { const s = shore(sim, r, town, here); if (s) return { inside: '', ...besideNooks(sim.world, sim.reached, s), about: 'wreck' }; break }
    case 'castle': { const s = place('castle', 1); if (s) return { inside: '', ...besideNooks(sim.world, sim.reached, open(s, 6, 12)) }; break }
  }
  return { inside: '', ...besideNooks(sim.world, sim.reached, open(town, NEAR, FAR)) }
}

export const reachable = (sim: Sim, s: Site) => !!sim.reached[tileAt(sim.world, s.ex, s.ey + 0.8)] || !!sim.reached[tileAt(sim.world, s.ex, s.ey)]

/** Whether a tile and all round it is dry, level and clear. */
function clear(a: Area, x: number, y: number): boolean {
  if (x < 3 || y < 3 || x >= a.w - 3 || y >= a.h - 3) return false
  const level = a.level[y * a.w + x]
  for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) { const k = (y + v) * a.w + x + u; if (a.blocked[k] || a.hurdle[k] || !a.level[k] || a.level[k] !== level) return false }
  return true
}

/** Whether a tile is clear of every place, of those there are about a spot. */
const apartFrom = (a: Area, at: { x: number; y: number }, within: number) => { const near = a.sites.filter(s => s.kind !== 'thing' && Math.abs(s.x - at.x) < within + 6 && Math.abs(s.y - at.y) < within + 6); return (x: number, y: number) => near.every(s => Math.hypot(s.x - x, s.y - y) > 5) }

/** A tile picked by chance from all that will do, so far from a spot at the least and at the most; or null. */
function openGround(sim: Sim, r: () => number, at: { x: number; y: number }, least: number, most: number, here: (s: { x: number; y: number }) => boolean): { x: number; y: number } | null {
  const a = withoutNooks(sim.world), found: number[] = [], apart = apartFrom(a, at, most)
  for (let y = Math.max(3, Math.floor(at.y - most)); y < Math.min(a.h - 3, at.y + most); y++)
    for (let x = Math.max(3, Math.floor(at.x - most)); x < Math.min(a.w - 3, at.x + most); x++) {
      const d = Math.hypot(x - at.x, y - at.y), k = y * a.w + x
      if (d < least || d > most || !sim.reached[k] || a.ground[k] !== Ground.Natural || !clear(a, x, y) || !here({ x, y }) || !apart(x, y)) continue
      found.push(k)
    }
  if (!found.length) return null
  const k = pick(r, found)
  return { x: (k % a.w) + 0.5, y: Math.floor(k / a.w) + 0.5 }
}

/** A dry spot with open water along the north of it, where a ship may have come to grief; the nearest few of them to the town. */
function shore(sim: Sim, r: () => number, town: { x: number; y: number }, here: (s: { x: number; y: number }) => boolean): { x: number; y: number } | null {
  const a = withoutNooks(sim.world), found: { x: number; y: number; d: number }[] = [], apart = apartFrom(a, town, Infinity)
  for (let y = 6; y < a.h - 4; y++) for (let x = 4; x < a.w - 4; x++) {
    const k = y * a.w + x
    if (!sim.reached[k] || a.level[k] !== 1 || a.blocked[k] || a.hurdle[k] || a.ground[k] === Ground.Bridge || a.ground[k] === Ground.Road) continue
    let good = !a.level[k - a.w]
    // Water three wide and two deep to the north, and dry land to the south that one can stand on.
    for (let u = -1; good && u <= 1; u++) good = !a.level[k - a.w + u] && !a.level[k - a.w * 2 + u] && a.ground[k - a.w + u] !== Ground.Bridge && !a.barrier?.[k - a.w + u] && !!a.level[k + a.w + u] && !a.blocked[k + a.w + u]
    if (good && here({ x, y }) && apart(x, y)) found.push({ x: x + 0.5, y: y + 0.5, d: Math.hypot(x - town.x, y - town.y) })
  }
  const some = found.filter(s => s.d > 12).sort((p, q) => p.d - q.d).slice(0, 12)
  return some.length ? (({ x, y }) => ({ x, y }))(pick(r, some)) : null
}

/** A corner of the inside of something: in a dungeon one of the rooms furthest in; anywhere else far from the way in, on the floor, with nothing to be opened before one is there, though there may be a hole to jump. */
export function cornerOf(a: Area, key: string): { x: number; y: number } {
  const rooms = restingPlaces(a)
  if (rooms.length) { const { x, y } = pick(rng(seedOf(key)), rooms.slice(0, 3)); return { x, y } }
  const steps = new Int32Array(a.w * a.h).fill(-1), start = tileAt(a, a.start.x, a.start.y), todo = [start]
  steps[start] = 0
  for (let i = 0; i < todo.length; i++) {
    const k = todo[i]
    for (const n of [k - 1, k + 1, k - a.w, k + a.w]) if (n >= 0 && n < steps.length && steps[n] < 0 && !a.blocked[n]) { steps[n] = steps[k] + 1; todo.push(n) }
  }
  const furthest = steps[todo[todo.length - 1]], at = (k: number) => ({ x: (k % a.w) + 0.5, y: Math.floor(k / a.w) + 0.5 })
  const good = todo.filter(k => steps[k] >= furthest * 0.6 && !a.hurdle[k] && a.sites.every(s => Math.hypot(s.x - at(k).x, s.y - at(k).y) > 1.3))
  return at(good.length ? pick(rng(seedOf(key)), good) : todo[todo.length - 1])
}
