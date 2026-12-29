import { memo, useCallback, useEffect, useMemo, useState } from 'react'
import { prefetchCards } from '@duel/duel/cards'
import type { Pool, PoolCard } from '@duel/decks/pool'
import { again, type Album, type AlbumSet, filled, type Leaf, leaves, needed, pageOf, plain, type Promised, type Slot, slots, tabs, toward, waiting } from '../../books/album.ts'
import { percent, tallyOf } from '../../books/complete.ts'
import type { Entry } from '../../books/creatures.ts'
import { stirred } from '../../books/stir.ts'
import { type Kept, type Order, pages as arrange, SECTIONS, sought } from '../../cards/binder.ts'
import { best, Mark } from '../../cards/Copies.tsx'
import { type Mine, useWindow } from '../../cards/hooks.ts'
import { wished, wishOf } from '../../cards/lacks.ts'
import { Coins, PixelCard, pixels } from '../../cards/PixelCard.tsx'
import { RARITY, usePlayer, type Value } from '../../cards/world.ts'
import { partOf } from '../guardian/cards.ts'
import { fetchPrize, type Handed, prizesHad } from './api.ts'
import { Aside } from './Aside.tsx'
import { Beast } from './Beast.tsx'
import { Volume } from './Volume.tsx'

type Show = 'all' | 'missing' | 'missing-0' | 'missing-1' | 'missing-2' | 'spares'
const lacking = (show: Show) => show.startsWith('missing')
type Arranged = 'sets' | Order
const ORDERS: Record<Arranged, string> = { sets: 'All', name: 'By color', cost: 'By mana', worth: 'By worth', newest: 'The newest first' }

/** How wide a card is in its pocket: as large as the window lets the open book be, beside its tabs and the card looked at. */
export function usePocket(): number {
  const { w, h } = useWindow()
  return Math.max(70, Math.floor(Math.min((w - 600) / 6, (h - 323) / 3 / 1.3929, 200)))
}
/** How much smaller than in a large window the pages are, for what is written on them. */
export const shrunk = (width: number) => Math.min(1, (width * 1.3929 * 3 + 76) / 735)
export const sized = (width: number) => ({ '--cw': `${width}px`, '--ch': `${Math.round(width * 1.3929)}px`, '--z': shrunk(width).toFixed(3) }) as React.CSSProperties

interface CardsProps { album: Album; all: Mine[]; pool: Pool; values: Map<string, Value>; carriers: Map<string, string[]>; creatures: Entry[]; /** What day it is out there. */ day: number; at: number; to?: string; onAt(n: number): void; onHanded(h: Handed): void }

