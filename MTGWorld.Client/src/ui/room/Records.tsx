import { lazy, Suspense, useEffect, useMemo, useState } from 'react'
import { ManaSymbol } from '@duel/duel/components/Symbols'
import type { ReplayFrame } from '@duel/duel/replay'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { ALL, by, type DraftDetail, type DraftRecord, type Filter, type GameRecord, type MatchRecord, places, records, seen, share, type Tally, tally } from '../../draft/records.ts'

const Replay = lazy(() => import('./Replay.tsx'))
const th = (n: number) => `${n}${['th', 'st', 'nd', 'rd'][n] ?? 'th'}`
const COLORS = { W: 'White', U: 'Blue', B: 'Black', R: 'Red', G: 'Green' } as const
const date = (at: string) => new Date(at).toLocaleString(undefined, { year: 'numeric', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })
const Colors = ({ of }: { of: string }) => <span className="mana">{[...of].map(c => <ManaSymbol key={c} symbol={`{${c}}`} />)}</span>
const outcome = (d: DraftRecord) => (d.place !== null ? `${th(d.place)} place` : d.over ? 'Left early' : 'Going on')
/** How a match was settled, where it wasn't by playing it out. */
const how = (m: MatchRecord) => (m.won === null ? 'Not decided' : `${m.won ? 'Won' : 'Lost'} ${m.gamesWon}\u2013${m.gamesLost}${m.how === 'left' ? ', as you left' : m.how === 'coin' ? ', by a coin' : ''}`)

