import { useEffect, useState } from 'react'
import { Lot } from '../ui/wild/Lot.tsx'
import { Against } from '../ui/bounties/Against.tsx'
import { Mark } from './Copies.tsx'
import { Temper } from './copies/Temper.tsx'
import { useCards, useEscape } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { Edge } from '../ui/Edge.tsx'
import { type Copy, type Duel, type Player, RARITY, usePlayer } from './world.ts'

export interface Find { n: number; card: string; coins: number; copy?: number | null }

/** The player's own copy of a card: the one of that id, or the one that came last. */
function useCopy(name: string, id?: number | null): Copy | undefined {
  const copies = usePlayer()?.cards.find(c => c.name === name)?.copies ?? []
  return id ? copies.find(c => c.id === id) : copies.reduce<Copy | undefined>((a, b) => (a && a.id > b.id ? a : b), undefined)
}

/** A card just found, shown for a moment at the edge of the screen while the world goes on. */
export function Found({ find, onGone }: { find: Find; onGone: () => void }) {
  const { pool, values } = useCards(), card = pool?.byName.get(find.card), rarity = values?.get(find.card)?.rarity ?? 0, copy = useCopy(find.card, find.copy)
  useEffect(() => { if (!card) return; const t = setTimeout(onGone, 6000); return () => clearTimeout(t) }, [card, onGone])
  return card ? (
    <Edge side="right"><div className="found long" role="status" key={find.n}>
      <PixelCard card={card} width={190} copy={copy} offered={copy?.set ?? true} but={copy?.id} />
      <Mark of={copy} />
      <p>You found {RARITY[rarity] === 'uncommon' ? 'an' : 'a'} {RARITY[rarity]} card{find.coins ? <>, and <Coins n={find.coins} /></> : null}.<br />{find.card} is in your album now.</p>
    </div></Edge>
  ) : null
}

export interface Foe { strength: number; life: number; /** The creature whose deck it plays. */ deck?: string; says?: string }

/** What the duel is for, laid on the table before it begins. */
export function Ante({ duel, foe, onBegin, onPay }: { duel: Duel; foe: Foe; onBegin: () => void; onPay: () => Promise<void> }) {
  const { pool } = useCards(), staked = useCopy(duel.yours, duel.copy)
  return (
    <div className="sheet ante" role="dialog" aria-label={`A duel with ${duel.foe}`}>
      <h2>{duel.foe}</h2>
      <Against duel={duel} foe={foe} />
      <Temper of={foe.deck} said={duel.foe} />
      {foe.says && <p className="says">“{foe.says}”</p>}
      <div className="stakes">
        {([['Your ante', duel.yours], ['Their ante', duel.theirs]] as const).map(([whose, name]) => {
          const card = pool?.byName.get(name)
          return <figure key={whose}><figcaption>{whose}</figcaption><div>{card ? <PixelCard card={card} width={230} copy={whose === 'Your ante' ? staked : undefined} offered={whose === 'Your ante' ? undefined : duel.theirSet ?? true} /> : null}{name === duel.yours && whose === 'Your ante' && duel.copy ? <Mark of={staked} /> : null}</div></figure>
        })}
      </div>
      <p>The winner keeps both.</p>
      {duel.small ? <p className="gentle">{duel.foe} is only little, so just commons were drawn from. Against anybody else, the ante can be any card in your deck.</p> : null}
      <Lot duel={duel} />
      {duel.lands ? <p className="short">Your deck is {duel.lands} {duel.lands === 1 ? 'card' : 'cards'} short of forty. {duel.lands} {duel.land} {duel.lands === 1 ? 'fills' : 'fill'} the gap.</p> : null}
      {duel.worn?.length ? <p className="short">Too worn to play without sleeves: {duel.worn.join(', ')}.</p> : null}
      <button className="go" autoFocus onClick={onBegin}>Duel</button>
      {duel.payOff ? <PayOff {...duel.payOff} onPay={onPay} /> : null}
    </div>
  )
}

/** The other way out: to pay, so that there is no duel at all. */
function PayOff({ price, times, onPay }: { price: number; times: number; onPay: () => Promise<void> }) {
  const coins = usePlayer()?.coins ?? 0, [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  const pay = () => { setBusy(true); onPay().catch(e => { setTrouble((e as Error).message); setBusy(false) }) }
  return (
    <div className="pay-off">
      <button disabled={busy || coins < price} onClick={pay}>Pay <Coins n={price} /> and walk away: no duel, and you both keep your cards</button>
      <p>{trouble ?? (coins < price ? `You can\u2019t: you have only ${coins} ${coins === 1 ? 'coin' : 'coins'}.` : times ? `The price goes up each time you pay. You have paid your way out ${times === 1 ? 'once' : `${times} times`} in the last day.` : `You have ${coins} coins. The price goes up each time you do this in one day.`)}</p>
    </div>
  )
}

export interface Settled { n: number; won: boolean; card: string; foe: string }

/** The card that changed hands, shown for a moment at the edge of the screen while the world goes on. */
export function Spoils({ settled: { n, won, card: name, foe }, onGone }: { settled: Settled; onGone: () => void }) {
  const { pool } = useCards(), card = pool?.byName.get(name), copy = useCopy(name)
  useEffect(() => { if (!card) return; const t = setTimeout(onGone, 4200); return () => clearTimeout(t) }, [card, n, onGone])
  return card ? (
    <Edge side="right"><div className={`found${won ? '' : ' lost'}`} role="status" key={n}>
      <PixelCard card={card} width={190} copy={won ? copy : undefined} offered={won ? copy?.set ?? true : undefined} but={copy?.id} />
      {won ? <Mark of={copy} /> : null}
      <p>{won ? `Won from ${foe}` : `Lost to ${foe}`}</p>
    </div></Edge>
  ) : null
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
        {extras.map((x, i) => { const card = pool?.byName.get(x.name); return <div key={x.name} style={{ animationDelay: `${i * 60}ms` }}>{card ? <PixelCard card={card} width={150} /> : null}</div> })}
      </div>
      <button className="go" autoFocus onClick={onDone}>Set out</button>
    </div>
  )
}
