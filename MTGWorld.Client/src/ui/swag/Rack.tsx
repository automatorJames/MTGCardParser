import { useEffect, useState } from 'react'
import { Says } from '../shop/Says.tsx'
import type { AtStore } from '../shop/StoreScreen.tsx'
import { enter } from '../shop/stores.ts'
import { type Seller, Stall } from './Stall.tsx'

/** The swag rack of one of the lands' stores: what lies by the till of any other shop. */
export default function Rack({ with: of, onClose }: { with?: unknown; onClose(): void }) {
  const at = of as AtStore, [shop, setShop] = useState<Seller | null>(null), [says, setSays] = useState(at.says)
  useEffect(() => {
    let live = true
    enter(at).then(s => { if (live) setShop({ id: s.id, sleeves: s.sleeves }) }, e => { if (live) setSays((e as Error).message) })
    return () => { live = false }
  }, [at])
  return (
    <div className="sheet shop" role="dialog" aria-label="The swag rack">
      <header><h2>{at.name}</h2><span className="quiet">The swag rack</span><span className="grow" /><button className="close" onClick={onClose}>Leave the rack</button></header>
      <Says className="till-says" name={at.keeper} says={says} />
      {shop ? <Stall shop={shop} onSays={setSays} onTraded={setShop} onClose={onClose} /> : null}
    </div>
  )
}
