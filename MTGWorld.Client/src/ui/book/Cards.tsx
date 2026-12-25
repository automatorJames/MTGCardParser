import { memo, useCallback, useEffect, useMemo, useState } from 'react'
import { prefetchCards } from '@duel/duel/cards'
import type { Pool, PoolCard } from '@duel/decks/pool'
import { type Album, type AlbumSet, filled, type Leaf, leaves, needed, pageOf, plain, type Promised, type Slot, slots, tabs, waiting } from '../../books/album.ts'
import type { Entry } from '../../books/creatures.ts'
import { type Kept, type Order, pages as arrange, SECTIONS, sought } from '../../cards/binder.ts'
import { best, Mark } from '../../cards/Copies.tsx'
import { type Mine, useWindow } from '../../cards/hooks.ts'
import { Coins, PixelCard, pixels } from '../../cards/PixelCard.tsx'
import { RARITY, usePlayer, type Value } from '../../cards/world.ts'
import { fetchPrize, type Handed, prizesHad } from './api.ts'
import { Aside } from './Aside.tsx'
import { Beast } from './Beast.tsx'
import { Volume } from './Volume.tsx'

type Show = 'all' | 'missing' | 'spares'
type Arranged = 'sets' | Order
const ORDERS: Record<Arranged, string> = { sets: 'All', name: 'By color', cost: 'By mana', worth: 'By worth', newest: 'The newest first' }

/** How wide a card is in its pocket: as large as the window lets the open book be, beside its tabs and the card looked at. */
export function usePocket(): number {
  const { w, h } = useWindow()
  return Math.max(70, Math.floor(Math.min((w - 600) / 6, (h - 278) / 3 / 1.3929, 200)))
}
/** How much smaller than in a large window the pages are, for what is written on them. */
export const shrunk = (width: number) => Math.min(1, (width * 1.3929 * 3 + 76) / 735)
export const sized = (width: number) => ({ '--cw': `${width}px`, '--ch': `${Math.round(width * 1.3929)}px`, '--z': shrunk(width).toFixed(3) }) as React.CSSProperties

interface CardsProps { album: Album; all: Mine[]; pool: Pool; values: Map<string, Value>; carriers: Map<string, string[]>; creatures: Entry[]; at: number; to?: string; onAt(n: number): void; onHanded(h: Handed): void }

