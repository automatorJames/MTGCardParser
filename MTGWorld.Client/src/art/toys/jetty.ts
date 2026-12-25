import { Model } from '../models.ts'
import { hex, lit } from '../pixels.ts'

/** What stands at the end of a jetty: two posts, a bucket with a tail in it, and a lantern. way is which way it runs out, as in WAYS (world/toys/jetties.ts). */
export function jettyModel(way: number): Model {
  const m = new Model(), wood = hex('#7d5a3c'), dark = hex('#4a3426'), tin = hex('#9fb0ba'), rope = hex('#cdb98a')
  const at = (along: number, aside: number): [number, number] => (way === 0 ? [aside, along] : way === 1 ? [along, aside] : [-along, aside])
  for (const s of [-1, 1]) for (const f of [0.44, -1.5]) { const [x, z] = at(f, s * 0.46); m.tube([x, -0.5, z], [x, f > 0 && s < 0 ? 1.0 : 0.34, z], 0.075, 0.065, 7, wood); if (!(f > 0 && s < 0)) m.tube([x, 0.2, z], [x, 0.27, z], 0.09, 0.09, 7, rope) }
  const [lx, lz] = at(0.44, -0.46)
  m.box(lx - 0.02, 0.96, lz - 0.02, 0.24, 0.04, 0.04, dark); m.box(lx + 0.12, 0.68, lz - 0.07, 0.14, 0.2, 0.14, hex('#ffd98a'), 'glow'); m.box(lx + 0.1, 0.88, lz - 0.09, 0.18, 0.04, 0.18, dark); m.box(lx + 0.1, 0.65, lz - 0.09, 0.18, 0.03, 0.18, dark)
  const [bx, bz] = at(-0.62, 0.3)
  m.tube([bx, 0, bz], [bx, 0.26, bz], 0.12, 0.16, 10, tin); m.tube([bx, 0.24, bz], [bx, 0.255, bz], 0.14, 0.14, 10, hex('#3c6f8f'))
  m.tri([bx - 0.02, 0.24, bz], [bx + 0.12, 0.46, bz + 0.02], [bx - 0.12, 0.44, bz], hex('#e08a4a')); m.tri([bx + 0.12, 0.46, bz + 0.02], [bx - 0.02, 0.24, bz], [bx - 0.12, 0.44, bz], lit(hex('#e08a4a'), 0.7))
  return m
}
