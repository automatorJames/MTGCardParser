import { type Area, Black, Colorless, Ground, Heath, type House, type Prop, type Site } from './area.ts'
import { THINGS } from './people.ts'
import { hash2, rng } from './rng.ts'

const DOORS = ['Card Shop', 'The Inn', 'Duelists\u2019 Hall', 'Elder\u2019s House', 'Smithy', 'Chapel', 'Cottage', 'Cottage']

/** What stands about a town in each land. */
const TREES: Prop['type'][] = ['oak', 'palm', 'dead', 'rock', 'pine', 'birch', 'dead', 'pillar', 'mast']

/** The inside of one town at true scale: a square with a well, two streets, and houses with doors. */
export function makeTown(site: Site): Area {
  const seed = 5000 + site.id * 77
  const r = rng(seed)
  const w = 40, h = 34
  const area: Area = {
    kind: 'town', name: site.name, seed, w, h,
    region: new Uint8Array(w * h).fill(site.region),
    level: new Uint8Array(w * h).fill(1),
    ground: new Uint8Array(w * h),
    blocked: new Uint8Array(w * h),
    hurdle: new Uint8Array(w * h),
    props: [], houses: [], sites: [],
    start: { x: 20, y: h - 5 },
  }
  const { ground, blocked, props } = area
  const at = (x: number, y: number) => y * w + x
  const pave = (x0: number, y0: number, x1: number, y1: number) => {
    for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) ground[at(x, y)] = Ground.Road
  }
  pave(19, 8, 20, h - 1)
  pave(8, 14, 32, 15)
  pave(9, 24, 31, 24)
  pave(16, 12, 23, 18)

  const lots = [[9, 9], [15, 7], [22, 7], [28, 9], [8, 19], [13, 20], [23, 20], [28, 19]]
  lots.forEach(([x, y], n) => {
    const big = n === 1 || n === 2
    const house: House = { x, y, w: big ? 4 : 3 + Math.round(r()), d: 3, v: r(), region: site.region, floors: big || r() > 0.6 ? 2 : 1 }
    area.houses.push(house)
    for (let j = y; j < y + house.d; j++) for (let i = x; i < x + house.w; i++) { blocked[at(i, j)] = 1; ground[at(i, j)] = Ground.Natural }
    const dx = x + house.w / 2, dy = y + house.d
    area.sites.push({ id: n, kind: 'door', name: DOORS[n], region: site.region, x: dx, y: dy - 0.2, ex: dx, ey: dy + 0.5, v: r() })
    for (let j = dy; j < h && ground[at(Math.floor(dx), j)] !== Ground.Road && j < dy + 4; j++) ground[at(Math.floor(dx), j)] = Ground.Road
  })
  // At the end of the street, the shop that is for sale, or the player's own (systems/ownshop.ts).
  area.houses.push({ x: 33, y: 10, w: 3, d: 3, v: 0.4, region: site.region, floors: 1 })
  for (let y = 10; y < 13; y++) for (let x = 33; x < 36; x++) blocked[at(x, y)] = 1
  pave(33, 13, 35, 15)
  area.sites.push({ id: 8, kind: 'shopfront', name: 'Shop for Sale', region: site.region, x: 34.5, y: 12.8, ex: 34.5, ey: 13.5, v: 0.5 })
  area.sites.push({ id: 99, kind: 'exit', name: 'the overworld', region: site.region, x: 20, y: h - 0.5, ex: 20, ey: h - 0.8, v: 0 })

  const put = (type: Area['props'][number]['type'], x: number, y: number, block: boolean) => {
    props.push({ type, x, y, v: r(), region: site.region })
    if (block) blocked[tile(x, y)] = 1
  }
  const tile = (x: number, y: number) => at(Math.floor(x), Math.floor(y))
  put('well', 17.5, 13.5, true)
  put('stall', 22.5, 13.5, true)
  put('stall', 22.5, 17.5, true)
  put('board', 17.5, 17.5, true)
  props.forEach((p, i) => {
    const t = THINGS[p.type as keyof typeof THINGS]
    area.sites.push({ id: 50 + i, kind: 'thing', name: t.name, region: site.region, x: p.x, y: p.y, ex: p.x, ey: p.y + 0.95, v: p.v, lines: t.lines })
  })
  // None stands before a door, where whoever comes out would be stuck in it (tests/doors.test.ts).
  for (const [x, y] of [[15.5, 11.5], [25.5, 11.5], [15.5, 18.5], [24.5, 18.5], [18.5, 27.5], [21.5, 27.5]]) put('lamp', x, y, true)

  // The town is ringed by whatever grows there, with a gap where the street leaves it.
  const tree = TREES[site.region]
  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      const k = at(x, y)
      const edge = Math.min(x, y, w - 1 - x, h - 1 - y) + hash2(x >> 1, y >> 1, seed) * 2.4
      if (ground[k] === Ground.Road || blocked[k]) continue
      if (edge < 3.6) {
        blocked[k] = 1
        if (hash2(x, y, seed + 1) < 0.62) put(tree, x + 0.5 + (r() - 0.5) * 0.4, y + 0.5 + (r() - 0.5) * 0.4, true)
        continue
      }
      if (area.houses.some(o => x >= o.x - 1 && x <= o.x + o.w && y >= o.y - 1 && y <= o.y + o.d + 1)) continue
      const t = r()
      if (t < 0.05) put(tree, x + 0.5, y + 0.5, true)
      else if (t < 0.12) put(site.region === Black ? 'mushroom' : site.region === Heath ? 'heather' : site.region === Colorless ? 'wires' : 'flowers', x + 0.5, y + 0.5, false)
      else if (t < 0.2) put('tuft', x + 0.5, y + 0.5, false)
    }
  // The way out can't be walked past.
  for (let x = 0; x < w; x++) if (x < 19 || x > 20) blocked[at(x, h - 1)] = 1
  return area
}
