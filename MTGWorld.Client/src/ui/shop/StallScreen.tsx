import { type ReactNode, useEffect, useRef, useState } from 'react'
import type { Pool } from '@duel/decks/pool'
import { Mark, setName } from '../../cards/Copies.tsx'
import { useCards, useEscape, useMine } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { usePlayer } from '../../cards/world.ts'
import type { Stall } from '../../world/shops/uses.ts'
import { known } from '../../world/crowd.ts'
import { CABINET } from '../../world/trade/words.ts'
import { Keeper, Portrait } from './Keeper.tsx'
import { act, type Answer, type Deed, type Doubt, enter, slips, type Store, type Won } from './stores.ts'
import './shop.css'

/** What each stall is given: where it is, the store, all the cards there are, and how to do something, which answers null where the store said no. */
interface Bench { at: Stall; store: Store; pool: Pool; coins: number; busy: boolean; say(text: string): void; go(deed: Deed, what: object): Promise<Answer | null>; onClose(): void }
const wait = (ms: number) => new Promise(f => setTimeout(f, ms))

const Cards = ({ of, pool, width = 150 }: { of: Won[]; pool: Pool; width?: number }) => (
  <div className="haul" ref={evenly}>{of.map((c, i) => { const card = pool.byName.get(c.name); return card ? <div key={c.copy} className="ware" style={{ animationDelay: `${i * 70}ms` }}><PixelCard card={card} width={width} offered={c.set} but={c.copy} />{c.foil ? <Mark of={{ grade: 'Mint', foil: true }} /> : null}</div> : null })}</div>
)

/** Three cards on the block, and four people who want them too. */
function Auction({ at, store, pool, coins, busy, say, go }: Bench) {
  const [on, setOn] = useState(() => Math.max(0, store.lots.findIndex(l => l.won === null)))
  // What has been called out so far, while the rest is still being said.
  const [called, setCalled] = useState<{ who: number; bid: number } | null>(null), [calling, setCalling] = useState(false)
  const alive = useRef(true), { color = 4, figure = 0 } = usePlayer() ?? {}
  useEffect(() => { alive.current = true; return () => { alive.current = false } }, [])
  const lot = store.lots[on], card = lot && pool.byName.get(lot.name), bidders = [0, 1, 2, 3].map(i => at.folk[i] ?? { name: ['Wells', 'Marrow', 'Pike', 'Osbert'][i], region: (at.land + i * 2 + 1) % 9, variant: known('white', 'm', 'middle', (at.shop * 5 + i * 7) % 40) }), names = bidders.map(b => b.name)
  if (!lot || !card) return <p className="trouble">The easels are empty today.</p>
  const leader = called ? called.who : lot.leader, bid = called ? called.bid : lot.bid, step = Math.max(1, Math.floor(lot.worth / 20)), over = lot.won !== null && !calling
  const move = async (much: number | null) => {
    setCalling(true)
    if (much) { setCalled({ who: -1, bid: much }); say(`I have ${much}! ${much} from the traveler!`) }
    const a = await go('bid', { lot: on, bid: much })
    if (a) {
      // One after the other, as they put their paddles up.
      for (const s of a.said!.slice(-6)) { await wait(750); if (!alive.current) return; setCalled(s); say(`${s.bid}, from ${names[s.who]}!`) }
      await wait(a.said!.length ? 500 : 900)
      if (!alive.current) return
      const l = a.store.lots[on]
      if (l.won) say(`Going once. Going twice. Sold, to the traveler, for ${l.bid}!`)
      else if (l.won === false) say(l.leader === null ? 'No bids? Back in the crate with it.' : `Sold, to ${names[l.leader]}, for ${l.bid}. Dry your eyes.`)
      else if (l.leader !== null) say(`${l.bid} from ${names[l.leader]}. Do I hear ${l.next}?`)
    }
    setCalled(null); setCalling(false)
  }
  return (
    <>
      <div className="easels">
        {store.lots.map((l, i) => { const c = pool.byName.get(l.name); return c ? (
          <button key={i} className={`ware easel${i === on ? ' out' : ''}${l.won !== null ? ' used' : ''}`} disabled={calling} onClick={() => { setOn(i); say(l.won === null ? `Lot ${i + 1}: ${l.name}. We open at ${l.leader === null ? l.next : l.bid}.` : 'That one is gone.') }}>
            <PixelCard card={c} width={i === on ? 214 : 150} offered={l.won ? undefined : l.set} />{l.foil ? <Mark of={{ grade: 'Mint', foil: true }} /> : null}
            <span className="lot">{l.won ? 'Yours' : l.won === false ? 'Sold' : `Lot ${i + 1}`}</span>
          </button>
        ) : null })}
      </div>
      <div className="bidders">
        {bidders.map((b, i) => <figure key={i} className={leader === i ? 'high' : ''}><span className="paddle">{leader === i ? bid : i + 1}</span><Portrait look="villager" region={b.region} variant={b.variant} k={2} /><figcaption>{b.name}</figcaption></figure>)}
        <figure className={`you${leader === -1 ? ' high' : ''}`}><span className="paddle">{leader === -1 ? bid : 5}</span><Portrait look="hero" region={color} variant={figure} k={2} /><figcaption>You</figcaption></figure>
      </div>
      <div className="calls">
        <p>{setName(pool, lot.set)}, mint{lot.foil ? ', foil' : ''}. Usually <Coins n={lot.worth} />. {over ? '' : leader === null ? 'No bids yet.' : <>The bid is at <Coins n={bid} />.</>}</p>
        {over ? null : (
          <div className="moves">
            <button className="go" disabled={busy || calling || lot.next > coins} onClick={() => void move(lot.next)}>Bid <Coins n={lot.next} /></button>
            <button disabled={busy || calling || lot.next + step * 3 > coins} onClick={() => void move(lot.next + step * 3)}>Bid <Coins n={lot.next + step * 3} /></button>
            <button disabled={busy || calling} onClick={() => void move(null)}>Let it go</button>
          </div>
        )}
      </div>
    </>
  )
}

