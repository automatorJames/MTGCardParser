import { SavedMatches } from './SavedMatches'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Card, hubConnection, prefetchCards } from '../duel'
import type { DeckEntry } from '../duel'
import { inGroup, listGroups, type DeckGroup } from '../decks/groups'
import { GroupEditor } from './GroupEditor'
import { getDeck, listDecks, saveShowBotDecks, savedShowBotDecks, type DeckSummary as MyDeck } from '../decks/api'

interface DeckList { id: string; format: string; archetype: string; source: string | null; main: DeckEntry[]; sideboard: DeckEntry[]; missing: string[]; mainCount: number; playable: boolean }
interface BotSetting { key: string; label: string; type: 'int' | 'real' | 'bool'; default: number | boolean; help?: string }
interface BotKind { kind: string; label: string; description: string; settings: BotSetting[] }

/** Where a seat's deck comes from: one of the player's decks, or a pasted list. (`deckId` and 'net' are from before the net decks became the player's own.) */
type DeckSource = 'mine' | 'paste'
interface SeatChoice { deckId: string; pasted: string; usePasted: boolean; source?: DeckSource | 'net'; myDeckId?: string }

const sourceOf = (c: SeatChoice): DeckSource => (c.source === 'paste' || (!c.source && c.usePasted) ? 'paste' : 'mine')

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
  /** Each seat gets a deck drawn at random as the match starts (a playable one, or any in debug mode); the pickers aren't used. */
  randomDecks?: boolean
  /** The deck group the pickers and the random draw are narrowed to, by its id (none: every deck). */
  deckGroup?: string
}

const SAVED = 'mtgduel.setup'
const blank: SeatChoice = { deckId: '', pasted: '', usePasted: false }