/** Every draft of the player's, in games and from the menu: what it comes to, which to look at, and each of its games played again. */
export function Records({ onWatch }: { onWatch: (on: boolean) => void }) {
  const [all, setAll] = useState<DraftRecord[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [filter, setFilter] = useState<Filter>(ALL), [open, setOpen] = useState<number | null>(null)
  const [watch, setWatch] = useState<{ draft: DraftRecord; match: MatchRecord; game: GameRecord } | null>(null)
  useEffect(() => { records.all().then(setAll, e => setTrouble((e as Error).message)) }, [])
  useEffect(() => { onWatch(!!watch); return () => onWatch(false) }, [!!watch]) // eslint-disable-line react-hooks/exhaustive-deps
  const some = useMemo(() => seen(all ?? [], filter, Date.now()), [all, filter]), total = tally(some)
  const sets = useMemo(() => [...new Map((all ?? []).map(d => [d.set, d])).values()].sort((a, b) => a.number - b.number), [all])
  if (!all) return <p className="trouble">{trouble ?? 'Looking up the records…'}</p>
  if (!all.length) return <p className="trouble">You haven’t drafted anything yet. Every draft is written down here, those in your games too.</p>
  if (watch) return (
    <Suspense fallback={<p className="trouble">Setting the game up again…</p>}>
      <Replay game={watch.game.id} title={`${watch.draft.name}, round ${watch.match.round}, against ${watch.match.foe}${watch.draft.bestOf > 1 ? `, game ${watch.game.game}` : ''}`} load={reveal => records.replay<ReplayFrame[]>(watch.game.id, reveal)} onExit={() => setWatch(null)} />
    </Suspense>
  )
  const change = (to: Partial<Filter>) => setFilter(f => ({ ...f, ...to })), filtered = JSON.stringify(filter) !== JSON.stringify(ALL)
  const pick = <K extends keyof Filter>(key: K, label: string, options: readonly (readonly [Filter[K], string])[]) => (
    <label>{label}<select value={String(filter[key])} onChange={e => change({ [key]: options.find(([v]) => String(v) === e.target.value)![0] })}>{options.map(([v, text]) => <option key={String(v)} value={String(v)}>{text}</option>)}</select></label>
  )
  return (
    <div className="records">
      <div className="filters">
        {pick('where', 'Where', [['', 'Everywhere'], ['world', 'In my games'], ['menu', 'From the menu']])}
        {pick('set', 'Set', [['', 'Every set'], ...sets.map(d => [d.set, d.name] as const)])}
        {pick('color', 'Deck', [['', 'Any colors'], ...Object.entries(COLORS).map(([c, name]) => [c, `With ${name.toLowerCase()}`] as const)])}
        {pick('bestOf', 'Matches', [['', 'Any length'], ['3', 'Best of three'], ['1', 'Single games']])}
        {pick('result', 'Result', [['', 'Any result'], ['won', 'First place'], ['top', 'First to fourth'], ['bottom', 'Fifth to eighth'], ['left', 'Left early'], ['going', 'Going on']])}
        {pick('days', 'When', [[0, 'At any time'], [7, 'The last week'], [30, 'The last month'], [365, 'The last year']])}
        {filtered ? <button onClick={() => setFilter(ALL)}>Show all</button> : null}
      </div>
      <div className="figures">
        <Figure n={String(total.drafts)} what={total.drafts === 1 ? 'draft' : 'drafts'} />
        <Figure n={String(total.firsts)} what={total.firsts === 1 ? 'first place' : 'first places'} />
        <Figure n={total.place === null ? '\u2013' : total.place.toFixed(1)} what="average place" />
        <Figure n={share(total.matches)} what={`of matches won (${total.matches.join('\u2013')})`} />
        <Figure n={share(total.games)} what={`of games won (${total.games.join('\u2013')})`} />
      </div>
      <div className="columns">
        <section aria-label="Drafts">
          {some.length ? <ul>{some.map(d => <One key={d.id} d={d} open={open === d.id} onOpen={() => setOpen(open === d.id ? null : d.id)} onWatch={(match, game) => setWatch({ draft: d, match, game })} />)}</ul> : <p>No draft is like that.</p>}
        </section>
        <aside>
          <h3>Places</h3>
          <table><tbody><tr>{places(some).map((_, i) => <th key={i}>{th(i + 1)}</th>)}</tr><tr>{places(some).map((n, i) => <td key={i} className={n ? '' : 'none'}>{n}</td>)}</tr></tbody></table>
          <Table title="By set" rows={by(some, 'set').map(x => ({ key: x.key, head: x.name, tally: x.tally }))} />
          <Table title="By color of the deck" rows={by(some, 'color').map(x => ({ key: x.key, head: <><Colors of={x.key} /> {COLORS[x.key as keyof typeof COLORS]}</>, tally: x.tally }))} />
        </aside>
      </div>
    </div>
  )
}

const Figure = ({ n, what }: { n: string; what: string }) => <div><b>{n}</b><span>{what}</span></div>

function Table({ title, rows }: { title: string; rows: { key: string; head: React.ReactNode; tally: Tally }[] }) {
  if (!rows.length) return null
  return (
    <>
      <h3>{title}</h3>
      <table className="by">
        <thead><tr><th /><th>Drafts</th><th>Average place</th><th>Matches won</th><th>Games won</th></tr></thead>
        <tbody>{rows.map(({ key, head, tally: t }) => <tr key={key}><th>{head}</th><td>{t.drafts}</td><td>{t.place?.toFixed(1) ?? '\u2013'}</td><td>{share(t.matches)}</td><td>{share(t.games)}</td></tr>)}</tbody>
      </table>
    </>
  )
}

/** A draft in the list; opened, its matches with their games, and the deck. */
function One({ d, open, onOpen, onWatch }: { d: DraftRecord; open: boolean; onOpen: () => void; onWatch: (match: MatchRecord, game: GameRecord) => void }) {
  const t = tally([d])
  return (
    <li className={open ? 'open' : ''}>
      <button className="line" aria-expanded={open} onClick={onOpen}>
        <b>{d.name}</b><Colors of={d.colors} /><span className={`place${d.place === 1 ? ' first' : ''}`}>{outcome(d)}</span>
        <small>{d.menu ? 'From the menu' : `${d.game ?? 'In a game'}, at ${d.town}`} · {d.bestOf === 3 ? 'best of three' : 'single games'}</small>
        <small className="count">{t.matches.join('\u2013')} in matches</small><small className="when">{date(d.began)}</small>
      </button>
      {open ? (
        <div className="inside">
          {d.matches.length ? d.matches.map(m => (
            <div key={m.round} className="match">
              <span>Round {m.round}</span><span>{m.foe} <Colors of={m.colors} /></span><b className={m.won === null ? '' : m.won ? 'won' : 'lost'}>{how(m)}</b>
              <div>{m.games.map(g => <button key={g.id} disabled={!g.replay} title={`${g.reason || (g.won ? 'Won' : 'Lost')}, turn ${g.turns}${g.replay ? '' : '. Nothing is left of it to look at'}`} onClick={() => onWatch(m, g)}>▶ {d.bestOf > 1 ? `Game ${g.game}` : 'Watch'}<small>{g.won === null ? 'drawn' : g.won ? 'won' : 'lost'}</small></button>)}{m.games.length ? null : <small>{m.won === null ? '' : 'No game was kept'}</small>}</div>
            </div>
          )) : <p>No match was played.</p>}
          <Deck id={d.id} />
        </div>
      ) : null}
    </li>
  )
}

function Deck({ id }: { id: number }) {
  const { pool } = useCards(), [detail, setDetail] = useState<DraftDetail | null>(null), [trouble, setTrouble] = useState<string | null>(null), [left, setLeft] = useState(false)
  useEffect(() => { let live = true; records.one(id).then(x => { if (live) setDetail(x) }, e => { if (live) setTrouble((e as Error).message) }); return () => { live = false } }, [id])
  if (!detail || !pool) return <p>{trouble ?? 'Laying the deck out…'}</p>
  const inDeck = new Map(detail.deck.map(x => [x.name, x.count])), rest = new Map<string, number>()
  for (const c of detail.pool) { const n = inDeck.get(c.name) ?? 0; if (n > 0) inDeck.set(c.name, n - 1); else rest.set(c.name, (rest.get(c.name) ?? 0) + 1) }
  const shown = (detail.deck.length && !left ? detail.deck : [...rest].map(([name, count]) => ({ name, count }))).map(x => ({ ...x, card: pool.byName.get(x.name) })).filter(x => x.card)
    .sort((a, b) => Number(a.card!.types.includes('Land')) - Number(b.card!.types.includes('Land')) || a.card!.manaValue - b.card!.manaValue || a.name.localeCompare(b.name))
  return (
    <div className="deck">
      <div className="which">{detail.deck.length ? <><button aria-pressed={!left} onClick={() => setLeft(false)}>The deck</button><button aria-pressed={left} onClick={() => setLeft(true)}>Left out</button></> : <span>What was picked</span>}</div>
      <div className="cards">{shown.map(x => <figure key={x.name}><PixelCard card={x.card!} width={92} />{x.count > 1 ? <figcaption>{x.count}</figcaption> : null}</figure>)}</div>
    </div>
  )
}
