import { useEffect, useMemo, useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { type At, cup, type CupOffer, type CupView, entered } from '../../cup/api.ts'
import { useFormat, useVerdicts } from '../../cup/format.ts'
import { LEAST, SIDE } from '../../cup/legal.ts'
import { CupMark } from '../../cup/Law.tsx'
import type { Prize } from '../../draft/api.ts'
import type { Game } from '../../game.ts'
import { Face } from '../draft/parts.tsx'
import type { ScreenProps } from '../screens/screen.ts'

const ORDINALS = ['', 'First', 'Second', 'Third', 'Fourth', 'Fifth', 'Sixth', 'Seventh', 'Eighth']

/** The names of some cards, each to be looked at by pointing at it. */
export function Names({ of, pool }: { of: readonly string[]; pool: Pool | null }) {
  const [at, setAt] = useState<{ name: string; x: number; y: number } | null>(null), card = at && pool?.byName.get(at.name), width = Math.min(300, innerHeight * 0.36), tall = width * 88 / 63
  return (
    <span className="cup-names" onPointerLeave={() => setAt(null)}>
      {of.map((name, i) => <span key={name}><span className="cup-name" onPointerEnter={e => { const b = e.currentTarget.getBoundingClientRect(); setAt({ name, x: b.left + b.width / 2, y: b.top }) }}>{name}</span>{i < of.length - 1 ? ', ' : ''}</span>)}
      {card ? <span className="cup-look" style={{ left: Math.max(10, Math.min(innerWidth - width - 10, at.x - width / 2)), top: at.y > tall + 14 ? at.y - tall - 8 : Math.min(innerHeight - tall - 10, at.y + 30) }}><PixelCard card={card} width={width} /></span> : null}
    </span>
  )
}

/** The prizes by place, neighbors that get the same in one line. */
const lines = (prizes: Prize[]) => prizes.reduce<{ from: Prize; to: Prize }[]>((all, p) => { const last = all.at(-1); if (last && last.to.packs === p.packs) last.to = p; else all.push({ from: p, to: p }); return all }, [])

/** What the sign says: what is played, what it costs and brings, and who comes; and which of the player's decks may be played. */
export function Sign({ at, pool, game, open, onIn }: { at: At; pool: Pool; game: Game; open: ScreenProps['open']; onIn: (v: CupView) => void }) {
  const player = usePlayer(), f = useFormat(), verdicts = useVerdicts(), who = useMemo(() => entered(game.sim, at), [game, at])
  const [offer, setOffer] = useState<CupOffer | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [picked, setPicked] = useState<number | null>(null)
  useEffect(() => { cup.offer(who).then(setOffer, e => setTrouble((e as Error).message)) }, [who])
  if (!offer || !f || !verdicts || !player) return <p className="trouble">{trouble ?? 'Reading the sign\u2026'}</p>
  // Those that may be played come first, and among them the one the player carries.
  const decks = [...player.decks].sort((a, b) => Number(verdicts.get(b.id)!.legal) - Number(verdicts.get(a.id)!.legal) || Number(b.id === player.deckId) - Number(a.id === player.deckId))
  const deck = decks.find(d => d.id === picked && verdicts.get(d.id)!.legal) ?? decks.find(d => verdicts.get(d.id)!.legal), short = player.coins < offer.fee
  const sign = async () => {
    setBusy(true); setTrouble(null)
    try { onIn(await cup.signUp(who, deck!.id)) } catch (e) { setTrouble((e as Error).message); setBusy(false) }
  }
  return (
    <div className="cup-wall">
      <div className="cup-sign">
        <div className="cup-board">
          <CupMark /><div><h2>Constructed Tournament</h2><p>Today at the card shop in {at.town}. Bring your own deck.</p></div><CupMark />
        </div>
        <section className="cup-paper cup-rules" aria-label="What is played">
          <h3>{f.name}</h3>
          <p>{f.word}</p>
          <h4>Sets you may use</h4>
          <p className="cup-sets">{f.sets.map(s => <span key={s.code}>{s.name}</span>)}</p>
          {f.banned.size ? <><h4>Banned: none of these</h4><div className="small"><Names of={[...f.banned]} pool={pool} /></div></> : null}
          {f.restricted.size ? <><h4>Restricted: only one of each</h4><div className="small"><Names of={[...f.restricted]} pool={pool} /></div></> : null}
          {f.legends.size ? <p className="small">Only one of each legendary card, too.</p> : null}
          <h4>Your deck</h4>
          <p className="small">At least {LEAST} cards, no more than four of any but basic lands, and a sideboard of up to {SIDE} if you like. Only cards you have with you.</p>
        </section>
        <section className="cup-paper cup-terms" aria-label="How it is played, and for what">
          <p className="cup-how"><b>Eight players, three rounds.</b> Best of three games, twenty life, no ante and no equipment. Everybody plays all three rounds.</p>
          <table><tbody>{lines(offer.prizes).map(({ from, to }) => <tr key={from.place}><td>{ORDINALS[from.place]}{to !== from ? ` to ${ORDINALS[to.place].toLowerCase()}` : ''}</td><td>{from.packs ? `${from.packs} ${from.packs === 1 ? 'pack' : 'packs'} of ${offer.setName}` : 'A handshake'}{from.place === 1 ? ` and a card of your choice out of ${offer.keepsakes}` : ''}</td></tr>)}</tbody></table>
          <div className="cup-field" aria-label="Who plays">{offer.field.map(x => <figure key={x.seat} title={x.habit ?? `${x.name}, of ${at.town}`}><Face name={x.name} scale={3} bust /><figcaption>{x.name}</figcaption></figure>)}</div>
        </section>
        <section className="cup-paper cup-decks" aria-label="Your decks">
          <h3>Your decks</h3>
          <div role="radiogroup" aria-label="Which deck to play">
            {decks.map(d => {
              const v = verdicts.get(d.id)!
              return (
                <button key={d.id} role="radio" aria-checked={d === deck} disabled={!v.legal} className={v.legal ? 'is-legal' : ''} onClick={() => setPicked(d.id)}>
                  <CupMark not={!v.legal} /><b>{d.name}</b><small>{v.legal ? 'Legal' : v.troubles.join(', ')}</small>
                </button>
              )
            })}
          </div>
          {deck ? null : <p className="small">None of your decks is legal in tournaments yet. They are all fine for the road. You can build one, or buy one that is ready to play.</p>}
          <p className="cup-doors"><button onClick={() => open('decks')}>Deck builder</button><button onClick={() => open('precons', at)}>Decks for sale</button></p>
          <footer>
            {trouble ? <p className="bad">{trouble}</p> : null}
            {offer.entered ? <p>You have played here today. There is another one tomorrow.</p>
              : <button className="go" disabled={busy || !deck || short} onClick={() => void sign()}>{short ? <>You have <Coins n={player.coins} />, and it takes <Coins n={offer.fee} /></> : <>Sign up for <Coins n={offer.fee} /></>}</button>}
          </footer>
        </section>
      </div>
    </div>
  )
}