/** The album: a pocket for every card of every set that is out, with what there is for filling them; or the cards one has, in any order one likes. */
export function Cards({ album, all, pool, values, carriers, creatures, day, at: first, to, onAt, onHanded }: CardsProps) {
  const player = usePlayer()!, width = usePocket()
  const [words, setWords] = useState(''), [order, setOrder] = useState<Arranged>('sets'), [show, setShow] = useState<Show>('all'), /** Only of this set, by its key, or of all. */ [only, setOnly] = useState(''), [look, setLook] = useState<Slot | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  const laid = useMemo(() => slots(album, all), [album, all]), had = useMemo(() => new Set(prizesHad(player)), [player]), due = useMemo(() => waiting(album, laid.sets, had), [album, laid, had])
  const whole = order === 'sets' && show === 'all' && !only && !words.trim()
  const book = useMemo((): Leaf[] => {
    if (whole) return leaves(laid.sets, laid.loose)
    const known = (name: string, rarity: number) => sought(words, name, pool.byName.get(name)?.typeLine ?? '', RARITY[rarity])
    if (order === 'sets' && show !== 'spares') return plain([...laid.sets.flat(), ...laid.loose].filter(s => (show === 'all' || (!s.copies.length && (show === 'missing' || s.rarity === Number(show.at(-1))))) && (!only || s.set?.key === only) && known(s.name, s.rarity)))
    const mine = all.filter(c => (show !== 'spares' || c.count > Math.max(1, c.carried)) && known(c.name, c.rarity))
    return arrange(mine, order === 'sets' ? 'name' : order).map((p, i): Leaf => (p.cards.some(Boolean) || !i ? { kind: 'pockets', set: null, n: i + 1, slots: p.cards.map((c: Kept | null) => (c ? { set: null, no: 0, name: c.name, rarity: c.rarity, copies: (c as Mine).copies, other: [] } : null)) } : { kind: 'blank', set: null }))
  }, [whole, laid, words, order, show, only, all, pool])
  const [at, setAt] = useState(() => { const page = to ? book.findIndex(l => (to === 'contents' ? l.kind === 'contents' : l.kind === 'title' && l.set.key === to)) : -1; return page >= 0 ? page >> 1 : first })
  const [aside, setSide] = useState(0), here = whole ? Math.min(at, book.length / 2 - 1) : aside
  const go = useCallback((n: number) => { if (whole) { setAt(n); onAt(n) } else setSide(n) }, [whole, onAt])
  // A search opens at its own front, and leaves the album open where it was.
  useEffect(() => setSide(0), [words, order, show, only])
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
    if (l.kind === 'front') return <Front laid={laid.sets} due={due} all={all} onPrize={p => toPage(pageOf(book, p))} onWish={(name, set) => setLook(laid.sets.flat().find(s => s.name === name && s.set?.code === set) ?? null)} />
    if (l.kind === 'contents') return <Contents laid={laid.sets} loose={laid.loose.length} more={album.more} had={had} onSet={key => toPage(key ? book.findIndex(x => x.kind === 'title' && x.set.key === key) : book.findIndex(x => x.kind === 'pockets' && !x.set))} />
    if (l.kind === 'title') return <Title set={l.set} all={laid.sets[album.sets.indexOf(l.set)]} had={had} rounds={again(album, l.set, had)} creatures={creatures} onTake={take} onCard={s => { setLook(s); toPage(book.findIndex(x => x.kind === 'pockets' && x.set === l.set && x.slots.includes(s))) }} onMissing={() => { setOnly(l.set.key); setShow('missing') }} />
    const prize = l.set?.prizes.find(p => p.key === `page/${l.set!.key}/${l.n}`)
    return <Pockets leaf={l} heading={whole ? 'Loose cards' : words.trim() ? `Found: ${words.trim()}` : lacking(show) ? `Missing${show === 'missing' ? '' : `: ${RARITIES[Number(show.at(-1))]}`}${only ? `, ${album.sets.find(s => s.key === only)?.name}` : ''}` : only ? 'All cards' : show === 'spares' ? 'Spares' : ORDERS[order]} width={width} chosen={look} card={pool.byName} prize={prize} had={had} rounds={l.set ? again(album, l.set, had, l.n) : []} all={l.set ? laid.sets[album.sets.indexOf(l.set)] : []} wish={wishing} onLook={lookAt} onTake={take} />
  }
  const wishing = useCallback((s: Slot) => !!s.set && wished(player, s.name, s.set.code), [player])
  // What is looked at may have changed hands meanwhile.
  const seen = look && ([...laid.sets.flat(), ...laid.loose].find(s => s.set === look.set && s.name === look.name) ?? look)
  return (
    <>
      <div className="tools">
        <input type="search" placeholder="Find a card" title="By its name, type or rarity" aria-label="Find a card" value={words} onChange={e => setWords(e.target.value)} onKeyDown={e => { if (e.key === 'Escape' && words) { e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); setWords('') } }} />
        <label>Lay out <select value={order} onChange={e => { setOrder(e.target.value as Arranged); if (e.target.value !== 'sets') { setOnly(''); if (lacking(show)) setShow('all') } }}><option value="sets">set by set</option><option value="name">mine by color</option><option value="cost">mine by mana</option><option value="worth">mine by worth</option><option value="newest">mine, newest first</option></select></label>
        <label>Show <select value={show} onChange={e => { setShow(e.target.value as Show); if (lacking(e.target.value as Show)) setOrder('sets') }}><option value="all">everything</option><option value="missing">what is missing</option>{RARITIES.map((r, i) => <option key={r} value={`missing-${i}`}>missing {r}</option>)}<option value="spares">spares</option></select></label>
        {order === 'sets' && show !== 'spares' ? <label>of <select value={only} onChange={e => setOnly(e.target.value)}><option value="">all sets</option>{album.sets.map(s => <option key={s.key} value={s.key}>{s.name}</option>)}</select></label> : null}
        {due.length ? <button className="due" onClick={() => { setWords(''); setOrder('sets'); setShow('all'); setOnly(''); const l = leaves(laid.sets, laid.loose), n = pageOf(l, due[0]) >> 1; setAt(n); onAt(n) }}>{due.length === 1 ? 'A prize is waiting' : `${due.length} prizes are waiting`}</button> : null}
        {trouble ? <span role="alert">{trouble}</span> : null}
      </div>
      <div className="tome-body" style={sized(width)}>
        <Volume pages={book.length} at={here} onGo={go} page={page}
          tabs={marks ? <nav className="tabs" aria-label="Kinds of card">{SECTIONS.map((name, s) => <button key={name} className={`tab tab-${s}`} disabled={marks[s] === null} aria-current={marks[s] !== null && marks[s]! >> 1 <= here && !marks.some(m => m !== null && m > marks[s]! && m >> 1 <= here) ? true : undefined} onClick={() => toPage(marks[s]!)}>{name}</button>)}</nav> : null}
          below={whole ? <select aria-label="Turn to a set" value={set?.key ?? ''} onChange={e => toPage(e.target.value ? book.findIndex(l => l.kind === 'title' && l.set.key === e.target.value) : 0)}><option value="">Contents</option>{album.sets.map(s => <option key={s.key} value={s.key}>{s.name}</option>)}</select> : <span className="found-n">{book.reduce((n, l) => n + (l.kind === 'pockets' ? l.slots.filter(Boolean).length : 0), 0)} cards</span>} />
        <Aside slot={seen} all={all} pool={pool} values={values} carriers={carriers} press={album.press} day={day} empty={whole ? 'Pick a pocket to take a closer look.' : book[0].kind === 'blank' ? 'There is nothing like that in here.' : 'Pick a card to take it out of its pocket.'} />
      </div>
    </>
  )
}

