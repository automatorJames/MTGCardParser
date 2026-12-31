import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { LawWords } from '../../cup/Law.tsx'
import { Chooser, Mark, setName } from '../../cards/Copies.tsx'
import { useCards, useCtrl, useEscape, useMine, useWindow } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { CardSize } from '../../cards/CardSize.tsx'
import { Huge } from '../../cards/Huge.tsx'
import { kept, type Pile } from '../../cards/shelf.ts'
import { useCardSize, widthOf } from '../../cards/size.ts'
import { type Copy, current, usePlayer } from '../../cards/world.ts'
import { paying } from '../../sound/noises/trade.ts'
import type { Sim, Want } from '../../world/sim.ts'
import type { When } from '../../world/shops/uses.ts'
import { PATTER, wordOn } from '../../world/shops/words.ts'
import { missingWords, news, type Sign, signTitle, signWords, thanksWords } from '../../world/trade/words.ts'
import { draftWord } from './draftword.ts'
import { Helps } from './Regret.tsx'
import { Keeper } from './Keeper.tsx'
import { Sleeves } from './Sleeves.tsx'
import { act, type Deed, enter, slips, type Store } from './stores.ts'
import { useSift, YourCards } from './YourCards.tsx'
import './shop.css'

type Trade = Extract<Want, { kind: 'trade' }>
export type AtStore = Trade & When & { land: number; look: string }
type Pick = { from: 'case'; ware: number } | { from: 'mine'; name: string; copy?: number }
const any = <T,>(of: T[]): T => of[Math.floor(Math.random() * of.length)]
/** What each land calls its case. */
const HEADS: Record<number, string> = { 0: 'By the guild\u2019s seal', 1: 'In the boats', 2: 'Behind the bars', 3: 'On the iron', 4: 'On the branch', 8: 'SELECT AN ITEM' }
/** The machine's cells are numbered. */
const cell = (i: number) => `${'ABCDEFGH'[Math.floor(i / 6)]}${(i % 6) + 1}`

/** A small arrow on a price that isn't what it is elsewhere. What is good for the player is green. */
const Arrow = ({ of, whose }: { of: Sign | undefined; whose: 'ware' | 'copy' }) => (of ? <i className={`lean${of.way > 0 === (whose === 'copy') ? ' good' : ''}`} role="img" aria-label={signTitle(of, whose)} title={signTitle(of, whose)}>{of.way > 0 ? '\u25b2' : '\u25bc'}</i> : null)

