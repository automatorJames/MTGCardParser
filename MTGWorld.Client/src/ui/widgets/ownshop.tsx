import { useEffect } from 'react'
import { ownShopOf } from '../../world/systems/ownshop.ts'
import { ownPart } from '../ownshop/api.ts'
import type { Widget, WidgetProps } from './index.ts'

/** Tells the world what the server says of the player's shop. There is nothing of it to be seen. */
export const ownShopKeeper: Widget = { name: 'ownshop', component: Agree }

function Agree({ game, player }: WidgetProps) {
  const { sim } = game, part = ownPart(player)
  useEffect(() => { if (part) ownShopOf(sim).agree(sim, part.shop) }, [sim, part])
  return null
}
