import { useState } from 'react'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer, world } from '../../cards/world.ts'

/** What the server says can still be undone (Shops/Regret.cs): the last thing sold, while it lies in that shop. */
interface Back { shop: number; name: string; count: number; price: number }

/** "Buy it back", for just what was paid, under what else there is to do at the counter of the shop it was sold in. */
export function Regret({ shop, onBack }: { shop: number; onBack: (says: string) => Promise<void> }) {
  const back = usePlayer()?.parts.back as Back | undefined, [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  if (back?.shop !== shop) return null
  const undo = async () => {
    setBusy(true)
    try { await world.change(`/shops/${shop}/back`); await onBack(back.count > 1 ? 'Changed your mind? Here they all are. I hadn\u2019t even got the lid off.' : 'Changed your mind? Here it is. It hardly had time to miss you.') } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
  }
  return <button className="regret" disabled={busy} onClick={() => void undo()}>{trouble ?? <>Buy back {back.count > 1 ? `the ${back.count} ` : ''}{back.name} for <Coins n={back.price} /></>}</button>
}
