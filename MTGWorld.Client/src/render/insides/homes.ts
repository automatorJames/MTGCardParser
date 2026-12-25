import { homeShell } from '../../art/stores/homes.ts'
import { ELDER_ART } from '../../art/stores/callings.ts'
import { loungeParts } from '../../art/stores/lounge.ts'
import { ringParts } from '../../art/stores/rings.ts'
import type { Part } from '../../art/towns/kit.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import type { Area } from '../../world/area.ts'
import { hallName, studyName } from '../../world/rooms/homes.ts'
import { innPlan } from '../../world/rooms/inn.ts'
import { INDOORS } from '../mood.ts'
import { going, setUp } from '../parts.ts'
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

/** The light in the Duelists' Halls and the inns, in the order of the lands: of the lamps, of the sky, and how much. */
const HALLS: [Light['light'], Light['sky'], number][] = [
  [[255, 232, 190], [196, 190, 200], 0.76], [[206, 232, 255], [140, 176, 206], 0.7], [[212, 200, 240], [120, 110, 150], 0.56], [[255, 206, 164], [176, 128, 120], 0.6], [[240, 240, 190], [150, 176, 130], 0.66],
  [[250, 218, 236], [176, 150, 196], 0.66], [[255, 240, 206], [196, 206, 196], 0.84], [[255, 220, 170], [160, 150, 130], 0.6], [[206, 232, 240], [120, 140, 170], 0.58],
]
/** What there is to look at in the middle of a Duelists' Hall, or of an inn, with all that moves of it. */
const centerpiece = (piece: string, of: (region: number) => Part[]) => (kit: Kit, area: Area) => {
  const site = area.sites.find(s => s.piece === piece)!, all = setUp(kit, of(area.region[0]), [site.x, 0, site.y], site)
  return (_: unknown, clock: number) => going(all, clock)
}
const contest = centerpiece('hall ring', ringParts), lounge = centerpiece('inn lounge', loungeParts)

export const HOMES: InsideKind[] = [
  ...HALLS.map(([light, sky], region) => house(innPlan(region), 1.2, { light, sky, bright: 0.6 }, (kit, area) => { const fire = fireside(kit, area), rest = lounge(kit, area); return (sim, clock) => { fire(sim, clock); rest(sim, clock) } }, ['cat'])),
  ...HALLS.map(([light, sky, bright], region) => house(hallName(region), 1.2, { light, sky, bright }, contest)),
  ...ELDER_ART.map((c, region) => house(studyName(region), 0.92, { bright: 0.54 }, (kit, area) => { const fire = fireside(kit, area), kept = centerpiece(`kept ${region}`, () => c.parts())(kit, area); return (sim, clock) => { fire(sim, clock); kept(sim, clock) } })),
  house('chapel', 1.02, { light: [236, 220, 214], sky: [190, 178, 196], bright: 0.56, motes: 0.6 }, colored),
]
