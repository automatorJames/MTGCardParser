import * as THREE from 'three'
import { homeShell } from '../../art/stores/homes.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import type { Area } from '../../world/area.ts'
import { INDOORS } from '../mood.ts'
import { fireside } from './cottage.ts'
import { burning } from './fire.ts'
import { type Fittings, FurnishedRoom } from './furnished.ts'
import { type InsideKind, type Kit, type Light, shaft } from './inside.ts'

// The inn and the houses with a trade, in the manner of whatever land they stand in, and what moves in them.

const house = (plan: string, distance: number, mood: Partial<Light>, more?: Fittings['more'], without: string[] = []): InsideKind =>
  ({ plan, distance, mood: () => ({ ...INDOORS, ...mood }), make: (area, skins) => new FurnishedRoom(area, skins, { shell: homeShell, without, more }) })

/** Coals with flames over them, and sparks going up the hood. */
function forge(kit: Kit, area: Area) {
  const { x, y } = area.sites.find(s => s.piece === 'smithy fire')!, { pictures, sheet } = burning(kit)
  const all = [[-0.5, 0.6], [0.05, 0.85], [0.52, 0.55]].map(([dx, k]) => { const m = new THREE.Mesh(sheet, pictures[0]); m.position.set(x + dx, 0.72, y); m.scale.setScalar(k); kit.group.add(m); return m })
  return (_: unknown, clock: number) => all.forEach((f, i) => { f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]; f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.16) })
}

/** What falls through the great window, in the land's color, along the way between the pews. */
function colored(kit: Kit, area: Area) {
  const c = COLOR_ACCENT[area.region[0]]
  for (const [d, k] of [[0.95, 0.12], [0.6, 0.12], [0.3, 0.14]]) kit.group.add(kit.soft(shaft([[5.5 - d, 1.95 + d * 0.6, 1.3], [5.5 + d, 1.95 + d * 0.6, 1.3]], [[5.5 - d * 1.2, 0.03, 6.8], [5.5 + d * 1.2, 0.03, 6.8]], c), k))
}

export const HOMES: InsideKind[] = [
  house('inn', 1.2, { bright: 0.6 }, fireside, ['cat']),
  house('duelists hall', 1.16, { light: [255, 226, 180], bright: 0.66 }),
  house('study', 0.92, { bright: 0.54 }, fireside),
  house('smithy', 0.92, { light: [255, 188, 130], sky: [170, 130, 130], bright: 0.5, mote: [255, 170, 80], moteFall: -0.3, motes: 0.7 }, forge),
  house('chapel', 1.02, { light: [236, 220, 214], sky: [190, 178, 196], bright: 0.56, motes: 0.6 }, colored),
]