/** Picking the decks and the bot, then starting the match. The last choices are remembered. */
export function SetupScreen({ onStart, onReplays, onDecks, onPlaytest }: { onStart: (matchId: string, seat: number) => void; onReplays: () => void; onDecks: (deckId?: string) => void; onPlaytest: () => void }) {
  const [mine, setMine] = useState<MyDeck[] | null>(null)
  const [bots, setBots] = useState<BotKind[]>([])
  const [setup, setSetup] = useState<Setup>(() => {
    const saved = localStorage.getItem(SAVED)
    return saved ? JSON.parse(saved) as Setup : { name: 'You', you: blank, bot: blank, botKind: 'search', botSettings: {}, bestOf: 1, clock: 0, mulligans: true, seed: '' }
  })
  const [error, setError] = useState<string | null>(null)
  const [starting, setStarting] = useState(false)
  const [hover, setHover] = useState<string | null>(null)
  // Whether the pickers show (and a random deck may be drawn from) the bot playtests' decks too: loaded only then.
  const [botDecks, setBotDecks] = useState(savedShowBotDecks)

  useEffect(() => {
    fetch('/api/bots').then((x) => x.json()).then(setBots).catch(() => {})
  }, [])
  const [groups, setGroups] = useState<DeckGroup[]>([])
  // The group being made (new) or changed.
  const [editing, setEditing] = useState<DeckGroup | 'new' | null>(null)
  useEffect(() => {
    listGroups().then(setGroups).catch(() => {})
  }, [])
  useEffect(() => { saveShowBotDecks(botDecks) }, [botDecks])
  // A group may hold bot playtest decks, and any deck can be put in one.
  const every = botDecks || !!setup.deckGroup || editing != null
  useEffect(() => {
    listDecks(every).then(setMine).catch((e) => setError(`Can't reach the duel server: ${e}`))
  }, [every])
  useEffect(() => { localStorage.setItem(SAVED, JSON.stringify(setup)) }, [setup])

  // A debug match plays any deck: limits aren't enforced, and cards the engine can't run are left out.
  const debug = setup.debug ?? false
  const decks = mine ?? []
  const group = groups.find((x) => x.id === setup.deckGroup) ?? null
  // What the pickers list and a random deck is drawn from: the group's decks, or all of them (the bot playtests' only when asked for).
  const listed = group ? inGroup(decks, group) : botDecks ? decks : decks.filter((d) => !d.tags?.includes('bot-playtest'))
  const playable = listed.filter((x) => x.problems.length === 0)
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
        deckId: random ? `my/${randomPool[Math.floor(Math.random() * randomPool.length)].id}` : sourceOf(choice) === 'mine' ? `my/${choice.myDeckId}` : null,
        deckText: !random && sourceOf(choice) === 'paste' ? choice.pasted : null,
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
      default: {
        if (mine === null) return "The decks haven't loaded (is the duel server running?)."
        if (!c.myDeckId) return `Choose a deck for ${whose} deck.`
        const deck = decks.find((x) => x.id === c.myDeckId)
        if (!deck) return `${whose[0].toUpperCase() + whose.slice(1)} saved deck isn't in the list (deleted, renamed, or a bot playtest deck while those are hidden): choose another.`
        if (deck.problems.length > 0 && !debug)
          return `${whose[0].toUpperCase() + whose.slice(1)} deck, ${deck.name}, can't be played outside debug mode:\n${deck.problems.map((p) => `• ${p}`).join('\n')}\nFix it in the deck builder, or tick Debug mode to play it anyway.`
        return null
      }
    }
  }
  const random = setup.randomDecks ?? false
  const randomPool = debug ? listed : playable
  const blocked = (random
    ? [mine === null ? "The decks haven't loaded (is the duel server running?)." : randomPool.length === 0 ? `There's no ${debug ? '' : 'playable '}deck ${group ? `in ${group.name} ` : ''}to draw from.` : null]
    : [notReady(setup.you, 'your'), notReady(setup.bot, "the bot's")]).filter((x): x is string => x != null)

  return (
    <div className="setup">
      <h1>Duel</h1>
      <div className="group-bar">
        <label title="Only this group's decks are listed below, and random decks are drawn from it">Decks
          <select value={group?.id ?? ''} onChange={(e) => update({ deckGroup: e.target.value || undefined })}>
            <option value="">All decks</option>
            {groups.map((g) => <option key={g.id} value={g.id}>{g.name} ({g.deckIds.length})</option>)}
          </select>
        </label>
        {group ? <button onClick={() => setEditing(group)}>Change group</button> : null}
        <button onClick={() => setEditing('new')}>New group</button>
      </div>
      {editing ? (
        <GroupEditor group={editing === 'new' ? null : editing} decks={decks}
          onSaved={(g) => { setGroups((all) => [...all.filter((x) => x.id !== g.id), g].sort((a, b) => a.name.localeCompare(b.name))); update({ deckGroup: g.id }); setEditing(null) }}
          onDeleted={(id) => { setGroups((all) => all.filter((x) => x.id !== id)); update({ deckGroup: undefined }); setEditing(null) }}
          onClose={() => setEditing(null)} />
      ) : null}
      <div className="setup-columns">
        <DeckPicker title="Your deck" group={group?.name ?? null} mine={listed} debug={debug} random={random ? randomPool.length : null} choice={setup.you} onChange={(you) => update({ you })} onHover={setHover} onDecks={onDecks} />
        <DeckPicker title="Bot's deck" group={group?.name ?? null} mine={listed} debug={debug} random={random ? randomPool.length : null} choice={setup.bot} onChange={(b) => update({ bot: b })} onHover={setHover} onDecks={onDecks} />
        <div className="setup-panel">
          <h2>Match</h2>
          <label title="Also list the decks the bot playtests play (tagged bot-playtest, as imported net decks are); a random deck may then be one of them"><span><input type="checkbox" checked={botDecks} onChange={(e) => setBotDecks(e.target.checked)} /> Show bot playtest decks</span></label>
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
          <label title="Each player is dealt a deck drawn at random as the match starts (a playable one; any in debug mode) from the group chosen at the top, whatever is chosen on the left"><span><input type="checkbox" checked={random} onChange={(e) => update({ randomDecks: e.target.checked })} /> 🎲 Select random decks</span></label>
          <label><input type="checkbox" checked={setup.mulligans} onChange={(e) => update({ mulligans: e.target.checked })} /> Mulligans</label>
          <label>Seed <input placeholder="random" value={setup.seed} onChange={(e) => update({ seed: e.target.value.replace(/[^0-9]/g, '') })} /></label>
          <label title="Logs the whole game state at each of your decisions and adds a bug report button (F8) to the duel screen"><span><input type="checkbox" checked={setup.debug ?? false} onChange={(e) => update({ debug: e.target.checked })} /> Debug mode (playtesting)</span></label>
          {/* The reason Start is disabled, on hover; on a wrapper, since a disabled button doesn't get the pointer in every browser. */}
          <span className="tip-wrap" title={starting ? 'Starting the match' : blocked.length > 0 ? `Can't start yet:\n${blocked.join('\n')}` : undefined}>
            <button className="primary big" disabled={starting || blocked.length > 0} onClick={start}>{starting ? 'Starting' : 'Start'}</button>
          </span>
          {error ? <div className="error-text">{error}</div> : null}
          <p className="hint">{debug ? `Debug mode: all ${listed.length} decks${group ? ` in ${group.name}` : ''} can be played; cards the engine can't run are left out of them.` : `${playable.length} of ${listed.length} decks${group ? ` in ${group.name}` : ''} are playable with the engine as it stands (debug mode plays them all).`}</p>
          <SavedMatches onContinue={onStart} />
          <button className="link" onClick={onReplays}>Game logs and replays</button>
          <button className="link" onClick={() => onDecks()}>Deck builder</button>
          <button className="link" onClick={onPlaytest} title="How the AI playtesting is going, and starting playtest games">Playtest dashboard</button>
        </div>
        <div className="setup-preview">{hover ? <Card cardName={hover} width={260} /> : null}</div>
      </div>
    </div>
  )
}

