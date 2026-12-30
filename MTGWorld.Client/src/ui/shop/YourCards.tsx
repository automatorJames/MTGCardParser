import { type ReactNode, useMemo, useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import { ManaSymbol } from '@duel/duel/components/Symbols'
import { sought } from '../../cards/binder.ts'
import { Mark, setName } from '../../cards/Copies.tsx'
import type { Mine } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { ALL, flip, HUES, KINDS, layOut, type Pile, type Sift, sifted } from '../../cards/shelf.ts'
import { type Copy, RARITY } from '../../cards/world.ts'
import './yours.css'

const HUE: Record<string, string> = { W: 'White', U: 'Blue', B: 'Black', R: 'Red', G: 'Green', C: 'No color' }
const big = (word: string) => word[0].toUpperCase() + word.slice(1)

let last = ALL
/** What the player has chosen to see of their cards, which is the same at the next counter, until the page is loaded again. */
export function useSift(): [Sift, (s: Sift) => void] {
  const [sift, set] = useState(last)
  return [sift, s => { last = s; set(s) }]
}

/** The player's side of a shop's counter: their cards, and what there is to choose among them by. */
export function YourCards({ all, pool, width, sift, onSift, hand, brings, price, on = () => 0, held, quick, onPick }: {
  all: readonly Mine[]; pool: Pool; width: number; sift: Sift; onSift(s: Sift): void
  /** Those of a card's copies that can be sold here, the one missed least first; what one of them brings, and how that is written. */
  hand(copies: Copy[]): Copy[]; brings(c: Copy): number; price(p: Pile): ReactNode
  /** How many of a card lie on the scales. */
  on?(c: Mine): number
  held: Mine | undefined; quick: boolean; onPick(p: Pile, at: { ctrlKey: boolean; metaKey: boolean }): void
}) {
  const [words, setWords] = useState('')
  // Only what there is of the player's own can be asked for, or what is asked for already.
  const here = useMemo(() => all.filter(c => hand(c.copies).length), [all, hand]), order = useMemo(() => new Map([...pool.sets].sort((a, b) => (a.released < b.released ? -1 : 1)).map((s, i) => [s.code, i])), [pool])
  const sets = useMemo(() => [...new Set([...here.flatMap(c => hand(c.copies).map(x => x.set)), ...(sift.set ? [sift.set] : [])])].sort((a, b) => (order.get(a) ?? 0) - (order.get(b) ?? 0)), [here, hand, order, sift.set])
  const kinds = KINDS.filter(k => sift.kinds.includes(k) || here.some(c => c.types.includes(k))), rarities = RARITY.map((_, i) => i).filter(i => i < 3 || sift.rarities.includes(i) || here.some(c => c.rarity === i))
  const piles = useMemo(() => layOut(here, sift, hand, brings, c => sought(words, c.name, c.card.typeLine, RARITY[c.rarity])), [here, sift, hand, brings, words])
  const hidden = !piles.length && !sift.inDecks && layOut(here, { ...sift, inDecks: true }, hand, brings, c => sought(words, c.name, c.card.typeLine, RARITY[c.rarity])).length > 0
  return (
    <section className="your-cards" aria-label="Your cards">
      <h3>Your cards <input type="search" placeholder="Find" value={words} onChange={e => setWords(e.target.value)} />
        <span className="order" role="group" aria-label="In what order">
          {([['worth', 'Most valuable'], ['name', 'A to Z']] as const).map(([key, label]) => <button key={key} aria-pressed={sift.order === key} onClick={() => onSift({ ...sift, order: key })}>{label}</button>)}
        </span>
      </h3>
      <div className="sieve">
        <select aria-label="Set" value={sift.set ?? ''} onChange={e => onSift({ ...sift, set: e.target.value || null })}>
          <option value="">Every set</option>
          {sets.map(s => <option key={s} value={s}>{setName(pool, s)}</option>)}
        </select>
        <span role="group" aria-label="Color">{HUES.map(h => <button key={h} className="hue" title={HUE[h]} aria-label={HUE[h]} aria-pressed={sift.hues.includes(h)} onClick={() => onSift({ ...sift, hues: flip(sift.hues, h) })}><ManaSymbol symbol={`{${h}}`} /></button>)}</span>
        <span role="group" aria-label="Rarity">{rarities.map(r => <button key={r} className={`r${r}`} aria-pressed={sift.rarities.includes(r)} onClick={() => onSift({ ...sift, rarities: flip(sift.rarities, r) })}>{big(RARITY[r])}</button>)}</span>
        <span role="group" aria-label="Type">{kinds.map(k => <button key={k} aria-pressed={sift.kinds.includes(k)} onClick={() => onSift({ ...sift, kinds: flip(sift.kinds, k) })}>{k}</button>)}</span>
        <label><input type="checkbox" checked={sift.inDecks} onChange={e => onSift({ ...sift, inDecks: e.target.checked })} /> Show cards in decks</label>
        {sifted(sift) ? <button className="clear" onClick={() => onSift({ ...ALL, inDecks: sift.inDecks, order: sift.order })}>Clear filters</button> : null}
      </div>
      <div className="wares">
        {piles.map(p => {
          const { card: c, copies, low } = p, lies = on(c)
          return (
            <button key={c.name} className={`ware${held === c || lies ? ' out' : ''}${c.count <= c.carried ? ' used' : ''}`} onClick={e => onPick(p, e)}>
              <PixelCard card={c.card} width={width} copy={low} />
              {copies.length > 1 || lies ? <span className="times">{lies ? `${lies} on` : `\u00d7${copies.length}`}</span> : null}
              <Mark of={low} />
              {quick ? <span className="at-once">Sell</span> : null}
              <span className="price">{price(p)}</span>
            </button>
          )
        })}
        {!piles.length ? <p className="quiet">{hidden ? 'All of these are in your decks. Tick \u201cShow cards in decks\u201d to see them.' : 'You have nothing like that here.'}</p> : null}
      </div>
    </section>
  )
}
