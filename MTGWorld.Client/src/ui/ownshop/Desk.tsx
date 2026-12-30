import { type ReactNode, useEffect, useMemo, useState } from 'react'
import { SWAG } from '../../art/swag/index.ts'
import { sought } from '../../cards/binder.ts'
import { Chooser, Mark, setName } from '../../cards/Copies.tsx'
import { type Mine, useCards, useEscape, useMine, useWindow } from '../../cards/hooks.ts'
import { CardSize } from '../../cards/CardSize.tsx'
import { Huge } from '../../cards/Huge.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { useCardSize, widthOf } from '../../cards/size.ts'
import { type Copy, FREE, RARITY, usePlayer } from '../../cards/world.ts'
import { EMBLEMS, PAINT_NAMES, PAINTS, PAPERS, trophyOf } from '../../world/ownshop/look.ts'
import { type Guard, LABELS, type OwnPart, type OwnRate, type OwnShop, rateAt } from '../../world/ownshop/types.ts'
import { GUARDS, LEANS, SHOP_NAMES, standingWord } from '../../world/ownshop/words.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Creature } from '../small/Sprite.tsx'
import { Pic } from '../swag/Pic.tsx'
import { own, ownPart } from './api.ts'
import { Emblem, Paper, Sign } from './Sign.tsx'
import './ownshop.css'

type Tab = 'shelves' | 'looks'

/** Behind the counter with nobody before it: the shelves and their prices, the box, and how the place looks. */
export default function Desk({ with: at, onClose, say }: ScreenProps) {
  const player = usePlayer(), part = ownPart(player), shop = part?.shop, [tab, setTab] = useState<Tab>((at as { tab?: Tab } | undefined)?.tab ?? 'shelves'), [trouble, setTrouble] = useState<string | null>(null), [size, setSize] = useCardSize()
  useEscape(onClose)
  if (!part || !shop) return null
  const go = async (what: Promise<unknown>) => { try { await what; setTrouble(null); return true } catch (e) { setTrouble((e as Error).message); return false } }
  const empty = async () => { const n = shop.till; if (await go(own.till())) say(`${n.toLocaleString('en-US')} ${n === 1 ? 'coin' : 'coins'} out of the box.`) }
  return (
    <div className="sheet shop own-shop desk" role="dialog" aria-label={shop.name}>
      <header>
        <h2>{shop.name}</h2>
        <nav>{(['shelves', 'looks'] as const).map(t => <button key={t} aria-pressed={tab === t} onClick={() => setTab(t)}>{t === 'shelves' ? 'The shelves' : 'The place'}</button>)}</nav>
        <span className="standing" title={`${shop.standing} of 100`}><i style={{ width: `${shop.standing}%` }} /><b>{standingWord(shop.standing)}</b></span>
        {shop.rush ? <span className="rush">A rush for the new set, {shop.rush.minutes} minutes yet</span> : null}
        {tab === 'shelves' ? <CardSize width={size || 130} onSize={setSize} /> : null}
        <span className="grow" />
        <button onClick={() => void empty()} disabled={!shop.till}>Empty the box: <Coins n={shop.till} /></button>
        <Coins n={player!.coins} />
        <button className="close" onClick={onClose}>Close the ledger</button>
      </header>
      {trouble ? <p className="trouble own-trouble">{trouble}</p> : null}
      <Huge />
      {tab === 'shelves' ? <Shelves shop={shop} resale={part.resale} size={size} go={go} /> : <Place shop={shop} part={part} coins={player!.coins} go={go} />}
    </div>
  )
}

type Go = (what: Promise<unknown>) => Promise<boolean>
const gradeOf = (c: Copy) => Math.max(0, (LABELS as readonly string[]).indexOf(c.grade))
const seen = (c: Copy) => c.how === 'bought' || c.how === 'swapped'
/** How a price sits beside the going rate, in the words of the street. */
const feel = (price: number, most: number) => { const k = price / Math.max(1, most); return k <= 0.7 ? 'Very cheap. It will be gone by lunch.' : k <= 0.9 ? 'Cheap. It will sell quickly.' : k <= 1.06 ? 'About what it goes for.' : k <= 1.2 ? 'Rather dear. It may take a while to sell.' : k <= 1.4 ? 'Very dear. People will look, and few will buy.' : 'Far too dear. Nobody will buy it.' }

