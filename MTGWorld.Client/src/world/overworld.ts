import { type Area, Barrier, Black, Blue, Colorless, Flats, Green, Ground, Heath, Hurdle, isNeutral, LANDS, type Pass, type Prop, type PropType, Red, type Site, White, Works, SOLID, WATER, GROWTH } from './area.ts'
import { castleName, dungeonName, KEEPS, PASSES, shrineName, townName } from './names.ts'
import { divide } from './map/cells.ts'
import { raiseHive } from './map/hive.ts'
import { painted, repaint } from './map/paint.ts'
import { signs } from './map/signs.ts'
import { patches, territories } from './map/territory.ts'
import { findTiles } from './path.ts'
import { standsOf } from './towns/plans.ts'
import { fbm, hash2, rng } from './rng.ts'

const N = 640
const TOWNS = 92
const DUNGEONS = 40
const SHRINES = 36
const BARRIERS = 245
/** How far a home region reaches beyond the stretches that are nobody's, and about how wide the land between two colors is, in tiles. */
const HOME = 88, GAP = 30
/** And how far the land with no color reaches, which has the middle of the map. */
const MIDDLE = 74
/** How far apart the points of those stretches lie, and from those of the home regions. */
const WILD = { apart: 80, home: 154 }
/** Sights to each land, and how far they are from any road at the least. */
const SIGHTS = 3, OFF_ROAD = 8

/** How each land lies: how much noise it takes to make a lake there (less is wetter), and how steeply, from what and up to how many levels it rises. */
const LIE = [
  { lakes: 0.76, hills: 6, from: 0.42, top: 2 }, { lakes: 0.6, hills: 5, from: 0.5, top: 2 }, { lakes: 0.655, hills: 5, from: 0.5, top: 2 },
  { lakes: 0.76, hills: 8.5, from: 0.3, top: 4 }, { lakes: 0.76, hills: 5, from: 0.5, top: 2 },
  { lakes: 0.72, hills: 7, from: 0.42, top: 2 }, { lakes: 0.7, hills: 4, from: 0.6, top: 1 }, { lakes: 0.74, hills: 6, from: 0.5, top: 2 },
  { lakes: 0.71, hills: 6, from: 0.46, top: 2 },
]

interface Seed { x: number; y: number; region: number; reach: number }

/** Whether a kind of place fills three tiles each way, and not one. */
const wide = (kind: Site['kind']): boolean => kind === 'keep' || kind === 'town' || kind === 'castle' || kind === 'landmark'

const nearest = (seeds: Seed[], x: number, y: number): number => {
  let best = Infinity, at = 0
  for (const s of seeds) { const d = (s.x - x) ** 2 + (s.y - y) ** 2; if (d < best) { best = d; at = s.region } }
  return at
}

/** How much of what might stand on the land does, from next to nothing to all of it. It goes by wide patches: open country in one place, a thicket in another. */
export const fullness = (x: number, y: number, seed: number): number => Math.max(0.12, Math.min(1, (fbm(x / 30, y / 30, seed + 12, 2) - 0.36) * 3.6))

/** The last world made, as it is to begin with, so that a change of owners costs next to nothing. */
let last: Area | null = null

/**
 * One continent, in six cells: one about each color's keep and one about the land in the middle, which has no color. Between
 * two cells lies no-man's land, of three kinds, and along the midst of that a barrier with a gate in it here and there.
 * Within each land lie three patches of other colors, each with a castle. owners says who has them now, by the ids of their
 * territories; without it, those who had them to begin with. All gates are shut.
 */
export function makeOverworld(seed: number, owners: Readonly<Record<number, number>> = {}): Area {
  if (last?.seed !== seed) last = shape(seed)
  return painted(last, owners)
}

/** The same in a world that is lived in: its ground, its castles and its open gates stay as they are, and a.changes says what has to be drawn again. Says which territories have changed. */
export const changeHands = (a: Area, owners: Readonly<Record<number, number>>): number[] => repaint(a, makeOverworld(a.seed, owners))

