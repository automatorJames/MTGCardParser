import { useEffect, useMemo, useState } from 'react'
import { Card, hubConnection, prefetchCards } from '../duel'
import type { DeckEntry } from '../duel'
import { getDeck, listDecks, type DeckSummary as MyDeck } from '../decks/api'

interface DeckSummary { id: string; format: string; archetype: string; source: string | null; mainCount: number; playable: boolean; missing: number }
interface DeckList { id: string; format: string; archetype: string; source: string | null; main: DeckEntry[]; sideboard: DeckEntry[]; missing: string[]; mainCount: number; playable: boolean }
interface BotSetting { key: string; label: string; type: 'int' | 'real' | 'bool'; default: number | boolean; help?: string }
interface BotKind { kind: string; label: string; description: string; settings: BotSetting[] }

/** Where a seat's deck comes from: a net deck, one of the player's saved decks, or a pasted list. */
type DeckSource = 'net' | 'mine' | 'paste'
interface SeatChoice { deckId: string; pasted: string; usePasted: boolean; source?: DeckSource; myDeckId?: string }

const sourceOf = (c: SeatChoice): DeckSource => c.source ?? (c.usePasted ? 'paste' : 'net')

interface Setup {
  name: string
  you: SeatChoice
  bot: SeatChoice
  botKind: string
  botSettings: Record<string, string>
  bestOf: number
  clock: number
  mulligans: boolean
  seed: string
  /** Playtesting: the whole game state logged at each decision, and bug reports from the duel screen. */
  debug?: boolean
}

const SAVED = 'mtgduel.setup'
const blank: SeatChoice = { deckId: '', pasted: '', usePasted: false }