const RARITIES = ['commons', 'uncommons', 'rares'] as const
const COLORS = ['#4a3a30', '#8496a5', '#c9982f', '#a8322a'] as const
/** How full it is, in hundredths. */
const Percent = ({ of: [have, of] }: { of: [number, number] }) => <em className="percent">{percent(have, of)}%</em>
const share = ([have, of]: [number, number]) => (of ? (have / of) * 100 : 0)
export const Fill = ({ of, color }: { of: [number, number]; color?: string }) => <span className="fill" aria-hidden="true"><i style={{ width: `${share(of)}%`, background: color }} /></span>

/** The first page: whose book it is, how far along, the latest cards, and what is waiting to be fetched. */
const ROUND = { clean: 'clean', won: 'won', foil: 'shining' } as Record<string, string>
function Front({ laid, due, all, onPrize, onWish }: { laid: Slot[][]; due: Promised[]; all: Mine[]; onPrize(p: Promised): void; onWish(name: string, set: string): void }) {
  const [have, of] = filled(laid.flat()), player = usePlayer()!, latest = all.slice(0, 3), names = new Map(laid.map(s => [s[0].set!.key, s[0].set!.name])), wish = wishOf(player)
  return (
    <div className="sheetlet flyleaf">
      <h2>The Album</h2>
      <p className="hand">Please return to its owner. They’ll be crying.</p>
      <p className="tally"><b>{have}</b> of {of} pockets full, <Percent of={[have, of]} /></p>
      <Fill of={[have, of]} />
      <p>{all.reduce((n, c) => n + c.count, 0)} cards in all, worth <Coins n={player.worth} /></p>
      {wish ? <button className="wishing" onClick={() => onWish(wish.name, wish.set)}><i className="pin" />{wish.copy === null ? 'Wishing for' : 'It came:'} <b>{wish.name}</b></button> : null}
      {due.length ? (
        <div className="waiting">
          <h3>Waiting to be fetched</h3>
          {due.slice(0, 5).map(p => { const [what, set, n] = p.key.split('/'); return <button key={p.key} onClick={() => onPrize(p)}>{names.get(set)}, {ROUND[what] ? `${Number(n) ? `page ${n}` : 'all of it'}, all ${ROUND[what]}` : what === 'page' ? `page ${n}` : what === 'set' ? 'the whole set' : `all ${what}`}<Reward of={p} /></button> })}
          {due.length > 5 ? <p className="hand">and {due.length - 5} more</p> : null}
        </div>
      ) : null}
      {due.length < 4 && latest.length ? (
        <div className="latest"><h3>The latest</h3><div>{latest.map(c => <figure key={c.name}><PixelCard card={c.card} width={104} copy={best(c.copies)} /></figure>)}</div></div>
      ) : null}
    </div>
  )
}

