import { Component, useEffect, useMemo, useState, type ReactNode } from 'react'
import { createDuelStore, DuelContext, useDuel, useDuelActions } from './store'
import type { DuelTransport } from './transport'
import { Battlefield, Hand } from './components/Board'
import { ActionMenu, PhaseBar, PromptBox } from './components/Prompt'
import { PlayerPanel, Preview, StackPanel } from './components/Rail'
import { Arrows, LogPanel, MatchOverlay, ZoneViewer } from './components/Panels'
import './duel.css'

export interface DuelViewProps {
  transport: DuelTransport
  /** The match seat this screen plays (or watches) from. */
  seat: number
  /** Leave the duel (the setup screen, or the larger game's map). */
  onExit?: () => void
}

/**
 * The duel screen. Everything it shows and does goes through the transport, so the larger game can mount it for a
 * battle with its own connection, and the replay viewer can feed it a recorded game.
 */
export function DuelView({ transport, seat, onExit }: DuelViewProps) {
  const duel = useMemo(() => createDuelStore(transport), [transport])
  useEffect(() => {
    let stop: (() => void) | undefined
    let cancelled = false
    duel.actions.connect().then((s) => (cancelled ? s() : (stop = s))).catch((e) => duel.store.setState({ error: String(e) }))
    return () => {
      cancelled = true
      stop?.()
    }
  }, [duel])
  return (
    <DuelContext.Provider value={duel}>
      <DuelErrorBoundary>
        <Table seat={seat} onExit={onExit} />
      </DuelErrorBoundary>
    </DuelContext.Provider>
  )
}

function Table({ seat, onExit }: { seat: number; onExit?: () => void }) {
  const view = useDuel((s) => s.view)
  const error = useDuel((s) => s.error)
  const showLog = useDuel((s) => s.ui.showLog)
  const actions = useDuelActions()
  useHotkeys()
  if (!view) return <div className="duel loading">Waiting for the game…</div>
  const me = view.players.find((p) => p.id === view.viewer) ?? view.players[0]
  const opponent = view.players.find((p) => p.id !== me.id) ?? view.players[1]
  return (
    <div className={`duel ${showLog ? 'with-log' : ''}`} onClick={actions.closeMenu}>
      <div className="rail">
        <PlayerPanel player={opponent} me={false} />
        <StackPanel />
        <PromptBox />
        <PlayerPanel player={me} me />
        <Preview />
        <RailFooter onExit={onExit} />
      </div>
      <div className="table">
        <Battlefield player={opponent.id} mirrored />
        <Battlefield player={me.id} mirrored={false} />
        <PhaseBar />
        <Hand player={me.id} />
      </div>
      <LogPanel />
      <Arrows />
      <ActionMenu />
      <ZoneViewer />
      <MatchOverlay seat={seat} onExit={onExit} />
      {error ? <div className="toast error" onClick={actions.clearError}>{error}</div> : null}
    </div>
  )
}

function RailFooter({ onExit }: { onExit?: () => void }) {
  const actions = useDuelActions()
  const reveal = useDuel((s) => s.view?.revealAll ?? false)
  const stops = useDuel((s) => s.stops)
  const showLog = useDuel((s) => s.ui.showLog)
  const [menu, setMenu] = useState(false)
  return (
    <div className="rail-footer">
      <button onClick={() => setMenu(!menu)} title="Settings">⚙</button>
      <button onClick={actions.toggleLog} title="Game log" className={showLog ? 'on' : ''}>📜</button>
      {actions.transport.interactive ? <button onClick={() => { if (window.confirm('Concede this game?')) void actions.concede() }} title="Concede">🏳</button> : null}
      {onExit ? <button onClick={onExit} title="Leave">⏏</button> : null}
      {menu ? (
        <div className="settings-menu" onClick={(e) => e.stopPropagation()}>
          <label><input type="checkbox" checked={stops?.autoPassOwnSpells ?? true} onChange={(e) => actions.setStopOptions({ autoPassOwnSpells: e.target.checked })} /> Pass after casting my own spells</label>
          <label><input type="checkbox" checked={stops?.skipWhenNothingToDo ?? true} onChange={(e) => actions.setStopOptions({ skipWhenNothingToDo: e.target.checked })} /> Skip stops when I can't do anything</label>
          <label className="debug"><input type="checkbox" checked={reveal} onChange={(e) => void actions.setRevealAll(e.target.checked)} /> Debug: reveal all hidden cards</label>
        </div>
      ) : null}
    </div>
  )
}

/** MTGO's keys: F2 pass, F4 pass until next turn, F6 pass the turn; Enter confirms, Escape cancels. */
function useHotkeys() {
  const actions = useDuelActions()
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return
      switch (e.key) {
        case 'F2': e.preventDefault(); actions.pass(); break
        case 'F4': e.preventDefault(); actions.passUntil('UntilNextTurn'); break
        case 'F6': e.preventDefault(); actions.passUntil('PassTurn'); break
        case 'Enter': actions.submit(); break
        case 'Escape': actions.closeMenu(); actions.openZone(null); break
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [actions])
}

/** A rendering bug shows itself instead of blanking the screen; the game goes on on the server, so retrying picks it up. */
class DuelErrorBoundary extends Component<{ children: ReactNode }, { error: Error | null }> {
  state = { error: null as Error | null }
  static getDerivedStateFromError(error: Error) { return { error } }
  render() {
    if (!this.state.error) return this.props.children
    return (
      <div className="duel loading">
        <div className="modal">
          <div className="modal-title">The duel screen hit a bug</div>
          <pre className="error-text">{this.state.error.stack ?? String(this.state.error)}</pre>
          <button className="primary" onClick={() => this.setState({ error: null })}>Retry</button>
        </div>
      </div>
    )
  }
}