type SortKey = 'name' | 'modified' | 'cards' | 'set'

/** The column a deck table is sorted by, and which way: kept for the next visit. */
const SORT = 'mtgduel.deckSort'

/** `random`: the seat gets a random deck from that many, so what's chosen here isn't used (null: it is). */
function DeckPicker({ title, group, mine, debug, random, choice, onChange, onHover, onDecks }: { title: string; group: string | null; mine: MyDeck[]; debug: boolean; random: number | null; choice: SeatChoice; onChange: (c: SeatChoice) => void; onHover: (name: string | null) => void; onDecks: (deckId?: string) => void }) {
  const source = sourceOf(choice)
  const setSource = (s: DeckSource) => onChange({ ...choice, source: s, usePasted: s === 'paste' })
  const [list, setList] = useState<DeckList | null>(null)
  const [sort, setSort] = useState<{ key: SortKey; descending: boolean }>(() => {
    try { return JSON.parse(localStorage.getItem(SORT) ?? '') } catch { return { key: 'modified', descending: true } }
  })
  useEffect(() => { localStorage.setItem(SORT, JSON.stringify(sort)) }, [sort])
  const sorted = useMemo(() => {
    const value = (d: MyDeck): string | number => sort.key === 'name' ? d.name.toLowerCase() : sort.key === 'modified' ? d.modifiedUtc : sort.key === 'cards' ? d.mainCount : (d.setName ?? '\uffff')
    return [...mine].sort((a, b) => {
      // Decks of no one set go last, whichever way the set column is sorted.
      if (sort.key === 'set' && !a.set !== !b.set) return a.set ? -1 : 1
      const [x, y] = [value(a), value(b)]
      const order = x < y ? -1 : x > y ? 1 : a.name.localeCompare(b.name)
      return sort.descending ? -order : order
    })
  }, [mine, sort])
  const sortBy = (key: SortKey) => setSort((s) => s.key === key ? { key, descending: !s.descending } : { key, descending: key === 'modified' || key === 'cards' })
  const arrow = (key: SortKey) => sort.key === key ? (sort.descending ? ' ▾' : ' ▴') : ''
  // Random: among those it could play (all of them in debug mode).
  const pickRandom = () => {
    const pool = debug ? mine : mine.filter((d) => d.problems.length === 0)
    if (pool.length > 0) onChange({ ...choice, source: 'mine', usePasted: false, myDeckId: pool[Math.floor(Math.random() * pool.length)].id })
  }
  const chosenRow = useRef<HTMLTableRowElement | null>(null)
  useEffect(() => { chosenRow.current?.scrollIntoView({ block: 'nearest' }) }, [choice.myDeckId])

  useEffect(() => {
    if (source === 'mine') {
      if (!choice.myDeckId) return setList(null)
      getDeck(choice.myDeckId)
        .then(({ deck, problems }) => setList({ id: `my/${deck.id}`, format: 'my', archetype: deck.name, source: null, main: deck.main, sideboard: deck.sideboard, missing: problems, mainCount: deck.main.reduce((n, x) => n + x.count, 0), playable: problems.length === 0 }))
        .catch(() => setList(null))
      return
    }
    if (!choice.pasted.trim()) return setList(null)
    const timer = window.setTimeout(() => {
      fetch('/api/decks/check', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ text: choice.pasted }) })
        .then((x) => x.json()).then(setList).catch(() => setList(null))
    }, 300)
    return () => window.clearTimeout(timer)
  }, [choice.pasted, choice.myDeckId, source, mine])
  useEffect(() => { if (list) prefetchCards([...list.main, ...list.sideboard].map((x) => x.name)) }, [list])

  return (
    <div className={`setup-panel deck-picker${random != null ? ' random' : ''}`}>
      <h2>{title}</h2>
      {random != null ? <div className="random-note">🎲 A random deck, drawn from {random} {debug ? '' : 'playable '}deck{random === 1 ? '' : 's'}{group ? ` in ${group}` : ''} as the match starts: what's chosen below isn't used.</div> : null}
      <div className="tabs">
        <button className={source === 'mine' ? 'on' : ''} onClick={() => setSource('mine')}>My decks</button>
        <button className={source === 'paste' ? 'on' : ''} onClick={() => setSource('paste')}>Paste a list</button>
        {source === 'mine' && mine.length > 0 ? <button className="deck-random" onClick={pickRandom} title={debug ? 'Choose any deck at random' : 'Choose a playable deck at random'}>🎲 Select random</button> : null}
      </div>
      {source === 'mine' ? (
        mine.length === 0 ? (
          <div className="hint">{group ? `No deck of ${group} is among the saved ones.` : 'No saved decks yet.'} <button className="link" onClick={() => onDecks()}>Build one</button></div>
        ) : (
          // Double-clicking a deck opens it in the deck builder.
          <div className="deck-table-wrap">
            <table className="deck-table">
              <thead>
                <tr>
                  <th onClick={() => sortBy('name')}>Name{arrow('name')}</th>
                  <th onClick={() => sortBy('modified')}>Modified{arrow('modified')}</th>
                  <th onClick={() => sortBy('cards')} className="num">Cards{arrow('cards')}</th>
                  <th onClick={() => sortBy('set')} title="The one set all its cards were printed in, if there is one">Set{arrow('set')}</th>
                </tr>
              </thead>
              <tbody>
                {sorted.map((d) => (
                  <tr key={d.id} ref={d.id === choice.myDeckId ? chosenRow : undefined} className={`${d.id === choice.myDeckId ? 'on' : ''} ${d.problems.length ? 'unplayable' : ''}`}
                    onClick={() => onChange({ ...choice, myDeckId: d.id })} onDoubleClick={() => onDecks(d.id)}
                    title={d.problems.length ? `Not playable outside debug mode:\n${d.problems.join('\n')}\n\nDouble-click to edit it` : 'Double-click to edit it'}>
                    <td>{d.problems.length ? '⚠ ' : ''}{d.name}</td>
                    <td>{new Date(d.modifiedUtc).toLocaleDateString()}</td>
                    <td className="num">{d.mainCount}{d.sideboardCount ? `+${d.sideboardCount}` : ''}</td>
                    <td>{d.set ? <img className="set-symbol" src={`/api/setsymbol/${d.set}`} alt={d.set.toUpperCase()} title={d.setName ?? d.set.toUpperCase()} /> : null}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )
      ) : (
        <textarea rows={10} placeholder={'4 Lightning Bolt\n20 Mountain\n\nSideboard\n2 Pyroblast'} value={choice.pasted} onChange={(e) => onChange({ ...choice, pasted: e.target.value })} />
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
