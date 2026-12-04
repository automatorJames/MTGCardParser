import { useEffect, useMemo, useState } from 'react'
import { Card, hubConnection, prefetchCards } from '../duel'
import type { DeckEntry } from '../duel'

interface DeckSummary { id: string; format: string; archetype: string; source: string | null; mainCount: number; playable: boolean; missing: number }
interface DeckList { id: string; format: string; archetype: string; source: string | null; main: DeckEntry[]; sideboard: DeckEntry[]; missing: string[]; mainCount: number; playable: boolean }
interface BotSetting { key: string; label: string; type: 'int' | 'real' | 'bool'; default: number | boolean; help?: string }
interface BotKind { kind: string; label: string; description: string; settings: BotSetting[] }

interface SeatChoice { deckId: string; pasted: string; usePasted: boolean }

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
}

const SAVED = 'mtgduel.setup'
const blank: SeatChoice = { deckId: '', pasted: '', usePasted: false }

/** Picking the decks and the bot, then starting the match. The last choices are remembered. */
export function SetupScreen({ onStart, onReplays }: { onStart: (matchId: string, seat: number) => void; onReplays: () => void }) {
  const [decks, setDecks] = useState<DeckSummary[]>([])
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
  }, [])
  useEffect(() => { localStorage.setItem(SAVED, JSON.stringify(setup)) }, [setup])

  const playable = decks.filter((x) => x.playable)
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
        deckId: choice.usePasted ? null : choice.deckId,
        deckText: choice.usePasted ? choice.pasted : null,
      })
      const connection = await hubConnection()
      const id = await connection.invoke<string>('CreateMatch', {
        seats: [seat(setup.you, setup.name || 'You', true), seat(setup.bot, bot?.label ?? 'Bot', false)],
        bestOf: setup.bestOf,
        clockMinutes: setup.clock || null,
        seed: setup.seed ? Number(setup.seed) : null,
        mulligans: setup.mulligans,
      })
      onStart(id, 0)
    } catch (e) {
      setError(e instanceof Error ? e.message.replace(/^.*HubException: /, '') : String(e))
    } finally {
      setStarting(false)
    }
  }

  const ready = (c: SeatChoice) => (c.usePasted ? c.pasted.trim().length > 0 : playable.some((x) => x.id === c.deckId))

  return (
    <div className="setup">
      <h1>Duel</h1>
      <div className="setup-columns">
        <DeckPicker title="Your deck" decks={playable} choice={setup.you} onChange={(you) => update({ you })} onHover={setHover} />
        <DeckPicker title="Bot's deck" decks={playable} choice={setup.bot} onChange={(b) => update({ bot: b })} onHover={setHover} />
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
          <button className="primary big" disabled={starting || !ready(setup.you) || !ready(setup.bot)} onClick={start}>{starting ? 'Starting…' : 'Start'}</button>
          {error ? <div className="error-text">{error}</div> : null}
          <p className="hint">{playable.length} of {decks.length} net decks are playable with the engine as it stands.</p>
          <button className="link" onClick={onReplays}>Saved games and replays</button>
        </div>
        <div className="setup-preview">{hover ? <Card cardName={hover} width={260} /> : null}</div>
      </div>
    </div>
  )
}

function DeckPicker({ title, decks, choice, onChange, onHover }: { title: string; decks: DeckSummary[]; choice: SeatChoice; onChange: (c: SeatChoice) => void; onHover: (name: string | null) => void }) {
  const formats = useMemo(() => [...new Set(decks.map((x) => x.format))], [decks])
  const current = decks.find((x) => x.id === choice.deckId)
  const [format, setFormat] = useState<string>(current?.format ?? '')
  const shownFormat = format || current?.format || formats[0] || ''
  const inFormat = decks.filter((x) => x.format === shownFormat)
  const [list, setList] = useState<DeckList | null>(null)

  useEffect(() => {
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
  }, [choice.deckId, choice.pasted, choice.usePasted])
  useEffect(() => { if (list) prefetchCards([...list.main, ...list.sideboard].map((x) => x.name)) }, [list])

  return (
    <div className="setup-panel deck-picker">
      <h2>{title}</h2>
      <div className="tabs">
        <button className={!choice.usePasted ? 'on' : ''} onClick={() => onChange({ ...choice, usePasted: false })}>Net decks</button>
        <button className={choice.usePasted ? 'on' : ''} onClick={() => onChange({ ...choice, usePasted: true })}>Paste a list</button>
      </div>
      {choice.usePasted ? (
        <textarea rows={10} placeholder={'4 Lightning Bolt\n20 Mountain\n…\nSideboard\n…'} value={choice.pasted} onChange={(e) => onChange({ ...choice, pasted: e.target.value })} />
      ) : (
        <>
          <select value={shownFormat} onChange={(e) => setFormat(e.target.value)}>
            {formats.map((f) => <option key={f} value={f}>{f}</option>)}
          </select>
          <select size={10} value={choice.deckId} onChange={(e) => onChange({ ...choice, deckId: e.target.value })}>
            {inFormat.map((d) => <option key={d.id} value={d.id}>{d.archetype} · {d.id.split('/').pop()}</option>)}
          </select>
        </>
      )}
      {list ? (
        <div className="deck-list">
          <div className="hint">{list.mainCount} cards{list.sideboard.length ? `, ${list.sideboard.reduce((n, x) => n + x.count, 0)} in the sideboard` : ''}{list.source ? ` · ${list.source}` : ''}</div>
          {list.missing.length ? <div className="error-text">The engine can't run: {list.missing.join(', ')}</div> : null}
          {list.main.map((x) => (
            <div key={x.name} className="deck-line" onMouseEnter={() => onHover(x.name)} onMouseLeave={() => onHover(null)}>{x.count} {x.name}</div>
          ))}
        </div>
      ) : null}
    </div>
  )
}
