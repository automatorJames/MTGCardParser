import type { Area } from '../../world/area.ts'
import { INDOORS, underground } from '../mood.ts'
import { Cavern } from './cavern.ts'
import { cottages } from './cottage.ts'
import { deep } from './dungeons/index.ts'
import { FurnishedRoom } from './furnished.ts'
import { HOMES } from './homes.ts'
import { home } from './home.ts'
import type { InsideKind } from './inside.ts'
import { smithies } from './smithy.ts'
import { STORES } from './stores.ts'
import { ownShopInside } from './ownshop.ts'
import { gallery } from './gallery.ts'
import { NOOKROOMS } from './nooks.ts'
import { paintedMoat, paintedOrb, paintedStasis } from './painted.ts'

// How each plan (world/rooms) is drawn, by its name, one to a line. A room told by a list of furniture needs no line here
// unless there is more to it than that: then it is drawn as it is told.

const INSIDES: InsideKind[] = [
  ...cottages,
  ...smithies,
  { plan: 'den', make: (area, skins) => new Cavern(area, skins) },
  ...STORES,
  ...HOMES,
  gallery,
  home,
  paintedMoat,
  paintedStasis,
  paintedOrb,
  deep,
  ownShopInside,
  ...NOOKROOMS,
]

/** How the area is to be drawn, if it is the inside of something. */
export function insideOf(area: Area): Required<Omit<InsideKind, 'aim'>> & Pick<InsideKind, 'aim'> | null {
  if (!area.plan) return null
  const kind = INSIDES.find(i => i.plan === area.plan) ?? { plan: area.plan, make: (a, skins) => new FurnishedRoom(a, skins) }, room = area.kind === 'room'
  // A larger room is seen from further off, so as to have it all in view.
  return { distance: room ? 0.92 * Math.max(1, area.w / 11, area.h / 9) : 1.08, follows: !room, high: 0.75, back: () => 0, mood: a => (room ? INDOORS : underground(a.region[0])), ...kind }
}
