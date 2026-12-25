import { useEffect, useState } from 'react'
import { picture } from '../../art/marvels/sheet.ts'
import { BY_THE_WAY, type PasserKey } from '../../world/marvels/passing.ts'
import { passersOn } from '../../world/systems/passers.ts'
import { Edge } from '../Edge.tsx'
import { Sprite } from '../small/Sprite.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** Which picture stands for each, and how large it is shown. */
export const PORTRAIT: Record<PasserKey, [string, number]> = { bird: ['bird/sit0', 4], stag: ['stag/look', 2], dragon: ['dragon/0', 4], snails: ['carrier2/0', 4], plane: ['plane/0', 4], whale: ['whale/0', 2], wisp: ['wisp/0', 5], balloon: ['balloon/1', 1.5] }

type Shown = { n: number; key?: PasserKey; text?: string }
/** One of those who pass by, seen for the first time; or somebody's letter, that came by air. */
function Passer({ game }: WidgetProps) {
  const { fresh, letter } = passersOn(game.sim), [shown, setShown] = useState<Shown | null>(null)
  useEffect(() => { if (fresh) setShown(fresh) }, [fresh])
  useEffect(() => { if (letter) setShown(letter) }, [letter])
  useEffect(() => { if (!shown) return; const t = setTimeout(() => setShown(null), shown.text ? 11000 : 8000); return () => clearTimeout(t) }, [shown])
  if (!shown) return null
  const of = shown.key && BY_THE_WAY[shown.key], [name, k] = shown.key ? PORTRAIT[shown.key] : ['plane/lie', 4]
  return (
    <Edge side="right"><div className="caught news" role="status" key={shown.n}>
      <Sprite of={picture(name)} k={k} />
      {of ? <><b>{of.title}</b><p>{of.line}</p></> : <p>{shown.text}</p>}
    </div></Edge>
  )
}
export const passerWidget: Widget = { name: 'passer', component: Passer }
