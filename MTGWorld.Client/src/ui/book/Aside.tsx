import { useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import type { Slot } from '../../books/album.ts'
import { best, Chooser, Mark, setName, Story } from '../../cards/Copies.tsx'
import type { Mine } from '../../cards/hooks.ts'
import { wished } from '../../cards/lacks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { RARITY, usePlayer, type Value } from '../../cards/world.ts'
import { LawWords } from '../../cup/Law.tsx'
import { press as pressed, wish } from './api.ts'
import { Gem } from './Cards.tsx'
import { stamped } from './rustle.ts'

interface AsideProps { slot: Slot | null; all: Mine[]; pool: Pool; values?: Map<string, Value>; carriers?: Map<string, string[]>; empty: string; /** Whether the card may be shown though one has none: it was seen at a table. */ shown?: boolean; /** How many copies are pressed into one that shines, where that may be done here. */ press?: number; /** What day it is, where a card may be wished for. */ day?: number }

/** Beside the book: one card held up to the light, the best copy of it or another one picks; or what is known of one that is missing. */
export function Aside({ slot, empty, ...rest }: AsideProps) {
  return <aside className="look">{slot ? <Held key={`${slot.set?.key}/${slot.name}`} slot={slot} {...rest} /> : <p className="hand">{empty}</p>}</aside>
}

const some = (names: string[]) => (names.length > 3 ? `${names.slice(0, 3).join(', ')} and ${names.length - 3} more` : names.length > 1 ? `${names.slice(0, -1).join(', ')} and ${names.at(-1)}` : names[0])

const COUNT = ['none', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten']

/** Does something at the server, and says what it thinks of that if it won't. */
function useDoing() {
  const [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  return { busy, trouble: trouble ? <p className="oops" role="alert">{trouble}</p> : null, doing: (what: () => Promise<unknown>) => { setBusy(true); setTrouble(null); what().catch(e => setTrouble((e as Error).message)).finally(() => setBusy(false)) } }
}

function Held({ slot, all, pool, values, carriers, shown, press, day }: Omit<AsideProps, 'empty' | 'slot'> & { slot: Slot }) {
  // Every copy there is of it lies here, those of this pocket first.
  const card = pool.byName.get(slot.name), copies = [...slot.copies, ...slot.other], [chosen, choose] = useState<number | null>(null), copy = copies.find(c => c.id === chosen) ?? best(slot.copies)
  const player = usePlayer(), inDecks = (player?.decks ?? []).filter(d => [...d.main, ...d.sideboard].some(x => x.name === slot.name)), who = carriers?.get(slot.name) ?? [], price = values?.get(slot.name)?.price
  const { busy, trouble, doing } = useDoing(), plain = slot.set ? slot.copies.filter(c => !c.foil && !c.stored).length : 0, set = slot.set, pinned = !!set && wished(player, slot.name, set.code)
  const seen = who.length ? <p>Seen with {some(who)}.</p> : null
  if (card && (copy || shown)) return (
    <>
      <div className="shown"><PixelCard card={card} width={284} copy={copy} /><Mark of={copy} /></div>
      <Chooser copies={copies} chosen={copy?.id} onChoose={choose} />
      {copy ? <Story of={copy} pool={pool} /> : <p>{all.some(c => c.name === slot.name) ? '' : 'You don\u2019t have this card.'}</p>}
      <p><LawWords name={slot.name} /></p>
      {inDecks.length ? <p>In {inDecks.map(d => d.name).join(', ')}</p> : null}
      {copy ? null : seen}
      {press && set && plain >= press ? <div className="wish"><button disabled={busy} onClick={() => doing(async () => { choose(await pressed(slot.name, set.code)); stamped() })}>Press {COUNT[press] ?? press} of them flat</button><p className="hand">Your {COUNT[press] ?? press} spare copies become a single one, and that one is a foil.</p></div> : null}
      {trouble}
    </>
  )
  return (
    <>
      <div className="wanted"><span className="hand">{slot.name}</span><small><Gem rarity={slot.rarity} />{RARITY[slot.rarity]}, {slot.set?.name} No. {slot.no}</small><i>?</i></div>
      <p className="hand">{pinned ? 'This is the one you wish for. Shops will hear of it, and so will others.' : 'Still missing.'}</p>
      {price ? <p>Shops ask about <Coins n={price} />.</p> : null}
      {seen}
      {set && day !== undefined ? <div className="wish"><button className={pinned ? '' : 'go'} disabled={busy} title={pinned ? undefined : 'You can wish for one card at a time. From tomorrow on, that card turns up in shops a little more often.'} onClick={() => doing(() => wish(pinned ? null : { name: slot.name, set: set.code }, day))}><i className="pin" />{pinned ? 'Take out the pin' : 'Wish for this one'}</button></div> : null}
      {trouble}
      {slot.other.length ? <p>Yours is from {some([...new Set(slot.other.map(c => setName(pool, c.set)))])}, and has its pocket there.</p> : null}
    </>
  )
}
