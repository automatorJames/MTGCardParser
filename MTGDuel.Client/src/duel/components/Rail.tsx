import { useCallback, useEffect, useState, type MouseEvent } from 'react'
import { faceOf, pictures, scanOf, useCard } from '../cards'
import { spoken } from '../keywords'
import { sameTarget, useDuel, useDuelActions, shown } from '../store'
import { useBlockPreview } from '../useBlockPreview'
import type { CardEntry, ClockView, ObjectView, PlayerView } from '../types'
import { Card } from './Card'
import { ManaSymbol } from './Symbols'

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

/** A hand that holds a fan of cards. */
function HandIcon() {
  return (
    <svg className="hand-icon" viewBox="0 0 48 44" aria-hidden="true">
      <g fill="#f2ead6" stroke="#2a2118" strokeWidth="1.4">
        {[-32, -11, 11, 32].map((turn) => (
          <g key={turn} transform={`rotate(${turn} 24 42)`}>
            <rect x="16.5" y="4" width="15" height="24" rx="2" />
            <rect x="19" y="6.8" width="10" height="9" rx="1" fill="#8a6a3c" stroke="none" />
          </g>
        ))}
      </g>
      <g fill="#e7b58c" stroke="#4a2c1c" strokeWidth="1.4" strokeLinejoin="round">
        <path d="M15 33 C14 27 20 25.500 24 25.500 C30 25.500 35 28 34 34 L32 43.300 L17 43.300 Z" />
        <path d="M34 34.500 C37 32 38 28.500 36.500 26 C34.800 24.200 32.600 26 32 29" />
        {[0, 1, 2, 3].map((i) => <rect key={i} x={13.2 + i * 4.7} y={25.6 - (i === 1 || i === 2 ? 1.300 : 0)} width="5" height="10.500" rx="2.500" />)}
      </g>
    </svg>
  )
}

/** What stands for a pile of cards: a deck face down, a headstone, and a card that is going. */
function ZoneIcon({ zone }: { zone: 'Library' | 'Graveyard' | 'Exile' }) {
  return (
    <svg className="zone-icon" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.700" strokeLinejoin="round" strokeLinecap="round">
      {zone === 'Library' ? <><path d="M8 20.500 H17 A1.500 1.500 0 0 0 18.500 19 V7" /><rect x="5" y="3.500" width="11" height="14.500" rx="1.500" fill="currentColor" fillOpacity=".22" /><ellipse cx="10.500" cy="10.700" rx="2.600" ry="4" /></>
        : zone === 'Graveyard' ? <><path d="M6 20 V10 A6 6 0 0 1 18 10 V20 Z" fill="currentColor" fillOpacity=".22" /><path d="M3.500 20.500 H20.500 M12 8 V14.500 M9.500 10.300 H14.500" /></>
          : <><path d="M12 3.500 H17.500 A1.500 1.500 0 0 1 19 5 V19 A1.500 1.500 0 0 1 17.500 20.500 H12" strokeDasharray="2.300 2.600" /><path d="M12 3.500 H8 A1.500 1.500 0 0 0 6.500 5 V19 A1.500 1.500 0 0 0 8 20.500 H12 Z" fill="currentColor" fillOpacity=".22" /></>}
    </svg>
  )
}

