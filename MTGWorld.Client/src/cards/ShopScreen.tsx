import { useEffect, useMemo, useRef, useState } from 'react'
import { Stall } from '../ui/swag/Stall.tsx'
import type { Sim, Want } from '../world/sim.ts'
import { paying } from '../sound/noises/trade.ts'
import { LawWords } from '../cup/Law.tsx'
import { Chooser, Mark, setName } from './Copies.tsx'
import { useCards, useCtrl, useEscape, useMine, useWindow } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { draftWord } from '../ui/shop/draftword.ts'
import { Helps } from '../ui/shop/Regret.tsx'
import { useSift, YourCards } from '../ui/shop/YourCards.tsx'
import { CardSize } from './CardSize.tsx'
import { Huge } from './Huge.tsx'
import { kept } from './shelf.ts'
import { useCardSize, widthOf } from './size.ts'
import { Says } from '../ui/shop/Says.tsx'
import { sells, sumOf, wornBy } from '../world/gear/goods.ts'
import { type Copy, current, gives, type Shop, usePlayer, world } from './world.ts'

type Trade = Extract<Want, { kind: 'trade' }>
type Pick = { from: 'case'; ware: number } | { from: 'mine'; name: string; copy?: number }
/** What will be missed least first, of what one has by one. */
const least = (copies: Copy[]) => copies.filter(c => !c.stored).sort((a, b) => a.worth - b.worth || b.wear - a.wear)
/** What a copy brings here, with what the player wears. */
const brings = (c: Copy) => sells(gives(c.worth), c.worth, sumOf(wornBy(current()), 'sell'))

