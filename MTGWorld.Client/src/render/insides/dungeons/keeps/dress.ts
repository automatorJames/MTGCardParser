import { brazierModel, columnModel, daisModel, hallBack } from '../../../../art/hall.ts'
import { Model } from '../../../../art/models.ts'
import { COLOR_ACCENT } from '../../../../art/palette.ts'
import { hex, lit, type RGB } from '../../../../art/pixels.ts'
import type { Rng } from '../../../../world/rng.ts'
import type { Sim } from '../../../../world/sim.ts'
import { FALL, guardiansOf } from '../../../../world/systems/guardians.ts'
import type { Stage } from '../frame.ts'

// What every keep has, whatever its style: the hall at the end with the lord's dais, doors with a bolt, and the trove.

const GOLD = hex('#e8b84a'), OAK = hex('#6e4a30'), IRON = hex('#5c5a68')

/** How high the fires of the hall leap: up, as its lord falls. */
const leap = (sim: Sim) => { const f = guardiansOf(sim).fall; return f?.site || f?.guardian.home !== 'keep' ? 1 : 1 + 1.6 * Math.max(0, Math.min(1, (f.t - FALL.look) * 1.5, (FALL.over - f.t) / 2)) }

/** A heap of coins with this and that in it. */
function hoard(c: RGB, r: Rng): Model {
  const m = new Model()
  for (let n = 0; n < 46; n++) { const a = r() * 6.283, q = Math.sqrt(r()) * 0.46, y = 0.34 * (1 - q / 0.5); m.tube([Math.cos(a) * q, y, Math.sin(a) * q], [Math.cos(a) * q + (r() - 0.5) * 0.05, y + 0.025, Math.sin(a) * q + (r() - 0.5) * 0.05], 0.07, 0.07, 7, lit(GOLD, 0.8 + r() * 0.5)) }
  m.soft(0, 0.12, 0, 0.44, 0.24, 0.42, lit(GOLD, 0.8), r)
  m.tube([0.16, 0.26, 0.1], [0.2, 0.5, 0.12], 0.03, 0.1, 8, lit(GOLD, 1.2)); m.soft(-0.16, 0.36, 0.14, 0.07, 0.07, 0.07, c, r, 0, undefined, 4); m.soft(0.02, 0.4, -0.08, 0.06, 0.06, 0.06, hex('#e8f4ff'), r, 0, undefined, 4)
  return m
}
/** Three tiles of planks with a bolt across them. */
function planks(): Model {
  const m = new Model()
  for (let i = 0; i < 9; i++) m.box(0.04 + i * 0.325, 0, -0.07, 0.31, 1.9, 0.14, lit(OAK, 0.88 + (i * 7 % 5) * 0.06))
  for (const y of [0.35, 1.45]) for (const s of [-1, 1]) m.box(0, y, s > 0 ? 0.07 : -0.11, 3, 0.14, 0.04, IRON)
  for (const s of [-1, 1]) { m.box(0.7, 0.88, s > 0 ? 0.1 : -0.18, 1.6, 0.12, 0.08, lit(IRON, 1.5)); for (const x of [0.8, 1.45, 2.1]) m.box(x, 0.82, s > 0 ? 0.07 : -0.2, 0.1, 0.24, 0.13, lit(IRON, 0.8)) }
  return m
}
/** And of a strongroom. */
function vault(c: RGB): Model {
  const m = new Model()
  m.box(0, 0, -0.12, 3, 2, 0.24, lit(IRON, 1.05))
  for (const s of [-1, 1]) {
    const z = (k: number) => (s > 0 ? 0.12 + k : -0.12 - k)
    for (let i = 0; i < 7; i++) for (const y of [0.16, 1.84]) m.soft(0.24 + i * 0.42, y, z(0), 0.06, 0.06, 0.04, GOLD, () => 0.5)
    m.tube([1.5, 1, z(0)], [1.5, 1, z(0.07)], 0.62, 0.58, 20, GOLD); m.tube([1.5, 1, z(0.07)], [1.5, 1, z(0.11)], 0.42, 0.4, 16, c)
    for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283 + 0.3; m.tube([1.5, 1, z(0.13)], [1.5 + Math.cos(a) * 0.5, 1 + Math.sin(a) * 0.5, z(0.15)], 0.045, 0.045, 6, lit(GOLD, 1.2)); m.soft(1.5 + Math.cos(a) * 0.52, 1 + Math.sin(a) * 0.52, z(0.15), 0.07, 0.07, 0.07, lit(GOLD, 1.3), () => 0.5) }
  }
  return m
}

export function dressKeep(s: Stage, r: Rng) {
  const { d, area } = s, c = hex(COLOR_ACCENT[d.land]), last = d.rooms.find(o => o.role === 'boss')!, trove = d.rooms.find(o => o.role === 'trove')!, wide = last.x1 - last.x0 + 1
  s.put(hallBack(d.land, wide, last.y1 - last.y0 + 2), last.x0, last.y0 - 1)
  s.put(daisModel(d.land), last.x, last.y0 + 1.7, area.sites.find(o => o.piece === 'dais'))
  s.light(last.x, 3.2, last.y0 + 3.2, 14, '#fff0d8')
  for (const o of d.stands) {
    if (o.what === 'hall column') s.put(columnModel(d.land), o.x, o.y)
    if (o.what === 'hall brazier') { s.put(brazierModel(d.land), o.x, o.y); s.fire(o.x, 0.98, o.y, 0.62, 11, leap) }
    if (o.what === 'hall hoard') { s.put(hoard(c, r), o.x, o.y); s.light(o.x, 0.9, o.y + 0.4, 5, '#ffd070') }
  }
  s.light(trove.x, 1.8, trove.y, 12, '#ffdf9a')
  s.gate(d.keep!.trove, vault(c))
  s.light(d.keep!.trove.x, 1.4, d.keep!.trove.y + 0.8, 7, '#ffc85a')
  for (const { link } of d.keep!.bolts) s.gate(link, planks())
}