/** Across the counter of one of the lands' stores: its goods to the left, the player's cards to the right, and the keeper between. In the green land cards are laid on the scales instead of coins. */
export function StoreScreen({ with: at, onClose, sim, noise }: { with: AtStore; onClose: () => void; sim: Sim; noise(name: string): void }) {
  const { pool, values, error } = useCards(), mine = useMine(pool, values), player = usePlayer(), { w, h } = useWindow(), graded = slips(player)
  const [store, setStore] = useState<Store | null>(null), [says, setSays] = useState(at.says), [pick, setPick] = useState<Pick | null>(null), [offer, setOffer] = useState<number[]>([])
  const [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  const land = at.land, swaps = land === 4, patter = PATTER[land], [heard, setHeard] = useState(0), [size, setSize] = useCardSize()
  useEscape(onClose)
  useEffect(() => {
    let live = true
    enter(at).then(s => {
      if (!live) return
      setStore(s)
      // What they are missing is on their mind when somebody has it, and most other times too.
      if (s.missing && (s.missing.copy || Math.random() < 0.6)) setSays(missingWords(at.land, s.missing))
      if (s.needs) setSays(`I keep the case locked until your own cards are worth ${s.needs.toLocaleString()} coins in all. Come back then.`)
      void draftWord(sim, current()?.coins ?? 0).then(word => { if (live && word) setSays(word) })
    }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [at, sim])

  const [sift, setSift] = useSift(), quick = useCtrl() && !swaps, brings = useCallback((c: Copy) => store?.gives[c.id] ?? 0, [store])
  /** Those at hand, the ones that bring least first. */
  const least = useCallback((copies: Copy[]) => copies.filter(c => store?.gives[c.id] !== undefined).sort((a, b) => store!.gives[a.id] - store!.gives[b.id] || b.wear - a.wear), [store])
  const wares = useMemo(() => (store && pool && values ? store.cards.flatMap(c => { const card = pool.byName.get(c.name); return card ? [{ ...c, card, rarity: values.get(c.name)?.rarity ?? 0 }] : [] }).sort((a, b) => b.price - a.price || (a.name < b.name ? -1 : 1)) : []), [store, pool, values])
  const ware = pick?.from === 'case' ? wares.find(c => c.id === pick.ware) : undefined, held = pick?.from === 'mine' ? mine.find(c => c.name === pick.name) : undefined
  const coins = player?.coins ?? 0, hand = held ? least(held.copies) : [], spare = held ? hand.length - kept(held, sift) : 0
  const one = pick?.from === 'mine' ? hand.find(c => c.id === pick.copy) ?? hand[0] : undefined
  const gives = (some: Copy[], by = store?.gives) => some.reduce((n, c) => n + (by?.[c.id] ?? 0), 0)
  // A set is four alike, or all the player can spare if that is more.
  const set = land === 0 && spare >= 4 ? hand.slice(0, spare) : []
  const offered = mine.flatMap(c => c.copies.filter(x => offer.includes(x.id)).map(x => ({ c, x }))), weighs = gives(offered.map(o => o.x))

  /** What the keeper says of a price that stands out, or nothing. */
  const remark = (sign: Sign | undefined, whose: 'ware' | 'copy', n: number) => { if (sign) setSays(signWords(land, sign, whose, n)) }
  const ask = () => {
    if (!store) return
    const all = news(land, { taste: store.taste, talk: store.talk, missing: store.missing, towns: at.near, shelf: store.cards.map(c => c.name), n: at.day + at.shop })
    setSays(all[heard % all.length]); setHeard(heard + 1)
  }
  const wanted = store?.missing, wantedCard = wanted && pool?.byName.get(wanted.name)
  // One after the other, however fast one clicks: each is as many as went before it are done.
  const queue = useRef(Promise.resolve()), going = useRef(new Set<string>())
  const deal = (deed: Deed, what: object, said: string) => {
    setBusy(true)
    const done = queue.current.then(async () => {
      try { setStore((await act(at.shop, deed, { copies: [], where: at.name, ...what })).store); noise(paying()); setSays(said); setTrouble(null); setOffer([]) }
      catch (e) { setSays((e as Error).message) }
    })
    queue.current = done
    return done.finally(() => { if (queue.current === done) setBusy(false) })
  }
  /** At once, by a click with Ctrl held, and never twice for the same ware or copy. */
  const once = (key: string, act: () => Promise<void>) => { if (going.current.has(key)) return; going.current.add(key); void act().finally(() => going.current.delete(key)) }
  const buy = (c: (typeof wares)[number], four = false) => deal('buy', { ware: c.id, price: four ? c.price * 3 : c.price, four }, four ? 'Four of a kind! You pay for three, and the fourth is from the guild.' : any(c.price >= 100 ? patter.dear : patter.buy))
  const sell = (some: Copy[], price: number) => deal('sell', { copies: some.map(c => c.id), price }, some.length >= 4 && land === 0 ? 'Four of the same card! We pay extra for that here.' : any(some.length === 1 && gives(some) > some[0].worth * 0.6 ? patter.taste : patter.sell))
  /** Lays another copy of a card on the scales, or takes them all off again if there are no more to spare. */
  const lay = ({ card: c, copies }: Pile) => {
    const free = least(c.copies), on = free.filter(x => offer.includes(x.id)), next = copies.find(x => !offer.includes(x.id))
    if (!next || on.length >= free.length - kept(c, sift)) { if (on.length) setOffer(offer.filter(x => !on.some(o => o.id === x))); else setSays(`Your deck needs ${c.name}. Take it out of the deck first, and I\u2019ll swap for it.`); return }
    setOffer([...offer, next.id]); setSays(wordOn(c.card))
  }

  const middle = 340, side = Math.floor((w - middle - 90) / 2), inner = side - 54, columns = Math.max(2, Math.floor(inner / 146)), width = widthOf(size, Math.min(170, Math.floor(inner / columns) - 14), side - 56)
  const tip = ware && swaps ? Math.max(-1, Math.min(1, (weighs - ware.price) / Math.max(ware.price, 1))) : 0
  // The card in the middle, small enough in a low window that the button below it is in sight.
  const large = Math.max(150, Math.min(234, Math.floor((h - 440) * 63 / 88)))
  return (
    <div className={`sheet shop store land-${land}${quick ? ' quick' : ''}`} role="dialog" aria-label={at.name}>
      <header>
        <h2>{at.name}</h2>
        {store ? <CardSize width={width} onSize={setSize} /> : null}
        {store ? <span className="quiet">{swaps ? 'Nothing is sold here. Cards are swapped for cards. ' : ''}New cards in {store.minutesLeft === 1 ? 'a minute' : `${store.minutesLeft} minutes`}.</span> : null}
        <span className="grow" />
        {store ? <Helps shop={at.shop} quick={swaps ? null : quick} onBack={async word => { setStore(await enter(at)); noise('sweptBack'); setPick(null); setSays(word) }} onNo={setSays} /> : null}
        <Coins n={coins} />
        <button className="close" onClick={onClose}>Leave the counter</button>
      </header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !store ? <p className="trouble">{at.keeper} is on the way…</p> : (
        <div className="shop-body" style={{ height: h - 74 }}>
          <section aria-label="For sale">
            <h3>{HEADS[land]}</h3>
            <div className="wares goods">
              {wares.map((c, i) => (
                <button key={c.id} className={`ware${ware === c ? ' out' : ''}`} onClick={e => { if ((e.ctrlKey || e.metaKey) && !swaps) { once(`w${c.id}`, () => buy(c)); return } setPick({ from: 'case', ware: c.id }); if (swaps) setSays(`${wordOn(c.card)} Click your own cards to offer them for it.`); else remark(store.signs.wares[c.id], 'ware', c.id) }}>
                  <PixelCard card={c.card} width={width} copy={c} offered={c.set} />
                  <Mark of={c} />
                  {c.count > 1 ? <span className="times">×{c.count}</span> : null}
                  {land === 8 ? <span className="cell">{cell(i)}</span> : null}
                  {quick ? <span className="at-once">Buy</span> : null}
                  <span className={`price${!swaps && c.price > coins ? ' dear' : ''}`}>{swaps ? <span className="acorns">{c.price}</span> : <Coins n={c.price} />}<Arrow of={store.signs.wares[c.id]} whose="ware" /></span>
                </button>
              ))}
              {!wares.length ? <p className="quiet">{store.needs ? 'The case is locked for now.' : 'You have bought everything. There will be new cards.'}</p> : null}
            </div>
          </section>
          <section className="talk" style={{ width: middle }}>
            <Keeper look={at.look} land={land} name={at.keeper} says={says} />
            <p className="after"><span>Pays well for <b>{store.taste}</b>{land === 0 ? ' and for four of a kind' : land === 8 ? ' and for any card graded nine or better' : ''}.</span> <button className="gossip" onClick={ask}>What sells here?</button></p>
            {wanted && wantedCard && !ware && !held && !offer.length ? (
              <div className={`lacking${wanted.copy ? ' have' : ''}`}>
                <PixelCard card={wantedCard} width={84} />
                <div>
                  <b>Missing: {wanted.name}</b>
                  {wanted.copy
                    ? <button className="go" disabled={busy || (mine.find(m => m.name === wanted.name)?.carried ?? 0) >= least(mine.find(m => m.name === wanted.name)?.copies ?? []).length} onClick={() => void deal('missing', { id: wanted.copy }, thanksWords(land))}>Hand it over for <Coins n={wanted.pays} /></button>
                    : <span>would give <Coins n={wanted.pays} /> for one</span>}
                </div>
              </div>
            ) : null}
            {ware && swaps ? (
              <>
                <div className="scales" style={{ '--tip': `${tip * 9}deg` } as React.CSSProperties}>
                  <i className="beam" />
                  <figure className="pan"><PixelCard card={ware.card} width={128} offered={ware.set} /><figcaption>asks {ware.price}</figcaption></figure>
                  <figure className="pan"><div className="heap">{offered.length ? offered.slice(-5).map(({ c, x }, i) => <div key={x.id} style={{ translate: `${i * 9}px ${i * 6}px` }}><PixelCard card={c.card} width={104} /></div>) : <span className="quiet">Nothing yet</span>}</div><figcaption>counts {weighs}</figcaption></figure>
                </div>
                <button className="go" disabled={busy || weighs < ware.price || !offer.length} onClick={() => void deal('swap', { ware: ware.id, copies: offer, price: 0 }, any(ware.price >= 100 ? patter.dear : patter.buy))}>{weighs < ware.price ? `${ware.price - weighs} short` : 'Swap'}</button>
                {offer.length ? <button onClick={() => setOffer([])}>Take yours back</button> : <p className="quiet">Click your own cards to offer them.</p>}
                {weighs > ware.price * 1.5 + 5 ? <p className="quiet">That is a good deal more than it asks.</p> : null}
              </>
            ) : ware ? (
              <>
                <div className="shown small"><PixelCard card={ware.card} width={large} copy={ware} offered={ware.set} /><Mark of={ware} /></div>
                <p className="quiet of-card">{ware.grade}{ware.foil ? ' foil' : ''}, {setName(pool, ware.set)}. You have {mine.find(c => c.name === ware.name)?.count ?? 0}.<br /><LawWords name={ware.name} /></p>
                <button className="go" disabled={busy || ware.price > coins} onClick={() => void buy(ware)}>Buy for <Coins n={ware.price} /></button>
                {land === 0 && ware.count >= 4 ? <button disabled={busy || ware.price * 3 > coins} onClick={() => void buy(ware, true)}>All four for <Coins n={ware.price * 3} /></button> : null}
              </>
            ) : held && one && !swaps ? (
              <>
                <div className="shown small"><PixelCard card={held.card} width={large} copy={one} /><Mark of={one} />{graded[one.id] ? <span className="slip">{graded[one.id]}</span> : null}</div>
                <p className="quiet of-card">You have {held.count}{held.carried ? `, and your deck uses ${held.carried}` : held.used ? `, and another deck of yours uses ${held.used}` : ''}.</p>
                <button className="go" disabled={busy || spare < 1} onClick={() => void sell([one], gives([one]))}>{spare < 1 ? 'Your deck needs it' : <>Sell for <Coins n={gives([one])} /></>}</button>
                {set.length ? <button disabled={busy} onClick={() => void sell(set, gives(set, store.fours))}>Sell {set.length === 4 ? 'the four' : `all ${set.length}`} as a set for <Coins n={gives(set, store.fours)} /></button>
                  : spare > 1 ? <button disabled={busy} onClick={() => void sell(hand.slice(0, spare), gives(hand.slice(0, spare)))}>Sell all {spare} spare for <Coins n={gives(hand.slice(0, spare))} /></button> : null}
                {wanted?.copy && wanted.name === held.name ? <button className="go" disabled={busy || spare < 1} onClick={() => void deal('missing', { id: wanted.copy }, thanksWords(land))}>Hand over the missing one for <Coins n={wanted.pays} /></button> : null}
                <Chooser copies={hand} chosen={one.id} onChoose={copy => setPick({ from: 'mine', name: held.name, copy })} />
              </>
            ) : (
              <>
                <p className="quiet">{swaps ? 'Pick what you want from the branch.' : 'Pick a card on either side to talk about it.'}</p>
                <Sleeves of={store.sleeves} coins={coins} busy={busy} onBuy={kind => void deal('sleeves', { kind }, patter.sleeves)} />
              </>
            )}
          </section>
          <YourCards all={mine} pool={pool} width={width} sift={sift} onSift={setSift} hand={least} brings={brings} held={held} quick={quick} on={c => c.copies.filter(x => offer.includes(x.id)).length}
            price={({ low }) => <>{swaps ? <span className="acorns">{gives([low])}</span> : <Coins n={gives([low])} />}<Arrow of={store.signs.copies[low.id]} whose="copy" /></>}
            onPick={(p, e) => { if (swaps) lay(p); else if (e.ctrlKey || e.metaKey) { const one = p.copies.find(c => !going.current.has(`c${c.id}`)); if (one) once(`c${one.id}`, () => sell([one], gives([one]))) } else { setPick({ from: 'mine', name: p.card.name, copy: p.low.id }); remark(store.signs.copies[p.low.id], 'copy', p.low.id) } }} />
        </div>
      )}
      <Huge />
    </div>
  )
}
