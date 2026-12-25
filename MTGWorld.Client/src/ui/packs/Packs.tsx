import { useEffect, useState } from 'react'
import { useWindow } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { hall, type OpenedView, type PackOffer, type PacksView } from '../../draft/api.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Opening, type ToOpen } from './Opening.tsx'
import { PackPicture } from './PackPicture.tsx'
import './packs.css'

/** The player's packs, and with { shop } those that a shop has on its rack too. */
export default function Packs({ with: at, onClose, game }: ScreenProps) {
  const shop = (at as { shop?: string } | undefined)?.shop, [packs, setPacks] = useState<PacksView | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  const [opening, setOpening] = useState<ToOpen | null>(null)
  useEffect(() => { hall.packs().then(setPacks, e => setTrouble((e as Error).message)) }, [])
  if (opening) return <Opening {...opening} key={opening.key} noise={(n, f) => game.noise(n, f)} left={packs?.sealed.find(s => s.set === opening.set)?.count ?? 0}
    onOpened={o => setPacks(o.packs)} onNext={() => { const s = packs?.sealed.find(s => s.set === opening.set); if (s) setOpening({ key: `p${s.id}`, set: s.set, name: s.name, cards: opening.cards, pack: s.id }) }} onDone={() => (shop || packs?.sealed.length ? setOpening(null) : onClose())} />
  const cardsOf = (set: string) => packs?.shelf.find(o => o.set === set)?.cards ?? 15
  return (
    <div className="sheet packs" role="dialog" aria-label="Packs">
      <header>
        <h2>{shop ? `The rack at ${shop}` : 'Your packs'}</h2>
        <span className="grow" />
        {packs ? <Coins n={packs.coins} /> : null}
        <button className="close" onClick={onClose}>{shop ? 'Leave the rack' : 'Put them away'}</button>
      </header>
      {trouble ? <p className="trouble">{trouble}</p> : !packs ? <p className="trouble">Turning the rack…</p> : (
        <div className="packs-body">
          {packs.sealed.length ? (
            <section aria-label="Yours, unopened">
              <h3>{shop ? 'Yours, unopened' : packs.sealed.length > 1 ? 'Which one first?' : 'Still shut'}</h3>
              <div className="pack-row">{packs.sealed.map(s => (
                <button key={s.set} className="pack-one yours" onClick={() => setOpening({ key: `p${s.id}`, set: s.set, name: s.name, cards: cardsOf(s.set), pack: s.id })}>
                  <span className="pack-heap">{Array.from({ length: Math.min(3, s.count) }, (_, i) => <PackPicture key={i} set={s.set} name={s.name} cards={cardsOf(s.set)} />)}</span>
                  <b>{s.name}{s.count > 1 ? ` ×${s.count}` : ''}</b><span className="ask">Tear it open</span>
                </button>
              ))}</div>
            </section>
          ) : shop ? null : <p className="trouble">Nothing left to tear. The card shops have more.</p>}
          {shop ? <PackShelf packs={packs} onPacks={setPacks} noise={(n, f) => game.noise(n, f)} onLoose={(o, offer) => setOpening({ key: `l${Date.now()}`, set: o.set, name: o.name, cards: offer.looseCards, loose: o })} /> : null}
        </div>
      )}
    </div>
  )
}

/**
 * What a shop has of packs, for any screen to put on its counter: it buys by itself, and says what the player has now by onPacks.
 * Loose cards bought are handed over by onLoose, for an Opening to turn over.
 */
export function PackShelf({ packs, onPacks, onLoose, noise }: { packs: PacksView; onPacks: (p: PacksView) => void; onLoose: (cards: OpenedView, offer: PackOffer) => void; noise?: (name: string, force?: number) => void }) {
  const [busy, setBusy] = useState(false), [says, setSays] = useState<string | null>(null), { w } = useWindow(), scale = w < 1100 ? 1.5 : 2
  const deal = async (act: () => Promise<void>) => {
    if (busy) return
    setBusy(true); setSays(null)
    try { await act() } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  return (
    <section aria-label="On the rack">
      <h3>On the rack {says ? <em className="bad">{says}</em> : null}</h3>
      <div className="pack-row">{packs.shelf.map(o => (
        <div key={o.set} className="pack-one">
          <PackPicture set={o.set} name={o.name} cards={o.cards} scale={scale} />
          <b>{o.name}</b><small>{o.released.slice(0, 4)}</small>
          <button disabled={busy || o.price > packs.coins} onClick={() => void deal(async () => { onPacks(await hall.buy(o.set, o.price)); noise?.('cardSlide') })}>A pack <Coins n={o.price} /></button>
          {o.price > packs.coins ? <small>You are {o.price - packs.coins} short of a pack</small> : null}
          <button disabled={busy || o.loosePrice > packs.coins} title="Somebody has been at this pack before you, and at its rare too. The rest is still good." onClick={() => void deal(async () => onLoose(await hall.loose(o.set, o.loosePrice), o))}>{o.looseCards} loose cards <Coins n={o.loosePrice} /></button>
        </div>
      ))}</div>
    </section>
  )
}