/** Across the counter: the shop's case on the left, the player's own cards on the right, and between them the one being talked about. */
export function ShopScreen({ with: at, onClose, sim, noise }: { with: Trade; onClose: () => void; sim: Sim; noise(name: string): void }) {
  const { pool, values, error } = useCards(), mine = useMine(pool, values), player = usePlayer(), { w, h } = useWindow()
  const [shop, setShop] = useState<Shop | null>(null), [says, setSays] = useState(at.says), [pick, setPick] = useState<Pick | null>(null)
  const [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null), [stall, setStall] = useState(false), [size, setSize] = useCardSize()
  useEscape(onClose)
  useEffect(() => {
    let live = true
    world.shop(at.shop, at.grade).then(s => {
      if (!live) return
      setShop(s)
      if (s.needs) setSays(`I keep the case locked until your own cards are worth ${s.needs.toLocaleString()} coins in all. I\u2019ll buy cards from you, though.`)
      void draftWord(sim, current()?.coins ?? 0).then(word => { if (live && word) setSays(word) })
    }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [at, sim])

  const wares = useMemo(() => (shop && pool && values ? shop.cards.flatMap(c => { const card = pool.byName.get(c.name); return card ? [{ ...c, card, rarity: values.get(c.name)?.rarity ?? 0 }] : [] }).sort((a, b) => b.price - a.price || (a.name < b.name ? -1 : 1)) : []), [shop, pool, values])
  const own = useMemo(() => mine.filter(c => c.price), [mine]), [sift, setSift] = useSift(), quick = useCtrl()
  const ware = pick?.from === 'case' ? wares.find(c => c.id === pick.ware) : undefined, held = pick?.from === 'mine' ? mine.find(c => c.name === pick.name) : undefined
  const coins = player?.coins ?? 0, hand = held ? least(held.copies) : [], spare = held ? hand.length - kept(held, sift) : 0
  // The one talked about is the one picked, or else the one that is missed least.
  const one = pick?.from === 'mine' ? hand.find(c => c.id === pick.copy) ?? hand[0] : undefined, sum = (some: Copy[]) => some.reduce((n, c) => n + brings(c), 0)

  // One after the other, however fast one clicks.
  const queue = useRef(Promise.resolve()), going = useRef(new Set<string>())
  const deal = (way: 'buy' | 'sell', what: Parameters<typeof world.trade>[2]) => {
    setBusy(true)
    const done = queue.current.then(() => carryOut(way, what))
    queue.current = done
    return done.finally(() => { if (queue.current === done) setBusy(false) })
  }
  /** At once, by a click with Ctrl held, and never twice for the same ware or copy. */
  const once = (key: string, act: () => Promise<void>) => { if (going.current.has(key)) return; going.current.add(key); void act().finally(() => going.current.delete(key)) }
  const carryOut = async (way: 'buy' | 'sell', what: Parameters<typeof world.trade>[2]) => {
    const { price = 0, count = 1 } = 'kind' in what ? {} : what
    try {
      setShop(await world.trade(at.shop, way, what))
      noise(paying())
      setSays(way === 'buy' ? (price >= 100 ? 'Look after that one.' : 'Good choice. They\u2019re all good choices.') : count > 1 ? 'I\u2019ll take the lot.' : price >= 60 ? 'Oh, that\u2019s a good one. That\u2019s going straight in the case.' : 'I can find a home for it.')
      // What is left to talk about once it has changed hands is the next copy, if there is one.
      setTrouble(null)
    } catch (e) { setSays((e as Error).message) }
  }

  const middle = 330, side = Math.floor((w - middle - 90) / 2), columns = Math.max(2, Math.floor(side / 148)), width = widthOf(size, Math.min(170, Math.floor(side / columns) - 14), side - 56)
  // The card in the middle, small enough in a low window that the button below it is in sight.
  const large = Math.max(150, Math.min(262, Math.floor((h - 395) * 63 / 88)))
  return (
    <div className={`sheet shop${quick ? ' quick' : ''}`} role="dialog" aria-label={at.name}>
      <header>
        <h2>{at.name}</h2>
        {shop && !stall ? <CardSize width={width} onSize={setSize} /> : null}
        {shop ? <span className="quiet">A {shop.kind}. New cards in {shop.minutesLeft === 1 ? 'a minute' : `${shop.minutesLeft} minutes`}.</span> : null}
        <span className="grow" />
        {shop ? <Helps shop={at.shop} quick={stall ? null : quick} onBack={async word => { setShop(await world.shop(at.shop, at.grade)); noise('sweptBack'); setPick(null); setSays(word) }} onNo={setSays} /> : null}
        <Coins n={coins} />
        <button className="close" onClick={onClose}>Leave the counter</button>
      </header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !shop ? <p className="trouble">{at.keeper} unlocks the case…</p> : stall ? <><Says className="till-says" name={at.keeper} says={says} /><Stall shop={shop} onSays={setSays} onTraded={s => { noise(paying()); setShop(s) }} onClose={() => setStall(false)} /></> : (
        <div className="shop-body" style={{ height: h - 74 }}>
          <section aria-label="For sale">
            <h3>In the case</h3>
            <div className="wares felt">
              {wares.map(c => (
                <button key={c.id} className={`ware${ware === c ? ' out' : ''}`} onClick={e => (e.ctrlKey || e.metaKey ? once(`w${c.id}`, () => deal('buy', { name: c.name, price: c.price, ware: c.id, where: at.name })) : setPick({ from: 'case', ware: c.id }))} onDoubleClick={e => { if (!e.ctrlKey && !e.metaKey) once(`w${c.id}`, () => deal('buy', { name: c.name, price: c.price, ware: c.id, where: at.name })) }}>
                  <PixelCard card={c.card} width={width} copy={c} offered={c.set} />
                  <Mark of={c} />
                  {c.count > 1 ? <span className="times">×{c.count}</span> : null}
                  {quick ? <span className="at-once">Buy</span> : null}
                  <span className={`price${c.price > coins ? ' dear' : ''}`}><Coins n={c.price} /></span>
                </button>
              ))}
              {!wares.length ? <p className="quiet">{shop.needs ? 'The case is locked for now.' : 'You have bought everything. There will be new cards.'}</p> : null}
            </div>
          </section>
          <section className="talk" style={{ width: middle }}>
            <Says name={at.keeper} says={says} />
            {ware ? (
              <>
                <div className="shown small"><PixelCard card={ware.card} width={large} copy={ware} offered={ware.set} /><Mark of={ware} /></div>
                <p className="quiet of-card">{ware.grade}{ware.foil ? ' foil' : ''}, {setName(pool, ware.set)}. You have {mine.find(c => c.name === ware.name)?.count ?? 0}.<br /><LawWords name={ware.name} /></p>
                <button className="go" disabled={busy || ware.price > coins} onClick={() => void deal('buy', { name: ware.name, price: ware.price, ware: ware.id, where: at.name })}>Buy for <Coins n={ware.price} /></button>
              </>
            ) : held && one ? (
              <>
                <div className="shown small"><PixelCard card={held.card} width={large} copy={one} /><Mark of={one} /></div>
                <p className="quiet of-card">You have {held.count}{held.carried ? `, and your deck uses ${held.carried}` : held.used ? `, and another deck of yours uses ${held.used}` : ''}.</p>
                <button className="go" disabled={busy || spare < 1} onClick={() => void deal('sell', { name: held.name, price: brings(one), copies: [one.id] })}>{spare < 1 ? 'Your deck needs it' : <>Sell for <Coins n={brings(one)} /></>}</button>
                {spare > 1 ? <button disabled={busy} onClick={() => { const all = hand.slice(0, spare); void deal('sell', { name: held.name, price: sum(all), count: spare, copies: all.map(c => c.id) }) }}>Sell all {spare} spare for <Coins n={sum(hand.slice(0, spare))} /></button> : null}
                <Chooser copies={hand} chosen={one.id} onChoose={copy => setPick({ from: 'mine', name: held.name, copy })} />
              </>
            ) : (
              <>
                <p className="quiet">Pick a card on either side to talk about it.</p>
                <button onClick={() => { setStall(true); setSays('Sleeves keep your deck from wearing out. And I have playmats, dice and the like.') }}>Sleeves and swag</button>
              </>
            )}
          </section>
          <YourCards all={own} pool={pool} width={width} sift={sift} onSift={setSift} hand={least} brings={brings} held={held} quick={quick} price={({ low }) => <Coins n={brings(low)} />}
            onPick={(p, e) => { if (!e.ctrlKey && !e.metaKey) { setPick({ from: 'mine', name: p.card.name, copy: p.low.id }); return } const one = p.copies.find(c => !going.current.has(`c${c.id}`)); if (one) once(`c${one.id}`, () => deal('sell', { name: p.card.name, price: brings(one), copies: [one.id] })) }} />
        </div>
      )}
      <Huge />
    </div>
  )
}