/** The shelves to the left, the album to the right, and between them one card with its price on a slider beside the going rate. */
function Shelves({ shop, resale, size, go }: { shop: OwnShop; resale: number; size: number; go: Go }) {
  const { pool, values, error } = useCards(), mine = useMine(pool, values), { w, h } = useWindow(), [words, setWords] = useState('')
  const [pick, setPick] = useState<{ name: string; copy: number } | null>(null), [asks, setAsks] = useState<{ copy: number; price: number; label: number } | null>(null), [busy, setBusy] = useState(false)
  // Until the town's own prices have come, a card is taken for what it is worth elsewhere.
  const [rates, setRates] = useState<Record<number, OwnRate>>({}), goes = (c: Copy) => rates[c.id]?.rate ?? c.worth
  useEffect(() => { let live = true; own.rates().then(r => { if (live) setRates(r) }, () => {}); return () => { live = false } }, [])
  const laid = useMemo(() => new Map(shop.shelf.map(x => [x.copy, x])), [shop])
  const atHand = (c: Mine) => c.copies.filter(x => !x.stored).sort((a, b) => goes(b) - goes(a))
  // What the deck uses stays out of it, and so do the lands anybody can have for nothing.
  const spare = useMemo(() => mine.filter(c => !FREE.has(c.name) && atHand(c).length > c.carried && sought(words, c.name, c.card.typeLine, RARITY[c.rarity])).sort((a, b) => b.price - a.price || (a.name < b.name ? -1 : 1)), [mine, words, rates])
  const held = pick && mine.find(c => c.name === pick.name), copy = held?.copies.find(c => c.id === pick!.copy), there = copy && laid.get(copy.id)
  const grade = copy ? gradeOf(copy) : 0, own_ = copy && (asks?.copy === copy.id ? asks : { copy: copy.id, price: there?.price ?? Math.max(1, Math.round(goes(copy) * (seen(copy) ? resale / 100 : 1))), label: there?.label ?? grade })
  const rate = copy && own_ ? rateAt(goes(copy), grade, own_.label) : 0, most = copy && seen(copy) ? Math.max(1, Math.floor((rate * resale) / 100)) : rate, top = Math.max(6, Math.ceil(rate * 1.8))
  const middle = 340, side = Math.floor((w - middle - 90) / 2), columns = Math.max(2, Math.floor((side - 54) / 128)), width = widthOf(size, Math.min(150, Math.floor((side - 54) / columns) - 14), side - 56)
  const set = (more: Partial<{ price: number; label: number }>) => { if (own_) setAsks({ ...own_, ...more }) }
  const run = async (what: Promise<unknown>) => { setBusy(true); const fine = await go(what); setBusy(false); return fine }
  const lay = async () => { if (own_ && await run(own_.label === grade ? own.lay([{ copy: own_.copy, price: own_.price }]) : own.lay([own_])) && !there) { setPick(null); setAsks(null) } }
  /** As many as there is room for, the best first, each for the going rate. */
  const fill = () => run(own.lay(spare.flatMap(c => atHand(c).slice(0, atHand(c).length - c.carried).filter(x => !seen(x) && goes(x) > 0)).sort((a, b) => goes(b) - goes(a)).slice(0, shop.spots - shop.shelf.length).map(x => ({ copy: x.id, price: goes(x) }))))
  if (error) return <p className="trouble">{error}</p>
  if (!pool) return <p className="trouble">Turning up the lamps{'\u2026'}</p>
  return (
    <div className="shop-body" style={{ height: h - 74 }}>
      <section aria-label="On the shelves">
        <h3>On the shelves <small>{shop.shelf.length} of {shop.spots}</small>{shop.shelf.length < shop.spots && spare.length ? <button disabled={busy} onClick={() => void fill()}>Fill them at the going rate</button> : null}</h3>
        <div className="wares planks" style={{ '--row': `${Math.round(width * 1.4) + 58}px` } as React.CSSProperties}>
          {shop.shelf.map(x => {
            const card = pool.byName.get(x.name), c = mine.find(m => m.name === x.name)?.copies.find(o => o.id === x.copy)
            return card ? (
              <button key={x.copy} className={`ware${pick?.copy === x.copy ? ' out' : ''}${x.days >= 4 ? ' dusty' : ''}`} title={x.days >= 4 ? `On the shelf for ${x.days} days. Nobody wants it at this price.` : undefined} onClick={() => { setPick({ name: x.name, copy: x.copy }); setAsks(null) }}>
                <PixelCard card={card} width={width} copy={c} /><Mark of={{ grade: LABELS[x.label], foil: !!c?.foil }} />
                <span className="tag">{x.price}</span>
              </button>
            ) : null
          })}
          {!shop.shelf.length ? <p className="quiet">The shelves are empty. Pick a card from your album to sell.</p> : null}
        </div>
      </section>
      <section className="talk" style={{ width: middle }}>
        {held && copy && own_ ? (
          <>
            <div className="shown small"><PixelCard card={held.card} width={210} copy={copy} /><Mark of={{ grade: LABELS[own_.label], foil: copy.foil }} /></div>
            {!there ? <Chooser copies={atHand(held)} chosen={copy.id} onChoose={id => { setPick({ name: held.name, copy: id }); setAsks(null) }} /> : null}
            <div className="pricing">
              <output>{own_.price}</output>
              <div className="slide">
                <i className="going" style={{ left: `${((Math.min(top, most) - 1) / (top - 1)) * 100}%` }}><b>{seen(copy) ? 'the most they\u2019ll give' : 'going rate'} {most}</b></i>
                <input type="range" min={1} max={top} value={Math.min(top, own_.price)} aria-label="Price" onChange={e => set({ price: Number(e.target.value) })} />
              </div>
              <p>{feel(own_.price, most)}</p>
              {rates[copy.id]?.why ? <p className={`own-lean ${rates[copy.id].percent > 100 ? 'more' : 'less'}`}>{LEANS[rates[copy.id].why!]}</p> : null}
            </div>
            {seen(copy) ? <p className="quiet">You bought this one in a shop, and people know what it cost there.</p> : null}
            {grade ? (
              <label className="label">The label says <select value={own_.label} onChange={e => { const label = Number(e.target.value); set({ label, price: Math.max(1, Math.round((own_.price / Math.max(1, rate)) * rateAt(goes(copy), grade, label))) }) }}>{LABELS.slice(0, grade + 1).map((l, i) => <option key={l} value={i}>{l}</option>)}</select></label>
            ) : null}
            {own_.label < grade ? <p className="fib">It is {LABELS[grade]}. Somebody will notice, sooner or later.</p> : null}
            <button className="go" disabled={busy || (!there && shop.shelf.length >= shop.spots) || (!!there && there.price === own_.price && there.label === own_.label)} onClick={() => void lay()}>{there ? 'Write a new tag' : shop.shelf.length >= shop.spots ? 'The shelves are full' : 'Put it on the shelf'}</button>
            {there ? <button disabled={busy} onClick={() => void run(own.take([copy.id])).then(() => setPick(null))}>Take it home again</button> : null}
            <p className="quiet">{setName(pool, copy.set)}. {there ? (there.days ? `Here for ${there.days} ${there.days === 1 ? 'day' : 'days'}.` : 'New on the shelf.') : ''}</p>
          </>
        ) : (
          <div className="ledger">
            <Emblem n={shop.emblem} k={9} />
            <p>{shop.sales ? <>{shop.sales.toLocaleString('en-US')} {shop.sales === 1 ? 'card' : 'cards'} sold, for <Coins n={shop.earned} /> in all.</> : 'Nothing sold yet. The first one is the hardest.'}</p>
            <p className="quiet">Pick a card on either side to put a price on it. While you are out, customers pay the asking price into the box. Stand behind the counter yourself, and they will haggle with you.</p>
          </div>
        )}
      </section>
      <section aria-label="Your album">
        <h3>Your album <input type="search" placeholder="Find" value={words} onChange={e => setWords(e.target.value)} /></h3>
        <div className="wares">
          {spare.map(c => {
            const x = atHand(c)[0]
            return (
              <button key={c.name} className={`ware${held === c && !there ? ' out' : ''}`} onClick={() => { setPick({ name: c.name, copy: x.id }); setAsks(null) }}>
                <PixelCard card={c.card} width={width} copy={x} /><Mark of={x} />
                {atHand(c).length - c.carried > 1 ? <span className="times">{'\u00d7'}{atHand(c).length - c.carried}</span> : null}
                <span className="price"><Coins n={goes(x)} /></span>
              </button>
            )
          })}
          {!spare.length ? <p className="quiet">{words ? 'Nothing like that.' : 'Nothing to spare. Your deck needs the rest.'}</p> : null}
        </div>
      </section>
    </div>
  )
}

