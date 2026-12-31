import { useMemo, useState } from 'react'
import { useCards, useWindow } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { decks, type Entry, FREE, usePlayer } from '../../cards/world.ts'
import type { ScreenProps } from '../screens/screen.ts'
import './first.css'

const size = (main: Entry[]) => main.reduce((n, e) => n + e.count, 0)
/** One more of a card, or one less. */
const change = (main: Entry[], name: string, by: 1 | -1): Entry[] =>
  (main.some(e => e.name === name) ? main.map(e => (e.name === name ? { ...e, count: e.count + by } : e)) : [...main, { name, count: by }]).filter(e => e.count > 0)

/** One card into the deck and one out of it, without the whole deck builder: first the one, then the other. */
export function Swap({ onClose, open }: ScreenProps) {
  const player = usePlayer(), { pool, error } = useCards(), { w } = useWindow(), [into, setInto] = useState<string | null>(null), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null), [did, setDid] = useState<{ into: string; out: string | null } | null>(null)
  const deck = player?.decks.find(d => d.id === player.deckId)
  const { fits, there } = useMemo(() => {
    const none = { fits: [], there: [] }
    if (!player || !pool || !deck) return none
    const has = new Map(player.cards.map(c => [c.name, c])), used = new Map<string, number>()
    for (const e of [...deck.main, ...deck.sideboard]) used.set(e.name, (used.get(e.name) ?? 0) + e.count)
    const lands = new Set(deck.main.flatMap(e => (FREE.has(e.name) ? pool.byName.get(e.name)?.identity ?? [] : [])))
    // What the deck could play and doesn't, the latest first; and its own cards but for the basic lands, those one no longer has before the rest.
    const spare = player.cards.flatMap(c => { const card = pool.byName.get(c.name); return card && c.copies.some(x => !x.stored) && c.count > (used.get(c.name) ?? 0) && card.colors.every(x => lands.has(x)) && !card.types.includes('Basic') ? [{ card, copy: c.copies[0], at: Math.max(...c.copies.map(x => x.id)) }] : [] }).sort((a, b) => b.at - a.at)
    const own = deck.main.filter(e => !FREE.has(e.name)).flatMap(e => { const card = pool.byName.get(e.name); return card ? [{ card, count: e.count, gone: e.count > (has.get(e.name)?.count ?? 0), copy: has.get(e.name)?.copies[0] }] : [] })
    return { fits: spare, there: own.sort((a, b) => Number(b.gone) - Number(a.gone) || a.card.manaValue - b.card.manaValue || (a.card.name < b.card.name ? -1 : 1)) }
  }, [player, pool, deck])
  const make = async (out: string | null) => {
    if (!deck || !into || busy) return
    setBusy(true); setTrouble(null)
    try {
      const main = change(out ? change(deck.main, out, -1) : deck.main, into, 1)
      await decks.save({ id: String(deck.id), name: deck.name, main, sideboard: deck.sideboard, notes: deck.notes })
      setDid({ into, out }); setInto(null)
    } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
  }
  const small = Math.max(118, Math.min(150, Math.floor((w - 80) / 9) - 12))
  return (
    <div className="sheet swap" role="dialog" aria-label="One in, one out">
      <header><h2>{busy ? 'In it goes\u2026' : did ? `${did.into} is in${did.out ? `, and ${did.out} is out` : ''}` : into ? 'And which one comes out?' : 'Which one goes in?'}</h2><span className="grow" />{deck ? <button onClick={() => open('decks')}>The whole deck</button> : null}<button className={did ? 'go' : 'close'} onClick={onClose}>{did ? 'Good!' : 'Not now'}</button></header>
      {trouble ?? error ? <p className="trouble">{trouble ?? error}</p> : null}
      {!deck ? <p className="trouble">You carry no deck to put it in.</p> : !pool ? <p className="trouble">Fennel clears a space on the floor…</p> : (
        <div className="swap-body">
          <section aria-label="Goes in"><h3>{did ? 'Another one?' : 'Yours, and not in the deck'}</h3>
            <div className="swap-in">{fits.slice(0, 24).map(({ card, copy }) => <button key={card.name} className={`pocket${into === card.name ? ' chosen' : ''}`} aria-pressed={into === card.name} aria-label={card.name} disabled={busy} onClick={() => { setDid(null); setInto(into === card.name ? null : card.name) }}><PixelCard card={card} width={small + 24} copy={copy} /></button>)}
              {!fits.length ? <p className="quiet">You have no spare card that your deck could use. The shopkeeper at the counter sells some.</p> : null}</div>
          </section>
          <section aria-label="Comes out" className={into && !busy ? 'asked' : undefined}><h3>{deck.name}{size(deck.main) < 40 ? <button disabled={!into || busy} onClick={() => void make(null)}>There is room: nothing comes out</button> : null}</h3>
            <div className="swap-out" ref={evenly}>{there.map(({ card, count, gone, copy }) => <button key={card.name} className={`pocket${gone ? ' gone' : ''}`} aria-label={`${card.name}, ${count}`} disabled={!into || busy || into === card.name} onClick={() => void make(card.name)}><PixelCard card={card} width={small} copy={copy} />{count > 1 ? <span className="times">×{count}</span> : null}{gone ? <em>Lost</em> : null}</button>)}</div>
          </section>
        </div>
      )}
    </div>
  )
}
