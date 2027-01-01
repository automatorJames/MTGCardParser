import { useCallback, useMemo, useState } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import type { Slot } from '../../books/album.ts'
import { type Entry, gait } from '../../books/creatures.ts'
import { NOTES } from '../../books/notes.ts'
import type { Pool } from '@duel/decks/pool'
import { SECTIONS } from '../../cards/binder.ts'
import type { Mine } from '../../cards/hooks.ts'
import { REGIONS } from '../../world/area.ts'
import { SET_NAMES } from '../../world/mobs.ts'
import { Aside } from './Aside.tsx'
import { Beast, Walking } from './Beast.tsx'
import { shrunk, sized, usePocket } from './Cards.tsx'
import { landscape } from './paint.ts'
import { Volume } from './Volume.tsx'

/** So many creatures to a page of the index. */
const INDEX = 20
/** The tab a creature is behind: its color's, or gold for more than one, or that of the artifacts for none. */
const tabOf = (e: Entry) => (e.creature.home.length > 1 ? 5 : e.creature.home[0] < 5 ? e.creature.home[0] : 6)

/** The field guide: an index of shapes to be filled in, and then two pages to each creature. at is the opening it is at. */
export function Creatures({ entries, all, pool, at: first, to, onAt }: { entries: Entry[]; all: Mine[]; pool: Pool; at: number; to?: string; onAt(n: number): void }) {
  const width = usePocket(), index = Math.ceil(entries.length / INDEX / 2) * 2, pages = index + entries.length * 2
  const openingOf = (i: number) => index / 2 + i
  const [at, setAt] = useState(() => { const i = to ? entries.findIndex(e => e.creature.name === to) : -1; return i >= 0 ? openingOf(i) : first }), [look, setLook] = useState<string | null>(null)
  const go = useCallback((n: number) => { setAt(n); onAt(n) }, [onAt])
  const here = Math.min(at, pages / 2 - 1), one = entries[here - index / 2] as Entry | undefined, sets = SET_NAMES.filter(s => entries.some(e => e.creature.set === s))
  const slot = useMemo((): Slot | null => (look ? { set: null, no: 0, name: look, rarity: 0, copies: all.find(c => c.name === look)?.copies ?? [], other: [] } : null), [look, all])
  const page = (n: number) => {
    if (n < index) return <Index small={shrunk(width)} entries={entries.slice(n * INDEX, (n + 1) * INDEX)} first={n === 0} met={entries.filter(e => e.met).length} of={entries.length} onPick={e => go(openingOf(e.no - 1))} />
    const e = entries[(n - index) >> 1]
    return n % 2 ? <Findings entry={e} chosen={look} onLook={setLook} /> : <Portrait entry={e} width={width * 3} />
  }
  return (
    <>
      <div className="tools"><span className="hand">{entries.filter(e => e.met).length} of {entries.length} met. Creatures you haven’t met yet are shown as shapes.</span></div>
      <div className="tome-body" style={sized(width)}>
        <Volume pages={pages} at={here} onGo={go} page={page}
          tabs={<nav className="tabs" aria-label="Colors">{SECTIONS.slice(0, 7).map((name, s) => {
            // The next of that color, or the first again, so that a tab leafs through its own.
            const own = entries.filter(e => tabOf(e) === s), next = own.find(e => !one || e.no > one.no) ?? own[0]
            return <button key={name} className={`tab tab-${s}`} disabled={!own.length} aria-current={one && tabOf(one) === s ? true : undefined} onClick={() => go(openingOf(next.no - 1))}>{s === 6 ? 'Colorless' : name}</button>
          })}</nav>}
          below={<select aria-label="Turn to a set" value={one?.creature.set ?? ''} onChange={e => go(e.target.value ? openingOf(entries.findIndex(x => x.creature.set === e.target.value)) : 0)}><option value="">Index</option>{sets.map(s => <option key={s}>{s}</option>)}</select>} />
        <Aside slot={slot} all={all} pool={pool} shown empty={one ? 'Pick a card on its pages to have a look at it.' : 'Pick a shape to turn to its pages.'} />
      </div>
    </>
  )
}