/** The album: a pocket for every card of every set that is out, with what there is for filling them; or the cards one has, in any order one likes. */
export function Cards({ album, all, pool, values, carriers, creatures, at: first, to, onAt, onHanded }: CardsProps) {
  const player = usePlayer()!, width = usePocket()
  const [words, setWords] = useState(''), [order, setOrder] = useState<Arranged>('sets'), [show, setShow] = useState<Show>('all'), [look, setLook] = useState<Slot | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  const laid = useMemo(() => slots(album, all), [album, all]), had = useMemo(() => new Set(prizesHad(player)), [player]), due = useMemo(() => waiting(laid.sets, had), [laid, had])
  const whole = order === 'sets' && show === 'all' && !words.trim()
  const book = useMemo((): Leaf[] => {
    if (whole) return leaves(laid.sets, laid.loose)
    const known = (name: string, rarity: number) => sought(words, name, pool.byName.get(name)?.typeLine ?? '', RARITY[rarity])
    if (order === 'sets' && show !== 'spares') return plain([...laid.sets.flat(), ...laid.loose].filter(s => (show === 'all' || !s.copies.length) && known(s.name, s.rarity)))
    const mine = all.filter(c => (show !== 'spares' || c.count > Math.max(1, c.carried)) && known(c.name, c.rarity))
    return arrange(mine, order === 'sets' ? 'name' : order).map((p, i): Leaf => (p.cards.some(Boolean) || !i ? { kind: 'pockets', set: null, n: i + 1, slots: p.cards.map((c: Kept | null) => (c ? { set: null, no: 0, name: c.name, rarity: c.rarity, copies: (c as Mine).copies, other: [] } : null)) } : { kind: 'blank', set: null }))
  }, [whole, laid, words, order, show, all, pool])
  const [at, setAt] = useState(() => { const page = to ? book.findIndex(l => l.kind === 'title' && l.set.key === to) : -1; return page >= 0 ? page >> 1 : first })
  const [aside, setSide] = useState(0), here = whole ? Math.min(at, book.length / 2 - 1) : aside
  const go = useCallback((n: number) => { if (whole) { setAt(n); onAt(n) } else setSide(n) }, [whole, onAt])
  // A search opens at its own front, and leaves the album open where it was.
  useEffect(() => setSide(0), [words, order, show])
  const toPage = (n: number) => go(n >> 1)

  // The next pages are fetched while one looks at these.
  useEffect(() => {
    const near = [here + 1, here - 1].flatMap(o => [book[o * 2], book[o * 2 + 1]]).flatMap(l => (l?.kind === 'pockets' ? l.slots.flatMap(s => (s?.copies.length ? [s.name] : [])) : []))
    prefetchCards(near)
    for (const name of near) { const art = pool.byName.get(name)?.art; if (art) new Image().src = `/assets/${pixels(art)}` }
  }, [book, here, pool])

  const take = useCallback(async (p: Promised) => { try { onHanded(await fetchPrize(p.key)); setTrouble(null) } catch (e) { setTrouble((e as Error).message) } }, [onHanded])
  const set = book[here * 2 + 1]?.kind === 'pockets' || book[here * 2 + 1]?.kind === 'blank' ? (book[here * 2 + 1] as { set: AlbumSet | null }).set : null
  const marks = useMemo(() => (whole && set ? tabs(book, set, n => pool.byName.get(n)) : null), [whole, set, book, pool])
  const lookAt = useCallback((s: Slot) => setLook(s), [])
  const page = (n: number) => {
    const l = book[n]
    if (!l || l.kind === 'blank') return <div className="sheetlet" />
    if (l.kind === 'front') return <Front laid={laid.sets} due={due} all={all} onPrize={p => toPage(pageOf(book, p))} />
    if (l.kind === 'contents') return <Contents laid={laid.sets} loose={laid.loose.length} more={album.more} had={had} onSet={key => toPage(key ? book.findIndex(x => x.kind === 'title' && x.set.key === key) : book.findIndex(x => x.kind === 'pockets' && !x.set))} />
    if (l.kind === 'title') return <Title set={l.set} all={laid.sets[album.sets.indexOf(l.set)]} had={had} creatures={creatures} onTake={take} />
    const prize = l.set?.prizes.find(p => p.key === `page/${l.set!.key}/${l.n}`)
    return <Pockets leaf={l} heading={whole ? 'Loose cards' : words.trim() ? `Found: ${words.trim()}` : show === 'missing' ? 'What is missing' : show === 'spares' ? 'Spares' : ORDERS[order]} width={width} chosen={look} card={pool.byName} prize={prize} had={!!prize && had.has(prize.key)} onLook={lookAt} onTake={take} />
  }
  // What is looked at may have changed hands meanwhile.
  const seen = look && ([...laid.sets.flat(), ...laid.loose].find(s => s.set === look.set && s.name === look.name) ?? look)
  return (
    <>
      <div className="tools">
        <input type="search" placeholder="Find by name, type or rarity" aria-label="Find a card" value={words} onChange={e => setWords(e.target.value)} onKeyDown={e => { if (e.key === 'Escape' && words) { e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); setWords('') } }} />
        <label>Lay out <select value={order} onChange={e => { setOrder(e.target.value as Arranged); if (e.target.value !== 'sets' && show === 'missing') setShow('all') }}><option value="sets">set by set</option><option value="name">mine by color</option><option value="cost">mine by mana</option><option value="worth">mine by worth</option><option value="newest">mine, newest first</option></select></label>
        <label>Show <select value={show} onChange={e => { setShow(e.target.value as Show); if (e.target.value === 'missing') setOrder('sets') }}><option value="all">everything</option><option value="missing">what is missing</option><option value="spares">spares</option></select></label>
        {due.length ? <button className="due" onClick={() => { setWords(''); setOrder('sets'); setShow('all'); const l = leaves(laid.sets, laid.loose), n = pageOf(l, due[0]) >> 1; setAt(n); onAt(n) }}>{due.length === 1 ? 'A prize is waiting' : `${due.length} prizes are waiting`}</button> : null}
        {trouble ? <span role="alert">{trouble}</span> : null}
      </div>
      <div className="tome-body" style={sized(width)}>
        <Volume pages={book.length} at={here} onGo={go} page={page}
          tabs={marks ? <nav className="tabs" aria-label="Kinds of card">{SECTIONS.map((name, s) => <button key={name} className={`tab tab-${s}`} disabled={marks[s] === null} aria-current={marks[s] !== null && marks[s]! >> 1 <= here && !marks.some(m => m !== null && m > marks[s]! && m >> 1 <= here) ? true : undefined} onClick={() => toPage(marks[s]!)}>{name}</button>)}</nav> : null}
          below={whole ? <select aria-label="Turn to a set" value={set?.key ?? ''} onChange={e => toPage(e.target.value ? book.findIndex(l => l.kind === 'title' && l.set.key === e.target.value) : 0)}><option value="">Contents</option>{album.sets.map(s => <option key={s.key} value={s.key}>{s.name}</option>)}</select> : <span className="found-n">{book.reduce((n, l) => n + (l.kind === 'pockets' ? l.slots.filter(Boolean).length : 0), 0)} cards</span>} />
        <Aside slot={seen} all={all} pool={pool} values={values} carriers={carriers} empty={whole ? 'Pick a pocket to take a closer look.' : book[0].kind === 'blank' ? 'There is nothing like that in here.' : 'Pick a card to take it out of its pocket.'} />
      </div>
    </>
  )
}

