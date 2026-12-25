import { useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import type { Slot } from '../../books/album.ts'
import { best, Chooser, Mark, setName, Story } from '../../cards/Copies.tsx'
import type { Mine } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { RARITY, usePlayer, type Value } from '../../cards/world.ts'
import { Gem } from './Cards.tsx'

interface AsideProps { slot: Slot | null; all: Mine[]; pool: Pool; values?: Map<string, Value>; carriers?: Map<string, string[]>; empty: string; /** Whether the card may be shown though one has none: it was seen at a table. */ shown?: boolean }

/** Beside the book: one card held up to the light, the best copy of it or another one picks; or what is known of one that is missing. */
export function Aside({ slot, empty, ...rest }: AsideProps) {
  return <aside className="look">{slot ? <Held key={`${slot.set?.key}/${slot.name}`} slot={slot} {...rest} /> : <p className="hand">{empty}</p>}</aside>
}

const some = (names: string[]) => (names.length > 3 ? `${names.slice(0, 3).join(', ')} and ${names.length - 3} more` : names.length > 1 ? `${names.slice(0, -1).join(', ')} and ${names.at(-1)}` : names[0])

function Held({ slot, all, pool, values, carriers, shown }: Omit<AsideProps, 'empty' | 'slot'> & { slot: Slot }) {
  // Every copy there is of it lies here, those of this pocket first.
  const card = pool.byName.get(slot.name), copies = [...slot.copies, ...slot.other], [chosen, choose] = useState<number | null>(null), copy = copies.find(c => c.id === chosen) ?? best(slot.copies)
  const player = usePlayer(), inDecks = (player?.decks ?? []).filter(d => [...d.main, ...d.sideboard].some(x => x.name === slot.name)), who = carriers?.get(slot.name) ?? [], price = values?.get(slot.name)?.price
  const seen = who.length ? <p>Seen with {some(who)}.</p> : null
  if (card && (copy || shown)) return (
    <>
      <div className="shown"><PixelCard card={card} width={284} copy={copy} /><Mark of={copy} /></div>
      <Chooser copies={copies} chosen={copy?.id} onChoose={choose} />
      {copy ? <Story of={copy} pool={pool} /> : <p>{all.some(c => c.name === slot.name) ? '' : 'You haven\u2019t got one.'}</p>}
      {inDecks.length ? <p>In {inDecks.map(d => d.name).join(', ')}</p> : null}
      {copy ? null : seen}
    </>
  )
  return (
    <>
      <div className="wanted"><span className="hand">{slot.name}</span><small><Gem rarity={slot.rarity} />{RARITY[slot.rarity]}, {slot.set?.name} No. {slot.no}</small><i>?</i></div>
      <p className="hand">Still missing.</p>
      {price ? <p>Shops ask about <Coins n={price} />.</p> : null}
      {seen}
      {slot.other.length ? <p>Yours is from {some([...new Set(slot.other.map(c => setName(pool, c.set)))])}, and has its pocket there.</p> : null}
    </>
  )
}
