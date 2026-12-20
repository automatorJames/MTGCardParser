import { useCallback, useEffect, useMemo, useState } from 'react'
import { createPortal } from 'react-dom'
import { Card } from '../duel'
import { faceOf, scanOf, useCard } from '../duel/cards'
import { reportKindLabel } from '../duel/reportKinds'
import './playtest.css'

// ---- What the server sends (MTGDuel.Server/Playtest/Dashboard.cs) ----------------------------------------------------

interface Agent { platform: string; model?: string | null; effort?: string | null }
interface Starter { kind: string; name?: string | null }
interface RunSettings {
  games: number; parallel: number; player: string; playerModel?: string | null; playerEffort?: string | null
  auditor?: string | null; auditorModel?: string | null; auditorEffort?: string | null; noAudit: boolean; batch?: number | null
  stops: string; stretch: number; resume: boolean
}
interface RunGame { number: number; match?: string | null; mine?: string | null; theirs?: string | null; phase: string; startedUtc?: string; finishedUtc?: string | null; reports: number; error?: string | null }
interface RunEvent { atUtc: string; text: string }
interface Run {
  id: string; status: string; startedBy: Starter; settings: RunSettings; startedUtc: string; updatedUtc: string; finishedUtc?: string | null
  pid: number; alive: boolean; done: number; failed: number; lost: number; active: number; reports: number; games: RunGame[]; events: RunEvent[]
}
interface LiveGame {
  match?: string | null; run?: string | null; number?: number | null; phase: string; startedUtc?: string | null; matchPhase?: string | null; turn?: number | null
  step?: string | null; activeSeat?: number | null; activeName?: string | null; stepSinceUtc?: string | null; lastDecisionUtc?: string | null
  mine?: string | null; theirs?: string | null; player?: Agent | null; auditor?: Agent | null; startedBy?: Starter | null
  notes?: number | null; decisions?: number | null; invariants?: number | null; log?: string | null
}
interface Orchestrator { name: string; platform?: string | null; model?: string | null; activity?: string | null; firstSeenUtc: string; lastSeenUtc: string; staleAfterSeconds: number; signedOffUtc?: string | null; state: string; recent?: RunEvent[] }
interface AdapterInfo { name: string; available: boolean; why?: string | null; models: string[]; efforts: string[]; defaultModel?: string | null }
interface DashboardData {
  nowUtc: string; engine: string; orchestrators: Orchestrator[]; runs: Run[]; live: LiveGame[]
  adapters: AdapterInfo[]; adaptersProblem?: string | null; adaptersCheckedUtc?: string | null; runnerProblem?: string | null
}
interface Bug { file: string; title: string; category: string; status: string; source?: string | null; createdUtc: string; matchId?: string | null; turn: number; cards: string[]; agent: string; summary: string; logCopy?: string | null }
interface Bucket { label: string; startUtc: string; endUtc: string; games: number; playtest: number; audit: number; invariant: number; commits: string[] }
interface RoundMark { round: number; commit: string; atUtc: string }
interface AgentRow { role: string; adapter: string; model: string; effort: string; games: number; ended: number; minutes?: number | null; tokens?: number | null; toolChars?: number | null; costUsd?: number | null; reportsPerGame: number }
interface Stats {
  range: string; trend: Bucket[]; rounds: RoundMark[]
  totals: { games: number; gamesEnded: number; gamesAllTime: number; playtest: number; audit: number; invariant: number; bugsPerGame?: number | null; filed: number; filedByHumans: number; botReports: number; open: number; reopened: number; closedInRange: number; addressedAllTime: number; notABugAllTime: number }
  agents: AgentRow[]
}

// ---- Helpers --------------------------------------------------------------------------------------------------------

const json = async <T,>(url: string, init?: RequestInit): Promise<T> => {
  const response = await fetch(url, init)
  if (!response.ok) throw new Error((await response.text()) || response.statusText)
  return response.json() as Promise<T>
}