const percent = ([have, of]: [number, number]) => (of ? (have / of) * 100 : 0)
export const Fill = ({ of, color }: { of: [number, number]; color?: string }) => <span className="fill" aria-hidden="true"><i style={{ width: `${percent(of)}%`, background: color }} /></span>

/** The first page: whose book it is, how far along, the latest cards, and what is waiting to be fetched. */
function Front({ laid, due, all, onPrize }: { laid: Slot[][]; due: Promised[]; all: Mine[]; onPrize(p: Promised): void }) {
  const [have, of] = filled(laid.flat()), player = usePlayer()!, latest = all.slice(0, 3), names = new Map(laid.map(s => [s[0].set!.key, s[0].set!.name]))
  return (
    <div className="sheetlet flyleaf">
      <h2>The Album</h2>
      <p className="hand">Please return to its owner. They’ll be crying.</p>
      <p className="tally"><b>{have}</b> of {of} pockets full</p>
      <Fill of={[have, of]} />
      <p>{all.reduce((n, c) => n + c.count, 0)} cards in all, worth <Coins n={player.worth} /></p>
      {due.length ? (
        <div className="waiting">
          <h3>Waiting to be fetched</h3>
          {due.slice(0, 5).map(p => { const [what, set, n] = p.key.split('/'); return <button key={p.key} onClick={() => onPrize(p)}>{names.get(set)}, {what === 'page' ? `page ${n}` : what === 'set' ? 'the whole set' : `all ${what}`}<Reward of={p} /></button> })}
          {due.length > 5 ? <p className="hand">and {due.length - 5} more</p> : null}
        </div>
      ) : null}
      {due.length < 4 && latest.length ? (
        <div className="latest"><h3>The latest</h3><div>{latest.map(c => <figure key={c.name}><PixelCard card={c.card} width={104} copy={best(c.copies)} /></figure>)}</div></div>
      ) : null}
    </div>
  )
}

function Contents({ laid, loose, more, had, onSet }: { laid: Slot[][]; loose: number; more: number; had: Set<string>; onSet(key: string | null): void }) {
  return (
    <div className="sheetlet contents">
      <h2>Contents</h2>
      <ol>
        {laid.map(all => { const set = all[0].set!, of = filled(all); return <li key={set.key}><button onClick={() => onSet(set.key)}><span>{set.name}{had.has(`set/${set.key}`) ? <i className="star" title="Complete" /> : null}</span><Fill of={of} /><small>{of[0]} of {of[1]}</small></button></li> })}
        {loose ? <li><button onClick={() => onSet(null)}><span>Loose cards</span><small>{loose}</small></button></li> : null}
        {Array.from({ length: more }, (_, i) => <li key={i} className="yet" aria-hidden="true"><button disabled><span className="hand">?</span></button></li>)}
      </ol>
      {more ? <p className="hand">{more === 1 ? 'One more set is' : `${more} more sets are`} still to come out. One does whenever a guardian is beaten, at a gate or in a keep. Leave room.</p> : <p className="hand">That’s all there are. Imagine.</p>}
    </div>
  )
}

/** "a shining Tabernacle", and not "a shining The Tabernacle". */
export const bare = (name: string) => name.replace(/^The /, '')
export const Reward = ({ of: p }: { of: Promised }) => (
  <span className="reward">{p.coins ? <Coins n={p.coins} /> : null}{p.packs ? <span className="packs">{p.packs} packs</span> : null}{p.shines ? <span className="shines">{p.shines === 'uncommon' ? 'a shining uncommon' : p.shines === 'rare' ? 'a shining rare' : `a shining ${bare(p.shines)}`}</span> : null}</span>
)