export function PlayerPanel({ player, me }: { player: PlayerView; me: boolean }) {
  const preview = useBlockPreview()
  const view = useDuel(shown)
  const debug = useDuel((s) => s.status?.debug ?? false)
  const prompt = useDuel((s) => s.prompt)
  const selected = useDuel((s) => s.ui.selected)
  const actions = useDuelActions()
  const candidate = prompt?.kind === 'targets' && prompt.candidates?.some((x) => x.player === player.id)
  const picked = selected.some((x) => sameTarget(x, { player: player.id }))
  const active = view?.activePlayer === player.id
  const priority = view?.priorityPlayer === player.id && !view?.over
  // A rule of the house holds for both players: shown with each, once, whoever has it.
  const emblems = (view?.objects ?? []).filter((o) => o.zone === 'Command' && (o.house || o.controller === player.id))
    .filter((o, i, all) => !o.house || all.findIndex((x) => x.house && x.name === o.name) === i)
  const peeking = debug && actions.transport.interactive
  const open = (zone: 'Hand' | 'Library' | 'Graveyard' | 'Exile') => (e: MouseEvent) => { e.stopPropagation(); actions.openZone({ player: player.id, zone }) }
  const companion = player.companion == null ? undefined : view?.objects.find((o) => o.id === player.companion)
  return (
    <div className={`player-panel ${me ? 'me' : 'opponent'} ${candidate ? 'hl-candidate' : ''} ${picked ? 'hl-selected' : ''}`} data-pid={player.id} onClick={() => actions.clickPlayer(player)}>
      <div className="player-top">
        <Clock clock={player.clock} />
        {active ? <span className="badge active" title="Active player">turn</span> : null}
        {priority ? <span className="badge priority" title="Has priority">priority</span> : null}
      </div>
      <div className="player-life">
        <span className="life">{player.life}</span>
        {me && preview && preview.lifeAfter !== player.life ? (
          <span className={`life-after${preview.lifeAfter <= 0 ? ' dead' : ''}`} title="Your life after combat, as the blocks stand">→ {preview.lifeAfter}</span>
        ) : null}
        {player.poison ? <span className="poison" title="Poison counters">☠ {player.poison}</span> : null}
        {player.energy ? <span className="energy" title="Energy counters">⚡ {player.energy}</span> : null}
        <span className="spacer" />
        {/* Opponent's hand can be opened whenever cards in it are revealed (or in debug mode to peek). */}
        {!me && (peeking || player.hand.some((id) => view?.objects.some((o) => o.id === id && !o.hidden)))
          ? <button className="hand-count" title={peeking ? 'Debug: peek at this hand' : 'Hand: some of these cards have been revealed. Click to see those.'} aria-label={`Hand: ${player.hand.length}`} onClick={open('Hand')}><HandIcon /><b>{player.hand.length}</b></button>
          : <span className={`hand-count${player.hand.length === 0 ? ' empty' : ''}`} title={me ? 'Hand: the cards you hold. Your opponent can’t see them.' : 'Hand: how many cards your opponent holds. You can’t see which.'} aria-label={`Hand: ${player.hand.length}`}><HandIcon /><b>{player.hand.length}</b></span>}
      </div>
      <div className="player-name">{player.name}</div>
      {player.citysBlessing ? <div className="player-emblems"><span className="emblem">City's blessing</span></div> : null}
      {player.monarch ? <div className="player-emblems"><span className="emblem" title="Draws a card at the beginning of their end step; combat damage to them takes it">The monarch</span></div> : null}
      {player.initiative ? <div className="player-emblems"><span className="emblem" title="Ventures into Undercity at the beginning of their upkeep; combat damage to them takes it">The initiative</span></div> : null}
      {companion ? (
        <div className="player-emblems">
          <span className="emblem" onMouseEnter={() => actions.hover({ object: companion.id })} onMouseLeave={() => actions.hover(null)}
            title={`${me ? 'Your' : 'Their'} companion, outside the game: once, in a main phase of ${me ? 'yours' : 'theirs'}, ${me ? 'you' : 'they'} may pay {3} to put it into ${me ? 'your' : 'their'} hand`}>Companion: {companion.name}</span>
        </div>
      ) : null}
      {player.counters && Object.keys(player.counters).length > 0 ? (
        <div className="player-emblems">
          {Object.entries(player.counters).map(([kind, count]) => (
            <span key={kind} className="emblem" title={`${kind} counters`}>{count} {kind.toLowerCase()}</span>
          ))}
        </div>
      ) : null}
      {/* Emblems the player has: in the command zone, with no card to show, so named with their text on hover. */}
      {emblems.length > 0 ? (
        <div className="player-emblems">
          {emblems.map((o) => (
            <span key={o.id} className="emblem" title={o.house ? `The rule of the house: ${o.text ?? o.name}` : o.text ?? o.name ?? 'Emblem'}>{o.house ? '⌂' : '✦'} {o.name ?? 'Emblem'}</span>
          ))}
        </div>
      ) : null}
      <div className="player-zones">
        <span className="zone" title={`Library: ${me ? 'your' : 'their'} deck, face down, with ${player.libraryCount} ${player.libraryCount === 1 ? 'card' : 'cards'} left to draw. Whoever has to draw from an empty one loses.`}><ZoneIcon zone="Library" /><b>{player.libraryCount}</b><small>Library</small></span>
        <button className="zone" title={`Graveyard: ${me ? 'your' : 'their'} creatures that died, spells that were used and cards that were discarded. Click to see them.`} onClick={open('Graveyard')}><ZoneIcon zone="Graveyard" /><b>{player.graveyard.length}</b><small>Graveyard</small></button>
        <button className="zone" title="Exile: cards that were taken out of the game. Click to see them." onClick={open('Exile')}><ZoneIcon zone="Exile" /><b>{player.exile.length}</b><small>Exile</small></button>
        {player.libraryKnown.length > 0 ? <button className="zone-known" title="Known: cards in this library that you have seen. Click to see them." onClick={open('Library')}>{player.libraryKnown.length} known in the library</button> : null}
      </div>
      <div className="player-pool">
        {MANA.filter(([k]) => player.pool[k] > 0).map(([k, s]) => <span key={k}><ManaSymbol symbol={s} />{player.pool[k]}</span>)}
      </div>
    </div>
  )
}

/** The hovered card, large: the full scan where there is one, else our frame. */
export function Preview() {
  const hover = useDuel((s) => s.ui.hover)
  const object = useDuel((s) => (s.ui.hover?.object != null ? shown(s)?.objects.find((o) => o.id === s.ui.hover!.object) : undefined))
  const name = object && !object.hidden ? object.cardName ?? object.name : hover?.cardName
  const entry = useCard(name)
  const face = faceOf(entry, hover?.face ?? object?.name ?? hover?.cardName, object?.backFace)
  const scan = pictures.scans ? scanOf(entry, face, object?.printing) : undefined
  const [failed, setFailed] = useState<string | null>(null)
  // A card drawn in our frame is as large as the room there is for it, as a scan is.
  const [frame, setFrame] = useState(250)
  const measure = useCallback((el: HTMLDivElement | null) => {
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setFrame(Math.max(120, Math.min(250, Math.floor((entry.contentRect.height - 34) / 1.4)))))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  if (!hover || (!object && !hover.cardName) || object?.hidden) return <div className="preview empty" />
  return (
    <div className="preview" ref={measure}>
      {scan && !object?.token && failed !== scan
        ? (halfOf(entry, hover.face) ?? -1) >= 0
          ? <HalfScan src={scan} half={halfOf(entry, hover.face)!} name={hover.face!} />
          : <img className="preview-scan" src={scan} alt={name} onError={() => setFailed(scan)} />
        : <Card object={object} cardName={hover.cardName} width={frame} />}
      {object ? <LiveFacts object={object} /> : null}
      {face?.artist ? <div className="preview-credit">{face.artist}{entry ? ` · ${entry.setName}` : ''}</div> : null}
    </div>
  )
}

/**
 * Which half of a two-halved card's scan an option names (0 the first, printed at the bottom; 1 the second, at the
 * top), for split cards and Rooms, whose halves both lie sideways on one image; undefined for anything else (an
 * aftermath card's first half is upright already, so it shows whole).
 */
function halfOf(entry: CardEntry | null | undefined, face: string | undefined): number | undefined {
  if (!entry || !face || entry.layout !== 'split' || entry.faces.length !== 2) return undefined
  if (entry.faces.some((f) => /\bAftermath\b/.test(f.oracleText))) return undefined
  const at = entry.faces.findIndex((f) => f.name === face)
  return at >= 0 ? at : undefined
}

/**
 * One half of a split card or Room, upright: the scan turned a quarter clockwise (the way the halves read) and cut to
 * that half. Scans are 672×936; a half turned upright is 468×672.
 */
function HalfScan({ src, half, name }: { src: string; half: number; name: string }) {
  return (
    <svg className="preview-scan" viewBox="0 0 468 672" width={468} height={672} role="img" aria-label={name}>
      <defs><clipPath id="half-clip"><rect width={468} height={672} rx={22} /></clipPath></defs>
      <g clipPath="url(#half-clip)">
        <image href={src} width={672} height={936} preserveAspectRatio="none" transform={`translate(${half === 0 ? 936 : 468} 0) rotate(90)`} />
      </g>
    </svg>
  )
}

/** What's true of the object now that the printed card doesn't say. */
function LiveFacts({ object }: { object: ObjectView }) {
  const facts: string[] = []
  if (object.power != null && (object.power !== object.basePower || object.toughness !== object.baseToughness)) facts.push(`${object.power}/${object.toughness} now`)
  if (object.damage) facts.push(`${object.damage} damage`)
  for (const [kind, n] of Object.entries(object.counters ?? {})) if (n) facts.push(`${n} ${kind} counter${n === 1 ? '' : 's'}`)
  if (object.keywords?.length) facts.push(object.keywords.map((k, i) => (i ? spoken(k).toLowerCase() : spoken(k))).join(', '))
  if (object.lostAbilities) facts.push('has lost all its abilities')
  for (const limit of object.limits ?? []) facts.push(limit)
  if (object.skipped?.length) facts.push(`engine skipped: ${object.skipped.join(', ')}`)
  if (facts.length === 0) return null
  return <div className="preview-facts">{facts.map((f) => <div key={f}>{f}</div>)}</div>
}
