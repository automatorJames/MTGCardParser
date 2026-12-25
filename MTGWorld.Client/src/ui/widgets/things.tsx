import { memo, useEffect, useRef, useState } from 'react'
import { SWAG, type SwagKind } from '../../art/swag/index.ts'
import { TEMPERS } from '../../art/tempers.ts'
import { type Things, urlOf } from '../../cards/copies/Worn.tsx'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import type { Player } from '../../cards/world.ts'
import { Pic } from '../swag/Pic.tsx'
import type { Widget } from './index.ts'
import { Edge } from '../Edge.tsx'
import '../swag/swag.css'

// What happens to one's things is shown as it does: a piece of swag that has come to one, whoever gave it, and what a sore loser did.

const has = (player: Player | null) => player?.parts?.things as Things | undefined

const Won = memo(function Won({ player }: { player: Player | null }) {
  const swag = has(player)?.swag, known = useRef<Map<string, string> | null>(null), [news, setNews] = useState<{ kind: SwagKind; key: string }[]>([])
  useEffect(() => {
    if (!swag) return
    const before = known.current, now = new Map(swag.map(s => [s.key, `${s.count}/${s.got}`]))
    known.current = now
    // What one has bought one knows about.
    const fresh = before ? swag.filter(s => before.get(s.key) !== now.get(s.key) && s.count >= Number(before.get(s.key)?.split('/')[0] ?? 0) && SWAG[s.kind].find(x => x.key === s.key)?.from !== 'shop') : []
    if (fresh.length) setNews(n => [...n, ...fresh])
  }, [swag])
  const one = news[0], piece = one && SWAG[one.kind].find(s => s.key === one.key)
  useEffect(() => { if (!one) return; const t = setTimeout(() => setNews(n => n.slice(1)), 6000); return () => clearTimeout(t) }, [one])
  return piece ? <Edge side="left"><div className="swag-won news" role="status" key={piece.key}><Pic kind={one.kind} of={piece.key} width={one.kind === 'mats' ? 150 : 74} /><div><small>Something for your side of the table</small><h3>{piece.name}</h3><p>{piece.blurb}</p></div></div></Edge> : null
})

/** What each mark is made by, having lost and having won. */
const DID: Record<string, (card: string) => [beaten: string, won: string]> = {
  crease: c => [`picks up your ${c}, folds it in half, looks you in the eye, and hands it back.`, `has won, and folds your ${c} in half to keep the score on.`],
  ring: c => [`puts a very wet mug down on your ${c}, and leaves it there for the rest of the conversation.`, `has won, and stands a mug on your ${c} while telling you how.`],
  scorch: c => [`leans over your ${c} to say that it was a good game. The breath that goes with it is rather warm.`, `has won, and holds your ${c} up to have a good laugh at it. The laugh has fire in it, and the card catches.`],
  bite: c => [`takes a bite out of your ${c}. It’s chewed for some time.`, `has won, and is hungry, and takes a bite out of your ${c}.`],
}
type Salt = NonNullable<Things['salt']>
export const wronged = (s: Salt): string => `${s.foe[0].toUpperCase()}${s.foe.slice(1)} ${(DID[s.mark] ?? DID.crease)(s.card)[s.won ? 0 : 1]}`
const MARKED: Record<string, string> = { crease: 'It has a crease in it now', ring: 'It has a ring on it now', scorch: 'It’s singed now', bite: 'There’s a corner gone' }
export const mended = (s: Salt): string => (s.sleeved ? 'The sleeve split from end to end. The card hasn’t a mark on it.' : `${MARKED[s.mark] ?? MARKED.crease}, as it had no sleeve. You still have it, and a smith could put it right, for something.`)
/** What has been told of already, at the table (cards/Ending.tsx), by when it was done. */
export const told = new Set<string>()
const Grudge = memo(function Grudge({ player }: { player: Player | null }) {
  const salt = has(player)?.salt, known = useRef<string | null | undefined>(undefined), [now, setNow] = useState<Things['salt']>(null), { pool } = useCards()
  useEffect(() => { if (known.current !== undefined && salt && salt.at !== known.current && !told.has(salt.at)) setNow(salt); if (player) known.current = salt?.at ?? null }, [salt, player])
  // It waits for the card that changed hands to be seen first.
  const [due, setDue] = useState(false)
  useEffect(() => { if (!now) return; const a = setTimeout(() => setDue(true), 1500), b = setTimeout(() => { setNow(null); setDue(false) }, 9000); return () => { clearTimeout(a); clearTimeout(b) } }, [now])
  const card = now && pool?.byName.get(now.card), copy = now && player?.cards.find(c => c.name === now.card)?.copies.find(c => c.id === now.copy)
  return now && due && card ? (
    <Edge side="left"><div className="grudge news" role="status">
      <div className="hurt"><PixelCard card={card} width={112} copy={copy ?? undefined} /></div>
      <div>
        <h3><img src={urlOf('salty', () => TEMPERS.salty.icon)} alt="" />A sore loser</h3>
        <p>{wronged(now)}</p>
        <p>{mended(now)}</p>
      </div>
    </div></Edge>
  ) : null
})

export const swagWon: Widget = { name: 'swag won', component: ({ player }) => <Won player={player} /> }
export const grudge: Widget = { name: 'grudge', component: ({ player }) => <Grudge player={player} /> }