/** How far it is to the next set, what has brought it nearer, and, if there is room for it, what else would. */
function Next({ latest, room }: { latest: string; room: boolean }) {
  const goal = partOf(usePlayer())?.goal
  if (!goal) return null
  const { done, open } = stirred(goal, latest)
  return (
    <div className="next">
      <p><b>The next set: {goal.next}</b><span>{Math.min(goal.have, goal.of)} of {goal.of}</span></p>
      <Fill of={[Math.min(goal.have, goal.of), goal.of]} color="#7a4fa0" />
      {room ? (
        <div className="ways">
          <ul><li className="hand">What has brought it nearer</li>{goal.left ? <li><span>Left over from before</span><b>{goal.left}</b></li> : null}{done.map(w => <li key={w.what} title={w.full ? 'No more than this for one set' : `At most ${w.most} for one set`}><span>{w.text}</span><b>{w.made}{w.full ? <i className="star" /> : null}</b></li>)}{done.length || goal.left ? null : <li><span>Nothing yet</span></li>}</ul>
          <ul><li className="hand">What else would</li>{open.map(w => <li key={w.what}><span>{w.text}</span><b>{w.worth}</b></li>)}</ul>
        </div>
      ) : <p className="hand">{open.slice(0, 4).map(w => `${w.text}: ${w.worth}`).join('. ')}.</p>}
    </div>
  )
}

/** Three small bars, one for each rarity. */
const Rarities = ({ all }: { all: readonly Slot[] }) => <span className="thirds" aria-hidden="true">{RARITIES.map((name, r) => { const of = filled(all.filter(s => s.rarity === r)); return <Fill key={name} of={of} color={COLORS[r]} /> })}</span>
const inRarities = (all: readonly Slot[]) => RARITIES.map((name, r) => { const [have, of] = filled(all.filter(s => s.rarity === r)); return `${have} of ${of} ${name}, ${percent(have, of)}%` }).join('\n')

function Contents({ laid, loose, more, had, onSet }: { laid: Slot[][]; loose: number; more: number; had: Set<string>; onSet(key: string | null): void }) {
  return (
    <div className="sheetlet contents">
      <h2>Contents</h2>
      <ol>
        {laid.map(all => { const set = all[0].set!, of = filled(all); return <li key={set.key}><button onClick={() => onSet(set.key)} title={inRarities(all)}><span>{set.name}{had.has(`set/${set.key}`) ? <i className="star" title="Complete" /> : null}</span><Rarities all={all} /><small>{of[0]} of {of[1]}</small><Percent of={of} /></button></li> })}
        {loose ? <li><button onClick={() => onSet(null)}><span>Loose cards</span><small>{loose}</small></button></li> : null}
      </ol>
      {more ? <><p className="hand">{more === 1 ? 'One more set is' : `${more} more sets are`} still to come out. Leave room.</p><Next latest={laid.at(-1)![0].set!.name} room={laid.length <= 13} /></> : <p className="hand">That’s all there are. Imagine.</p>}
    </div>
  )
}