/** Picking the decks and the bot, then starting the match. The last choices are remembered. */
export function SetupScreen({ onStart, onReplays, onDecks }: { onStart: (matchId: string, seat: number) => void; onReplays: () => void; onDecks: (deckId?: string) => void }) {
  const [decks, setDecks] = useState<DeckSummary[]>([])
  const [mine, setMine] = useState<MyDeck[]>([])
  const [bots, setBots] = useState<BotKind[]>([])
  const [setup, setSetup] = useState<Setup>(() => {
    const saved = localStorage.getItem(SAVED)
    return saved ? JSON.parse(saved) as Setup : { name: 'You', you: blank, bot: blank, botKind: 'search', botSettings: {}, bestOf: 1, clock: 0, mulligans: true, seed: '' }
  })
  const [error, setError] = useState<string | null>(null)
  const [starting, setStarting] = useState(false)
  const [hover, setHover] = useState<string | null>(null)

  useEffect(() => {
    fetch('/api/decks').then((x) => x.json()).then(setDecks).catch((e) => setError(`Can't reach the duel server: ${e}`))
    fetch('/api/bots').then((x) => x.json()).then(setBots).catch(() => {})
    listDecks().then(setMine).catch(() => {})
  }, [])
  useEffect(() => { localStorage.setItem(SAVED, JSON.stringify(setup)) }, [setup])

  const playable = decks.filter((x) => x.playable)
  // A debug match plays any deck: limits aren't enforced, and cards the engine can't run are left out.
  const debug = setup.debug ?? false
  const offered = debug ? decks : playable
  const bot = bots.find((x) => x.kind === setup.botKind)
  const update = (patch: Partial<Setup>) => setSetup((s) => ({ ...s, ...patch }))

  const start = async () => {
    setError(null)
    setStarting(true)
    try {
      const seat = (choice: SeatChoice, name: string, human: boolean) => ({
        name,
        human,
        bot: human ? null : { kind: setup.botKind, settings: setup.botSettings },
        deckId: sourceOf(choice) === 'net' ? choice.deckId : sourceOf(choice) === 'mine' ? `my/${choice.myDeckId}` : null,
        deckText: sourceOf(choice) === 'paste' ? choice.pasted : null,
      })
      const connection = await hubConnection()
      const id = await connection.invoke<string>('CreateMatch', {
        seats: [seat(setup.you, setup.name || 'You', true), seat(setup.bot, bot?.label ?? 'Bot', false)],
        bestOf: setup.bestOf,
        clockMinutes: setup.clock || null,
        seed: setup.seed ? Number(setup.seed) : null,
        mulligans: setup.mulligans,
        debug: setup.debug ?? false,
      })
      onStart(id, 0)
    } catch (e) {
      setError(e instanceof Error ? e.message.replace(/^.*HubException: /, '') : String(e))
    } finally {
      setStarting(false)
    }
  }

  /** Why a seat's deck can't start a match yet, or null when it can. */
  const notReady = (c: SeatChoice, whose: string): string | null => {
    switch (sourceOf(c)) {
      case 'paste':
        return c.pasted.trim().length > 0 ? null : `Paste a decklist for ${whose} deck.`
      case 'mine': {
        if (!c.myDeckId) return `Choose one of your saved decks for ${whose} deck.`
        const deck = mine.find((x) => x.id === c.myDeckId)
        if (!deck) return `${whose[0].toUpperCase() + whose.slice(1)} saved deck isn't there any more (deleted or renamed): choose another.`
        if (deck.problems.length > 0 && !debug)
          return `${whose[0].toUpperCase() + whose.slice(1)} deck, ${deck.name}, can't be played outside debug mode:\n${deck.problems.map((p) => `• ${p}`).join('\n')}\nFix it in the deck builder, or tick Debug mode to play it anyway.`
        return null
      }
      default: {
        if (decks.length === 0) return "The net decks haven't loaded (is the duel server running?)."
        if (!c.deckId) return `Choose a net deck for ${whose} deck.`
        const deck = decks.find((x) => x.id === c.deckId)
        if (!deck) return `${whose[0].toUpperCase() + whose.slice(1)} net deck isn't on the list any more: choose another.`
        if (!offered.includes(deck))
          return `${whose[0].toUpperCase() + whose.slice(1)} net deck, ${deck.archetype}, has ${deck.missing} card${deck.missing === 1 ? '' : 's'} the engine can't run. Choose another, or tick Debug mode to play it without them.`
        return null
      }
    }
  }
  const blocked = [notReady(setup.you, 'your'), notReady(setup.bot, "the bot's")].filter((x): x is string => x != null)

  return (
    <div className="setup">
      <h1>Duel</h1>
      <div className="setup-columns">
        <DeckPicker title="Your deck" decks={offered} mine={mine} debug={debug} choice={setup.you} onChange={(you) => update({ you })} onHover={setHover} onDecks={onDecks} />
        <DeckPicker title="Bot's deck" decks={offered} mine={mine} debug={debug} choice={setup.bot} onChange={(b) => update({ bot: b })} onHover={setHover} onDecks={onDecks} />
        <div className="setup-panel">
          <h2>Match</h2>
          <label>Your name <input value={setup.name} onChange={(e) => update({ name: e.target.value })} /></label>
          <label>Bot
            <select value={setup.botKind} onChange={(e) => update({ botKind: e.target.value, botSettings: {} })}>
              {bots.map((b) => <option key={b.kind} value={b.kind}>{b.label}</option>)}
            </select>
          </label>
          {bot ? <p className="hint">{bot.description}</p> : null}
          {bot?.settings.map((s) => (
            <label key={s.key} className="sub">{s.label}
              {s.type === 'bool'
                ? <input type="checkbox" checked={(setup.botSettings[s.key] ?? String(s.default)) === 'true'} onChange={(e) => update({ botSettings: { ...setup.botSettings, [s.key]: String(e.target.checked) } })} />
                : <input type="number" step={s.type === 'real' ? 0.01 : 1} value={setup.botSettings[s.key] ?? String(s.default)} onChange={(e) => update({ botSettings: { ...setup.botSettings, [s.key]: e.target.value } })} />}
            </label>
          ))}
          <label>Games
            <select value={setup.bestOf} onChange={(e) => update({ bestOf: Number(e.target.value) })}>
              <option value={1}>Single game</option>
              <option value={3}>Best of three</option>
            </select>
          </label>
          <label>Clock
            <select value={setup.clock} onChange={(e) => update({ clock: Number(e.target.value) })}>
              <option value={0}>None</option>
              <option value={10}>10 minutes</option>
              <option value={25}>25 minutes</option>
              <option value={50}>50 minutes</option>
            </select>
          </label>
          <label><input type="checkbox" checked={setup.mulligans} onChange={(e) => update({ mulligans: e.target.checked })} /> Mulligans</label>
          <label>Seed <input placeholder="random" value={setup.seed} onChange={(e) => update({ seed: e.target.value.replace(/[^0-9]/g, '') })} /></label>
          <label title="Logs the whole game state at each of your decisions and adds a bug report button (F8) to the duel screen"><span><input type="checkbox" checked={setup.debug ?? false} onChange={(e) => update({ debug: e.target.checked })} /> Debug mode (playtesting)</span></label>
          {/* The reason Start is disabled, on hover; on a wrapper, since a disabled button doesn't get the pointer in every browser. */}
          <span className="tip-wrap" title={starting ? 'Starting the match' : blocked.length > 0 ? `Can't start yet:\n${blocked.join('\n')}` : undefined}>
            <button className="primary big" disabled={starting || blocked.length > 0} onClick={start}>{starting ? 'Starting' : 'Start'}</button>
          </span>
          {error ? <div className="error-text">{error}</div> : null}
          <p className="hint">{debug ? `Debug mode: all ${decks.length} net decks are offered; cards the engine can't run are left out of them.` : `${playable.length} of ${decks.length} net decks are playable with the engine as it stands (debug mode offers them all).`}</p>
          <button className="link" onClick={onReplays}>Saved games and replays</button>
          <button className="link" onClick={() => onDecks()}>Deck builder</button>
        </div>
        <div className="setup-preview">{hover ? <Card cardName={hover} width={260} /> : null}</div>
      </div>
    </div>
  )
}