const ago = (utc: string | null | undefined, now: number) => {
  if (!utc) return ''
  const s = Math.max(0, Math.round((now - Date.parse(utc)) / 1000))
  return s < 60 ? `${s}s` : s < 3600 ? `${Math.floor(s / 60)}m ${s % 60}s` : s < 86400 ? `${Math.floor(s / 3600)}h ${Math.floor((s % 3600) / 60)}m` : `${Math.floor(s / 86400)}d`
}
const when = (utc: string | null | undefined) => (utc ? new Date(utc).toLocaleString() : '')
/** A span of time as "42s", "3m 05s", "1h 02m 07s" (a duration that keeps counting while it runs). */
const span = (ms: number) => {
  const s = Math.max(0, Math.floor(ms / 1000))
  const pad = (n: number) => String(n).padStart(2, '0')
  return s < 60 ? `${s}s` : s < 3600 ? `${Math.floor(s / 60)}m ${pad(s % 60)}s` : `${Math.floor(s / 3600)}h ${pad(Math.floor((s % 3600) / 60))}m ${pad(s % 60)}s`
}
/** A moment in local time, short: "Dec 20, 6:36 PM" (the year when it isn't this one's). */
const shortWhen = (utc: string | null | undefined) => {
  if (!utc) return ''
  const d = new Date(utc)
  return d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit', ...(d.getFullYear() === new Date().getFullYear() ? {} : { year: 'numeric' }) })
}
/** The engine's step names as words: DeclareAttackers → "declare attackers", Main1 → "main 1". */
const stepText = (step?: string | null) => (step ?? '').replace(/([a-z])([A-Z0-9])/g, '$1 $2').toLowerCase()
/** How long a game may sit at one decision before the dashboard calls it stalled. */
const STALL_MS = 5 * 60 * 1000
const agentText = (a?: Agent | null) => (a ? [a.platform, a.model, a.effort].filter(Boolean).join(' · ') : '—')
const deckName = (id?: string | null) => (id ?? '').replace(/^lib\//, '')
const startedByText = (s?: Starter | null) => (!s ? 'not a run (set up by hand or a harness)' : s.kind === 'human' ? 'you (dashboard)' : s.kind === 'orchestrator' ? `🤖 ${s.name ?? 'orchestrator'}` : `command line${s.name ? ` (${s.name})` : ''}`)
const sourceText = (s?: string | null) => (s === 'ai-playtest' ? 'playtest' : s === 'ai-audit' ? 'audit' : s === 'invariant' ? 'invariant' : 'human')
const SETTINGS = 'mtgduel.playtestForm'

// The trend's three series: the categorical slots 1-3 of the dark palette (validated on dark surfaces).
const SERIES = [
  { key: 'playtest', label: 'Player notes filed', color: '#338ced' },
  { key: 'audit', label: 'Audit reports', color: '#e76624' },
  { key: 'invariant', label: 'Invariant checks', color: '#00a888' },
] as const

/**
 * The playtest dashboard: how the AI playtesting is going (games in flight and who plays them, the orchestrator, the
 * runs, open bugs, the bugs-per-game trend) and a form to start runs of your own. Polls the server every few seconds.
 */
export function PlaytestDashboard({ onExit, onWatch }: { onExit: () => void; onWatch: (match: string) => void }) {
  const [data, setData] = useState<DashboardData | null>(null)
  const [bugs, setBugs] = useState<Bug[] | null>(null)
  const [stats, setStats] = useState<Stats | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [auto, setAuto] = useState(true)
  const [range, setRange] = useState(() => localStorage.getItem('mtgduel.playtestRange') ?? '7d')
  const [bucket, setBucket] = useState(() => localStorage.getItem('mtgduel.playtestBucket') ?? 'day')
  const [now, setNow] = useState(() => Date.now())
  const [logOf, setLogOf] = useState<string | null>(null)

  const refresh = useCallback(() => {
    json<DashboardData>('/api/playtest/dashboard').then((d) => { setData(d); setError(null) }).catch((e) => setError(String(e)))
  }, [])
  const refreshSlow = useCallback(() => {
    json<Bug[]>('/api/playtest/bugs').then(setBugs).catch(() => {})
    json<Stats>(`/api/playtest/stats?range=${range}&bucket=${bucket}`).then(setStats).catch(() => {})
  }, [range, bucket])
  useEffect(() => { refresh() }, [refresh])
  useEffect(() => { refreshSlow(); localStorage.setItem('mtgduel.playtestRange', range); localStorage.setItem('mtgduel.playtestBucket', bucket) }, [refreshSlow, range, bucket])
  useEffect(() => {
    if (!auto) return
    const fast = window.setInterval(refresh, 4000)
    const slow = window.setInterval(refreshSlow, 30000)
    return () => { window.clearInterval(fast); window.clearInterval(slow) }
  }, [auto, refresh, refreshSlow])
  useEffect(() => { const t = window.setInterval(() => setNow(Date.now()), 1000); return () => window.clearInterval(t) }, [])

  const stop = async (id: string, nowToo: boolean) => {
    if (nowToo && !window.confirm('Stop this run now? Its games in flight are ended (their matches stopped) and not audited.')) return
    await fetch(`/api/playtest/runs/${id}/stop?now=${nowToo}`, { method: 'POST' })
    refresh()
  }
  const stopAll = async () => {
    if (!window.confirm('Stop every run now? Games in flight are ended and not audited.')) return
    await fetch('/api/playtest/runs/stop-all', { method: 'POST' })
    refresh()
  }

  const liveRuns = data?.runs.filter((r) => r.status === 'running' || r.status === 'stopping') ?? []
  const orchestrator = data?.orchestrators.find((o) => o.state === 'active') ?? data?.orchestrators.find((o) => o.state === 'stale')

  return (
    <div className="setup playtest">
      <div className="pt-header">
        <h1>Playtest dashboard</h1>
        <button className="link" onClick={onExit}>← Back to setup</button>
        <span className="hint">engine {data?.engine.slice(0, 10) ?? '…'}</span>
        <label className="pt-auto"><input type="checkbox" checked={auto} onChange={(e) => setAuto(e.target.checked)} /> Auto-refresh</label>
        <button onClick={() => { refresh(); refreshSlow() }}>⟳ Refresh</button>
        {error ? <span className="error-text">Can't reach the server: {error}</span> : null}
      </div>

      <Tiles data={data} stats={stats} bugs={bugs} orchestrator={orchestrator} />

      <div className="pt-grid">
        <section className="setup-panel pt-wide">
          <h2>Games in progress <span className="hint">{data?.live.length ?? 0}</span></h2>
          <LiveTable live={data?.live ?? []} now={now} onWatch={onWatch} />
        </section>

        <section className="setup-panel">
          <h2>Orchestrator</h2>
          <Orchestrators list={data?.orchestrators ?? []} now={now} />
        </section>

        <section className="setup-panel">
          <h2>Start playtest games</h2>
          <SpawnForm adapters={data?.adapters ?? []} problem={data?.runnerProblem ?? data?.adaptersProblem ?? null} checked={data?.adaptersCheckedUtc} onStarted={refresh} />
        </section>

        <section className="setup-panel pt-wide">
          <h2>
            Runs <span className="hint">{liveRuns.length} running</span>
            {liveRuns.length > 0 ? <button className="pt-danger" onClick={stopAll}>■ Stop all now</button> : null}
          </h2>
          <RunsTable runs={data?.runs ?? []} now={now} onStop={stop} onLog={setLogOf} />
          {logOf ? <RunLog id={logOf} onClose={() => setLogOf(null)} /> : null}
        </section>

        <section className="setup-panel pt-wide">
          <h2>
            Bugs per game
            <span className="pt-filters">
              {['24h', '7d', '30d', '90d', 'all'].map((r) => <button key={r} className={range === r ? 'on' : ''} onClick={() => setRange(r)}>{r}</button>)}
              <select value={bucket} onChange={(e) => setBucket(e.target.value)} title="How games are grouped">
                <option value="hour">by hour</option>
                <option value="day">by day</option>
                <option value="batch">by batch / run</option>
              </select>
            </span>
          </h2>
          {stats ? <Trend stats={stats} /> : <p className="hint">Loading…</p>}
        </section>

        <section className="setup-panel pt-wide">
          <h2>Open bugs <span className="hint">{bugs?.length ?? '…'}</span></h2>
          <BugsTable bugs={bugs ?? []} />
        </section>

        <section className="setup-panel pt-wide">
          <h2>Agents <span className="hint">games finished in the timeframe, per player and auditor</span></h2>
          <AgentsTable rows={stats?.agents ?? []} />
        </section>
      </div>
    </div>
  )
}

function Tiles({ data, stats, bugs, orchestrator }: { data: DashboardData | null; stats: Stats | null; bugs: Bug[] | null; orchestrator?: Orchestrator }) {
  const t = stats?.totals
  const tile = (label: string, value: string | number | null | undefined, hint?: string, extra?: string) => (
    <div className={`pt-tile ${extra ?? ''}`} title={hint}>
      <div className="pt-tile-value">{value ?? '…'}</div>
      <div className="pt-tile-label">{label}</div>
    </div>
  )
  return (
    <div className="pt-tiles">
      {tile('playing now', data?.live.length)}
      {tile('orchestrator', orchestrator ? orchestrator.name : 'none', orchestrator?.activity ?? 'No coding agent has registered (POST /api/playtest/orchestrator)', orchestrator ? `pt-${orchestrator.state}` : '')}
      {tile(`games (${stats?.range ?? ''})`, t?.games, `${t?.gamesEnded ?? 0} reached the end of the game; ${t?.gamesAllTime ?? 0} all time`)}
      {tile('bugs per game', t?.bugsPerGame ?? '—', 'Playtest and audit reports filed by the timeframe’s games, per game (duplicates the server refused aren’t filed, so aren’t counted)')}
      {tile('open bugs', bugs?.length, `${t?.open ?? 0} open, ${t?.reopened ?? 0} reopened`)}
      {tile('closed', t?.closedInRange, `in the timeframe; all time ${t?.addressedAllTime ?? 0} addressed, ${t?.notABugAllTime ?? 0} not a bug`)}
      {tile('bot misplays', t?.botReports, 'Bot play reports filed in the timeframe')}
      {tile('by humans', t?.filedByHumans, 'Reports filed from the duel screen in the timeframe')}
    </div>
  )
}

function LiveTable({ live, now, onWatch }: { live: LiveGame[]; now: number; onWatch: (match: string) => void }) {
  if (live.length === 0) return <p className="hint">Nothing is being played.</p>
  return (
    <table className="pt-table">
      <thead><tr><th>Match</th><th>Decks</th><th>Phase</th><th>Turn</th><th title="How long the game has waited on its current decision">Last move</th><th>Elapsed</th><th>Player</th><th>Auditor</th><th>Started by</th><th className="num">Notes</th><th>Links</th></tr></thead>
      <tbody>
        {live.map((g, i) => {
          const waiting = g.lastDecisionUtc ? now - Date.parse(g.lastDecisionUtc) : 0
          return (
          <tr key={g.match ?? `${g.run}-${i}`}>
            <td>{g.match ?? '…'}{g.run ? <div className="hint">run {g.run} #{g.number}</div> : null}</td>
            <td>{deckName(g.mine)}<div className="hint">vs {deckName(g.theirs)} (Search)</div></td>
            <td><span className={`pt-phase pt-${g.phase}`}>{g.phase}</span>{g.matchPhase && g.matchPhase !== 'playing' ? <div className="hint">match {g.matchPhase}</div> : null}</td>
            <td className="pt-turn">
              {g.turn ? <><b>Turn {g.turn}</b> <span>{stepText(g.step)}</span><div className="hint">{g.activeName ? `${g.activeName}'s turn` : ''}{g.stepSinceUtc ? ` · this step ${ago(g.stepSinceUtc, now)}` : ''}</div></>
                : <span className="hint">{g.phase === 'auditing' ? 'game over' : 'not started'}</span>}
            </td>
            <td className={waiting > STALL_MS ? 'pt-bad' : ''} title={g.lastDecisionUtc ? `Asked for its current decision at ${when(g.lastDecisionUtc)}` : undefined}>
              {g.lastDecisionUtc ? <>{ago(g.lastDecisionUtc, now)} ago{waiting > STALL_MS ? ' ⚠ stalled?' : ''}</> : ''}
            </td>
            <td title={g.startedUtc ? `Started ${when(g.startedUtc)}` : undefined}>{g.startedUtc ? span(now - Date.parse(g.startedUtc)) : ''}</td>
            <td>{agentText(g.player)}</td>
            <td>{agentText(g.auditor)}</td>
            <td>{startedByText(g.startedBy)}</td>
            <td className="num" title={`${g.decisions ?? 0} decisions shown, ${g.invariants ?? 0} invariant findings`}>{g.notes ?? 0}{g.invariants ? <span className="pt-bad"> ⚠{g.invariants}</span> : null}</td>
            <td className="pt-links">
              {g.match ? <button className="link" onClick={() => onWatch(g.match!)} title="Watch the playtester's seat (read only)">Watch</button> : null}
              {g.log ? <a href={`#/replays/${encodeURIComponent(g.log)}`} title="Step through the game so far">Replay</a> : null}
              {g.log ? <a href={`/api/logs/${encodeURIComponent(g.log)}`} target="_blank" rel="noreferrer" title="The game's log (JSONL)">Log</a> : null}
            </td>
          </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function Orchestrators({ list, now }: { list: Orchestrator[]; now: number }) {
  if (list.length === 0)
    return (
      <div>
        <p><b>None.</b> No coding agent is orchestrating the playtest loop.</p>
        <p className="hint">An orchestrator (a Claude Code session running PLAYTEST-LOOP.md) registers with <code>playtest.py orchestrator --name … --activity …</code>; see PLAYTEST-LOOP.md.</p>
      </div>
    )
  return (
    <div className="pt-orchestrators">
      {list.map((o) => (
        <div key={o.name} className={`pt-orchestrator pt-${o.state}`}>
          <div><b>{o.name}</b> <span className={`pt-badge pt-${o.state}`}>{o.state}</span></div>
          <div className="hint">{[o.platform, o.model].filter(Boolean).join(' · ')} · heard from {ago(o.lastSeenUtc, now)} ago{o.state === 'stale' ? ` (stale after ${Math.round(o.staleAfterSeconds / 60)} min)` : ''}</div>
          {o.activity ? <div>Now: {o.activity}</div> : null}
          {o.recent && o.recent.length > 1 ? (
            <details><summary className="hint">Recent</summary>{[...o.recent].reverse().map((e, i) => <div key={i} className="hint">{when(e.atUtc)}: {e.text}</div>)}</details>
          ) : null}
        </div>
      ))}
    </div>
  )
}

interface Form { games: number; infinite: boolean; parallel: number; player: string; playerModel: string; playerEffort: string; auditor: string; auditorModel: string; auditorEffort: string; noAudit: boolean; stops: string; stretch: number; resume: boolean; batch: string }
const defaultForm: Form = { games: 5, infinite: false, parallel: 3, player: 'claude-code', playerModel: '', playerEffort: 'low', auditor: 'claude-code', auditorModel: '', auditorEffort: 'medium', noAudit: false, stops: 'lean', stretch: 4, resume: true, batch: '' }

function SpawnForm({ adapters, problem, checked, onStarted }: { adapters: AdapterInfo[]; problem: string | null; checked?: string | null; onStarted: () => void }) {
  const [form, setForm] = useState<Form>(() => { try { return { ...defaultForm, ...JSON.parse(localStorage.getItem(SETTINGS) ?? '{}') } } catch { return defaultForm } })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => { localStorage.setItem(SETTINGS, JSON.stringify(form)) }, [form])
  const set = (patch: Partial<Form>) => setForm((f) => ({ ...f, ...patch }))
  const available = adapters.filter((a) => a.available)
  const of = (name: string) => adapters.find((a) => a.name === name)

  const start = async () => {
    setBusy(true); setError(null)
    try {
      await json('/api/playtest/runs', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          settings: {
            games: form.infinite ? 0 : form.games, parallel: form.parallel, player: form.player, playerModel: form.playerModel || null, playerEffort: form.playerEffort || null,
            auditor: form.auditor, auditorModel: form.auditorModel || null, auditorEffort: form.auditorEffort || null, noAudit: form.noAudit, stops: form.stops,
            stretch: form.stretch, resume: form.resume, batch: form.batch ? Number(form.batch) : null,
          },
          startedBy: { kind: 'human' },
        }),
      })
      onStarted()
    } catch (e) {
      setError(String(e).replace(/^Error: /, ''))
    } finally {
      setBusy(false)
    }
  }

  const role = (label: string, adapter: string, model: string, effort: string, onAdapter: (v: string) => void, onModel: (v: string) => void, onEffort: (v: string) => void, list: string) => (
    <>
      <label>{label}
        <select value={adapter} onChange={(e) => onAdapter(e.target.value)}>
          {available.map((a) => <option key={a.name} value={a.name}>{a.name}</option>)}
          {available.some((a) => a.name === adapter) ? null : <option value={adapter}>{adapter}{adapters.length === 0 ? ' (checking…)' : ' (unavailable)'}</option>}
        </select>
      </label>
      <label className="sub">model
        <input list={list} value={model} placeholder={of(adapter)?.defaultModel ?? 'default'} onChange={(e) => onModel(e.target.value)} />
        <datalist id={list}>{(of(adapter)?.models ?? []).map((m) => <option key={m} value={m} />)}</datalist>
      </label>
      <label className="sub">effort
        <select value={effort} onChange={(e) => onEffort(e.target.value)}>
          <option value="">default</option>
          {(of(adapter)?.efforts ?? ['low', 'medium', 'high']).map((x) => <option key={x} value={x}>{x}</option>)}
        </select>
      </label>
    </>
  )

  return (
    <div className="pt-form">
      <label>Games
        <span>
          <input type="number" min={1} value={form.games} disabled={form.infinite} onChange={(e) => set({ games: Math.max(1, Number(e.target.value)) })} />
          <label className="pt-inline"><input type="checkbox" checked={form.infinite} onChange={(e) => set({ infinite: e.target.checked })} /> ∞ until stopped</label>
        </span>
      </label>
      <label>At once <input type="number" min={1} max={16} value={form.parallel} onChange={(e) => set({ parallel: Math.min(16, Math.max(1, Number(e.target.value))) })} /></label>
      {role('Player', form.player, form.playerModel, form.playerEffort, (v) => set({ player: v, playerModel: '' }), (v) => set({ playerModel: v }), (v) => set({ playerEffort: v }), 'pt-player-models')}
      <label title="A separate agent reads the finished game and files the reports"><span><input type="checkbox" checked={!form.noAudit} onChange={(e) => set({ noAudit: !e.target.checked })} /> Audit each game</span></label>
      {form.noAudit ? null : role('Auditor', form.auditor, form.auditorModel, form.auditorEffort, (v) => set({ auditor: v, auditorModel: '' }), (v) => set({ auditorModel: v }), (v) => set({ auditorEffort: v }), 'pt-auditor-models')}
      <details>
        <summary className="hint">More</summary>
        <label title="lean: no priority stops on the opponent's turn unless it puts something on the stack">Stops
          <select value={form.stops} onChange={(e) => set({ stops: e.target.value })}><option value="lean">lean</option><option value="full">full</option></select>
        </label>
        <label title="Turns per agent context (0: the whole game in one)">Stretch (turns) <input type="number" min={0} value={form.stretch} onChange={(e) => set({ stretch: Math.max(0, Number(e.target.value)) })} /></label>
        <label title="Seeds the deck choice (the playtest loop's batch number); empty: random">Batch seed <input value={form.batch} placeholder="random" onChange={(e) => set({ batch: e.target.value.replace(/[^0-9]/g, '') })} /></label>
        <label title="After a server restart (a publish) that lost the runner, start it again for the games it still owes"><span><input type="checkbox" checked={form.resume} onChange={(e) => set({ resume: e.target.checked })} /> Resume after a restart</span></label>
      </details>
      <span className="tip-wrap" title={problem ?? (available.length === 0 ? 'Asking the runner which adapters can run here' : undefined)}>
        <button className="primary" disabled={busy || !!problem || available.length === 0} onClick={start}>{busy ? 'Starting…' : `▶ Start ${form.infinite ? 'until stopped' : `${form.games} game${form.games === 1 ? '' : 's'}`}`}</button>
      </span>
      {error ? <div className="error-text">{error}</div> : null}
      {problem ? <div className="error-text">{problem}</div> : null}
      <p className="hint">Only the adapters the runner can use here are offered{checked ? ` (checked ${new Date(checked).toLocaleTimeString()})` : ''}. Playing well counts for nothing; the auditor is where a stronger model pays.</p>
    </div>
  )
}

function RunsTable({ runs, now, onStop, onLog }: { runs: Run[]; now: number; onStop: (id: string, now: boolean) => void; onLog: (id: string) => void }) {
  if (runs.length === 0) return <p className="hint">No runs yet.</p>
  return (
    <table className="pt-table">
      <thead><tr><th>Run</th><th>Status</th><th>Progress</th><th>Player</th><th>Auditor</th><th>Started by</th><th>Started</th><th className="num">Duration</th><th className="num">Reports</th><th>Actions</th></tr></thead>
      <tbody>
        {runs.map((r) => {
          const live = r.status === 'running' || r.status === 'stopping'
          const total = r.settings.games
          const last = r.events[r.events.length - 1]
          return (
            <tr key={r.id} className={live ? '' : 'pt-past'}>
              <td>{r.id}</td>
              <td>
                <span className={`pt-badge pt-${r.status}`}>{r.status}</span>
                {live && !r.alive && r.pid > 0 ? <span className="pt-bad" title="The runner process isn't running"> (runner gone)</span> : null}
                {last ? <div className="hint" title={r.events.map((e) => `${when(e.atUtc)}: ${e.text}`).join('\n')}>{last.text}</div> : null}
              </td>
              <td>
                <Progress done={r.done} active={r.active} total={total} />
                <div className="hint">{r.done} done{total ? ` of ${total}` : ' (until stopped)'}{r.active ? `, ${r.active} in flight` : ''}{r.failed ? `, ${r.failed} failed` : ''}{r.lost ? `, ${r.lost} lost` : ''}</div>
              </td>
              <td>{agentText({ platform: r.settings.player, model: r.settings.playerModel, effort: r.settings.playerEffort })}</td>
              <td>{r.settings.noAudit ? 'none' : agentText({ platform: r.settings.auditor ?? r.settings.player, model: r.settings.auditorModel, effort: r.settings.auditorEffort })}</td>
              <td>{startedByText(r.startedBy)}</td>
              <td title={when(r.startedUtc)}>{shortWhen(r.startedUtc)}</td>
              <td className="num" title={live ? 'Running' : `Ended ${when(r.finishedUtc ?? r.updatedUtc)}`}>{span((live ? now : Date.parse(r.finishedUtc ?? r.updatedUtc)) - Date.parse(r.startedUtc))}</td>
              <td className="num">{r.reports}</td>
              <td className="pt-links">
                {live && r.status !== 'stopping' ? <button onClick={() => onStop(r.id, false)} title="Finish the games in flight, start no more">Stop</button> : null}
                {live ? <button className="pt-danger" onClick={() => onStop(r.id, true)} title="End the run now: its runner and agents, and its matches">■ Now</button> : null}
                <button className="link" onClick={() => onLog(r.id)}>Log</button>
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function Progress({ done, active, total }: { done: number; active: number; total: number }) {
  if (!total) return <div className="pt-progress pt-infinite"><div style={{ width: '100%' }} /></div>
  return (
    <div className="pt-progress" title={`${done} of ${total}`}>
      <div style={{ width: `${(100 * done) / total}%` }} />
      <div className="pt-progress-active" style={{ width: `${(100 * active) / total}%` }} />
    </div>
  )
}

function RunLog({ id, onClose }: { id: string; onClose: () => void }) {
  const [text, setText] = useState('…')
  useEffect(() => {
    const load = () => fetch(`/api/playtest/runs/${id}/log`).then((x) => x.text()).then(setText).catch(() => {})
    load()
    const t = window.setInterval(load, 4000)
    return () => window.clearInterval(t)
  }, [id])
  return (
    <div className="pt-log">
      <div className="pt-log-bar"><b>Log of run {id}</b> <button className="link" onClick={onClose}>close</button></div>
      <pre>{text || '(empty)'}</pre>
    </div>
  )
}

function Trend({ stats }: { stats: Stats }) {
  const [table, setTable] = useState(false)
  const [hover, setHover] = useState<number | null>(null)
  const buckets = stats.trend
  const rows = buckets.map((b) => ({ ...b, perGame: b.games ? (b.playtest + b.audit) / b.games : 0 }))
  const max = Math.max(0.5, ...rows.map((r) => (r.games ? (r.playtest + r.audit + r.invariant) / r.games : 0)))
  // The rounds committed between one bucket's games and the next's.
  const roundsBefore = useMemo(() => buckets.map((b, i) => stats.rounds.filter((r) => Date.parse(r.atUtc) <= Date.parse(b.startUtc) && (i === 0 || Date.parse(r.atUtc) > Date.parse(buckets[i - 1].endUtc)))), [buckets, stats.rounds])
  if (buckets.length === 0) return <p className="hint">No playtest games finished in this timeframe.</p>
  const W = 900, H = 220, left = 40, bottom = 24, top = 10
  const plotW = W - left - 8, plotH = H - top - bottom
  const step = plotW / buckets.length
  const bar = Math.max(3, Math.min(48, step - 2))
  const y = (v: number) => top + plotH - (plotH * v) / max
  const ticks = [0, max / 2, max].map((v) => Math.round(v * 100) / 100)
  return (
    <div className="pt-trend">
      <div className="pt-legend">
        {SERIES.map((s) => <span key={s.key}><i style={{ background: s.color }} />{s.label}</span>)}
        <span><i className="pt-round-key" />engine round committed</span>
        <button className="link" onClick={() => setTable(!table)}>{table ? 'Chart' : 'Table'}</button>
      </div>
      {table ? (
        <table className="pt-table">
          <thead><tr><th>Bucket</th><th className="num">Games</th><th className="num">Playtest</th><th className="num">Audit</th><th className="num">Invariant</th><th className="num">Bugs / game</th><th>Rounds before</th></tr></thead>
          <tbody>{rows.map((r, i) => <tr key={r.label}><td>{r.label}</td><td className="num">{r.games}</td><td className="num">{r.playtest}</td><td className="num">{r.audit}</td><td className="num">{r.invariant}</td><td className="num">{r.perGame.toFixed(2)}</td><td>{roundsBefore[i].map((x) => x.round).join(', ')}</td></tr>)}</tbody>
        </table>
      ) : (
        <svg viewBox={`0 0 ${W} ${H}`} className="pt-chart" onMouseLeave={() => setHover(null)} role="img" aria-label="Reports per playtest game over time">
          {ticks.map((t) => (
            <g key={t}>
              <line x1={left} x2={W - 8} y1={y(t)} y2={y(t)} className="pt-grid-line" />
              <text x={left - 6} y={y(t) + 4} textAnchor="end" className="pt-axis">{t}</text>
            </g>
          ))}
          {rows.map((r, i) => {
            const x = left + i * step + (step - bar) / 2
            let base = 0
            return (
              <g key={r.label} onMouseEnter={() => setHover(i)}>
                <rect x={left + i * step} y={top} width={step} height={plotH} fill="transparent" />
                {roundsBefore[i].length > 0 ? <line x1={left + i * step} x2={left + i * step} y1={top} y2={top + plotH} className="pt-round" /> : null}
                {SERIES.map((s) => {
                  const v = r.games ? r[s.key] / r.games : 0
                  if (v <= 0) return null
                  const y0 = y(base), y1 = y(base + v)
                  base += v
                  return <rect key={s.key} x={x} y={y1} width={bar} height={Math.max(0, y0 - y1 - 2)} rx={2} fill={s.color} opacity={hover === null || hover === i ? 1 : 0.55} />
                })}
                {buckets.length <= 16 || i % Math.ceil(buckets.length / 16) === 0
                  ? <text x={left + i * step + step / 2} y={H - 6} textAnchor="middle" className="pt-axis">{r.label.replace(/^\d{4}-/, '').replace(/^batch /, 'b')}</text> : null}
              </g>
            )
          })}
        </svg>
      )}
      {!table && hover !== null ? (
        <div className="pt-tooltip">
          <b>{rows[hover].label}</b>: {rows[hover].games} game{rows[hover].games === 1 ? '' : 's'}, {rows[hover].perGame.toFixed(2)} bugs/game
          ({rows[hover].playtest} playtest, {rows[hover].audit} audit, {rows[hover].invariant} invariant)
          {roundsBefore[hover].length ? ` · after rounds ${roundsBefore[hover].map((x) => x.round).join(', ')}` : ''}
          {rows[hover].commits.length ? ` · engine ${rows[hover].commits.map((c) => c.slice(0, 7)).join(', ')}` : ''}
        </div>
      ) : <div className="pt-tooltip hint">Bars: reports per game, stacked by who filed them (the numerator counts playtest and audit reports). Point at a bar for its numbers.</div>}
    </div>
  )
}

function BugsTable({ bugs }: { bugs: Bug[] }) {
  const [kind, setKind] = useState('')
  const [source, setSource] = useState('')
  const [search, setSearch] = useState('')
  const shown = bugs.filter((b) => (!kind || b.category === kind) && (!source || sourceText(b.source) === source) &&
    (!search || `${b.title} ${b.summary} ${b.cards.join(' ')} ${b.agent}`.toLowerCase().includes(search.toLowerCase())))
  if (bugs.length === 0) return <p className="hint">No open bugs. 🎉</p>
  return (
    <>
      <div className="pt-filters-row">
        <select value={kind} onChange={(e) => setKind(e.target.value)}><option value="">every kind</option><option value="engine">Engine bug</option><option value="bot">Bot play</option><option value="interface">Duel interface</option></select>
        <select value={source} onChange={(e) => setSource(e.target.value)}><option value="">filed by anyone</option><option value="human">human</option><option value="playtest">playtest</option><option value="audit">audit</option><option value="invariant">invariant</option></select>
        <input placeholder="search" value={search} onChange={(e) => setSearch(e.target.value)} />
        <span className="hint">{shown.length} shown</span>
      </div>
      <div className="pt-scroll">
        <table className="pt-table">
          <thead><tr><th>Opened</th><th>Filed by</th><th>Kind</th><th>Status</th><th>Title</th><th>Cards</th><th>What went wrong</th><th>Links</th></tr></thead>
          <tbody>
            {shown.map((b) => (
              <tr key={b.file}>
                <td title={when(b.createdUtc)}>{new Date(b.createdUtc).toLocaleDateString()}</td>
                <td>{sourceText(b.source)}<div className="hint">{b.agent}</div></td>
                <td>{reportKindLabel(b.category)}</td>
                <td>{b.status}</td>
                <td>{b.title}</td>
                <td className="pt-cards">{b.cards.map((c, i) => <span key={`${c}-${i}`}>{i > 0 ? '; ' : ''}<CardLink name={c} /></span>)}</td>
                <td className="pt-summary">{b.summary}</td>
                <td className="pt-links">
                  {b.logCopy ? <a href={`#/replays/${encodeURIComponent(b.logCopy)}`} title="Replay the game to the moment it was filed">Replay</a> : null}
                  <a href={`/api/reports/${encodeURIComponent(b.file)}`} target="_blank" rel="noreferrer" title={b.file}>JSON</a>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

const PREVIEW_W = 250
const PREVIEW_H = Math.round(PREVIEW_W * 1.3929)

/** A card named in a report, shown as a link; pointing at it shows the card beside the name. */
function CardLink({ name }: { name: string }) {
  const [at, setAt] = useState<DOMRect | null>(null)
  return (
    <span className="pt-card-link" tabIndex={0} onMouseEnter={(e) => setAt(e.currentTarget.getBoundingClientRect())} onMouseLeave={() => setAt(null)}
      onFocus={(e) => setAt(e.currentTarget.getBoundingClientRect())} onBlur={() => setAt(null)}>
      {name}
      {at ? <CardPreview name={name} at={at} /> : null}
    </span>
  )
}

/** The card's scan (our own frame when there's none), beside the link and kept on screen; in a portal so no scrolling panel clips it. */
function CardPreview({ name, at }: { name: string; at: DOMRect }) {
  const entry = useCard(name)
  const [failed, setFailed] = useState(false)
  const scan = scanOf(entry, faceOf(entry, name))
  const right = at.right + 8 + PREVIEW_W <= window.innerWidth
  const left = right ? at.right + 8 : Math.max(4, at.left - 8 - PREVIEW_W)
  const top = Math.min(Math.max(4, at.top + at.height / 2 - PREVIEW_H / 2), window.innerHeight - PREVIEW_H - 4)
  return createPortal(
    <div className="pt-card-preview" style={{ left, top, width: PREVIEW_W, height: PREVIEW_H }}>
      {entry === undefined ? <span className="hint">Loading…</span>
        : entry === null ? <span className="hint">No card named “{name}” in the catalog.</span>
          : scan && !failed ? <img src={scan} alt={name} onError={() => setFailed(true)} />
            : <Card cardName={name} width={PREVIEW_W} />}
    </div>,
    document.body,
  )
}

function AgentsTable({ rows }: { rows: AgentRow[] }) {
  if (rows.length === 0) return <p className="hint">No games from the runner in this timeframe (older games, played by sub-agents, didn't record their agents).</p>
  const n = (v?: number | null, digits = 0) => (v == null ? '—' : v.toLocaleString(undefined, { maximumFractionDigits: digits }))
  return (
    <table className="pt-table">
      <thead><tr><th>Role</th><th>Adapter</th><th>Model</th><th>Effort</th><th className="num">Games</th><th className="num">Reached the end</th><th className="num">Min / game</th><th className="num">Tokens / game</th><th className="num">Tool output chars</th><th className="num">Cost / game</th><th className="num">Reports / game</th></tr></thead>
      <tbody>
        {rows.map((r) => (
          <tr key={`${r.role}-${r.adapter}-${r.model}-${r.effort}`}>
            <td>{r.role}</td><td>{r.adapter}</td><td>{r.model}</td><td>{r.effort}</td><td className="num">{r.games}</td><td className="num">{r.ended}</td>
            <td className="num">{n(r.minutes, 1)}</td><td className="num">{n(r.tokens)}</td><td className="num">{n(r.toolChars)}</td><td className="num">{r.costUsd == null ? '—' : `$${r.costUsd.toFixed(2)}`}</td><td className="num">{r.reportsPerGame}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