/** Six cards that look a good deal better than they cost. */
function Tray({ store, pool, coins, busy, say, go }: Bench) {
  const [on, setOn] = useState<number | null>(null), [got, setGot] = useState<{ card: Won; fake: boolean; of: Doubt } | null>(null)
  // The very copy, flaws and all: whoever has an eye for it can tell before they pay.
  const one = store.tray.find(t => t.id === on), seen = got?.of ?? one, card = seen && pool.byName.get(seen.name)
  return (
    <div className="tray">
      <div className="spill">
        {store.tray.map((t, i) => { const c = pool.byName.get(t.name); return c ? <button key={t.id} className={`ware${on === t.id ? ' out' : ''}`} style={{ rotate: `${((i * 37) % 13) - 6}deg` }} onClick={() => { setOn(t.id); setGot(null); say(['Is that one real? I was told so. I didn\u2019t like to ask twice.', 'The gentleman who left it was running at the time.', 'Have a good look at the picture and the lettering. That\u2019s where the fakes go wrong.', 'It\u2019s a fine card, if it\u2019s real. I can\u2019t promise that it is.'][i % 4]) }}><PixelCard card={c} width={150} copy={t} offered={t.set} /><span className="price"><Coins n={t.price} /></span></button> : null })}
        {!store.tray.length ? <p className="quiet">The tray is empty. There will be more cards in it tomorrow.</p> : null}
      </div>
      <div className="verdict">
        {card ? <div className={`shown small${got ? (got.fake ? ' fake' : ' real') : ''}`}><PixelCard card={card} width={300} copy={seen} offered={got || !one ? undefined : one.set} />{got ? <span className="stamp">{got.fake ? 'Fake' : 'Real'}</span> : null}</div> : <p className="quiet">About half of these cards are fakes. Nobody here will tell you which, so look closely at each before you buy.</p>}
        {got ? <p>{got.fake ? 'It\u2019s a fake: in the daylight the back is the wrong brown. No shop will buy it from you.' : 'You look at it in the daylight, and it\u2019s real!'}</p>
          : one ? <button className="go" disabled={busy || one.price > coins} onClick={async () => { const a = await go('tray', { id: one.id }); if (a?.cards) { setGot({ card: a.cards[0], fake: !!a.fake, of: one }); say(a.fake ? 'No refunds. It\u2019s on the sign.' : 'See? I told you that one was real. Well, I told you nothing. But it is.') } }}>Take it for <Coins n={one.price} /></button> : null}
      </div>
    </div>
  )
}

