import { type Area, Black, Blue, Colorless, COLORS, Flats, Green, Ground, Heath, Hurdle, isNeutral, type Prop, type PropType, Red, type Site, White, Works, SOLID, WATER, GROWTH } from './area.ts'
import { dungeonName, KEEPS, shrineName, townName } from './names.ts'
import { findTiles } from './path.ts'
import { fbm, hash2, rng } from './rng.ts'

const N = 448
const TOWNS = 46
const DUNGEONS = 20
const SHRINES = 18
const BARRIERS = 120
/** How far a home region reaches beyond the lesser patches, and about how wide the land between two colors is, in tiles. */
const HOME = 62, GAP = 21
/** And how far the land with no color reaches, which has the middle of the map. */
const MIDDLE = 46
/** How far apart the points of the lesser patches lie, and from those of the home regions, and how far the patches reach. */
const PATCH = { apart: 58, home: 112, reach: 8 }

/** How each land lies: how much noise it takes to make a lake there (less is wetter), and how steeply, from what and up to how many levels it rises. */
const LIE = [
  { lakes: 0.76, hills: 6, from: 0.42, top: 2 }, { lakes: 0.6, hills: 5, from: 0.5, top: 2 }, { lakes: 0.655, hills: 5, from: 0.5, top: 2 },
  { lakes: 0.76, hills: 8.5, from: 0.3, top: 4 }, { lakes: 0.76, hills: 5, from: 0.5, top: 2 },
  { lakes: 0.72, hills: 7, from: 0.42, top: 2 }, { lakes: 0.7, hills: 4, from: 0.6, top: 1 }, { lakes: 0.74, hills: 6, from: 0.5, top: 2 },
  { lakes: 0.71, hills: 6, from: 0.46, top: 2 },
]

interface Seed { x: number; y: number; region: number; reach: number }

const nearest = (seeds: Seed[], x: number, y: number): number => {
  let best = Infinity, at = 0
  for (const s of seeds) { const d = (s.x - x) ** 2 + (s.y - y) ** 2; if (d < best) { best = d; at = s.region } }
  return at
}

/** How much of what might stand on the land does, from next to nothing to all of it. It goes by wide patches: open country in one place, a thicket in another. */
export const fullness = (x: number, y: number, seed: number): number => Math.max(0.12, Math.min(1, (fbm(x / 30, y / 30, seed + 12, 2) - 0.36) * 3.6))

/**
 * One continent. Patches of all five colors of land lie on it, as warped cells around scattered points; five of the
 * points reach much further than the rest, and are the home regions, each with its keep. In the middle of them lies a sixth,
 * which has no color. No color ever touches another:
 * between them is no-man's land, of three kinds.
 */