function DeckPicker({ title, decks, mine, debug, choice, onChange, onHover, onDecks }: { title: string; decks: DeckSummary[]; mine: MyDeck[]; debug: boolean; choice: SeatChoice; onChange: (c: SeatChoice) => void; onHover: (name: string | null) => void; onDecks: (deckId?: string) => void }) {
  const source = sourceOf(choice)
  const setSource = (s: DeckSource) => onChange({ ...choice, source: s, usePasted: s === 'paste' })
  const formats = useMemo(() => [...new Set(decks.map((x) => x.format))], [decks])
  const current = decks.find((x) => x.id === choice.deckId)
  const [format, setFormat] = useState<string>(current?.format ?? '')
  const shownFormat = format || current?.format || formats[0] || ''
  const inFormat = decks.filter((x) => x.format === shownFormat)
  const [list, setList] = useState<DeckList | null>(null)

  // A list box whose value matches none of its options still shows its first option selected (React picks it), and
  // clicking an option that already looks selected changes nothing: so the seat would seem to have a deck it doesn't.
  // When the shown list doesn't hold the chosen deck, choose what it shows.
  const firstMine = mine[0]?.id
  const firstNet = inFormat[0]?.id
  const holdsMine = mine.some((x) => x.id === choice.myDeckId)
  const holdsNet = inFormat.some((x) => x.id === choice.deckId)
  useEffect(() => {
    if (source === 'mine' && firstMine && !holdsMine) onChange({ ...choice, myDeckId: firstMine })
    else if (source === 'net' && firstNet && !holdsNet) onChange({ ...choice, deckId: firstNet })
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [source, firstMine, firstNet, holdsMine, holdsNet])

  useEffect(() => {
    if (source === 'mine') {
      if (!choice.myDeckId) return setList(null)
      getDeck(choice.myDeckId)
        .then(({ deck, problems }) => setList({ id: `my/${deck.id}`, format: 'my', archetype: deck.name, source: null, main: deck.main, sideboard: deck.sideboard, missing: problems, mainCount: deck.main.reduce((n, x) => n + x.count, 0), playable: problems.length === 0 }))
        .catch(() => setList(null))
      return
    }
    if (choice.usePasted) {
      if (!choice.pasted.trim()) return setList(null)
      const timer = window.setTimeout(() => {
        fetch('/api/decks/check', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ text: choice.pasted }) })
          .then((x) => x.json()).then(setList).catch(() => setList(null))
      }, 300)
      return () => window.clearTimeout(timer)
    }
    if (!choice.deckId) return setList(null)
    fetch(`/api/decks/${choice.deckId}`).then((x) => x.json()).then(setList).catch(() => setList(null))
  }, [choice.deckId, choice.pasted, choice.usePasted, choice.myDeckId, source, mine])
  useEffect(() => { if (list) prefetchCards([...list.main, ...list.sideboard].map((x) => x.name)) }, [list])

  return (
    <div className="setup-panel deck-picker">
      <h2>{title}</h2>
      <div className="tabs">
        <button className={source === 'net' ? 'on' : ''} onClick={() => setSource('net')}>Net decks</button>
        <button className={source === 'mine' ? 'on' : ''} onClick={() => setSource('mine')}>My decks</button>
        <button className={source === 'paste' ? 'on' : ''} onClick={() => setSource('paste')}>Paste a list</button>
      </div>
      {source === 'mine' ? (
        mine.length === 0 ? (
          <div className="hint">No saved decks yet. <button className="link" onClick={() => onDecks()}>Build one</button></div>
        ) : (
          // Double-clicking a deck opens it in the deck builder.
          <select size={10} value={choice.myDeckId ?? ''} onChange={(e) => onChange({ ...choice, myDeckId: e.target.value })}
            onDoubleClick={(e) => { if (e.target instanceof HTMLOptionElement) onDecks(e.target.value) }} title="Double-click a deck to edit it">
            {mine.map((d) => (
              <option key={d.id} value={d.id} title={d.problems.length ? `Not playable outside debug mode:\n${d.problems.join('\n')}` : undefined}>
                {d.problems.length ? '⚠ ' : ''}{d.name} · {d.mainCount}{d.sideboardCount ? ` + ${d.sideboardCount}` : ''}{d.problems.length ? ` (${d.problems.length === 1 ? d.problems[0] : `${d.problems.length} problems`})` : ''}
              </option>
            ))}
          </select>
        )
      ) : source === 'paste' ? (
        <textarea rows={10} placeholder={'4 Lightning Bolt\n20 Mountain\n\nSideboard\n2 Pyroblast'} value={choice.pasted} onChange={(e) => onChange({ ...choice, pasted: e.target.value })} />
      ) : (
        <>
          <select value={shownFormat} onChange={(e) => setFormat(e.target.value)}>
            {formats.map((f) => <option key={f} value={f}>{f}</option>)}
          </select>
          <select size={10} value={choice.deckId} onChange={(e) => onChange({ ...choice, deckId: e.target.value })}>
            {inFormat.map((d) => <option key={d.id} value={d.id}>{d.playable ? '' : '⚠ '}{d.archetype} · {d.id.split('/').pop()}{d.playable ? '' : ` (${d.missing} card${d.missing === 1 ? '' : 's'} the engine can't run)`}</option>)}
          </select>
        </>
      )}
      {list ? (
        <div className="deck-list">
          <div className="hint">{list.mainCount} cards{list.sideboard.length ? `, ${list.sideboard.reduce((n, x) => n + x.count, 0)} in the sideboard` : ''}{list.source ? ` · ${list.source}` : ''}</div>
          {list.missing.length ? (
            <div className={debug ? 'hint deck-issues' : 'deck-issues'}>
              <b>{debug ? 'Debug mode plays it anyway.' : 'Not playable outside debug mode:'}</b>
              {list.missing.map((m) => <div key={m}>• {source === 'mine' || m.includes('copies') ? m : `the engine can't run ${m}`}{debug && !m.includes('copies') && !m.includes('empty') ? ' (left out)' : ''}</div>)}
            </div>
          ) : null}
          {list.main.map((x) => (
            <div key={x.name} className="deck-line" onMouseEnter={() => onHover(x.name)} onMouseLeave={() => onHover(null)}>{x.count} {x.name}</div>
          ))}
        </div>
      ) : null}
    </div>
  )
}
