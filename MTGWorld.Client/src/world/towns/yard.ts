import { type Area, Ground, type Site, SOLID, tileAt } from '../area.ts'
import type { Splendor } from '../shop.ts'
import { trodden } from '../town.ts'

// What the card shop has put out before its door: tables to play at, a rack for brooms, and two lamps. It takes the first of its spots that nobody has to walk through.

/** What they are called by in art/toys. */
export const TABLE = 'cardtable', RACK = 'broomrack'
const THINGS: Record<string, Pick<Site, 'name' | 'prompt' | 'lines' | 'tall' | 'reach'>> = {
  [TABLE]: { name: 'The Outside Table', prompt: 'Watch the duel', tall: 1.3, reach: 1.5, lines: ['Two people from the town are having a duel here. The shop lends out the table for nothing.', 'The one who is losing says it\u2019s because of the wind.', 'You may watch, but please don\u2019t say \u201cooh\u201d when you see somebody\u2019s hand.'] },
  [RACK]: { name: 'The Broom Rack', prompt: 'Look at the brooms', tall: 1.5, reach: 1.5, lines: ['Players from other towns leave their brooms here. One of the brooms has a bell on it.', 'A sign says \u201cBROOMS ONLY. NO CARPETS, NO DRAGONS.\u201d', 'Somebody has chained up their broom with three locks. It\u2019s not a very good broom.'] },
}

export function yard(area: Area, splendor: Splendor) {
  const shop = area.houses[0], door = area.sites[0], { w, blocked, ground, level, hurdle } = area, front = shop.y + shop.d + 0.5, half = shop.w / 2, flip = area.seed % 2 ? 1 : -1
  const free = (x: number, y: number) => { const k = tileAt(area, x, y); return !blocked[k] && !hurdle[k] && level[k] === 1 && ground[k] !== Ground.Bridge }
  /** Puts something down where there is room for it and for whoever comes to see it, and everything else can still be got to. */
  const place = (spots: [number, number][], aside: number, then: (x: number, y: number) => void) => {
    for (const [u, v] of spots) {
      const x = Math.floor(door.x + u) + 0.5, y = front + v
      if (Math.abs(x - door.x) < 1.9 || !free(x, y) || !free(x, y + 1)) continue
      if (Array.from({ length: aside }, (_, i) => i + 1).some(i => !free(x - i, y) || !free(x + i, y))) continue
      if (area.sites.some(s => Math.hypot(s.ex - x, s.ey - y) < 1.5 || Math.hypot(s.x - x, s.y - y) < 1.5 + aside || (s.kind === 'door' || s.kind === 'shopfront') && s !== door && Math.abs(s.x - x) < 1.4 + aside && y > s.y && y < s.ey + 2)) continue
      const k = tileAt(area, x, y)
      blocked[k] = SOLID
      const open = trodden(area)
      // A yard that would close a way is no use, and nor is one in a corner nobody can get to.
      if (open[k + w] && area.sites.every(s => open[tileAt(area, s.ex, s.ey)])) { area.props = area.props.filter(p => Math.abs(p.x - x) > aside + 0.7 || Math.abs(p.y - y) > 0.7 || p.type === 'lamp'); then(x, y); return true }
      blocked[k] = 0
    }
    return false
  }
  // The board that says there is a draft today comes later (systems/drafting.ts), and has to leave a way past as well.
  const board = tileAt(area, door.x + 1, front), was = blocked[board]
  blocked[board] = SOLID
  const thing = (piece: string, id: number) => (x: number, y: number) => { area.sites.push({ id, kind: 'toy', region: shop.region, x, y, ex: x, ey: y + 0.95, v: 0.5, piece, which: splendor, ...THINGS[piece] }) }
  const about = (s: number, rows = [0, 1, 2]): [number, number][] => rows.flatMap(v => [half + 0.6, half - 0.4, half + 1.6, half + 2.6].map(u => [s * u, v] as [number, number]))
  place([...about(flip, [1, 2, 0]), ...about(-flip, [1, 2, 0]), ...about(flip, [3])], 1, thing(TABLE, 70))
  if (splendor > 1) place([...about(-flip, [1, 2, 0]), ...about(flip, [2, 3])], 1, thing(TABLE, 71))
  place([...about(-flip), ...about(flip)], 0, thing(RACK, 72))
  for (const s of [-1, 1]) place(about(s), 0, (x, y) => { area.props.push({ type: 'lamp', x, y, v: 0.3, region: shop.region }) })
  blocked[board] = was
}
