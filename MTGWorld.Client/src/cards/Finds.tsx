import { useEffect } from 'react'
import { useCards, useEscape } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { type Ante, type Player, RARITY, usePlayer } from './world.ts'

export interface Find { n: number; card: string; coins: number }

/** A card just found, shown for a moment at the edge of the screen while the world goes on. */
export function Found({ find, onGone }: { find: Find; onGone: () => void }) {
  const { pool, values } = useCards(), card = pool?.byName.get(find.card), rarity = values?.get(find.card)?.rarity ?? 0
  useEffect(() => { if (!card) return; const t = setTimeout(onGone, 4200); return () => clearTimeout(t) }, [card, onGone])
  return card ? (
    <div className="found" role="status" key={find.n}>
      <PixelCard card={card} width={190} rarity={rarity} />
      <p>{RARITY[rarity] === 'uncommon' ? 'An' : 'A'} {RARITY[rarity]} card, and <Coins n={find.coins} /></p>
    </div>
  ) : null
}

export interface Stakes { n: number; foe: string; ante: Ante }

/** What the duel with a mob would be for, shown for a moment at the edge of the screen while the world goes on. */
export function Stake({ stakes: { n, foe, ante }, onGone }: { stakes: Stakes; onGone: () => void }) {
  const { pool, values } = useCards(), ready = !!pool
  useEffect(() => { if (!ready) return; const t = setTimeout(onGone, 5200); return () => clearTimeout(t) }, [ready, n, onGone])
  if (!pool) return null
  return (
    <div className="found stake" role="status" key={n}>
      <h3>{foe}</h3>
      <p>plays “{ante.deckName}”</p>
      <div>
        {([['Your ante', ante.yours], ['Their ante', ante.theirs]] as const).map(([whose, name]) => {
          const card = name && pool.byName.get(name)
          return <figure key={whose}>{card ? <PixelCard card={card} width={150} rarity={values?.get(card.name)?.rarity ?? 0} /> : <p className="none">You carry no deck</p>}<figcaption>{whose}</figcaption></figure>
        })}
      </div>
      <p className="small">There are no duels yet: both of you keep your cards.</p>
    </div>
  )
}

/** What a new player finds in their pack: the deck, and the cards chance put with it. */
export function Pack({ player, onDone }: { player: Player; onDone: () => void }) {
  const { pool, values, error } = useCards(), decks = usePlayer()?.decks ?? player.decks
  useEscape(onDone)
  const extras = (player.extras ?? []).map(name => ({ name, rarity: values?.get(name)?.rarity ?? 0 })).sort((a, b) => b.rarity - a.rarity)
  return (
    <div className="sheet pack" role="dialog" aria-label="Your pack">
      <h2>In your pack</h2>
      <p>A deck of forty, <b>{decks[0]?.name}</b>, a purse of <Coins n={player.coins} />, and {extras.length} cards somebody threw in:</p>
      {error ? <p className="trouble">{error}</p> : null}
      <div className="spread">
        {extras.map((x, i) => { const card = pool?.byName.get(x.name); return <div key={x.name} style={{ animationDelay: `${i * 60}ms` }}>{card ? <PixelCard card={card} width={150} rarity={x.rarity} /> : null}</div> })}
      </div>
      <button className="go" autoFocus onClick={onDone}>Set out</button>
    </div>
  )
}