export function makeOverworld(seed: number): Area {
  const r = rng(seed)
  const w = N, h = N
  const region = new Uint8Array(w * h), level = new Uint8Array(w * h)
  const ground = new Uint8Array(w * h), blocked = new Uint8Array(w * h), hurdle = new Uint8Array(w * h)
  const c = N / 2

  // Home regions stand around the middle, in an order that changes with the seed.
  const order = [White, Blue, Black, Red, Green]
  const turn = Math.floor(r() * 5), a0 = r() * Math.PI * 2
  const homes: Seed[] = order.map((_, i) => {
    const a = a0 + (i * Math.PI * 2) / 5 + (r() - 0.5) * 0.3
    const d = N * (0.285 + r() * 0.035)
    return { x: c + Math.cos(a) * d, y: c + Math.sin(a) * d, region: order[(i + turn) % 5], reach: HOME }
  })
  homes.push({ x: c, y: c, region: Colorless, reach: MIDDLE })
  // Smaller patches of every color lie further out, and among them stretches that are nobody's.
  const seeds: Seed[] = [...homes]
  for (let tries = 0; tries < 6000 && seeds.length < 40; tries++) {
    const x = r() * w, y = r() * h
    if (seeds.every(s => Math.hypot(s.x - x, s.y - y) > (s.reach > PATCH.reach ? PATCH.home : PATCH.apart)))
      seeds.push(r() < 0.45 ? { x, y, region: Heath, reach: 0 } : { x, y, region: Math.floor(r() * COLORS), reach: PATCH.reach })
  }
  // Which kind of no-man's land it is goes by a pattern of its own, in wide patches.
  const wilds: Seed[] = []
  for (let tries = 0; tries < 4000 && wilds.length < 15; tries++) {
    const x = r() * w, y = r() * h
    if (wilds.every(s => Math.hypot(s.x - x, s.y - y) > 95)) wilds.push({ x, y, region: Heath + (wilds.length % 3), reach: 0 })
  }

  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const wx = x + (fbm(x / 34, y / 34, seed + 1) - 0.5) * 50 + (hash2(x, y, seed) - 0.5) * 1.6
      const wy = y + (fbm(x / 34, y / 34, seed + 2) - 0.5) * 50 + (hash2(y, x, seed) - 0.5) * 1.6
      let best = Infinity, next = Infinity, mine = 0
      for (const s of seeds) {
        const dx = s.x - wx, dy = s.y - wy, d = Math.sqrt(dx * dx + dy * dy) - s.reach
        if (d < best) { if (s.region !== mine) next = best; best = d; mine = s.region }
        else if (d < next && s.region !== mine) next = d
      }
      // Where one color comes near another, neither has the land between.
      const strip = GAP * (0.75 + fbm(x / 36, y / 36, seed + 8) * 0.7)
      region[y * w + x] = isNeutral(mine) || next - best < strip ? nearest(wilds, wx, wy) : mine
    }
  tidy()

  const wet = new Float32Array(w * h)
  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const k = y * w + x, reg = region[k], { lakes: line, hills, from, top } = LIE[reg]
      const d = Math.sqrt((x - c) ** 2 + (y - c) ** 2) / c
      const land = 1.04 - d * d * 1.05 + (fbm(x / 62, y / 62, seed + 3, 5) - 0.5) * 1.25
      const lakes = fbm(x / 14, y / 14, seed + 4, 3)
      const edge = Math.min(x, y, w - 1 - x, h - 1 - y)
      wet[k] = land < 0.3 || lakes > line || edge < 4 ? 1 : 0
      level[k] = 1 + Math.max(0, Math.min(top, Math.floor((fbm(x / 15, y / 15, seed + 5, 3) - from) * hills)))
    }

  // Places to visit, each on dry level ground.
  const sites: Site[] = []
  const used = new Set<string>()
  const settle = (kind: Site['kind'], x: number, y: number, reg: number, name: string) => {
    const i = Math.round(x), j = Math.round(y), reach = kind === 'keep' ? 4 : kind === 'town' ? 3 : 2
    for (let v = -reach; v <= reach; v++)
      for (let u = -reach; u <= reach; u++) {
        const k = (j + v) * w + i + u
        wet[k] = 0
        level[k] = 1
        if (Math.abs(u) < reach && Math.abs(v) < reach) region[k] = reg
      }
    const half = kind === 'keep' || kind === 'town' ? 2 : 1
    sites.push({
      id: sites.length, kind, name, region: reg, x: i + 0.5, y: j + 0.5,
      ex: i + 0.5, ey: j + half + 0.5, v: r(),
    })
  }
  for (const s of homes) settle('keep', s.x, s.y, s.region, KEEPS[s.region]!)
  const spots = (count: number, apart: number, wild: number, use: (x: number, y: number, reg: number) => void) => {
    for (let tries = 0, n = 0; tries < 12000 && n < count; tries++) {
      const x = 12 + Math.floor(r() * (w - 24)), y = 12 + Math.floor(r() * (h - 24))
      let dry = true
      for (let v = -2; v <= 2 && dry; v++) for (let u = -2; u <= 2; u++) if (wet[(y + v) * w + x + u]) { dry = false; break }
      if (!dry || sites.some(s => Math.hypot(s.x - x, s.y - y) < apart)) continue
      // wild is how often a spot in no-man's land will do.
      if (isNeutral(region[y * w + x]) && r() > wild) continue
      use(x, y, region[y * w + x])
      n++
    }
  }
  // Every home region has a town of its own, so that a new game can start in one.
  for (const s of homes) {
    for (let tries = 0; tries < 400; tries++) {
      const a = r() * Math.PI * 2, d = 18 + r() * 14
      const x = Math.round(s.x + Math.cos(a) * d), y = Math.round(s.y + Math.sin(a) * d)
      if (x < 8 || y < 8 || x > w - 9 || y > h - 9) continue
      const k = y * w + x
      if (tries < 300 && (wet[k] || region[k] !== s.region)) continue
      if (sites.some(o => Math.hypot(o.x - x, o.y - y) < 8)) continue
      settle('town', x, y, s.region, townName(r, s.region, used))
      break
    }
  }
  spots(TOWNS - homes.length, 32, 0.3, (x, y, reg) => settle('town', x, y, reg, townName(r, reg, used)))
  let dungeons = 0
  spots(DUNGEONS, 23, 0.8, (x, y, reg) => settle('dungeon', x, y, reg, dungeonName(dungeons++)))
  let shrines = 0
  spots(SHRINES, 21, 1, (x, y, reg) => settle('shrine', x, y, reg, shrineName(shrines++)))

  for (let k = 0; k < w * h; k++) if (wet[k]) level[k] = 0
  smooth()

  const area: Area = {
    kind: 'world', name: 'Overworld', seed, w, h, region, level, ground, blocked, hurdle, props: [], houses: [], sites,
    start: { x: c, y: c },
  }

  // Roads: a tree that joins every place to its nearest neighbour, and a few more so that there are loops.
  const footprint = new Uint8Array(w * h)
  for (const s of sites) {
    const half = s.kind === 'keep' || s.kind === 'town' ? 1 : 0
    const i = Math.floor(s.x), j = Math.floor(s.y)
    for (let v = -Math.ceil(half); v <= half; v++)
      for (let u = -Math.ceil(half); u <= half; u++) footprint[(j + v) * w + i + u] = 1
  }
  const doorOf = (s: Site) => Math.floor(s.ey) * w + Math.floor(s.ex)
  const lay = (p: Site, q: Site) => {
    const way = findTiles(area, doorOf(p), doorOf(q), {
      enter: (k, f) =>
        footprint[k] ? Infinity
          : ground[k] === Ground.Road ? 0.45
            : ground[k] === Ground.Bridge ? 0.6
              : level[k] === 0 ? 5
                : 1 + Math.abs(level[k] - Math.max(1, level[f])) * 1.5 + hash2(k, 7, seed) * 0.7,
      diagonal: false,
      least: 0.45,
    })
    for (const k of way) ground[k] = level[k] === 0 ? Ground.Bridge : Ground.Road
  }
  const joined = [sites[0]], rest = sites.slice(1)
  const gap = (p: Site, q: Site) => Math.hypot(p.x - q.x, p.y - q.y)
  while (rest.length) {
    let bi = 0, bj = joined[0], bd = Infinity
    rest.forEach((s, i) => joined.forEach(o => { const d = gap(s, o); if (d < bd) { bd = d; bi = i; bj = o } }))
    const [s] = rest.splice(bi, 1)
    lay(bj, s)
    joined.push(s)
  }
  for (let i = 0; i < 18; i++) {
    const p = sites[Math.floor(r() * sites.length)]
    const near = sites.filter(o => o !== p && gap(o, p) < 75).sort((x, y) => gap(x, p) - gap(y, p))
    if (near.length > 2) lay(p, near[1 + Math.floor(r() * 2)])
  }

  // Beaches.
  for (let y = 1; y < h - 1; y++)
    for (let x = 1; x < w - 1; x++) {
      const k = y * w + x
      if (level[k] !== 1 || ground[k] !== Ground.Natural || region[k] === Black || region[k] === Red || region[k] === Flats || region[k] === Works || region[k] === Colorless) continue
      const shore = [k - 1, k + 1, k - w, k + w].some(n => level[n] === 0)
      if (shore && (region[k] === Blue || hash2(x >> 2, y >> 2, seed + 9) > 0.45)) ground[k] = Ground.Sand
    }

  const capped = bar()

  // What grows and stands on the land.
  const props: Prop[] = area.props
  const nearSite = (x: number, y: number) =>
    sites.some(s => { const r = s.kind === 'keep' ? 4 : s.kind === 'town' ? 3.1 : 2.6; return Math.abs(s.x - x) < r && Math.abs(s.y - y) < r })
  for (let y = 2; y < h - 2; y++)
    for (let x = 2; x < w - 2; x++) {
      const k = y * w + x
      if (level[k] === 0 || ground[k] === Ground.Road || ground[k] === Ground.Bridge) continue
      if (hurdle[k] || nearSite(x + 0.5, y + 0.5)) continue
      // Nothing tall stands right in front of a road, where it would hide whoever walks there.
      const hidesRoad = [k - 1, k - w, k - w - 1].some(n => ground[n] === Ground.Road) && r() < 0.8
      // Nor in front of what has to be jumped, which must be seen to be jumped.
      const hides = hidesRoad || hurdle[k - w] > 0 || (hurdle[k - 2 * w] > 0 && hurdle[k - 2 * w] !== Hurdle.Low)
      const t = r(), wild = fbm(x / 11, y / 11, seed + 6, 3), v = r()
      const full = fullness(x, y, seed)
      const barrier = [k - 1, k + 1, k - w, k + w].some(n => hurdle[n] > 0 && hurdle[n] !== Hurdle.Low)
      /** Stands something on the tile: in the way, underfoot, or low enough to be hopped over. */
      const put = (type: PropType, block: boolean | 'low') => {
        // What is underfoot thins out less than what stands up, so that open country isn't bare, and what can be hopped over hardly at all.
        if (r() > (block === 'low' ? 0.75 + full * 0.25 : block ? full : 0.35 + full * 0.65) && !capped.has(k)) return
        if (block === 'low') {
          if (barrier) return
          props.push({ type, x: x + 0.5 + (r() - 0.5) * 0.12, y: y + 0.5 + (r() - 0.5) * 0.12, v, region: region[k] })
          hurdle[k] = Hurdle.Low
          return
        }
        if (block && hides && !capped.has(k)) return
        const j = block ? 0.18 : 0.6
        props.push({ type, x: x + 0.5 + (r() - 0.5) * j, y: y + 0.5 + (r() - 0.5) * j, v, region: region[k] })
        if (block) blocked[k] = GROWTH
      }
      // Each end of a barrier is closed off, so that going round it is at least a detour.
      if (capped.has(k)) { put('rock', true); continue }
      if (ground[k] === Ground.Sand) {
        if (t < 0.07) put(region[k] === Heath ? 'birch' : 'palm', true)
        else if (t < 0.09) put('rock', true)
        else if (t < 0.12) put('stone', 'low')
        continue
      }
      switch (region[k]) {
        case White:
          if (wild > 0.6) { if (t < 0.75) put('wheat', false) }
          else if (wild < 0.36 && t < 0.3) put('oak', true)
          else if (t < 0.025) put('oak', true)
          else if (t < 0.1) put('flowers', false)
          else if (t < 0.122) put('bush', 'low')
          else if (t < 0.13) put('stone', 'low')
          else if (t < 0.22) put('tuft', false)
          break
        case Blue:
          if (t < 0.08) put('palm', true)
          else if (t < 0.105) put('rock', true)
          else if (t < 0.13) put('stone', 'low')
          else if (t < 0.3) put('reeds', false)
          else if (t < 0.36) put('flowers', false)
          break
        case Black:
          if (wild > 0.55 ? t < 0.24 : t < 0.05) put('dead', true)
          else if (t < 0.42) put('reeds', false)
          else if (t < 0.46) put('mushroom', false)
          else if (t < 0.487) put('grave', 'low')
          else if (t < 0.497) put('stump', 'low')
          break
        case Red:
          if (level[k] >= 3 ? t < 0.17 : wild > 0.6 && t < 0.24) put('peak', true)
          else if (t < 0.375 && t > 0.35) put('rock', true)
          else if (t < 0.4 && t > 0.375) put('stone', 'low')
          else if (t > 0.97) put('dead', true)
          else if (t > 0.9) put('tuft', false)
          break
        case Green:
          if (wild > 0.5 ? t < 0.48 : t < 0.05) put(hash2(x >> 3, y >> 3, seed) > 0.45 ? 'pine' : 'oak', true)
          else if (t > 0.962) put('bush', 'low')
          else if (t > 0.95) put('stump', 'low')
          else if (t > 0.942) put('stone', 'low')
          else if (t > 0.905 && t < 0.92) put('mushroom', false)
          else if (t > 0.86) put('flowers', false)
          else if (t > 0.68) put('tuft', false)
          break
        case Heath:
          if (wild < 0.4 && t < 0.2) put('birch', true)
          else if (t < 0.02) put('birch', true)
          else if (t < 0.032) put('rock', true)
          else if (t < 0.045) put('stone', 'low')
          else if (t < 0.05) put('stump', 'low')
          else if (t < (wild > 0.5 ? 0.62 : 0.3)) put('heather', false)
          else if (t > 0.9) put('tuft', false)
          break
        case Flats:
          // There is next to nothing here, and what there is can be seen from a long way off.
          if (t < 0.011) put('bones', true)
          else if (t < 0.018) put('rock', true)
          else if (t < 0.03) put('stone', 'low')
          else if (t < 0.037) put('dead', true)
          else if (t > (wild > 0.55 ? 0.85 : 0.97)) put('tuft', false)
          break
        case Works:
          if (wild > 0.52 ? t < 0.09 : t < 0.02) put('pillar', true)
          else if (t < (wild > 0.52 ? 0.13 : 0.035)) put('cog', true)
          else if (t < (wild > 0.52 ? 0.155 : 0.06)) put('bush', 'low')
          else if (t < (wild > 0.52 ? 0.165 : 0.072)) put('stone', 'low')
          else if (t > 0.76) put('tuft', false)
          break
        case Colorless:
          // Groves of things that were made and not grown, and between them what has been left lying about.
          if (wild > 0.55 ? t < 0.2 : t < 0.022) put('mast', true)
          else if (t > 0.4 && t < 0.414) put('crystal', true)
          else if (t > 0.42 && t < 0.431) put('husk', true)
          else if (t > 0.44 && t < 0.468) put('nut', 'low')
          else if (t > 0.8) put('wires', false)
          break
      }
    }

  for (let k = 0; k < w * h; k++) {
    if (footprint[k]) blocked[k] = SOLID
    else if (level[k] === 0 && ground[k] !== Ground.Bridge) blocked[k] = WATER
  }
  return area

  /**
   * Lays what has to be jumped: logs, walls and cracks across roads, reaching out to either side as far as there is room,
   * and planks missing from bridges, which there is no way round. Returns the tiles that close off the ends.
   */
  function bar(): Set<number> {
    const caps = new Set<number>(), laid: number[] = []
    const road = (k: number) => ground[k] === Ground.Road || ground[k] === Ground.Bridge
    const far = (k: number, gap: number, from: number[]) => from.every(o => Math.hypot((o % w) - (k % w), ((o / w) | 0) - ((k / w) | 0)) >= gap)
    const doors = sites.map(s => Math.floor(s.y) * w + Math.floor(s.x))
    /** Which way a road runs here: 1 for east to west, w for north to south, 0 if it bends or meets another. */
    const runs = (k: number) => {
      const x = road(k - 1) && road(k + 1), y = road(k - w) && road(k + w)
      return x && !road(k - w) && !road(k + w) ? 1 : y && !road(k - 1) && !road(k + 1) ? w : 0
    }
    const spots: { k: number; along: number; pit: boolean; rank: number }[] = []
    for (let k = w * 3; k < w * (h - 3); k++) {
      if (!road(k)) continue
      const along = runs(k), bridge = ground[k] === Ground.Bridge
      if (!along || runs(k - along) !== along || runs(k + along) !== along) continue
      // Nor so soon after a step down that one is still in the air when it is time to jump.
      if (!bridge && [k, k - along, k + along, k - 2 * along, k + 2 * along].some(n => level[n] !== level[k] || ground[n] !== Ground.Road)) continue
      spots.push({ k, along, pit: bridge, rank: r() - (bridge ? 0.35 : 0) })
    }
    spots.sort((p, q) => p.rank - q.rank)
    for (const s of spots) {
      if (laid.length >= BARRIERS) break
      if (!far(s.k, 11, laid) || !far(s.k, 6, doors)) continue
      // Not where a keep to the south would stand in front of it.
      const sx = s.k % w, sy = (s.k / w) | 0
      if (sites.some(o => Math.abs(o.x - sx) < 5 && o.y > sy && o.y - sy < (o.kind === 'keep' ? 12 : 7))) continue
      laid.push(s.k)
      if (s.pit) { hurdle[s.k] = Hurdle.Pit; continue }
      const across = s.along === 1 ? w : 1
      const kind = region[s.k] === Red ? Hurdle.Pit : across === 1 ? Hurdle.AlongX : Hurdle.AlongY
      hurdle[s.k] = kind
      for (const way of [-across, across]) {
        const reach = 2 + Math.floor(r() * 3)
        for (let i = 1; i <= reach + 1; i++) {
          const n = s.k + way * i
          if (level[n] !== level[s.k] || road(n) || ground[n] === Ground.Sand) break
          if (i > reach) caps.add(n)
          else hurdle[n] = kind
        }
      }
    }
    return caps
  }

  /** Gives up scraps of color too small to be anywhere, and fills in scraps of no-man's land lying within a color. */
  function tidy() {
    const seen = new Uint8Array(w * h)
    for (let k = 0; k < w * h; k++) {
      if (seen[k]) continue
      const mine = region[k], wild = isNeutral(mine), patch = [k], about = new Set<number>()
      seen[k] = 1
      for (let i = 0; i < patch.length; i++) {
        const x = patch[i] % w, y = (patch[i] / w) | 0
        for (let side = 0; side < 4; side++) {
          if (side === 0 ? x === w - 1 : side === 1 ? x === 0 : side === 2 ? y === h - 1 : y === 0) continue
          const n = patch[i] + (side === 0 ? 1 : side === 1 ? -1 : side === 2 ? w : -w)
          if (region[n] !== mine) about.add(region[n])
          else if (!seen[n]) { seen[n] = 1; patch.push(n) }
        }
      }
      if (patch.length >= (wild ? 160 : 700) || !about.size) continue
      const colors = [...about].filter(o => !isNeutral(o)), wilds = [...about].filter(isNeutral)
      const to = wild ? (colors.length === 1 && !wilds.length ? colors[0] : wilds[0]) : wilds[0]
      if (to !== undefined) for (const n of patch) region[n] = to
    }
  }

  /** Brings neighbouring land within one level of each other, lowering what stands too high. */
  function smooth() {
    for (let changed = true; changed;) {
      changed = false
      for (let y = 1; y < h - 1; y++)
        for (let x = 1; x < w - 1; x++) {
          const k = y * w + x
          if (level[k] < 2) continue
          let low = 9
          for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) low = Math.min(low, level[k + v * w + u])
          if (level[k] > low + 1) { level[k] = low + 1; changed = true }
        }
    }
  }
}
