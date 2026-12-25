import { shellModel } from '../../art/cottage.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, shaft } from './inside.ts'

/** The inside of a card shop. */
export const cardShop: InsideKind = {
  plan: 'card shop',
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: region => shellModel(region, true),
    // Dust in the light over the tables, from the window in the west.
    more: kit => { for (const d of [0, 0.3, 0.6]) kit.group.add(kit.soft(shaft([[1.1, 1.7, 5.5 + d], [1.1, 1.05, 5.5 + d]], [[3.6, 0.03, 5.9 + d], [2.6, 0.03, 5.9 + d]], '#ffe9b8'), 0.12)) },
  }),
}
