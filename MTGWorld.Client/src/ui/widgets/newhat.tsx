import { useEffect, useState } from 'react'
import { hatsOf } from '../../cards/small.ts'
import { HAT_WORDS, type HatWords } from '../../world/hats/words.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import { HatPicture, useClock } from '../small/Sprite.tsx'
import { Edge } from '../Edge.tsx'
import type { Widget, WidgetProps } from './index.ts'

/** How many seconds it is shown for. */
const SHOWN = 14

/** The hats each game had when this page last looked, so that one that has just come is known for new. */
const seen = new Map<number, Set<string>>()

function NewHat({ game, player }: WidgetProps) {
  const [hat, setHat] = useState<{ words: HatWords; from: string } | null>(null), clock = useClock()
  useEffect(() => {
    if (!player) return
    const had = seen.get(player.id), all = hatsOf(player)
    seen.set(player.id, new Set(all.map(h => h.key)))
    const fresh = had && all.find(h => !had.has(h.key) && h.how === 'won'), words = fresh && HAT_WORDS.find(w => w.key === fresh.key)
    if (!words) return
    setHat({ words, from: fresh.from })
    game.sim.happen('newhat', game.sim.player)
  }, [player, game])
  useEffect(() => { if (!hat) return; const t = setTimeout(() => setHat(null), SHOWN * 1000); return () => clearTimeout(t) }, [hat])
  if (!hat) return null
  return (
    <Edge side="right"><div className="new-hat news" role="status">
      <HatPicture hat={hat.words.key} k={3} clock={clock} />
      <b>{hat.words.name}</b>
      <p>{hat.from ? `${hat.from[0].toUpperCase()}${hat.from.slice(1)} left without it.` : 'A hat for you! You can change hats at the Mirror.'} {hat.words.blurb}</p>
      <div className="row"><button className="go" onClick={() => { hatsOn(game.sim).wear(game.sim, hat.words.key); setHat(null) }}>Put it on</button><button onClick={() => setHat(null)}>Later</button></div>
    </div></Edge>
  )
}

/** Shows a hat that has been won, and offers to put it on. */
export const newHat: Widget = { name: 'new hat', component: NewHat }
