import { useEffect, useState } from 'react'
import { faceOf, scanOf, useCard } from '../cards'
import { sameTarget, useDuel, useDuelActions } from '../store'
import type { ClockView, ObjectView, PlayerView, StackItemView } from '../types'
import { Card } from './Card'
import { ManaSymbol, RulesLine } from './Symbols'

function Clock({ clock }: { clock: ClockView | null }) {
  // The server sends the time left when the view was made; the running clock counts down here between views.
  const [now, setNow] = useState(() => Date.now())
  const [since, setSince] = useState(() => Date.now())
  useEffect(() => { setSince(Date.now()) }, [clock])
  useEffect(() => {
    if (!clock?.running) return
    const timer = window.setInterval(() => setNow(Date.now()), 500)
    return () => window.clearInterval(timer)
  }, [clock?.running])
  if (!clock) return null
  const left = Math.max(0, clock.remainingMs - (clock.running ? now - since : 0))
  const minutes = Math.floor(left / 60000)
  const seconds = Math.floor((left % 60000) / 1000)
  return <span className={`clock ${clock.running ? 'running' : ''} ${left < 60000 ? 'low' : ''}`}>{minutes}:{String(seconds).padStart(2, '0')}</span>
}

const MANA: [keyof PlayerView['pool'], string][] = [['w', '{W}'], ['u', '{U}'], ['b', '{B}'], ['r', '{R}'], ['g', '{G}'], ['c', '{C}']]

export function PlayerPanel({ player, me }: { player: PlayerView; me: boolean }) {
  const view = useDuel((s) => s.view)
  const prompt = useDuel((s) => s.prompt)
  const selected = useDuel((s) => s.ui.selected)
  const actions = useDuelActions()
  const candidate = prompt?.kind === 'targets' && prompt.candidates?.some((x) => x.player === player.id)
  const picked = selected.some((x) => sameTarget(x, { player: player.id }))
  const active = view?.activePlayer === player.id
  const priority = view?.priorityPlayer === player.id && !view?.over
  return (
    <div className={`player-panel ${me ? 'me' : 'opponent'} ${candidate ? 'hl-candidate' : ''} ${picked ? 'hl-selected' : ''}`} data-pid={player.id} onClick={() => actions.clickPlayer(player)}>
      <div className="player-top">
        <Clock clock={player.clock} />
        {active ? <span className="badge active" title="Active player">turn</span> : null}
        {priority ? <span className="badge priority" title="Has priority">priority</span> : null}
      </div>
      <div className="player-life">
        <span className="life">{player.life}</span>
        {player.poison ? <span className="poison" title="Poison counters">☠ {player.poison}</span> : null}
      </div>
      <div className="player-name">{player.name}</div>
      <div className="player-zones">
        <span title="Library">📚 {player.libraryCount}</span>
        <span title="Hand">✋ {player.hand.length}</span>
        <button title="Graveyard" onClick={(e) => { e.stopPropagation(); actions.openZone({ player: player.id, zone: 'Graveyard' }) }}>🪦 {player.graveyard.length}</button>
        <button title="Exile" onClick={(e) => { e.stopPropagation(); actions.openZone({ player: player.id, zone: 'Exile' }) }}>⛔ {player.exile.length}</button>
        {player.libraryKnown.length > 0 ? <button title="Known library cards" onClick={(e) => { e.stopPropagation(); actions.openZone({ player: player.id, zone: 'Library' }) }}>👁 {player.libraryKnown.length}</button> : null}
      </div>
      <div className="player-pool">
        {MANA.filter(([k]) => player.pool[k] > 0).map(([k, s]) => <span key={k}><ManaSymbol symbol={s} />{player.pool[k]}</span>)}
      </div>
    </div>
  )
}

function StackEntry({ item }: { item: StackItemView }) {
  const view = useDuel((s) => s.view)
  const actions = useDuelActions()
  const mine = item.controller === view?.viewer
  const named = (t: { object?: number | null; player?: number | null }) =>
    t.player != null ? view?.players.find((p) => p.id === t.player)?.name : view?.objects.find((o) => o.id === t.object)?.name ?? 'a card'
  return (
    <div className={`stack-item ${mine ? 'mine' : 'theirs'}`} data-sid={item.id}
      onMouseEnter={() => actions.hover(item.source != null ? { object: item.source } : item.cardName ? { cardName: item.cardName } : null)}
      onMouseLeave={() => actions.hover(null)}>
      <div className="stack-kind">{item.kind === 'Spell' ? item.sourceName : `${item.kind === 'Triggered' ? 'Trigger' : 'Ability'}: ${item.sourceName ?? ''}`}</div>
      {item.kind !== 'Spell' ? <div className="stack-text"><RulesLine text={item.text} /></div> : null}
      {item.x ? <div className="stack-x">X = {item.x}</div> : null}
      {item.targets.length ? <div className="stack-targets">→ {item.targets.map(named).join(', ')}</div> : null}
    </div>
  )
}

export function StackPanel() {
  const stack = useDuel((s) => s.view?.stack)
  if (!stack?.length) return null
  return (
    <div className="stack-panel">
      <div className="rail-heading">Stack</div>
      {stack.map((item) => <StackEntry key={item.id} item={item} />)}
    </div>
  )
}

/** The hovered card, large: the full scan where there is one, else our frame. */
export function Preview() {
  const hover = useDuel((s) => s.ui.hover)
  const object = useDuel((s) => (s.ui.hover?.object != null ? s.view?.objects.find((o) => o.id === s.ui.hover!.object) : undefined))
  const name = object && !object.hidden ? object.cardName ?? object.name : hover?.cardName
  const entry = useCard(name)
  const face = faceOf(entry, object?.name ?? hover?.cardName, object?.backFace)
  const scan = scanOf(entry, face)
  const [failed, setFailed] = useState<string | null>(null)
  if (!hover || (!object && !hover.cardName) || object?.hidden) return <div className="preview empty" />
  return (
    <div className="preview">
      {scan && !object?.token && failed !== scan ? <img className="preview-scan" src={scan} alt={name} onError={() => setFailed(scan)} /> : <Card object={object} cardName={hover.cardName} width={250} />}
      {object ? <LiveFacts object={object} /> : null}
      {face?.artist ? <div className="preview-credit">Illustrated by {face.artist}{entry ? ` · ${entry.setName}` : ''}</div> : null}
    </div>
  )
}

/** What's true of the object now that the printed card doesn't say. */
function LiveFacts({ object }: { object: ObjectView }) {
  const facts: string[] = []
  if (object.power != null && (object.power !== object.basePower || object.toughness !== object.baseToughness)) facts.push(`${object.power}/${object.toughness} now`)
  if (object.damage) facts.push(`${object.damage} damage`)
  for (const [kind, n] of Object.entries(object.counters ?? {})) if (n) facts.push(`${n} ${kind} counter${n === 1 ? '' : 's'}`)
  if (object.keywords?.length) facts.push(object.keywords.join(', '))
  if (object.skipped?.length) facts.push(`engine skipped: ${object.skipped.join(', ')}`)
  if (facts.length === 0) return null
  return <div className="preview-facts">{facts.map((f) => <div key={f}>{f}</div>)}</div>
}