/** "a shining Tabernacle", and not "a shining The Tabernacle". */
export const bare = (name: string) => name.replace(/^The /, '')
export const Reward = ({ of: p }: { of: Promised }) => (
  <span className="reward">{p.coins ? <Coins n={p.coins} /> : null}{p.packs ? <span className="packs">{p.packs === 1 ? 'a pack' : `${p.packs} packs`}</span> : null}{p.shines ? <span className="shines">{p.shines === 'uncommon' ? 'a shining uncommon' : p.shines === 'rare' ? 'a shining rare' : `a shining ${bare(p.shines)}`}</span> : null}</span>
)

const when = (day: string) => new Date(`${day}T12:00:00`).toLocaleDateString('en-US', { month: 'long', year: 'numeric' })
const KINDS = [['commons', 'Commons'], ['uncommons', 'Uncommons'], ['rares', 'Rares'], ['set', 'The whole set']] as const

const AGAIN: Record<string, [string, string]> = { clean: ['Clean', 'all of them clean, no worse than Near Mint'], won: ['Won', 'all of them won in duels'], foil: ['Shining', 'all of them foils'] }
/** The second time round: three small stamps, each with how far it is, and gold once it has been had. */
const Again = ({ of, all, had, onTake }: { of: Promised[]; all: readonly Slot[]; had: ReadonlySet<string>; onTake(p: Promised): void }) => (
  <span className="again">
    {of.map(p => {
      const [name, how] = AGAIN[p.key.split('/')[0]], [have, whole] = toward(p, all), pays = [p.coins ? `${p.coins} coins` : '', p.packs ? (p.packs === 1 ? 'a pack' : `${p.packs} packs`) : '', p.shines ? 'a shining rare' : ''].filter(Boolean).join(' and ')
      return had.has(p.key) ? <span key={p.key} className="stamped" title={`Had: ${pays}`}><i className="star" />{name}</span>
        : have === whole ? <button key={p.key} className="take" title={pays} onClick={() => onTake(p)}>{name}! Fetch <Reward of={{ ...p, shines: p.shines && 'rare' }} /></button>
        : <span key={p.key} className="stamp" title={`Fill it again, ${how}: ${pays}`}>{name} <b>{have}/{whole}</b></span>
    })}
  </span>
)

/** What stands before a set: its name, some of those who live in it, how full it is and what there is for that. */
function Title({ set, all, had, rounds, creatures, onTake, onCard, onMissing }: { set: AlbumSet; all: Slot[]; had: Set<string>; rounds: Promised[]; creatures: Entry[]; onTake(p: Promised): void; onCard(s: Slot): void; onMissing(): void }) {
  const four = tallyOf(usePlayer(), set.code)?.four ?? 0, [have, of] = filled(all)
  const own = creatures.filter(e => e.creature.set === set.name), some = own.filter((_, i) => i % Math.max(1, Math.floor(own.length / 5)) === 0).slice(0, 5)
  return (
    <div className="sheetlet set-title">
      <h2>{set.name}</h2>
      <p className="hand">{when(set.released)}{have === of ? '. You have them all!' : ''}{four >= 5 ? <span title="Four of a card is as many as a deck may have. The more of them you have, the fewer creatures of this set are about."> Four of each: {four}%</span> : null}</p>
      <div className="frieze">{some.map(e => <Beast key={e.creature.name} look={e.creature.look} room={[96, 150]} most={3} met={e.met > 0} />)}</div>
      <ul>
        {KINDS.map(([kind, name]) => {
          const p = set.prizes.find(x => x.key === `${kind}/${set.key}`)!, of = filled(needed(p, all)), done = had.has(p.key)
          return (
            <li key={kind} className={kind}>
              <span className="kind"><Gem rarity={kind === 'set' ? 3 : KINDS.findIndex(k => k[0] === kind)} />{name}</span><b>{of[0]} of {of[1]} <Percent of={of} /></b>
              <Fill of={of} color={COLORS[KINDS.findIndex(k => k[0] === kind)]} />
              {done ? <span className="had"><i className="star" />Had: <Reward of={p} /></span> : of[0] === of[1] ? <button className="take" onClick={() => onTake(p)}>Fetch <Reward of={p} /></button> : <span className="promise">For all of them: <Reward of={p} /></span>}
            </li>
          )
        })}
        {rounds.length ? <li className="round"><span className="kind">And round again</span><Again of={rounds} all={all} had={had} onTake={onTake} /></li> : null}
      </ul>
      <Mosaic all={all} onCard={onCard} />
      {have < of ? <button className="lacking" onClick={onMissing}>Show the {of - have} that {of - have === 1 ? 'is' : 'are'} missing</button> : null}
    </div>
  )
}

