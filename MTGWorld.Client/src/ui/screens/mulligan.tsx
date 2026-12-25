import { useEffect, useMemo, useState } from 'react'
import { beastOf, paintBeast } from '../../art/bestiary.ts'
import { paintCharacter } from '../../art/characters.ts'
import { engraved } from '../../art/engraving.ts'
import { wear } from '../../art/hats.ts'
import { small } from '../../cards/small.ts'
import { usePlayer } from '../../cards/world.ts'
import { KEEPS } from '../../world/guardians/keeps.ts'
import { PASSES } from '../../world/guardians/passes.ts'
import { lookArt } from '../../art/looks/index.ts'
import { ROBBERS_CAST } from '../../world/robbers/cast.ts'
import type { Look } from '../../world/sim/types.ts'
import { lookOf } from '../../world/company/who.ts'
import type { Edition, Piece } from '../../world/mulligan/edition.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import { NOBODY, paperOn } from '../../world/systems/paper.ts'
import type { Game } from '../../game.ts'
import { Sprite } from '../small/Sprite.tsx'
import '../small/mulligan.css'
import type { Screen, ScreenProps } from './screen.ts'

const DAYS = ['Monday', 'Tuesday', 'Also Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Nearly Sunday', 'Sunday']
const BYLINES = ['by our correspondent, who was hiding', 'by somebody who was told', 'from our man in the bushes', 'by a witness, with his eyes shut', 'by the editor\u2019s nephew', 'as overheard at the inn', 'by a person who wishes to be named']
const CAPTIONS = ['as described to our artist over a wall.', 'or somebody very like them.', 'in happier times.', 'Our artist ran out of patience at the feet.', 'drawn from memory, by someone who wasn\u2019t there.', 'The likeness is said to be unkind.']
/** The problem, as it has stood since Alpha: white below, and nine pawns to it. */
const BOARD = ['r..k..Rr', 'pp.b.ppp', '..n.p...', '.q.pP...', 'P..P.nQ.', '.PN..P..', 'P.P.BPPP', 'B..RK...'], MEN: Record<string, string> = { k: '\u265a', q: '\u265b', r: '\u265c', b: '\u265d', n: '\u265e', p: '\u265f' }

/** What somebody in a story looks like, by the name the paper has for them: a guardian, a robber, or a creature by its card, with or without its article. */
const faceOf = (foe: string) => [...KEEPS, ...PASSES, ...ROBBERS_CAST].find(g => g.name === foe)?.look ?? lookOf(foe) ?? lookOf(foe.replace(/^(the|an?) /i, ''))

/** Whom the picture on the front is of: the other one, if the first story is of one, or else the player as they are, hat and all. */
function Front({ lead, game, name, n }: { lead: Piece; game: Game; name: string; n: number }) {
  const known = lead.foe && faceOf(lead.foe), look = known && (beastOf(known) || lookArt(known)?.dressed) ? known : null, hat = hatsOn(game.sim).worn
  const of = useMemo(() => {
    if (look) { const p = beastOf(look) ? paintBeast(look, 'front', 0) : paintCharacter(look as Look, 4, 'front', 0), k = p.h > 60 ? 3 : p.h > 44 ? 4 : 5; return engraved(p, k) }
    const p = paintCharacter('hero', game.sim.color, 'quarter', 1)
    return engraved(hat ? wear(p, hat, 'quarter', 1) : p, 8, 24)
  }, [look, hat, game])
  return <figure><Sprite of={of} k={1} label={look ? lead.foe! : name} /><figcaption><b>{look ? lead.foe : name}</b>, {CAPTIONS[n % CAPTIONS.length]}</figcaption></figure>
}