const when = (day: string) => new Date(`${day}T12:00:00`).toLocaleDateString('en-US', { month: 'long', year: 'numeric' })
const KINDS = [['commons', 'Commons'], ['uncommons', 'Uncommons'], ['rares', 'Rares'], ['set', 'The whole set']] as const

/** What stands before a set: its name, some of those who live in it, how full it is and what there is for that. */
function Title({ set, all, had, creatures, onTake }: { set: AlbumSet; all: Slot[]; had: Set<string>; creatures: Entry[]; onTake(p: Promised): void }) {
  const own = creatures.filter(e => e.creature.set === set.name), some = own.filter((_, i) => i % Math.max(1, Math.floor(own.length / 5)) === 0).slice(0, 5)
  return (
    <div className="sheetlet set-title">
      <h2>{set.name}</h2>
      <p className="hand">{when(set.released)}</p>
      <div className="frieze">{some.map(e => <Beast key={e.creature.name} look={e.creature.look} room={[96, 150]} most={3} met={e.met > 0} />)}</div>
      <ul>
        {KINDS.map(([kind, name]) => {
          const p = set.prizes.find(x => x.key === `${kind}/${set.key}`)!, of = filled(needed(p, all)), done = had.has(p.key)
          return (
            <li key={kind} className={kind}>
              <span className="kind"><Gem rarity={kind === 'set' ? 3 : KINDS.findIndex(k => k[0] === kind)} />{name}</span><b>{of[0]} of {of[1]}</b>
              <Fill of={of} color={['#4a3a30', '#8496a5', '#c9982f', '#a8322a'][KINDS.findIndex(k => k[0] === kind)]} />
              {done ? <span className="had"><i className="star" />Had: <Reward of={p} /></span> : of[0] === of[1] ? <button className="take" onClick={() => onTake(p)}>Fetch <Reward of={p} /></button> : <span className="promise">For all of them: <Reward of={p} /></span>}
            </li>
          )
        })}
      </ul>
    </div>
  )
}
export const Gem = ({ rarity }: { rarity: number }) => <i className={`gem gem-${rarity}`} aria-hidden="true" />

/** Nine pockets. A card lies in each that has one; in the others stands in pencil what belongs there. */
const Pockets = memo(function Pockets({ leaf, heading, width, chosen, card, prize, had, onLook, onTake }: { leaf: Extract<Leaf, { kind: 'pockets' }>; /** What stands over a page of no set. */ heading: string; width: number; chosen: Slot | null; card: Map<string, PoolCard>; prize: Promised | undefined; had: boolean; onLook(s: Slot): void; onTake(p: Promised): void }) {
  const there = leaf.slots.filter(s => s !== null), of = filled(there)
  return (
    <div className="sheetlet">
      <p className="running"><span>{leaf.set?.name ?? heading}</span><span>page {leaf.n}</span></p>
      <div className="pockets">
        {leaf.slots.map((s, i) => {
          if (!s) return <span key={i} className="pocket none" />
          const c = card.get(s.name), out = chosen?.name === s.name && chosen.set === s.set ? ' out' : ''
          return s.copies.length && c ? (
            <button key={s.name} className={`pocket${out}`} onClick={() => onLook(s)} title={s.name}>
              {s.copies.length > 1 ? <><span className="under" /><span className="times">×{s.copies.length}</span></> : null}
              <PixelCard card={c} width={width} copy={best(s.copies)} />
              <Mark of={best(s.copies)} />
            </button>
          ) : (
            <button key={s.name} className={`pocket missing${out}`} onClick={() => onLook(s)} title={`${s.name}, missing`}>
              <span className="hand">{s.name}</span><small><Gem rarity={s.rarity} />{leaf.set ? `No. ${s.no}` : s.set?.name}</small>
            </button>
          )
        })}
      </div>
      {prize ? (
        <p className="slip">
          {had ? <span className="had"><i className="star" />Full. You’ve had <Reward of={prize} /></span> : of[0] === of[1] ? <button className="take" onClick={() => onTake(prize)}>A full page! Fetch <Reward of={prize} /></button> : <><span>{of[0]} of {of[1]}</span><span className="promise">For a full page: <Reward of={prize} /></span></>}
        </p>
      ) : null}
    </div>
  )
})