function shape(seed: number): Area {
  const r = rng(seed)
  const w = N, h = N
  const region = new Uint8Array(w * h), level = new Uint8Array(w * h), territory = new Uint8Array(w * h)
  const ground = new Uint8Array(w * h), blocked = new Uint8Array(w * h), hurdle = new Uint8Array(w * h)
  const c = N / 2

  // Home regions stand around the middle, in the order of the colors, turned another way with each seed, so that each has its allies beside it.
  const order = [White, Blue, Black, Red, Green]
  const turn = Math.floor(r() * 5), a0 = r() * Math.PI * 2
  const homes: Seed[] = order.map((_, i) => {
    const a = a0 + (i * Math.PI * 2) / 5 + (r() - 0.5) * 0.2
    const d = N * (0.29 + r() * 0.025)
    return { x: c + Math.cos(a) * d, y: c + Math.sin(a) * d, region: order[(i + turn) % 5], reach: HOME }
  })
  homes.push({ x: c, y: c, region: Colorless, reach: MIDDLE })
  // Further out lie stretches that are nobody's.
  const seeds: Seed[] = []
  for (let tries = 0; tries < 6000 && seeds.length < 12; tries++) {
    const x = r() * w, y = r() * h
    if (seeds.every(s => Math.hypot(s.x - x, s.y - y) > WILD.apart) && homes.every(s => Math.hypot(s.x - x, s.y - y) > WILD.home)) seeds.push({ x, y, region: Heath, reach: 0 })
  }
  // Which kind of no-man's land it is goes by a pattern of its own, in wide patches.
  const wilds: Seed[] = []
  for (let tries = 0; tries < 4000 && wilds.length < 24; tries++) {
    const x = r() * w, y = r() * h
    if (wilds.every(s => Math.hypot(s.x - x, s.y - y) > 95)) wilds.push({ x, y, region: Heath + (wilds.length % 3), reach: 0 })
  }

  const bendX = new Float32Array(w * h), bendY = new Float32Array(w * h), high = new Float32Array(w * h)
  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const k = y * w + x, d = Math.sqrt((x - c) ** 2 + (y - c) ** 2) / c
      bendX[k] = (fbm(x / 34, y / 34, seed + 1) - 0.5) * 50
      bendY[k] = (fbm(x / 34, y / 34, seed + 2) - 0.5) * 50
      // The sea keeps its distance from the keeps, so that every land is a good size.
      let least = Infinity
      for (const s of homes) least = Math.min(least, (s.x - x) ** 2 + (s.y - y) ** 2)
      const near = Math.max(0, 1 - Math.sqrt(least) / 120)
      high[k] = 1.04 - d * d * 1.05 + (fbm(x / 80, y / 80, seed + 3, 5) - 0.5) * 1.25 + near * 0.35
    }
  const land = (x: number, y: number) => high[y * w + x]
  const cells = divide(N, homes, seed, Math.floor(r() * 5), (x, y) => [x + bendX[y * w + x], y + bendY[y * w + x]], land), { cell, lean, barrier, gates } = cells

  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const k = y * w + x, wx = x + bendX[k] + (hash2(x, y, seed) - 0.5) * 1.6, wy = y + bendY[k] + (hash2(y, x, seed) - 0.5) * 1.6
      const mine = homes.find(s => s.region === cell[k])!, d = Math.sqrt((mine.x - wx) ** 2 + (mine.y - wy) ** 2) - mine.reach
      // Where one cell comes near another, neither color has the land between.
      const strip = GAP * (0.75 + fbm(x / 36, y / 36, seed + 8) * 0.7) + (hash2(x, y, seed + 9) - 0.5) * 2
      let wild = lean[k] < strip
      for (let i = 0; !wild && i < seeds.length; i++) wild = (seeds[i].x - wx) ** 2 + (seeds[i].y - wy) ** 2 < Math.max(0, d + strip) ** 2
      region[k] = wild ? nearest(wilds, wx, wy) : cell[k]
    }
  tidy()
  const found = patches(N, homes, cells, region, territory, seed, r, land)

  const wet = new Float32Array(w * h)
  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const k = y * w + x, reg = region[k], { lakes: line, hills, from, top } = LIE[reg]
      const lakes = fbm(x / 14, y / 14, seed + 4, 3)
      const edge = Math.min(x, y, w - 1 - x, h - 1 - y)
      // No lakes along the barriers, where the sea alone breaks them up, and few in the patches, which are small as it is.
      wet[k] = high[k] < 0.3 || (lakes > line + (territory[k] > LANDS.length ? 0.15 : 0) && lean[k] > 17) || edge < 4 ? 1 : 0
      level[k] = 1 + Math.max(0, Math.min(top, Math.floor((fbm(x / 15, y / 15, seed + 5, 3) - from) * hills)))
    }
  for (const g of gates)
    for (let v = -g.long - 4; v <= g.long + 4; v++)
      for (let u = -g.half - 5; u <= g.half + 5; u++) { const k = (g.y + v) * w + g.x + u; wet[k] = 0; level[k] = 1 }
  // Where a barrier runs out into water, rocks stand in it; and a gorge ends well before the shore, or the sea would run into it.
  const shore = spread(k => wet[k] > 0)
  for (let k = 0; k < w * h; k++) if (barrier[k] && barrier[k] !== Barrier.Gate && (wet[k] || (barrier[k] === Barrier.Gorge && shore[k] < 4))) barrier[k] = Barrier.Reef
  // How many steps every tile is from a barrier or a gate.
  const off = spread(k => barrier[k] > 0)

  // Places to visit, each on dry level ground.
  const sites: Site[] = []
  const used = new Set<string>()
  const settle = (kind: Site['kind'], x: number, y: number, reg: number, name: string, more?: Partial<Site>) => {
    const i = Math.round(x), j = Math.round(y), reach = kind === 'keep' ? 4 : kind === 'town' || kind === 'castle' || kind === 'landmark' ? 3 : 2
    for (let v = -reach; v <= reach; v++)
      for (let u = -reach; u <= reach; u++) {
        const k = (j + v) * w + i + u
        wet[k] = 0
        level[k] = 1
        if (Math.abs(u) < reach && Math.abs(v) < reach) { region[k] = reg; territory[k] = territory[j * w + i] }
      }
    const half = wide(kind) ? 2 : 1
    sites.push({
      id: sites.length, kind, name, region: reg, x: i + 0.5, y: j + 0.5,
      ex: i + 0.5, ey: j + half + 0.5, v: r(), territory: territory[j * w + i] || undefined, ...more,
    })
  }
  /** Whether there is room for a place about a spot: dry, and well away from what bars the way and from other places. */
  const roomy = (x: number, y: number, apart: number, clear = 5) => {
    if (x < 9 || y < 9 || x > w - 10 || y > h - 10 || off[y * w + x] <= clear) return false
    for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (wet[(y + v) * w + x + u]) return false
    return !sites.some(s => Math.hypot(s.x - x, s.y - y) < apart)
  }
  for (const s of homes) settle('keep', s.x, s.y, s.region, KEEPS[s.region]!)
  // Each patch has a castle, as near its middle as the ground allows.
  found.forEach((p, n) => {
    const id = LANDS.length + n + 1, before = found.slice(0, n).filter(o => o.native === p.native).length
    let best = Infinity, x = p.x, y = p.y
    for (let v = -16; v <= 16; v++) for (let u = -16; u <= 16; u++) {
      const d = Math.hypot(u, v)
      if (d < best && territory[(p.y + v) * w + p.x + u] === id && roomy(p.x + u, p.y + v, 10)) { best = d; x = p.x + u; y = p.y + v }
    }
    settle('castle', x, y, p.native, castleName(p.native, before), { which: before, tall: 4.2 })
  })
  const spots = (count: number, apart: number, wild: number, use: (x: number, y: number, reg: number) => void) => {
    for (let tries = 0, n = 0; tries < 12000 && n < count; tries++) {
      const x = 12 + Math.floor(r() * (w - 24)), y = 12 + Math.floor(r() * (h - 24))
      if (!roomy(x, y, apart)) continue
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
      if (region[y * w + x] !== s.region || !roomy(x, y, 12)) continue
      settle('town', x, y, s.region, townName(r, s.region, used))
      break
    }
  }
  // And a dungeon and a ring of stones, so that there is plenty to do before the first gate.
  let dungeons = 0, shrines = 0
  const dungeon = (x: number, y: number) => {
    const reg = region[y * w + x]
    settle('dungeon', x, y, reg, dungeonName(reg, sites.filter(s => s.kind === 'dungeon' && (s.region === reg || (isNeutral(s.region) && isNeutral(reg)))).length))
    dungeons++
  }
  const shrine = (x: number, y: number) => settle('shrine', x, y, region[y * w + x], shrineName(shrines++))
  for (const s of homes) for (const [build, from, to] of [[dungeon, 26, 70], [shrine, 20, 66]] as const)
    for (let tries = 0; tries < 3000; tries++) {
      const a = r() * Math.PI * 2, d = from + r() * (to - from), x = Math.round(s.x + Math.cos(a) * d), y = Math.round(s.y + Math.sin(a) * d)
      if (!roomy(x, y, tries < 2000 ? 14 : 8) || cell[y * w + x] !== s.region) continue
      build(x, y)
      break
    }
  // And a second town, further off.
  let towns = homes.length
  const town = (x: number, y: number) => { settle('town', x, y, region[y * w + x], townName(r, region[y * w + x], used)); towns++ }
  for (const s of homes) for (let tries = 0; tries < 6000; tries++) {
    const x = 12 + Math.floor(r() * (w - 24)), y = 12 + Math.floor(r() * (h - 24))
    if (cell[y * w + x] !== s.region || !roomy(x, y, tries < 4000 ? 24 : 12)) continue
    town(x, y)
    break
  }
  spots(TOWNS - towns, 31, 0.3, town)
  spots(DUNGEONS - dungeons, 22, 0.8, dungeon)
  spots(SHRINES - shrines, 20, 1, shrine)
  for (const g of gates) {
    const k = g.y * w + g.x, bars: number[] = []
    for (let u = -g.half; u <= g.half; u++) bars.push(k + u)
    const x = g.x + 0.5, y = g.y + 0.5, pass: Pass = { joins: g.joins, closed: true, half: g.half, bars, posts: [{ x, y: y + 2.4 }, { x, y: y - 2.4 }] }
    // One comes up to it from either side, so it is found from its middle.
    sites.push({ id: sites.length, kind: 'pass', name: PASSES[g.which], region: region[k], x, y, ex: x, ey: y, v: r(), which: g.which, reach: 2.1, tall: 4.4, pass })
  }

  // The towns of a land are counted, as no two of them are laid out about the same thing (town.ts).
  for (const s of sites) if (s.kind === 'town') s.which = sites.filter(o => o.kind === 'town' && o.region === s.region && o.id < s.id).length
  // Where the card shop of each stands goes by that of its neighbors, so that no two are alike.
  for (const land of new Set(sites.map(s => s.region))) { const towns = sites.filter(o => o.kind === 'town' && o.region === land); standsOf(towns).forEach((stand, n) => { towns[n].stand = stand }) }

  for (let k = 0; k < w * h; k++) if (wet[k]) level[k] = 0
  smooth()

  const area: Area = {
    kind: 'world', name: 'Overworld', seed, w, h, region, level, ground, blocked, hurdle, props: [], houses: [], sites,
    start: { x: c, y: c }, cell, barrier, territory,
  }

  // Roads: in each cell a tree that joins every place and gate to its nearest neighbor, and a few more so that there are loops.
  const footprint = new Uint8Array(w * h)
  for (const s of sites) {
    if (s.pass) continue
    stand(s)
  }
  /** Where a road comes to: before a door, or to one side of a gate. */
  interface Stop { x: number; y: number; k: number }
  const stopsOf = (land: number): Stop[] => [
    ...sites.filter(s => !s.pass && cell[tile(s.x, s.y)] === land).map(s => ({ x: s.x, y: s.y, k: tile(s.ex, s.ey) })),
    ...gates.flatMap(g => g.joins.flatMap((o, i) => (o === land ? [{ x: g.x, y: g.y + (i ? -1 : 1) * (g.long + 1), k: (g.y + (i ? -1 : 1) * (g.long + 1)) * w + g.x }] : []))),
  ]
  const within = new Uint8Array(w * h)
  for (const g of gates) for (let v = -g.long; v <= g.long; v++) for (let u = -g.half; u <= g.half; u++) within[(g.y + v) * w + g.x + u] = 1
  // Before a gate and in it nothing stands in the way, nor along the unmarked ways to the sights.
  const kept = new Uint8Array(w * h)
  for (const g of gates) for (let v = -g.long - 4; v <= g.long + 4; v++) for (let u = -g.half - 1; u <= g.half + 1; u++) kept[(g.y + v) * w + g.x + u] = 1
  const lay = (p: Stop, q: Stop) => {
    const way = findTiles(area, p.k, q.k, {
      enter: (k, f) =>
        footprint[k] || barrier[k] || within[k] ? Infinity
          : ground[k] === Ground.Road ? 0.45
            : ground[k] === Ground.Bridge ? 0.6
              : level[k] === 0 ? 5
                : 1 + Math.abs(level[k] - Math.max(1, level[f])) * 1.5 + hash2(k, 7, seed) * 0.7,
      diagonal: false,
      least: 0.45,
    })
    for (const k of way) ground[k] = level[k] === 0 ? Ground.Bridge : Ground.Road
  }
  const gap = (p: Stop, q: Stop) => Math.hypot(p.x - q.x, p.y - q.y)
  for (const land of LANDS) {
    const stops = stopsOf(land), joined = [stops[0]], rest = stops.slice(1)
    while (rest.length) {
      let bi = 0, bj = joined[0], bd = Infinity
      rest.forEach((s, i) => joined.forEach(o => { const d = gap(s, o); if (d < bd) { bd = d; bi = i; bj = o } }))
      const [s] = rest.splice(bi, 1)
      lay(bj, s)
      joined.push(s)
    }
    for (let i = 0; i < 8; i++) {
      const p = stops[Math.floor(r() * stops.length)]
      const near = stops.filter(o => o !== p && gap(o, p) < 75).sort((x, y) => gap(x, p) - gap(y, p))
      if (near.length > 2) lay(p, near[1 + Math.floor(r() * 2)])
    }
  }
  // Through a gate the road is as wide as the gate, and over a gorge it is a bridge.
  for (const g of gates)
    for (let v = -g.long; v <= g.long; v++)
      for (let u = -g.half; u <= g.half; u++) {
        const k = (g.y + v) * w + g.x + u
        const over = [-g.half - 1, g.half + 1].some(o => barrier[(g.y + v) * w + g.x + o] === Barrier.Gorge) || (Math.abs(v) <= 1 && barrier[(g.y + 2) * w + g.x - g.half - 1] === Barrier.Gorge)
        ground[k] = over ? Ground.Bridge : Ground.Road
      }

  // Sights stand well off the roads, on ground one can get to dry-shod.
  const trod = spread(k => ground[k] === Ground.Road || ground[k] === Ground.Bridge)
  for (const [n, home] of LANDS.map(l => homes.find(s => s.region === l)!).entries()) {
    const dry = flood(tile(home.x, home.y + 3)), spare: number[] = []
    for (let k = 0; k < w * h; k++) if (dry[k] && cell[k] === home.region && trod[k] >= OFF_ROAD && off[k] > 6) spare.push(k)
    for (let i = 0; i < SIGHTS; i++) {
      let best = -1, most = -Infinity
      // In its own color rather than another's or nobody's, and the three of them far from one another.
      for (let tries = 0; tries < 500; tries++) {
        const k = spare.length ? spare[Math.floor(r() * spare.length)] : Math.floor(r() * w * h), x = k % w, y = (k / w) | 0
        if (!spare.length && !(dry[k] && cell[k] === home.region)) continue
        if (!roomy(x, y, tries < 350 ? 13 : 9) || near(footprint, x, y, 5) || near(ground, x, y, 4)) continue
        const others = sites.filter(s => s.kind === 'landmark' && cell[tile(s.x, s.y)] === home.region).map(s => Math.hypot(s.x - x, s.y - y))
        const score = (region[k] === home.region ? 40 : isNeutral(region[k]) ? 0 : 20) + Math.min(60, ...others) + Math.min(16, trod[k]) + r() * 10
        if (score > most) { most = score; best = k }
      }
      if (best < 0) continue
      const x = best % w, y = (best / w) | 0
      settle('landmark', x, y, region[best], 'Something in the distance', { which: n * SIGHTS + i, tall: 3 })
      stand(sites[sites.length - 1])
      // A way to it from the nearest road is kept open, but not marked.
      const nearest = findTiles(area, tile(x, y + 2), tile(home.x, home.y + 2), { enter: k => (footprint[k] || barrier[k] || (level[k] === 0 && ground[k] !== Ground.Bridge) ? Infinity : 1), diagonal: false, least: 1 })
      for (const k of nearest) { if (trod[k] === 0) break; kept[k] = 1 }
    }
  }
  smooth()

  // Beaches.
  for (let y = 1; y < h - 1; y++)
    for (let x = 1; x < w - 1; x++) {
      const k = y * w + x
      if (level[k] !== 1 || barrier[k] || ground[k] !== Ground.Natural || region[k] === Black || region[k] === Red || region[k] === Flats || region[k] === Works || region[k] === Colorless) continue
      const shore = [k - 1, k + 1, k - w, k + w].some(n => level[n] === 0)
      if (shore && (region[k] === Blue || hash2(x >> 2, y >> 2, seed + 9) > 0.45)) ground[k] = Ground.Sand
    }

  const capped = bar()
  for (const s of signs(area, k => !ground[k] && !barrier[k] && !hurdle[k] && !footprint[k] && !kept[k] && level[k] > 0)) {
    footprint[tile(s.x, s.y)] = 1
    sites.push({ id: sites.length, kind: 'sign', name: s.ways!.map(o => `${o.to}, ${o.way}`).join('  \u00b7  '), ex: s.x, ey: s.y + 1, v: r(), tall: 1.35, reach: 0, ...s })
  }

  // What grows and stands on the land.
  const props: Prop[] = area.props
  const taken = new Uint8Array(w * h)
  for (const s of sites) {
    if (s.pass) continue
    const r = s.kind === 'keep' ? 4 : wide(s.kind) ? 3.1 : 2.6
    for (let j = Math.max(0, Math.floor(s.y) - 6); j < Math.min(h, s.y + 6); j++) for (let i = Math.max(0, Math.floor(s.x) - 6); i < Math.min(w, s.x + 6); i++) {
      const x = i + 0.5, y = j + 0.5
      // Nor does anything hide the way in to a castle.
      if (s.kind === 'sign' ? Math.abs(s.x - x) < 1.1 && y > s.y - 1 && y < s.y + 2 : Math.abs(s.x - x) < r && Math.abs(s.y - y) < (s.kind === 'castle' && y > s.y ? 5.1 : r)) taken[j * w + i] = 1
    }
  }
  for (let y = 2; y < h - 2; y++)
    for (let x = 2; x < w - 2; x++) {
      const k = y * w + x
      if (level[k] === 0 || barrier[k] || within[k] || ground[k] === Ground.Road || ground[k] === Ground.Bridge) continue
      if (hurdle[k] || taken[k]) continue
      // Nothing tall stands right in front of a road, where it would hide whoever walks there.
      const hidesRoad = [k - 1, k - w, k - w - 1].some(n => ground[n] === Ground.Road) && r() < 0.8
      // Nor in front of what has to be jumped, which must be seen to be jumped.
      const hides = hidesRoad || hurdle[k - w] > 0 || (hurdle[k - 2 * w] > 0 && hurdle[k - 2 * w] !== Hurdle.Low)
      const t = r(), wild = fbm(x / 11, y / 11, seed + 6, 3), v = r()
      const full = fullness(x, y, seed)
      const beside = [k - 1, k + 1, k - w, k + w].some(n => hurdle[n] > 0 && hurdle[n] !== Hurdle.Low)
      /** Stands something on the tile: in the way, underfoot, or low enough to be hopped over. */
      const put = (type: PropType, block: boolean | 'low') => {
        // What is underfoot thins out less than what stands up, so that open country isn't bare, and what can be hopped over hardly at all.
        if (r() > (block === 'low' ? 0.75 + full * 0.25 : block ? full : 0.35 + full * 0.65) && !capped.has(k)) return
        if (block === 'low') {
          if (beside || kept[k]) return
          props.push({ type, x: x + 0.5 + (r() - 0.5) * 0.12, y: y + 0.5 + (r() - 0.5) * 0.12, v, region: region[k] })
          hurdle[k] = Hurdle.Low
          return
        }
        if (block && ((hides && !capped.has(k)) || kept[k])) return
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
    if (footprint[k] || barrier[k]) blocked[k] = SOLID
    else if (level[k] === 0 && ground[k] !== Ground.Bridge) blocked[k] = WATER
  }
  for (const s of sites) if (s.pass) for (const k of s.pass.bars) blocked[k] = SOLID
  const seats = new Map<number, number>()
  for (const s of sites) if (s.kind === 'keep' || s.kind === 'castle') seats.set(s.kind === 'keep' ? LANDS.indexOf(s.region as (typeof LANDS)[number]) + 1 : territory[tile(s.x, s.y)], s.id)
  area.territories = territories(N, territory, level, found, seats)
  raiseHive(area)
  return area

  /** Puts a place's walls in the way. */
  function stand(s: Site) {
    const half = wide(s.kind) ? 1 : 0, k = tile(s.x, s.y)
    for (let v = -half; v <= half; v++) for (let u = -half; u <= half; u++) footprint[k + v * w + u] = 1
  }

  function tile(x: number, y: number): number { return Math.floor(y) * w + Math.floor(x) }

  /** Whether there is anything of some kind within so many tiles. */
  function near(of: Uint8Array, x: number, y: number, far: number): boolean {
    for (let v = -far; v <= far; v++) for (let u = -far; u <= far; u++) if (of[(y + v) * w + x + u]) return true
    return false
  }

  /** How many steps each tile is from the nearest of some kind. */
  function spread(from: (k: number) => boolean): Uint8Array {
    const far = new Uint8Array(w * h).fill(255), todo: number[] = []
    for (let k = 0; k < w * h; k++) if (from(k)) { far[k] = 0; todo.push(k) }
    for (let i = 0; i < todo.length; i++) {
      const k = todo[i], x = k % w
      if (far[k] > 60) break
      for (const o of [x ? k - 1 : -1, x < w - 1 ? k + 1 : -1, k - w, k + w]) if (o >= 0 && o < w * h && far[o] === 255) { far[o] = far[k] + 1; todo.push(o) }
    }
    return far
  }

  /** What can be come to from a tile without getting wet. */
  function flood(from: number): Uint8Array {
    const seen = new Uint8Array(w * h), todo = [from]
    seen[from] = 1
    while (todo.length) {
      const k = todo.pop()!
      for (const o of [k - 1, k + 1, k - w, k + w]) if (!seen[o] && !footprint[o] && !barrier[o] && !within[o] && (level[o] || ground[o] === Ground.Bridge)) { seen[o] = 1; todo.push(o) }
    }
    return seen
  }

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
      if (!far(s.k, 11, laid) || !far(s.k, 6, doors) || kept[s.k] || off[s.k] < 5) continue
      // Not where a keep to the south would stand in front of it.
      const sx = s.k % w, sy = (s.k / w) | 0
      if (sites.some(o => Math.abs(o.x - sx) < 5 && o.y > sy && o.y - sy < (o.kind === 'keep' ? 12 : o.kind === 'castle' ? 9 : 7))) continue
      laid.push(s.k)
      if (s.pit) { hurdle[s.k] = Hurdle.Pit; continue }
      const across = s.along === 1 ? w : 1
      const kind = region[s.k] === Red ? Hurdle.Pit : across === 1 ? Hurdle.AlongX : Hurdle.AlongY
      hurdle[s.k] = kind
      for (const way of [-across, across]) {
        const reach = 2 + Math.floor(r() * 3)
        for (let i = 1; i <= reach + 1; i++) {
          const n = s.k + way * i
          if (level[n] !== level[s.k] || road(n) || ground[n] === Ground.Sand || barrier[n] || kept[n]) break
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
