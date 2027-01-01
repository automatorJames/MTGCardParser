import { type ReactNode, useMemo, useState } from 'react'
import { evenly } from '@duel/duel/rows'
import type { Pool } from '@duel/decks/pool'
import { useWindow } from '../../cards/hooks.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import type { DraftView, PairingView } from '../../draft/api.ts'
import { drafter } from '../../draft/cast.ts'
import { PackPicture } from '../packs/PackPicture.tsx'
import { Face, type Look, OneCard, type Tile, useTiles } from './parts.tsx'

const ROUNDS = ['Round one', 'Round two', 'Round three'], th = (n: number) => `${n}${['th', 'st', 'nd', 'rd'][n] ?? 'th'}`
const nameOf = (seat: number, name: string) => (seat === 0 ? null : name)

/** What is said of a place that there is no prize for. */
const FOR_NOTHING = ['First place! Nobody at the table did better.', 'Second place. Only one player did better.', 'Third place. You won more than you lost.', 'Fourth place. A respectable finish.', 'Fifth place, just below the middle.', 'Sixth place. The next deck will be better.', 'Seventh place. Somebody did worse.', 'Last place. It happens to everyone once.']

/** What the hall is told of a draft, or of any other tournament of eight. */
export type HallView = Pick<DraftView, 'name' | 'town' | 'set' | 'games' | 'rounds' | 'standings' | 'foe' | 'match' | 'canPlay' | 'othersPlaying' | 'place' | 'prize'>
interface HallProps {
  view: HallView; busy: boolean
  /** The set the packs are of, where the name on the board isn't that. */
  packs?: string
  /** What there is still to choose before one goes, in the words of its button. */
  choose?: string | null
  /** What each plays, as far as that is known. */
  plays?: (seat: number) => string | null
  onPlay: () => void
  /** Whether one may change the deck between matches. */
  onChange?: () => void
  onChoose: () => void; onPacks: () => void; onHome: () => void
  children?: ReactNode
}

/** The tournament: the board with who plays whom, and whoever sits across next; and when it is over, the prizes. */
export function Hall({ view, busy, packs, choose, plays, onPlay, onChange, onChoose, onPacks, onHome, children }: HallProps) {
  const mine = view.rounds.at(-1)?.tables.find(t => t.a === 0 || t.b === 0), foe = view.foe ? drafter(view.foe) : null, done = view.place !== null
  const won = mine?.winner === 0, before = view.rounds.length > 1 ? view.rounds.at(-2)!.tables.find(t => t.a === 0 || t.b === 0) : undefined
  return (
    <div className="hall">
      <section className="board" aria-label="The board">
        <h3>{view.name} at {view.town}</h3>
        <div className="rounds">
          {[0, 1, 2].map(r => (
            <div key={r} className="round"><h4>{ROUNDS[r]}</h4>
              {view.rounds[r] ? view.rounds[r].tables.map((t, i) => <Pairing key={i} t={t} now={r === view.rounds.length - 1} />) : [0, 1, 2, 3].map(i => <div key={i} className="pairing blank" />)}
            </div>
          ))}
        </div>
      </section>
      <section className="standings" aria-label="Standings">
        <h3>Standings</h3>
        <ol>{view.standings.map(s => (
          <li key={s.seat} className={s.you ? 'you' : ''}><span>{s.best === s.worst ? th(s.best) : `${s.best}\u2013${s.worst}`}</span><Face name={nameOf(s.seat, s.name)} scale={2} bust /><b>{s.name}{plays?.(s.seat) ? <small>{plays(s.seat)}</small> : null}</b><i>{s.won}–{s.lost}</i></li>
        ))}</ol>
      </section>
      {done ? <Prizes view={view} packs={packs} choose={choose} onChoose={onChoose} onPacks={onPacks} onHome={onHome} /> : (
        <section className="desk" aria-label="Your match">
          {foe ? <Face name={view.foe} scale={7} /> : null}
          <div className="talks">
            {view.canPlay ? (
              <>
                {before && before.winner !== null ? <p className="quiet">{before.winner === 0 ? 'You won the last one. ' : 'You lost the last one. '}{mine?.for}.</p> : <p className="quiet">{mine?.for}. {view.games === 3 ? 'Best of three' : 'A single game'}, twenty life, no ante.</p>}
                <h3>{view.foe}</h3>
                <blockquote>{view.match ? 'Still your turn, I think. I\u2019ve kept your place.' : foe?.hello}</blockquote>
                <div className="buttons"><button className="go" autoFocus disabled={busy} onClick={onPlay}>{view.match ? 'Go on with the match' : 'Sit down and play'}</button>{view.match || !onChange ? null : <button disabled={busy} onClick={onChange}>Change the deck</button>}</div>
                {children}
              </>
            ) : (
              <>
                <h3>{won ? 'You won.' : `${view.foe} won.`}</h3>
                <blockquote>{won ? foe?.lost : foe?.won}</blockquote>
                <p className="quiet waiting">The others are still playing their matches. Have a biscuit<i>.</i><i>.</i><i>.</i></p>
              </>
            )}
          </div>
        </section>
      )}
    </div>
  )
}

