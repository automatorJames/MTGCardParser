import { useEffect, useMemo, useState } from 'react'
import { catchArt } from '../../art/catch.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { type Caught, fishingOn } from '../../world/systems/fishing.ts'
import { Sprite } from '../small/Sprite.tsx'
import { Edge } from '../Edge.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** So many feet and inches, as anglers say them. */
const long = (n: number) => (n < 24 ? `${n} inches` : `${Math.floor(n / 12)} feet${n % 12 ? ` ${n % 12}` : ''}`)

function Catch({ game }: WidgetProps) {
  const { caught } = fishingOn(game.sim), [shown, setShown] = useState<Caught | null>(null)
  useEffect(() => { setShown(caught); if (!caught) return; const t = setTimeout(() => setShown(null), 7000); return () => clearTimeout(t) }, [caught])
  const of = useMemo(() => (shown && !shown.card ? catchArt(shown.name, shown.kind, shown.inches) : null), [shown])
  if (!shown) return null
  return (
    <Edge side="right"><div className="caught news" role="status" key={shown.name + shown.inches}>
      {of ? <Sprite of={of} k={3} /> : null}
      <b>{shown.card ? 'A card!' : shown.name}</b>
      {shown.inches ? <span className={shown.record ? 'record' : undefined}>{long(shown.inches)}{shown.record ? ', your longest yet' : ''}</span> : null}
      {shown.coins ? <span><Coins n={shown.coins} /></span> : null}
      <p>{shown.says}</p>
    </div></Edge>
  )
}

/** What has just come up on the hook. */
export const catchWidget: Widget = { name: 'catch', component: Catch }
