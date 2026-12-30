import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { System } from './system.ts'

/** The ground is remembered in squares this many tiles wide, and the player sees this far about them. */
export const SQUARE = 8
const SIGHT = 15

export interface Chart extends System {
  /** For each square of the overworld, in rows, whether the player has had it in sight. */
  seen: Uint8Array
  has(x: number, y: number): boolean
}
export const chartOf = (sim: Sim): Chart => sim.system<Chart>('chart')

/** Which of the ground the player has seen. */
export function chart(): Chart {
  let wide = 0, last = -1
  const look = (sim: Sim) => {
    const { x, y } = sim.player, sight = SIGHT * sim.kit.chart, at = Math.floor(y / SQUARE) * wide + Math.floor(x / SQUARE)
    if (at === last) return
    last = at
    const { seen } = me, tall = seen.length / wide, from = (n: number) => Math.max(0, Math.floor((n - sight) / SQUARE)), to = (n: number, most: number) => Math.min(most - 1, Math.floor((n + sight) / SQUARE))
    for (let j = from(y); j <= to(y, tall); j++) for (let i = from(x); i <= to(x, wide); i++) if (Math.hypot((i + 0.5) * SQUARE - x, (j + 0.5) * SQUARE - y) < sight + SQUARE / 2) seen[j * wide + i] = 1
  }
  const size = (a: Area) => { wide = Math.ceil(a.w / SQUARE); return wide * Math.ceil(a.h / SQUARE) }
  const me: Chart = {
    name: 'chart', seen: new Uint8Array(0),
    has: (x, y) => !!me.seen[Math.floor(y / SQUARE) * wide + Math.floor(x / SQUARE)],
    begin(sim) { if (!me.seen.length) me.seen = new Uint8Array(size(sim.world)); if (sim.area === sim.world) look(sim) },
    step(sim) { if (sim.area === sim.world) look(sim) },
    /** Eight squares to a byte, as text. */
    save() {
      const bytes = new Uint8Array(Math.ceil(me.seen.length / 8))
      me.seen.forEach((v, i) => { if (v) bytes[i >> 3] |= 1 << (i & 7) })
      return btoa(String.fromCharCode(...bytes))
    },
    load(sim, saved) {
      const bytes = atob(String(saved)), n = size(sim.world)
      me.seen = Uint8Array.from({ length: n }, (_, i) => (bytes.charCodeAt(i >> 3) >> (i & 7)) & 1)
    },
  }
  return me
}