const PIPS: Record<number, number[]> = { 1: [4], 2: [0, 8], 3: [0, 4, 8], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8] }
const Die = ({ n, dark, rolling, picked, onClick }: { n: number; dark?: boolean; rolling?: boolean; picked?: boolean; onClick?: () => void }) => (
  <button className={`die${dark ? ' dark' : ''}${rolling ? ' rolling' : ''}${picked ? ' picked' : ''}`} disabled={!onClick} aria-label={`A ${n}`} aria-pressed={onClick ? !!picked : undefined} onClick={onClick}>{Array.from({ length: 9 }, (_, i) => <i key={i} className={PIPS[n].includes(i) ? 'pip' : ''} />)}</button>
)
/** Two dice each. The higher sum wins, and the keeper wins ties; but the player may throw one of theirs again. */
function Dice({ at, store, pool, coins, busy, say, go }: Bench) {
  const [again, setAgain] = useState<number | null>(null), [end, setEnd] = useState<Answer | null>(null), [rolling, setRolling] = useState(false)
  const now = store.dice!.now, yours = end?.yours ?? now?.yours, theirs = end?.theirs
  const roll = async (what: object) => {
    setRolling(true); setEnd(null)
    const [a] = await Promise.all([go('dice', what), wait(650)])
    setRolling(false)
    if (!a) return
    if (a.theirs) { setEnd(a); setAgain(null); const [y, t] = [a.yours!, a.theirs].map(d => d[0] + d[1]); say(a.won ? `${y} to my ${t}! Take it! TAKE IT! Best out of three?` : y === t ? `You threw ${y}, I threw ${t}! On a tie, I win! House rule!` : `My ${t} beats your ${y}! HA! I keep your coins!`) }
    else { const y = a.yours![0] + a.yours![1]; say(y >= 10 ? `${y}! Good throw! Leave them, or throw one again?` : `${y}! Want to throw one of them again? Or is it my turn?`) }
  }
  return (
    <div className="anvil">
      <div className="throws">
        <div><h4>Yours</h4><div className="pair">{(yours ?? [6, 6]).map((n, i) => <Die key={i} n={n} rolling={rolling && (!now || again === i)} picked={again === i} onClick={now && !end && !rolling ? () => setAgain(again === i ? null : i) : undefined} />)}</div></div>
        <div className={theirs ? '' : 'waiting'}><h4>{at.keeper.split(' ')[0]}’s</h4><div className="pair">{(theirs ?? [1, 1]).map((n, i) => <Die key={i} n={n} dark rolling={rolling && !!now} />)}</div></div>
      </div>
      {now && !end ? (
        <div className="calls"><p>{again === null ? 'Click a die to throw it once more, or let them lie.' : 'That one goes again.'}</p>
          <div className="moves"><button className="go" disabled={busy || rolling} onClick={() => void roll({ again })}>{again === null ? 'Let them lie' : 'Throw it again'}</button></div></div>
      ) : (
        <div className="calls">
          {end?.cards?.length ? <Cards of={end.cards} pool={pool} width={end.cards.length > 5 ? 112 : 160} /> : <p>Pick a prize and stake coins on it. You both throw two dice, and the higher total wins. You may throw one of yours again. {at.keeper.split(' ')[0]} wins ties.</p>}
          <div className="moves">{store.dice!.prizes.map(p => <button key={p.key} className={p.key === 'pack' ? 'go' : ''} disabled={busy || rolling || p.stake > coins} onClick={() => void roll({ prize: p.key })}>Stake <Coins n={p.stake} /> for {p.name}</button>)}</div>
        </div>
      )}
    </div>
  )
}

