import { topOfStack } from '../pointed'
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { prefetchCards } from '../cards'
import { shown, useDuel, useDuelActions } from '../store'
import { stepInWords, type DeckEntry, type LogLine, type ObjectView } from '../types'
import { Card } from './Card'
import { CardSlot } from './Board'
import { sortingOf } from '../sorting'
import { logParts } from '../logText'

/**
 * The game log, MTGO style: one line per thing that happened, newest at the bottom; hover a line to see the game as it
 * was then, its card, its step and its targets. Players, cards, zones and amounts are set apart in colour; the search box
 * keeps the lines with what's typed (card names offered as it's typed).
 */
export function LogPanel() {
  const log = useDuel((s) => s.log)
  const show = useDuel((s) => s.ui.showLog)
  const players = useDuel((s) => s.view?.players)
  const viewer = useDuel((s) => s.view?.viewer)
  const actions = useDuelActions()
  // Debug: each line can be pointed out to the assistant.
  const ask = useDuel((s) => (s.status?.debug ?? false) && !!actions.transport.assistantSend)
  const end = useRef<HTMLDivElement>(null)
  const [query, setQuery] = useState('')
  // Clicking a line copies its text; dragging across lines marks them as it goes and copies them all on release, one
  // line each. What was copied is marked a moment.
  const [copied, setCopied] = useState<number[]>([])
  const [drag, setDrag] = useState<{ from: number; to: number } | null>(null)
  const wanted = query.trim().toLowerCase()
  const lines = wanted ? log.filter((x) => x.text.toLowerCase().includes(wanted)) : log
  const span = (d: { from: number; to: number }) => {
    const a = lines.findIndex((x) => x.index === d.from)
    const b = lines.findIndex((x) => x.index === d.to)
    return a < 0 || b < 0 ? [] : lines.slice(Math.min(a, b), Math.max(a, b) + 1)
  }
  const dragged = new Set(drag ? span(drag).map((x) => x.index) : [])
  const copy = (picked: LogLine[]) => {
    if (picked.length === 0) return
    const marks = picked.map((x) => x.index)
    void navigator.clipboard?.writeText(picked.map((x) => x.text).join('\n')).then(() => {
      setCopied(marks)
      window.setTimeout(() => setCopied((x) => (x === marks ? [] : x)), 1200)
    })
  }
  const latest = useRef(drag)
  latest.current = drag
  const spanOf = useRef(span)
  spanOf.current = span
  useEffect(() => {
    if (!drag) return
    const up = () => {
      const d = latest.current
      setDrag(null)
      if (d) copy(spanOf.current(d))
    }
    window.addEventListener('mouseup', up)
    return () => window.removeEventListener('mouseup', up)
    // Listening from the press until the release; the latest range is read through the refs.
  }, [drag != null])
  const cardNames = useMemo(() => [...new Set(log.flatMap((x) => x.cards ?? []))].sort(), [log])
  const opponents = (players ?? []).filter((p) => p.id !== viewer).map((p) => p.name)
  // Braces: scrollIntoView returns a promise in newer browsers, and an effect may only return a cleanup function.
  useEffect(() => { if (!wanted) void end.current?.scrollIntoView({ block: 'end' }) }, [log.length, show, wanted])
  if (!show) return null
  return (
    <div className="log-panel">
      <div className="rail-heading">Game log <button className="link" onClick={actions.toggleLog}>hide</button></div>
      <div className="log-search">
        <input type="search" placeholder="Search the log" value={query} list="log-card-names" onChange={(e) => setQuery(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Escape') setQuery('') }} aria-label="Search the game log" />
        <datalist id="log-card-names">{cardNames.map((n) => <option key={n} value={n} />)}</datalist>
        {wanted ? <span className="hint">{lines.length} of {log.length}</span> : null}
      </div>
      <div className="log-lines" onMouseLeave={() => actions.snapTo(null)}>
        {copied.length > 0 ? <div className="log-copied" role="status">Copied{copied.length > 1 ? ` ${copied.length} lines` : ''}</div> : null}
        {lines.map((line) => (
          <div key={line.index} className={`log-line log-${line.kind}${copied.includes(line.index) ? ' copied' : ''}${dragged.has(line.index) ? ' dragged' : ''}`}
            onMouseDown={(e) => { if (e.button !== 0 || (e.target instanceof Element && e.target.closest('button'))) return; e.preventDefault(); setDrag({ from: line.index, to: line.index }) }}
            onMouseEnter={() => { if (drag) setDrag({ ...drag, to: line.index }); actions.snapTo(line); if (line.objects?.length) actions.hover({ object: line.objects[0] }) }}
            onMouseLeave={() => actions.hover(null)}>
            {line.kind === 'turn' ? <b>{line.text}</b> : <LogText line={line} opponents={opponents} />}
            {ask ? (
              <button className="log-ask" title="Ask the assistant about this line"
                onClick={(e) => { e.stopPropagation(); actions.askAbout(`log #${line.index} (turn ${line.turn}, ${stepInWords(line.step)}): ${line.text}`) }}>Ask</button>
            ) : null}
          </div>
        ))}
        <div ref={end} />
      </div>
    </div>
  )
}

/** A log line with its players, cards, zones and amounts set apart, each in its colour. */
function LogText({ line, opponents }: { line: LogLine; opponents: string[] }) {
  const parts = logParts(line.text, line.cards ?? [], opponents)
  return <>{parts.map((p, i) => (p.kind ? <span key={i} className={`lt-${p.kind}`}>{p.text}</span> : p.text))}</>
}


/** A graveyard, exile or the known part of a library, opened from a player's panel. */
export function ZoneViewer() {
  const zone = useDuel((s) => s.ui.zone)
  const view = useDuel((s) => s.view)
  const actions = useDuelActions()
  const debug = useDuel((s) => s.status?.debug ?? false)
  // Peeking at a hand (debug) shows hidden cards while the viewer is open, unless they were shown already.
  const peeking = zone?.zone === 'Hand' && zone.player !== view?.viewer && debug && actions.transport.interactive
  const alreadyRevealed = useDuel((s) => s.view?.revealAll ?? false)
  const [wasRevealed] = useState(alreadyRevealed)
  useEffect(() => {
    if (!peeking || wasRevealed) return
    void actions.setRevealAll(true)
    return () => { void actions.setRevealAll(false) }
  }, [peeking, wasRevealed, actions])
  if (!zone || !view) return null
  const player = view.players.find((p) => p.id === zone.player)
  const ids = zone.zone === 'Graveyard' ? player?.graveyard : zone.zone === 'Exile' ? player?.exile : zone.zone === 'Hand' ? player?.hand : player?.libraryKnown
  const cards = (ids ?? []).map((id) => view.objects.find((o) => o.id === id)).filter((x): x is ObjectView => !!x && (zone.zone !== 'Hand' || zone.player === view.viewer || peeking || !x.hidden))
  return (
    <ZoneCards cards={cards} title={`${player?.name}: ${zone.zone === 'Library' ? 'known library cards' : zone.zone === 'Hand' ? (peeking ? 'hand (peeking)' : 'revealed hand') : zone.zone.toLowerCase()} (${cards.length})`} />
  )
}

/** The opened zone's cards, as large as the battlefield's. */
function ZoneCards({ cards, title }: { cards: ObjectView[]; title: string }) {
  const actions = useDuelActions()
  const width = useDuel((s) => s.fieldCardWidth) || 140
  return (
    <div className="modal-backdrop" onClick={() => actions.openZone(null)}>
      <div className="modal zone-viewer" onClick={(e) => e.stopPropagation()}>
        <div className="modal-title">{title}</div>
        <div className="zone-cards">
          {cards.length === 0 ? <div className="empty">Empty</div> : [...cards].reverse().map((o) => <CardSlot key={o.id} object={o} width={width} />)}
        </div>
        <button onClick={() => actions.openZone(null)}>Close</button>
      </div>
    </div>
  )
}

/**
 * The cards a prompt offers that the table doesn't show (the top of a library being looked at, a graveyard, exile, an
 * opponent's revealed hand), laid out over the table to click like any other candidate. Cards on the battlefield, on the
 * stack and in the player's own hand are chosen where they are.
 */
export function ChoiceTray() {
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const selected = useDuel((s) => s.ui.selected)
  const cardSize = useDuel((s) => s.prefs.cardSize)
  const fieldWidth = useDuel((s) => s.fieldCardWidth)
  const actions = useDuelActions()
  const [hidden, setHidden] = useState<number | null>(null)
  if (!prompt || !view || (prompt.kind !== 'targets' && prompt.kind !== 'bottom')) return null
  // The cards as large as the battlefield draws them, so the tray grows to hold them (wrapping onto more rows if need be).
  const width = fieldWidth || cardSize
  const count = selected.length
  const ok = count >= prompt.min && count <= prompt.max
  const sorting = sortingOf(prompt.text)
  // Cards found by searching a library are anywhere in it; those looked at or revealed are on top.
  const searching = /^search\b/i.test(prompt.text)
  const offTable = (prompt.candidates ?? [])
    .map((x) => (x.object != null ? view.objects.find((o) => o.id === x.object) : undefined))
    .filter((o): o is ObjectView => !!o && o.zone !== 'Battlefield' && o.zone !== 'Stack' && !(o.zone === 'Hand' && o.owner === view.viewer))
  if (offTable.length === 0) return null
  // When choosing from an opponent's revealed hand (Cracked Skull, Thoughtseize, Duress), show the rest of their
  // revealed hand too (such as lands that aren't legal discard targets) so the player sees everything revealed.
  const shownOffTable = [...offTable]
  for (const owner of new Set(offTable.filter((o) => o.zone === 'Hand' && o.owner !== view.viewer).map((o) => o.owner))) {
    const handIds = view.players.find((p) => p.id === owner)?.hand ?? []
    for (const id of handIds) {
      if (shownOffTable.some((o) => o.id === id)) continue
      const card = view.objects.find((o) => o.id === id && !o.hidden)
      if (card) shownOffTable.push(card)
    }
  }
  if (hidden === prompt.seq) {
    return <button className="choice-tray-show" onClick={() => setHidden(null)}>Show the cards to choose from ({shownOffTable.length})</button>
  }
  const whose = (o: ObjectView) => (o.owner === view.viewer ? 'your' : `${view.players.find((p) => p.id === o.owner)?.name ?? 'their'}'s`)
  return (
    <div className="choice-tray">
      <div className="choice-tray-heading">
        <span>{prompt.text}</span>
        <button className="link" onClick={() => setHidden(prompt.seq)} title="Hide these to see the table">hide</button>
      </div>
      <div className="choice-tray-cards">
        {shownOffTable.map((o) => (
          <div key={o.id} className="choice-tray-card">
            <CardSlot object={o} width={width} />
            <div className="choice-tray-zone">{o.zone === 'Library' ? (searching ? `${whose(o)} library` : `top of ${whose(o)} library`) : `${whose(o)} ${o.zone.toLowerCase()}`}</div>
            {sorting ? <div className={`choice-tray-fate ${selected.some((x) => x.object === o.id) ? 'away' : ''}`}>{selected.some((x) => x.object === o.id) ? sorting.away : sorting.kept}</div> : null}
          </div>
        ))}
      </div>
      {/* The prompt's own buttons, here too, by the cards they're about. */}
      <div className="choice-tray-buttons">
        {!(prompt.min === 1 && prompt.max === 1) ? <button className="primary" disabled={!ok} onClick={actions.submit}>Done</button> : null}
        {prompt.cancelable ? <button onClick={actions.cancel} title="Escape">Cancel</button> : null}
      </div>
    </div>
  )
}

/**
 * Ordering triggers that triggered together, as the cards: each ability's source with what it does, over the table; the
 * one clicked resolves first of those left, and the rest are asked again.
 */
export function TriggerOrderTray() {
  const prompt = useDuel((s) => s.prompt)
  const view = useDuel((s) => s.view)
  const fieldWidth = useDuel((s) => s.fieldCardWidth)
  const actions = useDuelActions()
  const [hidden, setHidden] = useState<number | null>(null)
  if (!prompt || !view || prompt.kind !== 'choose' || !prompt.choiceObjects?.length) return null
  if (hidden === prompt.seq) return <button className="choice-tray-show" onClick={() => setHidden(null)}>Show the abilities to order ({prompt.choiceObjects.length})</button>
  const width = Math.min(fieldWidth || 160, 200)
  return (
    <div className="choice-tray trigger-order">
      <div className="choice-tray-heading">
        <span>Your abilities triggered together: click the one to resolve first</span>
        <button className="link" onClick={() => setHidden(prompt.seq)} title="Hide these to see the table">hide</button>
      </div>
      <div className="choice-tray-cards">
        {prompt.choiceObjects.map((id, i) => {
          const object = view.objects.find((o) => o.id === id)
          const text = prompt.choices?.[i] ?? ''
          return (
            <div key={i} className="choice-tray-card trigger-order-card" onClick={() => actions.chooseIndex(i)}
              onMouseEnter={() => actions.hover(object ? { object: object.id } : { cardName: text.split(/[:(]/)[0].trim() })} onMouseLeave={() => actions.hover(null)}>
              {object ? <Card object={object} width={width} highlight="candidate" /> : <Card cardName={text.split(/[:(]/)[0].trim()} width={width} highlight="candidate" />}
              <div className="trigger-order-text">{text}</div>
            </div>
          )
        })}
      </div>
    </div>
  )
}

/** Between games and at the end: the score, how each game ended, and sideboarding. */
export function MatchOverlay({ seat, onExit }: { seat: number; onExit?: () => void }) {
  const status = useDuel((s) => s.status)
  const view = useDuel((s) => s.view)
  const [dismissed, setDismissed] = useState<number | null>(null)
  const [next, setNext] = useState<{ game: number; cards: ObjectView[]; shown: number } | null>(null)
  const actions = useDuelActions()
  if (!status) return null
  const last = status.games[status.games.length - 1]
  const name = (s: number | null) => (s == null ? 'nobody' : status.seats[s]?.name)
  if (status.phase === 'sideboarding') return <Sideboard seat={seat} />
  if (status.phase === 'error') {
    return (
      <div className="modal-backdrop"><div className="modal">
        <div className="modal-title">The match stopped with an error</div>
        <pre className="error-text">{status.error}</pre>
        {onExit ? <button onClick={onExit}>Back to setup</button> : null}
      </div></div>
    )
  }
  const gameOver = view?.over || status.phase === 'over'
  if (!gameOver || !last || dismissed === status.games.length) return null
  // As on MTGO: what would have been drawn next, one card a click.
  const drawn = next?.game === last.gameNumber ? next : null
  const drawNext = async () => {
    if (drawn) return setNext({ ...drawn, shown: drawn.shown + 1 })
    const cards = await actions.transport.nextCards!().catch(() => [])
    setNext({ game: last.gameNumber, cards, shown: 1 })
  }
  const left = drawn ? drawn.cards.length - drawn.shown : null
  return (
    <div className="modal-backdrop"><div className="modal match-over">
      <div className="modal-title">{last.winnerSeat === seat ? 'You won' : last.winnerSeat == null ? 'Draw' : 'You lost'} game {last.gameNumber}</div>
      <div>{name(last.winnerSeat)} won: {last.reason} (turn {last.turns})</div>
      {status.bestOf > 1 ? <div className="score">Match score: {status.seats.map((s) => `${s.name} ${status.score[s.index]}`).join(' – ')}</div> : null}
      {last.winnerSeat != null && status.games.some((g) => g.reason.startsWith('engine error')) ? <pre className="error-text">{status.error}</pre> : null}
      {drawn && drawn.cards.length > 0 ? (
        <div className="zone-cards next-cards">
          {drawn.cards.slice(0, drawn.shown).map((x) => <Card key={x.id} object={x} width={130} />)}
        </div>
      ) : drawn ? <div className="hint">No cards were left in your library.</div> : null}
      <div className="modal-buttons">
        {actions.transport.nextCards ? (
          <button onClick={() => void drawNext()} disabled={left !== null && left <= 0} title="What you would have drawn, one card at a time">
            Draw next card{left !== null && left > 0 ? ` (${left} left)` : ''}
          </button>
        ) : null}
        <button onClick={() => setDismissed(status.games.length)}>Look at the board</button>
        {status.phase === 'over' && onExit ? <button className="primary" onClick={onExit}>New match</button> : null}
      </div>
      {status.phase !== 'over' ? <div className="hint">Next game starting…</div> : null}
    </div></div>
  )
}

/** Moving cards between main deck and sideboard before the next game. */
function Sideboard({ seat }: { seat: number }) {
  const status = useDuel((s) => s.status)
  const actions = useDuelActions()
  const me = status?.seats[seat]
  const [main, setMain] = useState<DeckEntry[]>(me?.main ?? [])
  const [side, setSide] = useState<DeckEntry[]>(me?.sideboard ?? [])
  const [error, setError] = useState<string | null>(null)
  useLayoutEffect(() => prefetchCards([...main, ...side].map((x) => x.name)), [main, side])
  if (!me) return null
  const move = (name: string, from: DeckEntry[], to: DeckEntry[], setFrom: (x: DeckEntry[]) => void, setTo: (x: DeckEntry[]) => void) => {
    setFrom(from.flatMap((x) => (x.name !== name ? [x] : x.count > 1 ? [{ ...x, count: x.count - 1 }] : [])))
    setTo(to.some((x) => x.name === name) ? to.map((x) => (x.name === name ? { ...x, count: x.count + 1 } : x)) : [...to, { name, count: 1 }])
  }
  const count = (list: DeckEntry[]) => list.reduce((n, x) => n + x.count, 0)
  const submit = async () => setError(await actions.transport.submitDeck(main, side))
  return (
    <div className="modal-backdrop"><div className="modal sideboard">
      <div className="modal-title">Sideboarding for game {(status?.gameNumber ?? 0) + 1} — click a card to move it</div>
      {me.submitted ? <div className="hint">Submitted. Waiting for the next game…</div> : null}
      <div className="sideboard-columns">
        <DeckColumn title={`Main deck (${count(main)})`} list={main} onPick={(n) => move(n, main, side, setMain, setSide)} />
        <DeckColumn title={`Sideboard (${count(side)})`} list={side} onPick={(n) => move(n, side, main, setSide, setMain)} />
      </div>
      {error ? <div className="error-text">{error}</div> : null}
      <div className="modal-buttons"><button className="primary" onClick={submit}>Ready</button></div>
    </div></div>
  )
}

function DeckColumn({ title, list, onPick }: { title: string; list: DeckEntry[]; onPick: (name: string) => void }) {
  const actions = useDuelActions()
  return (
    <div className="deck-column">
      <div className="rail-heading">{title}</div>
      {list.map((x) => (
        <div key={x.name} className="deck-line" onClick={() => onPick(x.name)}
          onMouseEnter={() => actions.hover({ cardName: x.name })} onMouseLeave={() => actions.hover(null)}>
          {x.count} {x.name}
        </div>
      ))}
    </div>
  )
}

/** Lines from blockers to what they block, from attackers to the planeswalker or battle they attack, and from the top of the stack to its targets. */
export function Arrows() {
  const view = useDuel(shown)
  const ui = useDuel((s) => s.ui)
  const logLine = useDuel((s) => s.logLine)
  const stackHover = useDuel((s) => s.stackHover)
  const [lines, setLines] = useState<{ x1: number; y1: number; x2: number; y2: number; kind: string }[]>([])
  const measure = () => {
    const center = (selector: string) => {
      const el = document.querySelector(selector)
      if (!el) return null
      const r = el.getBoundingClientRect()
      // (Of a card under others in a pile, the part that shows.)
      const strip = Number(el.getAttribute('data-strip') ?? 0)
      return { x: r.left + r.width / 2, y: r.top + (strip || r.height) / 2 }
    }
    const next: typeof lines = []
    const link = (from: string, to: string, kind: string) => {
      const a = center(from)
      const b = center(to)
      if (!a || !b) return
      // (An attack's stops short of the middle, where what its target would lose is shown.)
      const length = Math.hypot(b.x - a.x, b.y - a.y)
      const keep = kind === 'attack' && length > 100 ? 1 - 36 / length : 1
      next.push({ x1: a.x, y1: a.y, x2: a.x + (b.x - a.x) * keep, y2: a.y + (b.y - a.y) * keep, kind })
    }
    for (const o of view?.objects ?? []) for (const attacker of o.blocking ?? []) link(`[data-oid="${o.id}"]`, `[data-oid="${attacker}"]`, 'block')
    for (const b of ui.blocks) link(`[data-oid="${b.blocker}"]`, `[data-oid="${b.attacker}"]`, 'block')
    // (An attack on a player needs no line: it's what an attack without one is.)
    for (const o of view?.objects ?? []) if (o.attacking && o.attackTarget?.object != null) link(`[data-oid="${o.id}"]`, `[data-oid="${o.attackTarget.object}"]`, 'attack')
    for (const id of ui.attackers) if (ui.attackAt[id]?.object != null) link(`[data-oid="${id}"]`, `[data-oid="${ui.attackAt[id].object}"]`, 'attack')
    const top = topOfStack(view?.stack, stackHover)
    const to = (t: { player?: number | null; object?: number | null }) => (t.player != null ? `[data-pid="${t.player}"]` : `[data-oid="${t.object}"]`)
    // A hovered log line's targets, from what targeted them: the spell on the stack, or the permanent whose ability it was.
    const source = logLine?.objects?.[0]
    if (logLine?.targets?.length && source != null) {
      const item = view?.stack.find((x) => x.source === source)
      const from = document.querySelector(`[data-oid="${source}"]`) ? `[data-oid="${source}"]` : item ? `[data-sid="${item.id}"]` : null
      if (from) for (const t of logLine.targets) link(from, to(t), 'log')
    } else if (top) for (const t of top.targets) link(`[data-sid="${top.id}"]`, to(t), 'target')
    setLines((was) => (JSON.stringify(was) === JSON.stringify(next) ? was : next))
    return next.length > 0
  }
  // The cards still move and change size once it's drawn (a card taps, a row makes room), so while there are arrows they keep up.
  useLayoutEffect(() => {
    if (!measure()) return
    const timer = setInterval(measure, 100)
    return () => clearInterval(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [view, ui.blocks, ui.attackers, ui.attackAt, logLine, stackHover])
  if (lines.length === 0) return null
  return (
    <svg className="arrows">
      <defs>
        <marker id="arrowhead" markerWidth="8" markerHeight="8" refX="6" refY="4" orient="auto"><path d="M0,0 L8,4 L0,8 z" /></marker>
      </defs>
      {lines.map((l, i) => <line key={i} className={`arrow arrow-${l.kind}`} x1={l.x1} y1={l.y1} x2={l.x2} y2={l.y2} markerEnd="url(#arrowhead)" />)}
    </svg>
  )
}

/** A card shown by name, at a size (decklists, previews). */
export function NamedCard({ name, width }: { name: string; width: number }) {
  return <Card cardName={name} width={width} />
}
