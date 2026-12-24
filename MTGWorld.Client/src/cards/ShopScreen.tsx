import { useEffect, useMemo, useState } from 'react'
import type { Want } from '../world/sim.ts'
import { sought } from './binder.ts'
import { useCards, useEscape, useMine, useWindow } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { gives, RARITY, type Shop, usePlayer, world } from './world.ts'

type Trade = Extract<Want, { kind: 'trade' }>
type Pick = { from: 'case' | 'mine'; name: string }

/** Across the counter: the shop's case on the left, the player's own cards on the right, and between them the one being talked about. */
export function ShopScreen({ with: at, onClose }: { with: Trade; onClose: () => void }) {
  const { pool, values, error } = useCards(), mine = useMine(pool, values), player = usePlayer(), { w, h } = useWindow()
  const [shop, setShop] = useState<Shop | null>(null), [says, setSays] = useState(at.says), [pick, setPick] = useState<Pick | null>(null)
  const [words, setWords] = useState(''), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  useEscape(onClose)
  useEffect(() => {
    let live = true
    world.shop(at.shop, at.grade).then(s => {
      if (!live) return
      setShop(s)
      if (s.needs) setSays(`The good case stays locked, friend. Come back when your own cards are worth ${s.needs.toLocaleString()} or so, and we\u2019ll talk. I\u2019ll buy, though.`)
    }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [at])

  const wares = useMemo(() => (shop && pool && values ? shop.cards.flatMap(c => { const card = pool.byName.get(c.name); return card ? [{ ...c, card, rarity: values.get(c.name)?.rarity ?? 0 }] : [] }).sort((a, b) => b.price - a.price || (a.name < b.name ? -1 : 1)) : []), [shop, pool, values])
  const own = useMemo(() => mine.filter(c => c.price && sought(words, c.name, c.card.typeLine, RARITY[c.rarity])).sort((a, b) => b.price - a.price || (a.name < b.name ? -1 : 1)), [mine, words])
  const ware = pick?.from === 'case' ? wares.find(c => c.name === pick.name) : undefined, held = pick?.from === 'mine' ? mine.find(c => c.name === pick.name) : undefined
  const coins = player?.coins ?? 0, spare = held ? held.count - held.carried : 0

  const deal = async (way: 'buy' | 'sell', name: string, price: number, count = 1) => {
    if (busy) return
    setBusy(true)
    try {
      setShop(await world.trade(at.shop, way, name, price, count))
      setSays(way === 'buy' ? (price >= 100 ? 'Look after that one.' : 'Good choice. They\u2019re all good choices.') : count > 1 ? 'I\u2019ll take the lot.' : price >= 60 ? 'Oh, that\u2019s going straight in the case.' : 'I can find a home for it.')
      // What is left to talk about once it has changed hands is the next copy, if there is one.
      setTrouble(null)
    } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }

  const middle = 330, side = Math.floor((w - middle - 90) / 2), columns = Math.max(2, Math.floor(side / 148)), width = Math.min(170, Math.floor(side / columns) - 14)
  return (
    <div className="sheet shop" role="dialog" aria-label={at.name}>
      <header>
        <h2>{at.name}</h2>
        {shop ? <span className="quiet">A {shop.kind}. New cards in {shop.minutesLeft === 1 ? 'a minute' : `${shop.minutesLeft} minutes`}.</span> : null}
        <span className="grow" />
        <Coins n={coins} />
        <button className="close" onClick={onClose}>Leave the counter</button>
      </header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !shop ? <p className="trouble">{at.keeper} unlocks the case…</p> : (
        <div className="shop-body" style={{ height: h - 74 }}>
          <section aria-label="For sale">
            <h3>In the case</h3>
            <div className="wares felt">
              {wares.map(c => (
                <button key={c.name} className={`ware${ware === c ? ' out' : ''}`} onClick={() => setPick({ from: 'case', name: c.name })} onDoubleClick={() => void deal('buy', c.name, c.price)}>
                  <PixelCard card={c.card} width={width} rarity={c.rarity} />
                  {c.count > 1 ? <span className="times">×{c.count}</span> : null}
                  <span className={`price${c.price > coins ? ' dear' : ''}`}><Coins n={c.price} /></span>
                </button>
              ))}
              {!wares.length ? <p className="quiet">{shop.needs ? 'A shutter, and a very good lock.' : 'You have cleaned the place out.'}</p> : null}
            </div>
          </section>
          <section className="talk" style={{ width: middle }}>
            <blockquote><b>{at.keeper}</b>{says}</blockquote>
            {ware ? (
              <>
                <PixelCard card={ware.card} width={262} rarity={ware.rarity} />
                <p className="quiet">You have {mine.find(c => c.name === ware.name)?.count ?? 0}.</p>
                <button className="go" disabled={busy || ware.price > coins} onClick={() => void deal('buy', ware.name, ware.price)}>Buy for <Coins n={ware.price} /></button>
              </>
            ) : held ? (
              <>
                <PixelCard card={held.card} width={262} rarity={held.rarity} />
                <p className="quiet">You have {held.count}{held.carried ? `, and your deck uses ${held.carried}` : ''}.</p>
                <button className="go" disabled={busy || spare < 1} onClick={() => void deal('sell', held.name, gives(held.price))}>{spare < 1 ? 'Your deck needs it' : <>Sell for <Coins n={gives(held.price)} /></>}</button>
                {spare > 1 ? <button disabled={busy} onClick={() => void deal('sell', held.name, gives(held.price), spare)}>Sell all {spare} spare for <Coins n={gives(held.price) * spare} /></button> : null}
              </>
            ) : <p className="quiet">Pick a card on either side to talk about it.</p>}
          </section>
          <section aria-label="Yours">
            <h3>Yours <input type="search" placeholder="Find" value={words} onChange={e => setWords(e.target.value)} /></h3>
            <div className="wares">
              {own.map(c => (
                <button key={c.name} className={`ware${held === c ? ' out' : ''}${c.count <= c.carried ? ' used' : ''}`} onClick={() => setPick({ from: 'mine', name: c.name })}>
                  <PixelCard card={c.card} width={width} rarity={c.rarity} />
                  {c.count > 1 ? <span className="times">×{c.count}</span> : null}
                  <span className="price"><Coins n={gives(c.price)} /></span>
                </button>
              ))}
              {!own.length ? <p className="quiet">Nothing like that.</p> : null}
            </div>
          </section>
        </div>
      )}
    </div>
  )
}