/** The machine looks at a card, and says a number. */
function Grade({ store, pool, coins, busy, say, go }: Bench) {
  const { values } = useCards(), all = useMine(pool, values), graded = slips(usePlayer()), [on, setOn] = useState<number | null>(null), [told, setTold] = useState<Answer | null>(null), [looking, setLooking] = useState(false)
  const copies = all.flatMap(c => c.copies.filter(x => !x.stored).map(x => ({ c, x }))).sort((a, b) => b.c.price - a.c.price || a.x.wear - b.x.wear), one = copies.find(o => o.x.id === on), score = one && graded[one.x.id]
  return (
    <div className="tray">
      <div className="spill rows">
        {copies.slice(0, 120).map(({ c, x }) => <button key={x.id} className={`ware${on === x.id ? ' out' : ''}`} onClick={() => { setOn(x.id); setTold(null) }}><PixelCard card={c.card} width={112} /><Mark of={x} />{graded[x.id] ? <span className="slip">{graded[x.id]}</span> : null}</button>)}
      </div>
      <div className="verdict">
        {one ? <div className={`slab${looking ? ' looking' : ''}`}><header>{score ? <><b>{score}</b><span>{score >= 9 ? 'Pristine' : score >= 7 ? 'Presentable' : score >= 4 ? 'Beloved' : 'Survived'}</span></> : told?.fake ? <><b>?</b><span>Not a card</span></> : <><b>–</b><span>Ungraded</span></>}</header><PixelCard card={one.c.card} width={214} /></div> : <p className="quiet">Lay a card under the lens. For one graded nine or better the machine pays well.</p>}
        {one && !score && !told ? <button className="go" disabled={busy || looking || store.slip > coins} onClick={async () => {
          setLooking(true); say('SCANNING. PLEASE HOLD YOUR BREATH. THANK YOU. YOU MAY BREATHE NOW.')
          const [a] = await Promise.all([go('grade', { id: one.x.id }), wait(1300)])
          setLooking(false)
          if (a) { setTold(a); say(a.fake ? 'THIS IS A DRAWING OF A CARD. IT IS A GOOD DRAWING. FIVE COINS.' : a.score! >= 9 ? `${a.score}. I HAVE RUN OUT OF FAULTS TO LIST.` : a.score! >= 6 ? `${a.score}. THIS CARD HAS BEEN PLAYED A GOOD DEAL. IT SHOWS.` : `${a.score}. THIS CARD IS IN A BAD WAY. DID A DOG HAVE IT?`) }
        }}>Grade it for <Coins n={store.slip} /></button> : null}
      </div>
    </div>
  )
}

/** Coins go in, and something comes out. */
function Mystery({ store, pool, coins, busy, say, go }: Bench) {
  const [got, setGot] = useState<Answer | null>(null), [n, setN] = useState(0), [pulling, setPulling] = useState(false)
  return (
    <div className="mystery">
      <div className={`slot${pulling ? ' pulling' : ''}`}>
        <div className="mark">?</div>
        <div className="flap" key={n}>{got && !pulling ? got.cards?.length ? <Cards of={got.cards} pool={pool} width={190} /> : got.coins ? <p className="odd"><Coins n={got.coins} /></p> : <p className="odd">{got.odd}</p> : null}</div>
      </div>
      <div className="calls"><p>You get a card, or some of your coins back, or something else. There’s no telling which.</p>
        <div className="moves"><button className="go" disabled={busy || pulling || store.mystery > coins} onClick={async () => {
          setPulling(true); setGot(null)
          const [a] = await Promise.all([go('mystery', {}), wait(900)])
          setPulling(false)
          if (a) { setGot(a); setN(n + 1); say(a.cards?.length ? 'CONGRATULATIONS. IT IS A CARD. THEY ARE ALL CARDS. EXCEPT WHEN THEY ARE NOT.' : a.coins ? 'NO CARD THIS TIME. THE SLOT GIVES YOU SOME OF YOUR COINS BACK.' : `YOU HAVE WON ${a.odd!.toUpperCase()}.`) }
        }}>Pull for <Coins n={store.mystery} /></button></div></div>
    </div>
  )
}