/** The sign, the paper, what lies on the counter and hangs on the wall, one shelf more, and somebody to keep an eye on it all. */
function Place({ shop, part, coins, go }: { shop: OwnShop; part: OwnPart; coins: number; go: Go }) {
  const player = usePlayer(), { h } = useWindow(), [name, setName_] = useState(shop.name), [busy, setBusy] = useState(false)
  const mats = ((player?.parts?.things as { swag: { key: string; count: number }[] } | undefined)?.swag ?? []).flatMap(s => { const mat = SWAG.mats.find(m => m.key === s.key); return mat ? [mat] : [] })
  const put = async (more: Partial<OwnShop>) => { const { emblem, paint, paper, mat, trophies } = shop; setBusy(true); const fine = await go(own.furnish({ name, emblem, paint, paper, mat, trophies, ...more })); setBusy(false); return fine }
  const fit = async (what: string) => { setBusy(true); await go(own.fit(what)); setBusy(false) }
  const group = (title: string, body: ReactNode, about?: string) => <section><h3>{title}</h3>{about ? <p className="quiet">{about}</p> : null}<div className="own-choices">{body}</div></section>
  const buy = (what: string, cost: number, label: string, about: string, picture?: ReactNode) => (
    <div className="fitting" key={what}>{picture}<div><b>{label}</b><p>{about}</p>{shop.guards.includes(what as Guard) ? <span className="has">{what === 'lock' ? 'On the window' : 'On duty'}</span> : <button disabled={busy || coins < cost} onClick={() => void fit(what)}><Coins n={cost} /></button>}</div></div>
  )
  return (
    <div className="own-place" style={{ height: h - 74 }}>
      <div className="over-door">
        <Sign name={name} emblem={shop.emblem} paint={shop.paint} />
        <label>Name <input value={name} maxLength={24} onChange={e => setName_(e.target.value)} onKeyDown={e => { if (e.key === 'Enter') void put({}) }} /></label>
        <button disabled={busy || !name.trim() || name === shop.name} onClick={() => void put({})}>Paint it on</button>
        <button onClick={() => setName_(SHOP_NAMES[(SHOP_NAMES.indexOf(name as never) + 1) % SHOP_NAMES.length])}>Something else</button>
      </div>
      <div className="columns">
        {group('On the sign', <>
          {EMBLEMS.map((e, i) => <button key={e} className="swatch" title={e} aria-label={e} aria-pressed={shop.emblem === i} disabled={busy} onClick={() => void put({ emblem: i })}><Emblem n={i} k={4} /></button>)}
          {PAINTS.map((c, i) => <button key={c} className="swatch" title={PAINT_NAMES[i]} aria-label={PAINT_NAMES[i]} aria-pressed={shop.paint === i} disabled={busy} style={{ background: c }} onClick={() => void put({ paint: i })} />)}
        </>)}
        {group('Wallpaper', PAPERS.map((p, i) => <button key={p.name} className="paper-choice" aria-pressed={shop.paper === i} disabled={busy} onClick={() => void put({ paper: i })}><Paper n={i} />{p.name}</button>))}
        {group('On the counter', mats.length ? <>
          <button className="mat-choice" aria-pressed={!shop.mat} disabled={busy} onClick={() => void put({ mat: null })}>Bare wood</button>
          {mats.map(m => <button key={m.key} className="mat-choice" aria-pressed={shop.mat === m.key} title={m.name} disabled={busy} onClick={() => void put({ mat: m.key })}><Pic kind="mats" of={m.key} width={132} /></button>)}
        </> : <p className="quiet">A playmat would look well here. The Swag Stand has some, and so do people who lose to you.</p>)}
        {group(`On the wall, ${shop.trophies.length} of 4`, part.won.length ? part.won.flatMap(key => {
          const t = trophyOf(key), on = shop.trophies.includes(key)
          return t ? [<button key={key} className="trophy" title={t.about} aria-pressed={on} disabled={busy || (!on && shop.trophies.length >= 4)} onClick={() => void put({ trophies: on ? shop.trophies.filter(x => x !== key) : [...shop.trophies, key] })}><Creature look={t.look} k={2} still /><small>{t.name}</small></button>] : []
        }) : <p className="quiet">Four empty nails. Beat a guardian, or whoever is at the bottom of a dungeon, and hang them there.</p>, shop.charm ? `It brings in ${shop.charm}% more people.` : undefined)}
        {group('Against burglars', (Object.keys(GUARDS) as Guard[]).map(g => buy(g, part.guarding[g], GUARDS[g].name, GUARDS[g].about)))}
        {group('Shelves', part.shelving === null ? <p className="quiet">Three shelves, and no wall left to put a fourth on.</p> : buy('case', part.shelving, 'One more shelf', 'Room for twelve more cards.'))}
      </div>
    </div>
  )
}
