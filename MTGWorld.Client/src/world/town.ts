import { type Area, Ground, type Site, SOLID, tileAt } from './area.ts'
import { THINGS, WARES } from './people.ts'
import { hash2, rng } from './rng.ts'
import type { Splendor } from './shop.ts'
import { boastOf } from './towns/boasts.ts'
import { Pen } from './towns/pen.ts'
import { HEIGHT, PLANS } from './towns/plans.ts'
import { yard } from './towns/yard.ts'

const DOORS = ['Card Shop', 'The Inn', 'Cottage', 'Elder\u2019s House', 'Smithy', 'Chapel', 'Cottage', 'Cottage', 'Shop for Sale']
/** Who has changed houses with whom, in every other pair of a land's towns. */
const MOVED = [0, 1, 2, 5, 7, 3, 4, 6, 8]

/** How wide the card shop is, by how grand it is: a third wider than any other house, and a tile deeper. */
export const SHOP_WIDE = [5, 6, 6, 7] as const, SHOP_DEEP = 4

/** The inside of one town at true scale, after the plan of its land (towns/plans.ts): its number among them (Site.which) says which way about, and what it is known for. */
export function makeTown(site: Site, splendor: Splendor = 0): Area {
  const plan = PLANS[site.region], nth = site.which ?? 0, r = rng(5000 + site.id * 77), h = HEIGHT, pen = new Pen(site, plan.w, h, nth % 2 === 1, plan.off), { area } = pen, { w, ground, blocked, props, hurdle, level } = area
  plan.lie?.(pen)
  const stand = plan.stands[(site.stand ?? nth) % plan.stands.length], [doorX, front] = stand.at, broad = SHOP_WIDE[splendor], corner = doorX - Math.floor(broad / 2)
  plan.ways(pen)
  stand.ways?.(pen)
  // The way out goes straight, and on past where one can get to.
  pen.pave(plan.gate, plan.to, plan.gate + 1, area.h - 1)
  pen.pave(corner, front, corner + broad - 1, front)
  pen.house(0, DOORS[0], 'door', corner, front - SHOP_DEEP, broad, r(), splendor > 1 ? 2 : 1, SHOP_DEEP)
  pen.keep(corner - 1, front, corner + broad, front + 1)
  Object.assign(area.houses[0], { splendor, shop: nth })
  const own = [null, ...plan.lots.map((lot, i) => stand.lots?.[(i + 1) as 1] ?? lot)], lots = nth % 4 > 1 ? own.map((_, n) => own[MOVED[n]]) : own
  lots.forEach((lot, n) => { if (lot) pen.house(n, DOORS[n], n === 8 ? 'shopfront' : 'door', ...lot, n === 8 ? 0.4 : r(), n !== 8 && (n === 1 || r() > 0.65) ? 2 : 1) })
  const out = pen.x(plan.gate + 1)
  area.start = { x: out, y: h - 5 }
  area.sites.push({ id: 99, kind: 'exit', name: 'the overworld', region: site.region, x: out, y: h - 0.5, ex: out, ey: h - 0.8, v: 0 })

  // What the town is known for.
  const { at: [bx, by], wide, deep, reach } = plan.boast, boast = boastOf(site.region, nth), X = pen.x(bx), shut = (k: number) => { blocked[k] = SOLID; hurdle[k] = 0 }
  pen.each(Math.floor(bx) - wide, Math.floor(by) - deep, Math.floor(bx - 0.01) + wide, Math.floor(by) + deep, shut)
  area.square = { x: X, y: by }
  area.sites.push({ id: 60, kind: 'toy', name: boast.name, region: site.region, x: X, y: by, ex: X, ey: plan.boast.from ?? Math.floor(by) + deep + 1.45, v: 0.5, piece: 'boast', which: nth, lines: boast.lines, reach, tall: boast.tall, prompt: boast.prompt })

  const things: [keyof typeof THINGS, [number, number]][] = [['well', stand.well ?? plan.well], ...(stand.stalls ?? plan.stalls).map(s => ['stall', s] as ['stall', [number, number]]), ['board', stand.board ?? plan.board]]
  things.forEach(([type, [x, y]], i) => {
    pen.put(type, x, y, r())
    const p = props[props.length - 1], t = THINGS[type]
    area.sites.push({ id: 50 + i, kind: 'thing', name: t.name, region: site.region, x: p.x, y, ex: p.x, ey: y + 0.95, v: p.v, lines: type === 'stall' ? WARES[site.region][i - 1] : t.lines })
  })
  // None stands before a door, where whoever comes out would be stuck in it (tests/doors.test.ts).
  for (const [x, y] of plan.lamps) pen.put('lamp', x, y, r())
  plan.last?.(pen)

  // The town is ringed by whatever grows there, with a gap where the street leaves it.
  /** Nothing tall grows between the card shop and whoever looks at it. */
  const shop = area.houses[0], seen = (x: number, y: number) => x > shop.x - 2 && x < shop.x + shop.w + 1 && y >= front && y < front + 6
  const used = new Set([...props.map(p => tileAt(area, p.x, p.y)), ...area.sites.flatMap(s => [-1, 0, 1].map(u => tileAt(area, s.ex + u, s.ey)))]), tree = () => plan.tall[Math.floor(r() * plan.tall.length)]
  const put = (type: Area['props'][number]['type'], x: number, y: number, block: boolean) => { props.push({ type, x, y, v: r(), region: site.region }); if (block) blocked[tileAt(area, x, y)] = SOLID }
  for (let y = 0; y < area.h; y++)
    for (let x = 0; x < w; x++) {
      const k = y * w + x, edge = Math.min(x, y, w - 1 - x, h - 1 - y) + hash2(x >> 1, y >> 1, area.seed) * 2.4
      if (ground[k] || (blocked[k] && level[k] < 2) || used.has(k) || hurdle[k]) continue
      const near = [k - 1, k + 1, k - w, k + w]
      if (edge < 3.6) {
        blocked[k] = SOLID
        if (seen(x, y)) { if (hash2(x, y, area.seed + 1) < plan.thick * 0.6) put(plan.low[Math.floor(r() * plan.low.length)], x + 0.5, y + 0.5, false) }
        else if (hash2(x, y, area.seed + 1) < plan.thick && !near.some(n => ground[n] === Ground.Road)) put(tree(), x + 0.5 + (r() - 0.5) * 0.4, y + 0.5 + (r() - 0.5) * 0.4, true)
        continue
      }
      if (level[k] > 1 || area.houses.some(o => x >= o.x - 1 && x <= o.x + o.w && y >= o.y - 1 && y <= o.y + o.d + 1)) continue
      const t = r(), clear = !near.some(n => ground[n] || hurdle[n]) && Math.hypot(x + 0.5 - X, y + 0.5 - by) > 3.4 && !seen(x, y) && !area.sites.some(s => Math.hypot(s.ex - x - 0.5, s.ey - y - 0.5) < 1.7)
      if (t < plan.thick * 0.1) { if (clear) put(tree(), x + 0.5, y + 0.5, true) }
      else if (t < 0.24) put(plan.low[Math.floor(r() * plan.low.length)], x + 0.5, y + 0.5, false)
    }
  // The way out can't be walked past.
  for (let y = h - 1; y < area.h; y++) for (let x = 0; x < w; x++) if (Math.abs(x + 0.5 - out) > 1) blocked[y * w + x] = SOLID
  yard(area, splendor)
  return area
}