/** One card behind glass: not for sale, until the keeper relents. */
function Cabinet({ at, store, pool, coins, busy, say, go }: Bench) {
  const g = store.glass, card = g && pool.byName.get(g.name), [asked, setAsked] = useState(0), loud = (s: string) => (at.land === 8 ? s.toUpperCase() : s), n = at.shop + at.day
  useEffect(() => { say(loud(!g || g.sold ? CABINET.gone[n % CABINET.gone.length] : g.price !== null ? CABINET.sale[n % CABINET.sale.length] : CABINET.not[0])) }, [])
  return (
    <div className="glass-case">
      <div className={`pane${g && !g.sold ? '' : ' empty'}`}>{g && card && !g.sold ? <><PixelCard card={card} width={250} offered={g.set} /><Mark of={{ grade: 'Mint', foil: g.foil }} /></> : null}<i className="cushion" /></div>
      <div className="calls">
        {g && !g.sold ? <p>{setName(pool, g.set)}, mint{g.foil ? ', and it shines' : ''}.</p> : <p>There will be another in a few days.</p>}
        <div className="moves">
          {!g || g.sold ? null : g.price !== null
            ? <button className="go" disabled={busy || g.price > coins} onClick={async () => { if (await go('cabinet', { price: g.price, copies: [] })) say(loud(CABINET.sold[n % CABINET.sold.length])) }}>{g.price > coins ? <>It would be <Coins n={g.price} /></> : <>Buy it for <Coins n={g.price} /></>}</button>
            : <button className="go" onClick={() => { say(loud(CABINET.not[1 + (asked % (CABINET.not.length - 1))])); setAsked(asked + 1) }}>Ask anyway</button>}
        </div>
      </div>
    </div>
  )
}

const WAYS: Record<Stall['way'], { title: string; bench: (b: Bench) => ReactNode; says: string }> = {
  auction: { title: 'The auction', bench: Auction, says: 'Welcome, welcome, mind the wet patch! Three lots today. Paddles up when you mean it.' },
  tray: { title: 'The doubtful tray', bench: Tray, says: 'These cards are a third of the usual price, because some of them are fakes. I couldn\u2019t say which.' },
  dice: { title: 'The dice anvil', bench: Dice, says: 'Throw dice with me! Beat my total, and you win a pack! Which one are we throwing for?' },
  grade: { title: 'The grading booth', bench: Grade, says: 'PLACE CARD UNDER LENS. REMOVE THUMB. THAT IS YOUR THUMB.' },
  cabinet: { title: 'The glass cabinet', bench: Cabinet, says: '\u2026' },
  mystery: { title: 'The mystery slot', bench: Mystery, says: 'IT IS A MYSTERY. I STOCKED IT AND I DO NOT KNOW.' },
}

export function StallScreen({ with: at, onClose }: { with: Stall; onClose: () => void }) {
  const { pool, error } = useCards(), player = usePlayer(), way = WAYS[at.way], Bench = way.bench
  const [store, setStore] = useState<Store | null>(null), [says, setSays] = useState(way.says), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null)
  useEscape(onClose)
  useEffect(() => { let live = true; enter(at).then(s => { if (live) setStore(s) }, e => { if (live) setTrouble((e as Error).message) }); return () => { live = false } }, [at])
  const go: Bench['go'] = async (deed, what) => {
    setBusy(true)
    try { const a = await act(at.shop, deed, { where: at.name, ...what }); setStore(a.store); return a } catch (e) { setSays((e as Error).message); return null } finally { setBusy(false) }
  }
  return (
    <div className={`sheet store stall land-${at.land} way-${at.way}`} role="dialog" aria-label={way.title}>
      <header><h2>{way.title}</h2><span className="quiet">{at.name}</span><span className="grow" /><Coins n={player?.coins ?? 0} /><button className="close" onClick={onClose}>Walk away</button></header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !store ? <p className="trouble">One moment…</p> : (
        <div className="stall-body">
          <Keeper look={at.way === 'auction' ? 'auctioneer' : at.look} land={at.land} name={at.way === 'auction' ? 'The auctioneer' : at.keeper} says={says} />
          <Bench at={at} store={store} pool={pool} coins={player?.coins ?? 0} busy={busy} say={setSays} go={go} onClose={onClose} />
        </div>
      )}
      <Huge />
    </div>
  )
}