/** The whole set at a glance: a tile for every card, in the order of its pockets, full in the color of its rarity or empty. */
const Mosaic = memo(function Mosaic({ all, onCard }: { all: readonly Slot[]; onCard(s: Slot): void }) {
  return <div className="mosaic" role="group" aria-label="Every card of the set">{all.map(s => <button key={s.name} className={`r${s.rarity}${s.copies.length ? ' has' : ''}`} title={`${s.name}, ${RARITY[s.rarity].toLowerCase()}${s.copies.length ? `, ${s.copies.length}` : ', missing'}`} aria-label={`${s.name}${s.copies.length ? '' : ', missing'}`} onClick={() => onCard(s)} />)}</div>
})
export const Gem = ({ rarity }: { rarity: number }) => <i className={`gem gem-${rarity}`} aria-hidden="true" />

/** Nine pockets. A card lies in each that has one, and below it what shape it is in and how many there are; in the others stands in pencil what belongs there. */
const Pockets = memo(function Pockets({ leaf, heading, width, chosen, card, prize, had, rounds, all, wish, onLook, onTake }: { leaf: Extract<Leaf, { kind: 'pockets' }>; /** What stands over a page of no set. */ heading: string; width: number; chosen: Slot | null; card: Map<string, PoolCard>; prize: Promised | undefined; had: ReadonlySet<string>; /** What there is for filling it again. */ rounds: Promised[]; all: readonly Slot[]; wish(s: Slot): boolean; onLook(s: Slot): void; onTake(p: Promised): void }) {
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
              {s.copies.length > 1 ? <span className="under" /> : null}
              <PixelCard card={c} width={width} copy={best(s.copies)} />
              <Mark of={best(s.copies)} />
              {s.copies.length > 1 ? <span className="times">×{s.copies.length}</span> : null}
            </button>
          ) : (
            <button key={s.name} className={`pocket missing${out}`} onClick={() => onLook(s)} title={`${s.name}, missing`}>
              {c?.art ? <span className="ghost" aria-hidden="true" style={{ backgroundImage: `url("/assets/${pixels(c.art)}")` }} /> : null}
              {wish(s) ? <i className="pin" title="You wish for this one" /> : null}
              <span className="hand">{s.name}</span><small><Gem rarity={s.rarity} />{leaf.set ? `No. ${s.no}` : s.set?.name}</small>
            </button>
          )
        })}
      </div>
      {prize ? (
        <p className="slip">
          {had.has(prize.key) ? <><span className="had"><i className="star" />Full</span><Again of={rounds} all={all} had={had} onTake={onTake} /></> : of[0] === of[1] ? <button className="take" onClick={() => onTake(prize)}>A full page! Fetch <Reward of={prize} /></button> : <><span>{of[0]} of {of[1]}</span><span className="promise">For a full page: <Reward of={prize} /></span></>}
        </p>
      ) : null}
    </div>
  )
})