function Pairing({ t, now }: { t: PairingView; now: boolean }) {
  const side = (seat: number, name: string, wins: number) => <span className={`side${t.winner === seat ? ' won' : t.winner !== null ? ' lost' : ''}`}><Face name={nameOf(seat, name)} scale={2} bust /><b>{name}</b><i>{t.winner !== null || wins ? wins : ''}</i></span>
  return <div className={`pairing${t.a === 0 || t.b === 0 ? ' you' : ''}${now && t.winner === null ? ' now' : ''}`} title={t.how === 'coin' ? 'Settled by a coin' : undefined}><small>{t.for}</small>{side(t.a, t.nameA, t.winsA)}{side(t.b, t.nameB, t.winsB)}</div>
}

/** One's place, and what is handed over for it. */
function Prizes({ view, packs, choose, onChoose, onPacks, onHome }: Pick<HallProps, 'view' | 'packs' | 'choose' | 'onChoose' | 'onPacks' | 'onHome'>) {
  const p = view.prize ?? { place: view.place!, packs: 0, coins: 0, words: FOR_NOTHING[view.place! - 1] }, best = view.standings.filter(s => s.best === s.worst && s.best <= 3)
  return (
    <section className={`desk prize-giving place-${p.place}`} aria-label="Prizes">
      {best.length === 3 ? <div className="steps">{[1, 0, 2].map(i => <span key={i} className={`step s${i + 1}`}><Face name={nameOf(best[i].seat, best[i].name)} scale={4} /><b>{i + 1}</b></span>)}</div> : <Face name={null} scale={6} />}
      <div className="talks">
        <h3>{p.words}</h3>
        <div className="handed">
          {Array.from({ length: p.packs }, (_, i) => <span key={i} style={{ animationDelay: `${0.25 + i * 0.22}ms`.replace('ms', 's') }}><PackPicture set={view.set} name={packs ?? view.name} scale={1} /></span>)}
          {p.coins ? <span className="purse" style={{ animationDelay: `${0.25 + p.packs * 0.22}s` }}><Coins n={p.coins} /></span> : null}
        </div>
        {view.othersPlaying ? <p className="quiet">The others are still playing for the places above and below.</p> : null}
        <div className="buttons">
          {choose ? <button className="go" autoFocus onClick={onChoose}>{choose}</button> : p.packs ? <button className="go" onClick={onPacks}>Open {p.packs === 1 ? 'the pack' : 'the packs'}</button> : null}
          {choose ? null : <button className={p.packs ? '' : 'go'} onClick={onHome}>{view.prize ? 'Shake hands and go' : 'Done'}</button>}
        </div>
      </div>
    </section>
  )
}

/** The shop has its cards back, but for three of one's choice. */
export function Keeping({ view, pool, busy, onKeep, onLook }: { view: DraftView; pool: Pool | null; busy: boolean; onKeep: (cards: number[]) => void; onLook: Look }) {
  const { w, h } = useWindow(), keep = view.keep!, mine = useTiles(view.pool, pool, true), [chosen, setChosen] = useState<number[]>([]), [sure, setSure] = useState(false)
  const owes = (at: number) => Math.max(0, keep.worth[at] - keep.free), all = chosen.reduce((n, at) => n + owes(at), 0), short = all > view.coins
  // The dearest first, and as many rows as show them largest.
  const sorted = useMemo(() => [...mine].sort((a, b) => keep.worth[b.at] - keep.worth[a.at] || a.name.localeCompare(b.name)), [mine, keep.worth])
  const fit = (rows: number) => Math.min(170, (w - 60) / Math.ceil(sorted.length / rows) - 8, ((h - 236) / rows - 36) * 63 / 88), rows = [2, 3, 4, 5].reduce((a, b) => (fit(b) > fit(a) ? b : a)), across = Math.ceil(sorted.length / rows), width = Math.floor(fit(rows))
  const flip = (t: Tile) => { setSure(false); setChosen(c => (c.includes(t.at) ? c.filter(x => x !== t.at) : c.length < keep.count ? [...c, t.at] : [...c.slice(1), t.at])) }
  return (
    <div className="keeping">
      <h3>Choose {keep.count} to take home</h3>
      <p>For {th(view.place!)} place, cards worth up to <Coins n={keep.free} /> are free. For a dearer card you pay the difference.</p>
      <div className="keep-cards" ref={evenly} style={{ width: across * (width + 8) }}>
        {sorted.map(t => (
          <OneCard key={t.at} tile={t} width={width} onClick={flip} onLook={onLook} className={chosen.includes(t.at) ? 'chosen' : chosen.length === keep.count ? 'faded' : ''}>
            <span className={`owes${owes(t.at) ? ' pay' : ''}${owes(t.at) > view.coins ? ' dear' : ''}`}>{owes(t.at) ? <>pay <Coins n={owes(t.at)} /></> : <>worth <Coins n={keep.worth[t.at]} /></>}</span>
          </OneCard>
        ))}
      </div>
      <button className="go" disabled={busy || short} onClick={() => (chosen.length < keep.count && !sure ? setSure(true) : onKeep(chosen))}>
        {short ? <>That comes to <Coins n={all} />, and you have <Coins n={view.coins} /></> : chosen.length < keep.count ? (sure ? `Really only ${chosen.length || 'none'}?` : `${chosen.length} of ${keep.count} chosen`) : all ? <>Take them home for <Coins n={all} /></> : 'Take them home'}
      </button>
    </div>
  )
}