/** Which tiles of an area can be walked to from where one comes in, without a jump. */
export function trodden(a: Area): Uint8Array {
  const seen = new Uint8Array(a.w * a.h), todo = [tileAt(a, a.start.x, a.start.y)]
  seen[todo[0]] = 1
  while (todo.length) {
    const k = todo.pop()!, x = k % a.w
    for (const n of [x ? k - 1 : -1, x < a.w - 1 ? k + 1 : -1, k - a.w, k + a.w]) if (n >= 0 && n < seen.length && !seen[n] && !a.blocked[n] && a.hurdle[n] !== 3 && a.level[n] <= 1) { seen[n] = 1; todo.push(n) }
  }
  return seen
}

/** The open spots of a town in order of how far they are from a point, whose tiles pass. */
export function spotsNear(a: Area, x: number, y: number, far: number, ok: (x: number, y: number) => boolean = () => true): [number, number][] {
  const open = trodden(a), found: [number, number][] = []
  for (let j = Math.max(1, Math.floor(y - far)); j <= y + far; j++) for (let i = Math.max(1, Math.floor(x - far)); i <= x + far; i++) if (i < a.w && j < a.h && open[j * a.w + i] && ok(i + 0.5, j + 0.5)) found.push([i + 0.5, j + 0.5])
  return found.sort((p, q) => Math.hypot(p[0] - x, p[1] - y) - Math.hypot(q[0] - x, q[1] - y))
}
