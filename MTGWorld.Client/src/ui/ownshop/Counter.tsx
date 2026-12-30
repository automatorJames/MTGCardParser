import { useEffect, useRef, useState } from 'react'
import { Mark, setName } from '../../cards/Copies.tsx'
import { useCards, useEscape } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { ROSTER } from '../../world/mobs.ts'
import { type Caller, LABELS } from '../../world/ownshop/types.ts'
import { answerTo, greeting } from '../../world/ownshop/words.ts'
import { townsfolk } from '../../world/people.ts'
import { rng } from '../../world/rng.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Portrait } from '../shop/Keeper.tsx'
import { Says } from '../shop/Says.tsx'
import { Creature } from '../small/Sprite.tsx'
import { own, ownPart } from './api.ts'
import './ownshop.css'

/** Whoever has come to the counter, face to face: they say a number, and the player holds firm, meets them halfway, throws in a pack, or shakes on it. */
export default function Counter({ onClose, game }: ScreenProps) {
  const player = usePlayer(), shop = ownPart(player)?.shop, { pool } = useCards()
  // They stay to say the last word once the server has them gone.
  const [c, setC] = useState<Caller | null>(shop?.caller ?? null), [says, setSays] = useState(() => (shop?.caller ? greeting(shop.caller) : '')), [over, setOver] = useState<{ coins: number | null; good: boolean } | null>(null), [busy, setBusy] = useState(false)
  const packs = (player?.parts?.drafts as { sealed: number } | undefined)?.sealed ?? 0, closed = useRef(false)
  useEscape(onClose)
  useEffect(() => () => { closed.current = true }, [])
  if (!c || !shop) return <div className="sheet own-shop own-news" role="dialog"><div className="paper"><p>There is no customer just now. Only Norbert the hat stand.</p><button onClick={onClose}>Nod to him</button></div></div>
  const beast = c.creature ? ROSTER.find(k => k.name === c.creature) : undefined, one = townsfolk(rng(c.seed), c.seed % 5, 1)[0], card = c.name ? pool?.byName.get(c.name) : undefined
  const sells = c.wants === 'sell', grade = LABELS[c.label] ?? 'Mint', at = Math.min(c.yours, c.theirs), span = Math.max(1, Math.abs(c.yours - c.theirs)), coins = player?.coins ?? 0

  const say = async (move: Parameters<typeof own.say>[0]) => {
    if (busy) return
    setBusy(true)
    try {
      const a = await own.say(move), next = ownPart(a.player)?.shop?.caller ?? null
      if (closed.current) return
      setSays(answerTo(a.said, c.seed + c.theirs, next?.theirs, sells))
      if (next) setC(next)
      else { setOver({ coins: a.coins, good: a.coins !== null }); if (a.coins !== null) game.sim.happenAt('till', { ...game.sim.player, region: 0 }) }
    } catch (e) { setSays((e as Error).message); setOver({ coins: null, good: false }) } finally { setBusy(false) }
  }
  return (
    <div className="sheet own-shop caller" role="dialog" aria-label={beast?.name ?? one.name}>
      <Huge />
      <div className="paper">
        <div className="own-face">{beast ? <Creature look={beast.look} k={5} still={!!over} /> : <Portrait look="villager" region={c.seed % 5} variant={one.variant} k={6} whole />}<h2>{beast?.name ?? one.name}</h2></div>
        <div className="deal">
          <Says says={says} />
          {card ? <div className="own-wanted"><PixelCard card={card} width={186} copy={{ id: c.copy || c.seed, wear: c.wear, grade, foil: c.foil }} offered={sells && !over ? c.set ?? true : undefined} /><Mark of={{ grade, foil: c.foil }} /></div> : null}
          {card && !over ? (
            <>
              <p>{sells ? 'Theirs' : 'On your shelf'}: {grade}{c.foil ? ' foil' : ''}{c.set ? `, ${setName(pool, c.set)}` : ''}. It goes for about <Coins n={c.worth} />.</p>
              <div className="gap" aria-label={`You say ${c.yours}, they say ${c.theirs}`}>
                <span className="theirs" style={{ left: `${((c.theirs - at) / span) * 100}%` }}>{sells ? 'They ask' : 'They offer'} <b>{c.theirs}</b></span>
                <span className="own-yours" style={{ left: `${((c.yours - at) / span) * 100}%` }}>{sells ? 'You offer' : 'You ask'} <b>{c.yours}</b></span>
              </div>
              <p className="restless">{c.restless ? 'The customer is about to leave. This is your last try.' : '\u00a0'}</p>
              <div className="own-moves">
                <button className="go" disabled={busy || (sells && coins < c.theirs)} onClick={() => void say('take')}>Shake on <Coins n={c.theirs} /></button>
                {c.yours !== c.theirs ? <button disabled={busy} onClick={() => void say('half')}>Meet halfway<small>{Math[sells ? 'floor' : 'ceil']((c.yours + c.theirs) / 2)}</small></button> : null}
                {c.yours !== c.theirs ? <button disabled={busy} onClick={() => void say('firm')}>Hold firm<small>{c.yours}</small></button> : null}
                {!sells && packs ? <button disabled={busy} onClick={() => void say('pack')}>Throw in a pack<small>the cheapest of your {packs}</small></button> : null}
                <button disabled={busy} onClick={() => void say('no')}>{sells ? 'No, thank you' : 'Not for sale today'}</button>
              </div>
            </>
          ) : null}
          {over?.coins ? <p className="done">{sells ? 'Bought for' : 'Sold for'} <Coins n={over.coins} />{sells ? '. It is in your album.' : '. It is in the box.'}</p> : null}
          {over || c.wants === 'talk' ? <button className="go" autoFocus onClick={() => { if (!over) own.say('no').catch(() => {}); onClose() }}>{over?.good ? 'Next, please' : 'Good day to you'}</button> : null}
        </div>
      </div>
    </div>
  )
}
