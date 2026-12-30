import { useCallback, useEffect, useMemo, useState } from 'react'
import { CardSize } from '../../cards/CardSize.tsx'
import { Mark, setName } from '../../cards/Copies.tsx'
import { useCards, useMine, useWindow } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { PixelCard } from '../../cards/PixelCard.tsx'
import type { Pile } from '../../cards/shelf.ts'
import { useCardSize, widthOf } from '../../cards/size.ts'
import { ask, type Copy, keep, mine as path, type Player } from '../../cards/world.ts'
import { type Trading, tradersOf } from '../../world/systems/traders.ts'
import { filled, type Nature, SHUT, TALK } from '../../world/trade/traders.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Keeper } from './Keeper.tsx'
import { useSift, YourCards } from './YourCards.tsx'
import './shop.css'

interface Held { id: number; name: string; set: string; foil: boolean; wear: number; grade: string; worth: number }
interface Piles { theirs: number[]; yours: number[] }
/** Somebody with a binder as the server tells of them (Traders.cs). */
interface Told { nature: Nature; wants: string; done: boolean; left: number; deals: number; binder: Held[]; wanted: number[]; pitch: Piles | null }
interface Answer { player: Player; trader: Told; said: 'deal' | 'much' | 'close' | 'short' | 'far' | 'gone'; add: number | null; drop: number | null; got: number[] | null }
/** Something they have said would do, which one button lays out: a trade of their own, or a card more on top of the player's, which is off once that is changed. */
interface Idea { label: string; piles: Piles; whole?: boolean }

/** As the server has it: so many of theirs in one trade, and so many of the player's. */
const MOST = { theirs: 3, yours: 4 }
const any = <T,>(of: T[]): T => of[Math.floor(Math.random() * of.length)]
const both = (names: string[]) => names.join(' and ')