function Index({ small, entries, first, met, of, onPick }: { small: number; entries: Entry[]; first: boolean; met: number; of: number; onPick(e: Entry): void }) {
  return (
    <div className="sheetlet">
      {first ? <h2 className="guide-name">Creatures, and How to Leave Them</h2> : <p className="running"><span>Index</span><span>{met} of {of} met</span></p>}
      <div className="shapes">
        {entries.map(e => (
          <button key={e.creature.name} onClick={() => onPick(e)} title={e.met ? e.creature.name : 'Not met yet'}>
            <span><Beast look={e.creature.look} room={[88 * small, 82 * small]} most={2} met={e.met > 0} /></span>
            <small>{e.met ? e.creature.name : `No. ${e.no}`}</small>{e.won ? <i className="star" title={`Beaten ${e.won} times`} /> : null}
          </button>
        ))}
      </div>
    </div>
  )
}

const homes = (e: Entry) => e.creature.home.map(h => REGIONS[h].replace(' lands', '').toLowerCase()).join(' and ')
function Portrait({ entry: e, width }: { entry: Entry; width: number }) {
  const { creature: k } = e, met = e.met > 0, room: [number, number] = [width - 30, Math.round(width * 0.587) - 26]
  return (
    <div className="sheetlet portrait">
      <p className="running"><span>No. {e.no}</span><span>{k.set}</span></p>
      <h2>{met ? k.name : 'Somebody'}</h2>
      <div className={`plate${met ? '' : ' faint'}`} style={{ width, height: Math.round(width * 0.587), backgroundImage: `url(${landscape(k.home[0])})` }}><span className="ground" /><Walking look={k.look} room={room} met={met} /></div>
      <p className="facts"><span>{k.home.map(h => <i key={h} className="dot" style={{ background: COLOR_ACCENT[h] }} />)}At home in the {homes(e)} lands</span><span aria-label={`Strength ${k.strength} of 5`} title={`Strength ${k.strength} of 5`} className="pips">{'\u25c6'.repeat(k.strength)}{'\u25c7'.repeat(5 - k.strength)}</span></p>
      {met ? <><p>{gait(k)}</p><blockquote className="hand">{NOTES[k.name]}</blockquote>
        <div className="studies" aria-hidden="true">{(['back', 'side', 'front'] as const).map((view, i) => <Beast key={view} look={k.look} room={[Math.round(width * 0.27), Math.round(width * 0.24)]} most={4} met view={view} step={i} />)}</div></> : <blockquote className="hand">You haven’t dueled this creature yet. Its page fills in once you have.</blockquote>}
    </div>
  )
}

const day = (at: string) => new Date(at).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })
function Findings({ entry: e, chosen, onLook }: { entry: Entry; chosen: string | null; onLook(name: string): void }) {
  const decided = e.won + e.lost, name = (n: string, count = 1) => <li key={n}><button aria-pressed={chosen === n} onClick={() => onLook(n)}>{n}</button>{count > 1 ? <small>×{count}</small> : null}</li>
  // The dearest to it first is its own card, then the rest by name; how many of each were seen at once.
  const deck = e.deck ? [...e.deck.cards].sort((a, b) => Number(b.name.split(' // ')[0] === e.creature.name) - Number(a.name.split(' // ')[0] === e.creature.name) || (a.name < b.name ? -1 : 1)) : [], seen = deck.length
  return (
    <div className="sheetlet findings">
      <h3>From the field</h3>
      {e.met ? (
        <>
          <dl><div><dt>Met</dt><dd>{e.met}</dd></div><div><dt>Won</dt><dd>{e.won}</dd></div><div><dt>Lost</dt><dd>{e.lost}</dd></div><div><dt>Won of all</dt><dd>{decided ? `${Math.round((e.won / decided) * 100)}%` : '\u2013'}</dd></div></dl>
          <p className="hand">First met on {day(e.first!)}.</p>
          <h3>Taken from it</h3>
          {e.took.size ? <ul className="names">{[...e.took].map(([n, c]) => name(n, c))}</ul> : <p className="hand">Nothing yet.</p>}
          {e.gave.size ? <><h3>Taken from you</h3><ul className="names lost">{[...e.gave].map(([n, c]) => name(n, c))}</ul></> : null}
        </>
      ) : <p className="hand">Beat it once, and there will be a note about it here.</p>}
      {e.deck ? <><h3>Its deck, “{e.deck.name}”<small>{seen} of {e.deck.of} different cards seen</small></h3><ul className="names deck">{deck.map(c => name(c.name, c.count))}</ul>{e.met ? null : <p className="hand">Somebody else has played this deck against you too.</p>}</> : null}
    </div>
  )
}
