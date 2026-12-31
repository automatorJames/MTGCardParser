import { useState } from 'react'
import { Lot } from '../ui/wild/Lot.tsx'
import { Against, isIt } from '../ui/bounties/Against.tsx'
import { Mark } from './Copies.tsx'
import { Temper } from './copies/Temper.tsx'
import { useCards } from './hooks.ts'
import { PixelCard } from './PixelCard.tsx'
import { type Copy, type Duel, type Rolled, usePlayer, world } from './world.ts'
import { gearOf } from '../world/gear/goods.ts'
import { Worn } from '../ui/gear/parts.tsx'
import { Skip } from '../ui/aids/Dev.tsx'

/** The player's own copy of a card: the one of that id, or the one that came last. */
function useCopy(name: string, id?: number | null): Copy | undefined {
  const copies = usePlayer()?.cards.find(c => c.name === name)?.copies ?? []
  return id ? copies.find(c => c.id === id) : copies.reduce<Copy | undefined>((a, b) => (a && a.id > b.id ? a : b), undefined)
}

export interface Foe { strength: number; life: number; /** The creature whose deck it plays. */ deck?: string; says?: string }

/** What the duel is for, laid on the table before it begins. */
export function Ante({ duel, foe, onBegin, onPay, onRolled, onDeck }: { duel: Duel; foe: Foe; onBegin: () => Promise<void> | void; onPay: () => Promise<void>; onRolled: (now: Rolled) => void; /** Opens the deck builder, where the deck can still be changed. */ onDeck?: () => void }) {
  /** Smaller where the window is low, so that all of it is to be seen at once. */
  const wide = innerHeight < 860 ? 170 : 230
  const { pool } = useCards(), staked = useCopy(duel.yours, duel.copy), [rolling, setRolling] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  /** What is worn that draws a stake anew, by name. */
  const by = (of: 'rollYours' | 'rollTheirs') => duel.gear?.map(gearOf).filter(g => g?.does[of]).map(g => g!.name).join(' or ')
  const roll = (theirs: boolean) => { setRolling(true); setTrouble(null); world.reroll(duel.id, theirs).then(onRolled, e => setTrouble((e as Error).message)).finally(() => setRolling(false)) }
  return (
    <div className="sheet ante" role="dialog" aria-label={`A duel with ${duel.foe}`}>
      <h2>{duel.foe}</h2>
      <Against duel={duel} foe={foe} />
      <Temper of={foe.deck} said={duel.foe} />
      {foe.says && <blockquote>{foe.says}</blockquote>}
      {duel.fun ? <p>There is no ante. It’s just for fun, and nobody can lose a card.</p> : <><div className="stakes" style={{ '--wide': `${wide}px` } as React.CSSProperties}>
        {([['Your ante', duel.yours], ['Their ante', duel.theirs]] as const).map(([whose, name]) => {
          const card = pool?.byName.get(name), own = whose === 'Your ante', left = (own ? duel.rolls?.yours : duel.rolls?.theirs) ?? 0
          return <figure key={whose}><figcaption>{whose === 'Their ante' && isIt(foe.deck ?? '') ? 'Its ante' : whose}</figcaption><div>{card ? <PixelCard card={card} width={wide} copy={whose === 'Your ante' ? staked : undefined} offered={whose === 'Your ante' ? undefined : duel.theirSet ?? true} /> : null}{name === duel.yours && whose === 'Your ante' && duel.copy ? <Mark of={staked} /> : null}</div>
            {left > 0 ? <button disabled={rolling} onClick={() => roll(!own)} title={`By your ${by(own ? 'rollYours' : 'rollTheirs')}.`}>Draw another card{left > 1 ? ` (${left} times left)` : ''}</button> : null}</figure>
        })}
      </div>
      <p>{trouble ?? 'The winner keeps both.'}</p></>}
      {duel.gear?.length ? <Worn keys={duel.gear} /> : null}
      <Lot duel={duel} />
      {duel.lands || onDeck ? <p className="short">{duel.lands ? `Your deck is ${duel.lands} ${duel.lands === 1 ? 'card' : 'cards'} short of forty. ${duel.lands} ${duel.land} ${duel.lands === 1 ? 'fills' : 'fill'} the gap.` : 'Your deck has forty cards or more now.'}
        {onDeck ? <button onClick={onDeck} title={duel.fun ? undefined : `Your ${duel.yours} stays in the deck, as it is your ante. You can change all the rest.`}>Edit deck</button> : null}</p> : null}
      {duel.worn?.length ? <p className="short">Too worn to play without sleeves: {duel.worn.join(', ')}.</p> : null}
      <button className="go" autoFocus onClick={() => void Promise.resolve(onBegin()).catch(e => setTrouble((e as Error).message))}>Duel</button>
      {duel.payOff ? <PayOff {...duel.payOff} onPay={onPay} /> : null}
      <Skip duel={duel} />
    </div>
  )
}

/** The other way out: to pay, so that there is no duel at all. */
function PayOff({ price, times, onPay }: { price: number; times: number; onPay: () => Promise<void> }) {
  const coins = usePlayer()?.coins ?? 0, [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  const pay = () => { setBusy(true); onPay().catch(e => { setTrouble((e as Error).message); setBusy(false) }) }
  return (
    <div className="pay-off">
      <button disabled={busy || coins < price} onClick={pay}>{busy ? 'Paying…' : `Pay ${price} coins and walk away: no duel, and you both keep your cards`}</button>
      <p>{trouble ?? (coins < price ? `You can\u2019t: you have only ${coins} ${coins === 1 ? 'coin' : 'coins'}.` : times ? `The price goes up each time you pay. You have paid your way out ${times === 1 ? 'once' : `${times} times`} in the last day.` : `You have ${coins} coins. The price goes up each time you do this in one day.`)}</p>
    </div>
  )
}

export interface Settled { n: number; won: boolean; card: string; foe: string }