function Mulligan({ onClose, game }: ScreenProps) {
  const paper = paperOn(game.sim), player = usePlayer()
  paper.known = (player?.parts?.save as { name: string | null } | undefined)?.name ?? null
  const [issue, setIssue] = useState<Edition | null>(null), [trouble, setTrouble] = useState<string | null>(null), [name, setName] = useState(paper.called === NOBODY ? '' : paper.called), [sent, setSent] = useState(false)
  useEffect(() => { small.news().then(news => setIssue(paper.read(game.sim, news)), () => setTrouble('There is no paper today. The printing press is stuck.')) }, [paper, game])
  if (trouble) return <div className="sheet"><p className="trouble">{trouble}</p></div>
  if (!issue) return <div className="sheet"><p className="trouble">The ink is still wet…</p></div>
  const [lead, ...rest] = issue.stories, n = issue.number
  const correct = () => { if (!name.trim()) return; paper.call(name); setSent(true) }
  return (
    <div className="sheet news-sheet" onClick={e => { if (e.target === e.currentTarget) onClose() }}>
      <article className="news" aria-label="The Daily Mulligan">
        <button className="fold" onClick={onClose}>Fold it up</button>
        <header className="masthead">
          <div className="ear"><b>Weather</b>{issue.weather}</div>
          <div><h1>The Daily Mulligan</h1><p>If at first you don’t like it, draw again</p></div>
          <div className="ear"><b>Price</b>One egg. Yesterday’s, half an egg. Tomorrow’s, by arrangement.</div>
        </header>
        <div className="dateline"><span>No. {n.toLocaleString('en-US')}</span><span>{issue.town}, {DAYS[issue.day % DAYS.length]}</span><span>Printed on both sides</span></div>
        <div className="front">
          <section className="lead">
            <h2>{lead.headline}</h2>
            <p className="by">{BYLINES[n % BYLINES.length]}</p>
            <Front lead={lead} game={game} name={paper.called} n={n} />
            <p className="first">{lead.body}</p>
            {rest[3] ? <div className="piece under"><h3>{rest[3].headline}</h3><p>{rest[3].body}</p></div> : null}
          </section>
          <section className="column">
            {rest.slice(0, 2).map((s, i) => <div key={s.headline} className="piece"><h3>{s.headline}</h3><p className="by">{BYLINES[(n + i + 2) % BYLINES.length]}</p><p>{s.body}</p></div>)}
          </section>
          <section className="column">
            {rest.slice(2, 3).map(s => <div key={s.headline} className="piece"><h3>{s.headline}</h3><p>{s.body}</p></div>)}
            <div className="piece chess">
              <h4>The Chess Corner</h4>
              <h3>{issue.chess.headline}</h3>
              <div className="board" role="img" aria-label="A chess problem. White has nine pawns.">{BOARD.flatMap((row, y) => [...row].map((c, x) => <i key={`${x}/${y}`} className={(x + y) % 2 ? 'dark' : undefined}>{c === '.' ? '' : <span className={c === c.toLowerCase() ? 'black' : 'white'}>{MEN[c.toLowerCase()]}</span>}</i>))}</div>
              <p>{issue.chess.body}</p>
            </div>
          </section>
        </div>
        <div className="below">
          <section className="ads"><h4>Small Advertisements</h4><div>{issue.ads.map(a => <p key={a.body}><b>{a.title.toUpperCase()}.</b> {a.body}</p>)}</div></section>
          <section><h4>Letters to the Editor</h4><p>{issue.letter.body}</p><p className="signed">{issue.letter.from}</p></section>
          <section><h4>Your Stars</h4><p>{issue.horoscope}</p>
            <h4>Corrections</h4><p>{issue.correction}</p>
            <div className="slip">
              {sent ? <p>Thank you, {paper.called}. We’ll get it wrong some other way.</p> : <>
                <label htmlFor="slip-name">{paper.called === NOBODY ? 'We\u2019d like to write about you, but we don\u2019t know your name. It is:' : 'We have your name down as this. If it isn\u2019t, it is:'}</label>
                <span><input id="slip-name" maxLength={18} value={name} placeholder={paper.called} onChange={e => setName(e.target.value)} onKeyDown={e => { e.stopPropagation(); if (e.key === 'Enter') correct() }} /><button onClick={correct}>Send</button></span>
              </>}
            </div>
          </section>
        </div>
      </article>
    </div>
  )
}

/** The newspaper, on a stand in every town. */
export const mulligan: Screen = { name: 'mulligan', component: Mulligan, waiting: 'The ink is still wet\u2026' }