/** Trading with somebody who has a binder: their cards to the left, the player's to the right, and what is offered between. No coin changes hands. */
export function TraderScreen({ with: at, onClose, game }: ScreenProps) {
  const { who, name, look, region, variant, day } = at as Trading, { pool, values, error } = useCards(), mine = useMine(pool, values), { w, h } = useWindow()
  const [told, setTold] = useState<Told | null>(null), [says, setSays] = useState(''), [on, setOn] = useState<Piles>({ theirs: [], yours: [] }), [idea, setIdea] = useState<Idea | null>(null), [got, setGot] = useState<number[]>([])
  const [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null), [size, setSize] = useCardSize(), [sift, setSift] = useSift()
  useEffect(() => {
    let live = true
    ask<Told>(path(`/traders/${who}?day=${day}`)).then(t => {
      if (!live) return
      setTold(t)
      setSays(t.done ? SHUT : any(TALK[t.nature][t.deals ? 'again' : 'hello']))
      if (t.done) tradersOf(game.sim).finish(game.sim, who)
    }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [who, day, game])

  const wanted = useMemo(() => new Set(told?.wanted), [told]), worth = useCallback((c: Copy) => c.worth, [])
  /** Those that can be traded at all, the ones worth least first. */
  const hand = useCallback((copies: Copy[]) => copies.filter(c => !c.stored && c.worth > 0).sort((a, b) => a.worth - b.worth || b.wear - a.wear), [])
  const copies = useMemo(() => new Map(mine.flatMap(c => c.copies.map(x => [x.id, { c, x }] as const))), [mine])
  const theirs = on.theirs.flatMap(id => told?.binder.filter(b => b.id === id) ?? []), yours = on.yours.flatMap(id => copies.get(id) ?? []), sum = (of: { worth: number }[]) => of.reduce((n, c) => n + c.worth, 0)
  const words = told && TALK[told.nature], nameOf = (id: number | null) => (id === null ? '' : copies.get(id)?.c.name ?? 'that card')

  // What they suggest themselves is said a moment after the greeting, and once.
  const pitch = told?.pitch, ready = !!words && mine.length > 0
  useEffect(() => {
    if (!pitch || !ready || !told) return
    const names = { theirs: both(pitch.theirs.map(id => told.binder.find(b => b.id === id)!.name)), yours: both(pitch.yours.map(id => copies.get(id)?.c.name ?? 'that card')) }
    setIdea({ label: 'Lay out that trade', piles: pitch, whole: true })
    const t = setTimeout(() => setSays(s => (Object.values(TALK[told.nature]).slice(0, 2).some(l => l.includes(s)) ? filled(any(TALK[told.nature].pitch), names) : s)), 3400)
    return () => clearTimeout(t)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [pitch, ready])

  const change = (to: Piles) => { setOn(to); setIdea(i => (i?.whole ? i : null)) }
  const take = (b: Held) => {
    if (told!.done) return
    if (on.theirs.includes(b.id)) change({ ...on, theirs: on.theirs.filter(id => id !== b.id) })
    else if (on.theirs.length >= MOST.theirs) setSays('Three of my cards at the most, please.')
    else change({ ...on, theirs: [...on.theirs, b.id] })
  }
  /** Lays another copy of a card down, or takes them all back if there are no more to spare. */
  const lay = ({ card: c, copies: some }: Pile) => {
    if (told!.done) return
    const free = hand(c.copies), lies = free.filter(x => on.yours.includes(x.id)), next = some.find(x => !on.yours.includes(x.id)), spare = c.copies.filter(x => !x.stored).length - c.carried
    if (!next || lies.length >= spare) { if (lies.length) change({ ...on, yours: on.yours.filter(id => !lies.some(x => x.id === id)) }); else setSays(`Your deck needs ${c.name}. Take it out of the deck first, and then you can offer it.`); return }
    if (on.yours.length >= MOST.yours) { setSays('Four of your cards at the most, please.'); return }
    change({ ...on, yours: [...on.yours, next.id] })
  }
  const offer = async () => {
    setBusy(true)
    try {
      const a = await ask<Answer>(path(`/traders/${who}`), 'POST', { ...on, name }), talk = TALK[a.trader.nature], card = nameOf(a.add ?? a.drop)
      keep(a.player); setTold(a.trader); setIdea(null)
      if (a.said === 'deal') { setGot(a.got ?? []); setOn({ theirs: [], yours: [] }) }
      if (a.said === 'much') setOn({ ...on, yours: on.yours.filter(id => id !== a.drop) })
      if (a.add !== null) setIdea({ label: `Add ${card}`, piles: { ...on, yours: [...on.yours, a.add] } })
      if (a.trader.done) tradersOf(game.sim).finish(game.sim, who)
      setSays(`${filled(any(talk[a.said]), { card })}${a.add !== null ? ` ${filled(any(talk.add), { card })}` : ''}`)
    } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }

  const middle = 360, side = Math.floor((w - middle - 90) / 2), inner = side - 54, columns = Math.max(2, Math.floor(inner / 146)), width = widthOf(size, Math.min(170, Math.floor(inner / columns) - 14), side - 56)
  const pile = (key: keyof Piles, title: string, of: { id: number; draw: React.ReactNode; name: string; worth: number }[]) => (
    <figure>
      <figcaption>{title}<small>{of.length ? `Worth ${sum(of)}` : '\u00a0'}</small></figcaption>
      <div className="heap">
        {of.map((c, i) => <button key={c.id} style={{ left: 6 + i * 21, top: 6 + i * 19 }} title={`Take back ${c.name}`} aria-label={`Take back ${c.name}`} onClick={() => change({ ...on, [key]: on[key].filter(id => id !== c.id) })}>{c.draw}</button>)}
        {!of.length ? <span className="quiet">Nothing yet</span> : null}
      </div>
    </figure>
  )
  return (
    <div className="sheet shop store trader" role="dialog" aria-label={`Trading with ${name}`}>
      <header>
        <h2>Trading with {name}</h2>
        {told ? <CardSize width={width} onSize={setSize} /> : null}
        <span className="quiet">Cards for cards. No coins.</span>
        <span className="grow" />
        <button className="close" onClick={onClose}>Say goodbye</button>
      </header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !told ? <p className="trouble">{name} opens the binder…</p> : (
        <div className="shop-body" style={{ height: h - 74 }}>
          <section aria-label="Their binder">
            <h3>{name}’s binder</h3>
            <div className={`wares goods${told.done ? ' shut' : ''}`}>
              {told.binder.map(b => {
                const card = pool.byName.get(b.name)
                return card ? (
                  <button key={b.id} className={`ware${on.theirs.includes(b.id) ? ' out' : ''}`} aria-pressed={on.theirs.includes(b.id)} disabled={told.done} title={`${b.grade}${b.foil ? ' foil' : ''}, ${setName(pool, b.set)}`} onClick={() => take(b)}>
                    <PixelCard card={card} width={width} copy={b} offered={b.set} /><Mark of={b} /><span className="price">Worth {b.worth}</span>
                  </button>
                ) : null
              })}
            </div>
          </section>
          <section className="talk" style={{ width: middle }}>
            <Keeper look={look} land={region} variant={variant} name={name} says={says} />
            <p className="after">Wants <b>{told.wants}</b>. Yours have a <i className="after-it">♥</i>.</p>
            {got.length ? (
              <div className="piles got">
                <figure><figcaption>Yours now</figcaption><div className="row">{got.flatMap(id => copies.get(id) ?? []).map(({ c, x }) => <span key={x.id} className="shown small"><PixelCard card={c.card} width={got.length > 2 ? 104 : 142} copy={x} /><Mark of={x} /></span>)}</div></figure>
              </div>
            ) : (
              <div className="piles">
                {pile('theirs', 'You get', theirs.map(b => ({ ...b, draw: <PixelCard card={pool.byName.get(b.name)!} width={92} copy={b} offered={b.set} /> })))}
                {pile('yours', 'You give', yours.map(({ c, x }) => ({ id: x.id, name: c.name, worth: x.worth, draw: <PixelCard card={c.card} width={92} copy={x} /> })))}
              </div>
            )}
            {told.done ? <button className="go" onClick={onClose}>Say goodbye</button> : (
              <>
                <button className="go" disabled={busy || !on.theirs.length || !on.yours.length} onClick={() => void offer()}>Offer this trade</button>
                <div className="idea">{idea ? <button disabled={busy} onClick={() => { setOn(idea.piles); setIdea(null) }}>{idea.label}</button> : <span className="quiet">{on.theirs.length ? on.yours.length ? '' : 'Now click your own cards to offer them.' : 'Click what you want in the binder.'}</span>}</div>
                <div className="idea"><button disabled={busy || !(on.theirs.length + on.yours.length)} onClick={() => change({ theirs: [], yours: [] })}>Take everything back</button></div>
              </>
            )}
          </section>
          <YourCards all={mine} pool={pool} width={width} sift={sift} onSift={setSift} hand={hand} brings={worth} held={undefined} quick={false} on={c => c.copies.filter(x => on.yours.includes(x.id)).length}
            price={({ low }) => <>{wanted.has(low.id) ? <i className="after-it" title={`${name} is after these`}>♥ </i> : null}Worth {low.worth}</>} onPick={lay} />
        </div>
      )}
      <Huge />
    </div>
  )
}
