import { homeShell } from '../../art/stores/homes.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import type { Area } from '../../world/area.ts'
import { INDOORS } from '../mood.ts'
import { fireside } from './cottage.ts'
import { type Fittings, FurnishedRoom } from './furnished.ts'
import { type InsideKind, type Kit, type Light, shaft } from './inside.ts'

// The inn and the houses with a trade, in the manner of whatever land they stand in, and what moves in them.

const house = (plan: string, distance: number, mood: Partial<Light>, more?: Fittings['more'], without: string[] = []): InsideKind =>
  ({ plan, distance, mood: () => ({ ...INDOORS, ...mood }), make: (area, skins) => new FurnishedRoom(area, skins, { shell: homeShell, without, more }) })

/** What falls through the great window, in the land's color, along the way between the pews. */
function colored(kit: Kit, area: Area) {
  const c = COLOR_ACCENT[area.region[0]]
  for (const [d, k] of [[0.95, 0.12], [0.6, 0.12], [0.3, 0.14]]) kit.group.add(kit.soft(shaft([[5.5 - d, 1.95 + d * 0.6, 1.3], [5.5 + d, 1.95 + d * 0.6, 1.3]], [[5.5 - d * 1.2, 0.03, 6.8], [5.5 + d * 1.2, 0.03, 6.8]], c), k))
}

export const HOMES: InsideKind[] = [
  house('inn', 1.2, { bright: 0.6 }, fireside, ['cat']),
  house('duelists hall', 1.16, { light: [255, 226, 180], bright: 0.66 }),
  house('study', 0.92, { bright: 0.54 }, fireside),
  house('chapel', 1.02, { light: [236, 220, 214], sky: [190, 178, 196], bright: 0.56, motes: 0.6 }, colored),
]
