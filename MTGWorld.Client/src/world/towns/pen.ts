import { type Area, Ground, Hurdle, type PropType, type Site, SOLID, WATER } from '../area.ts'

// What the towns are drawn with (plans.ts). A plan is told once, and a pen that is mirrored draws it the other way about, so that two towns of a land aren't the same walk.

/** How far south of the way out the ground goes on, where nobody gets to: the player is seen from there, and would otherwise look out over nothing. */
export const BEYOND = 9

export class Pen {
  readonly area: Area
  private readonly flip: boolean
  /** How much wider the land is than the plan, to the west of it. */
  private readonly off: number
  constructor(site: Site, w: number, h: number, flip: boolean, off = 0) {
    this.flip = flip
    this.off = off
    w += off
    const n = w * (h + BEYOND)
    this.area = {
      kind: 'town', name: site.name, seed: 5000 + site.id * 77, w, h: h + BEYOND, region: new Uint8Array(n).fill(site.region), level: new Uint8Array(n).fill(1),
      ground: new Uint8Array(n), blocked: new Uint8Array(n), hurdle: new Uint8Array(n), props: [], houses: [], sites: [], start: { x: 0, y: 0 },
    }
  }

  /** Where something of the plan comes to stand, a tile by its number and a point by itself. */
  i(x: number): number { return this.flip ? this.area.w - 1 - x - this.off : x + this.off }
  x(x: number): number { return this.flip ? this.area.w - x - this.off : x + this.off }
  private tile(x: number, y: number, what: (k: number) => void) { const { w, h } = this.area; if (x >= -this.off && y >= 0 && x < w - this.off && y < h) what(y * w + this.i(x)) }
  /** All the tiles from one corner to the other. */
  each(x0: number, y0: number, x1: number, y1: number, what: (k: number) => void) { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) this.tile(x, y, what) }
  round(x: number, y: number, rx: number, ry: number, what: (k: number) => void) { this.each(Math.floor(x - rx), Math.floor(y - ry), Math.ceil(x + rx), Math.ceil(y + ry), k => { const at = (k % this.area.w) + 0.5, u = (this.flip ? this.area.w - at : at) - this.off - x, v = Math.floor(k / this.area.w) + 0.5 - y; if ((u / rx) ** 2 + (v / ry) ** 2 <= 1) what(k) }) }

  private readonly road = (k: number) => { const { ground, level } = this.area; ground[k] = level[k] === 0 ? Ground.Bridge : Ground.Road; if (level[k] === 0) this.area.blocked[k] = 0 }
  pave(x0: number, y0: number, x1: number, y1: number) { this.each(x0, y0, x1, y1, this.road) }
  plaza(x: number, y: number, r: number, ry = r) { this.round(x, y, r, ry, this.road) }
  /** A way from point to point, so many tiles wide. */
  way(points: [number, number][], wide = 1.4) {
    for (let n = 1; n < points.length; n++) {
      const [a, b] = points[n - 1], [c, d] = points[n], long = Math.hypot(c - a, d - b), steps = Math.ceil(long * 4)
      for (let s = 0; s <= steps; s++) { const x = a + ((c - a) * s) / steps, y = b + ((d - b) * s) / steps; this.each(Math.floor(x - wide / 2 + 0.01), Math.floor(y - wide / 2 + 0.01), Math.floor(x + wide / 2 - 0.01), Math.floor(y + wide / 2 - 0.01), this.road) }
    }
  }
  /** Water comes before the ways, which then cross it on planks. */
  private readonly wet = (k: number) => { this.area.level[k] = 0; this.area.blocked[k] = WATER }
  water(x0: number, y0: number, x1: number, y1: number) { this.each(x0, y0, x1, y1, this.wet) }
  pond(x: number, y: number, rx: number, ry: number) { this.round(x, y, rx, ry, this.wet) }
  /** Raises the ground, where nothing else is. It is for looking at. */
  hill(x: number, y: number, rx: number, ry: number, to = 2) { this.round(x, y, rx, ry, k => { this.area.level[k] = Math.max(this.area.level[k], to); this.area.blocked[k] = SOLID }) }
  /** A crack in the ground from point to point, which the ways are laid over. It can be jumped. */
  crack(points: [number, number][]) {
    for (let n = 1; n < points.length; n++) {
      const [a, b] = points[n - 1], [c, d] = points[n], steps = Math.ceil(Math.hypot(c - a, d - b) * 3)
      for (let s = 0; s <= steps; s++) this.tile(Math.floor(a + ((c - a) * s) / steps), Math.floor(b + ((d - b) * s) / steps), k => { if (!this.area.ground[k] && !this.area.blocked[k]) this.area.hurdle[k] = Hurdle.Pit })
    }
  }
  /** Something that stands by itself, at a point. */
  put(type: PropType, x: number, y: number, v: number, block = true) {
    // But what there is one of has to stand, and a plan that puts it there is wrong (tests/towns.test.ts).
    if (!['well', 'stall', 'board'].includes(type) && this.kept.has(Math.floor(y) * this.area.w + Math.floor(this.x(x)))) return
    this.area.props.push({ type, x: this.x(x), y, v, region: this.area.region[0] })
    if (block) this.each(Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y), k => { this.area.blocked[k] = SOLID })
  }
  /** The ground of the houses and what lies before the card shop, where nothing is put. */
  private readonly kept = new Set<number>()
  keep(x0: number, y0: number, x1: number, y1: number) { this.each(x0, y0, x1, y1, k => { this.kept.add(k) }) }
  house(n: number, name: string, kind: string, x: number, y: number, w: number, v: number, floors: number, d = 3) {
    const { area } = this, region = area.region[0], X = this.flip ? area.w - x - w - this.off : x + this.off, dx = X + w / 2, dy = y + d
    area.houses.push({ x: X, y, w, d, v, region, floors })
    this.each(x, y, x + w - 1, y + d - 1, k => { area.blocked[k] = SOLID; area.ground[k] = Ground.Natural; area.hurdle[k] = 0; area.level[k] = Math.max(1, area.level[k]) })
    this.keep(x, y, x + w - 1, y + d - 1)
    area.sites.push({ id: n, kind, name, region, x: dx, y: dy - 0.2, ex: dx, ey: dy + 0.5, v })
    // A step before the door, wherever the way to it comes from.
    this.each(Math.floor(x + w / 2 - 0.01), y + d, Math.floor(x + w / 2), y + d, this.road)
  }
}
