import { Component, useEffect, useMemo, useRef, useState, type PointerEvent, type ReactNode } from 'react'
import { createDuelStore, DuelContext, matOverlay, shown, useDuel, useDuelActions } from './store'
import { faceOf, pictures, scanOf, useCard } from './cards'
import { Card } from './components/Card'
import type { DuelTransport } from './transport'
import { BlockAlignment, Battlefield, Hand, ZonePiles } from './components/Board'
import { ActionMenu, PhaseBar, PromptBox, RememberedChoices } from './components/Prompt'
import { PlayerPanel, Preview } from './components/Rail'
import { DamageTray } from './components/DamageTray'
import { StackView } from './components/Stack'
import { Arrows, ChoiceTray, LogPanel, MatchOverlay, TriggerOrderTray, ZoneViewer } from './components/Panels'
import { BugReportDialog } from './components/BugReport'
import { AssistantPane } from './components/Assistant'
import './duel.css'

export interface DuelViewProps {
  transport: DuelTransport
  /** The match seat this screen plays (or watches) from. */
  seat: number
  /** Leave the duel (the setup screen, or the larger game's map). */
  onExit?: () => void
  /** Leave with the match kept for later (none: it can't be). */
  onSave?: () => void
  /** What the button that leaves a finished match says. */
  exitLabel?: string
  /** Something rides on this match: it's left by finishing or conceding it, and nobody looks at hidden cards. */
  staked?: boolean
  /** Offers to reveal all hidden cards even so: the larger game's own debug mode. */
  peek?: boolean
  /** Something of the larger game's own beside the table, which may look on (useDuel) but takes no part. */
  beside?: ReactNode
  /** What a finished match says, in place of this screen's own panel; look: puts it away, to look at the board. */
  ending?: (look: () => void) => ReactNode
  /** Buttons of the larger game's own, over the toolbar's while the duel is on. */
  tools?: ReactNode
  /** What the larger game adds to a bug report filed here. */
  reportExtra?: () => object
}

/**
 * The duel screen. Everything it shows and does goes through the transport, so the larger game can mount it for a
 * battle with its own connection, and the replay viewer can feed it a recorded game.
 */
export function DuelView({ transport, seat, onExit, onSave, exitLabel, staked, peek, beside, ending, tools, reportExtra }: DuelViewProps) {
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
        <Table seat={seat} onExit={onExit} onSave={onSave} exitLabel={exitLabel} staked={staked} peek={peek} beside={beside} ending={ending} tools={tools} reportExtra={reportExtra} />
      </DuelErrorBoundary>
    </DuelContext.Provider>
  )
}

function Table({ seat, onExit, onSave, exitLabel, staked, peek, beside, ending, tools, reportExtra }: Omit<DuelViewProps, 'transport'>) {
  const view = useDuel(shown)
  const snap = useDuel((s) => s.snap)
  const error = useDuel((s) => s.error)
  const showLog = useDuel((s) => s.ui.showLog)
  const actions = useDuelActions()
  const debug = useDuel((s) => s.status?.debug ?? false) && actions.transport.interactive
  // A larger game takes reports from every duel.
  const reports = useDuel((s) => !!s.status?.debug || !!s.status?.aids) && actions.transport.interactive
  const [reporting, setReporting] = useState(false)
  const [reported, setReported] = useState<string | null>(null)
  const over = useDuel((s) => s.status?.phase === 'over' || s.status?.phase === 'error')
  const matBrightness = useDuel((s) => s.matBrightness)
  useHotkeys()
  useBigPreview()
  // F8 or Ctrl+B files a bug report where they are taken.
  useEffect(() => {
    if (!reports) return
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'F8' || e.ctrlKey && !e.shiftKey && !e.altKey && e.key.toLowerCase() === 'b') { e.preventDefault(); setReporting(true) }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [reports])
  if (!view)
    return error || over ? (
      <div className="duel loading"><div className="modal">
        <div className="modal-title">{error ?? 'This match is over.'}</div>
        {onExit ? <button className="primary" onClick={onExit}>{exitLabel ?? 'Back to setup'}</button> : null}
      </div></div>
    ) : <div className="duel loading">Waiting for the game…</div>
  const me = view.players.find((p) => p.id === view.viewer) ?? view.players[0]
  const opponent = view.players.find((p) => p.id !== me.id) ?? view.players[1]
  return (
    <div className={`duel ${showLog ? 'with-log' : ''}`} onClick={actions.closeMenu} style={{ ['--mat-overlay' as string]: matOverlay(matBrightness) }}
      onContextMenu={(e) => e.preventDefault()}>
      {/* MTGO's rail: the opponent at the top, you at the bottom, each with their graveyard and exile; what to do now in the middle. */}
      <div className="rail">
        <PlayerPanel player={opponent} me={false} />
        <ZonePiles player={opponent} top />
        <div className="rail-room rail-preview"><Preview /></div>
        <PromptBox />
        <RememberedChoices />
        <ZonePiles player={me} />
        <PlayerPanel player={me} me />
        {over ? null : tools}
        <RailFooter onExit={staked && !over ? undefined : onExit} onSave={onSave} staked={staked} peek={peek} onReport={reports ? () => setReporting(true) : undefined} />
      </div>
      <TableArea me={me.id} opponent={opponent.id} />
      {snap ? <div className="snap-banner">As it was: {snap.line.text}</div> : null}
      <LogPanel />
      <Arrows />
      {beside}
      <ActionMenu />
      <ZoneViewer />
      <BigPreview />
      <MatchOverlay seat={seat} onExit={onExit} exitLabel={exitLabel} ending={ending} />
      {error ? <div className="toast error" onClick={actions.clearError}>{error}</div> : null}
      {reporting ? <BugReportDialog extra={reportExtra} onClose={(file) => { setReporting(false); if (file) { setReported(file); window.setTimeout(() => setReported(null), 4000) } }} /> : null}
      {reported ? <div className="toast note" onClick={() => setReported(null)}>Bug report saved: {reported}</div> : null}
      {debug && actions.transport.assistantSend ? <AssistantPane /> : null}
    </div>
  )
}

const HAND_HEIGHT = 'mtgduel.handHeight'

/** The battlefields over the hand, split where the player last dragged it (kept in this browser between sessions). */
function TableArea({ me, opponent }: { me: number; opponent: number }) {
  const table = useRef<HTMLDivElement>(null)
  const [hand, setHand] = useState(() => Number(localStorage.getItem(HAND_HEIGHT)) || 230)
  const [fields, setFields] = useState(600)
  const fieldsBox = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const el = fieldsBox.current
    if (!el) return
    const observer = new ResizeObserver(([entry]) => setFields(entry.contentRect.height))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  const drag = (e: PointerEvent<HTMLDivElement>) => {
    // No text selection or native drag while resizing; the window's listeners follow the pointer from here.
    e.preventDefault()
    const box = table.current
    if (!box) return
    const bottom = box.getBoundingClientRect().bottom
    const limit = box.clientHeight * 0.6
    let latest = hand
    const move = (m: globalThis.PointerEvent) => {
      latest = Math.round(Math.max(90, Math.min(limit, bottom - m.clientY)))
      setHand(latest)
    }
    const up = () => {
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      localStorage.setItem(HAND_HEIGHT, String(latest))
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
  }
  return (
    <div className="table" ref={table} style={{ gridTemplateRows: `1fr auto 6px ${hand}px` }}>
      <div className="fields" ref={fieldsBox}>
        <Battlefield player={opponent} mirrored />
        <Battlefield player={me} mirrored={false} />
        <StackView height={fields} />
        <ChoiceTray />
        <TriggerOrderTray />
        <DamageTray />
        <BlockAlignment />
      </div>
      <PhaseBar />
      <div className="splitter" onPointerDown={drag} title="Drag to resize the hand" />
      <Hand player={me} height={hand} />
    </div>
  )
}

function RailFooter({ onExit, onSave, onReport, staked, peek }: { peek?: boolean; onExit?: () => void; onSave?: () => void; onReport?: () => void; staked?: boolean }) {
  const actions = useDuelActions()
  const reveal = useDuel((s) => s.view?.revealAll ?? false)
  const stops = useDuel((s) => s.stops)
  const showLog = useDuel((s) => s.ui.showLog)
  const matBrightness = useDuel((s) => s.matBrightness)
  const prefs = useDuel((s) => s.prefs)
  const aids = useDuel((s) => (s.status?.phase === 'playing' ? s.status.aids : null))
  const undoable = useDuel((s) => !!s.prompt?.undo || !!s.prompt?.actions?.some((x) => x.kind === 'untap'))
  const [menu, setMenu] = useState(false)
  const settings = useRef<HTMLDivElement>(null)
  const gear = useRef<HTMLButtonElement>(null)
  // The settings panel closes on a press anywhere outside it (the ⚙ toggles it itself), or on Escape.
  useEffect(() => {
    if (!menu) return
    const press = (e: globalThis.PointerEvent) => {
      const target = e.target as Node
      if (!settings.current?.contains(target) && !gear.current?.contains(target)) setMenu(false)
    }
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); setMenu(false) } }
    window.addEventListener('pointerdown', press, true)
    window.addEventListener('keydown', key, true)
    return () => {
      window.removeEventListener('pointerdown', press, true)
      window.removeEventListener('keydown', key, true)
    }
  }, [menu])
  return (
    <div className="rail-footer">
      <button ref={gear} onClick={() => setMenu(!menu)} title="Settings">⚙</button>
      <button onClick={actions.toggleLog} title="Game log" className={showLog ? 'on' : ''}>📜</button>
      {aids ? <button onClick={(e) => { e.stopPropagation(); actions.undoTap() }} disabled={!undoable} aria-label="Undo" title="Undo your last step, and whatever was done in answer (Ctrl+Z). One step only: then you have to do something new first">↶</button> : null}
      {aids ? <button onClick={(e) => { e.stopPropagation(); e.currentTarget.blur(); actions.autoplay(!aids.autoplay) }} className={aids.autoplay ? 'on' : ''} aria-pressed={aids.autoplay} title={aids.autoplay ? 'Auto-play is on: click to play on yourself' : 'Auto-play: a bot plays your deck until you click again'}>Auto</button> : null}
      {onReport ? <button onClick={(e) => { e.stopPropagation(); onReport() }} title="Report an issue: engine, bot or interface (F8 or Ctrl+B)" className="report-bug">🐞</button> : null}
      {actions.transport.interactive ? <button onClick={() => { if (window.confirm('Concede this game?')) void actions.concede() }} title="Concede">🏳</button> : null}
      {onSave ? <button onClick={onSave} title="Save and leave: go on with this match later, from the start page">💾</button> : null}
      {onExit ? <button onClick={onExit} title={onSave ? 'Leave: the match ends' : 'Leave'}>⏏</button> : null}
      {menu ? (
        <div className="settings-menu" ref={settings} onClick={(e) => e.stopPropagation()}>
          <label title="The game stops for you only at the steps marked on the phase bar and, when you have something to play, for the bot's spells and after it blocks your attack. Hold Ctrl as you cast or activate to keep priority, as you attack or block to get priority before and after blocks, or as you pass to get the next priority; press Ctrl while the bot is playing to get the next priority"><input type="checkbox" checked={stops?.fastMode ?? false} onChange={(e) => actions.setStopOptions({ fastMode: e.target.checked })} /> Fast duel mode: stop only at marked phases and to respond to spells (Ctrl: stop me next)</label>
          <label title={stops?.fastMode ? 'Always so in fast duel mode' : 'Hold Ctrl as you cast or activate to keep priority that once'}><input type="checkbox" disabled={stops?.fastMode} checked={stops?.fastMode || (stops?.autoPassOwnSpells ?? true)} onChange={(e) => actions.setStopOptions({ autoPassOwnSpells: e.target.checked })} /> Don't stop for my own spells and abilities (Ctrl: keep priority)</label>
          <label title="The bot's creatures and other permanents that target nothing just appear; where you could respond, you're still stopped"><input type="checkbox" checked={stops?.noStackPauses ?? false} onChange={(e) => actions.setStopOptions({ noStackPauses: e.target.checked })} /> Don't pause on the bot's permanents I can't answer</label>
          {stops?.noStackPauses ? (
            <label className="sub" title="How long the bot's other spells and abilities stay on screen, with arrows to what they target">Show the bot's other spells for {((stops.stackPauseMs ?? 1200) / 1000).toFixed(1)}s
              <input type="range" min={200} max={4000} step={100} value={stops.stackPauseMs ?? 1200} onChange={(e) => actions.setStopOptions({ stackPauseMs: Number(e.target.value) })} />
            </label>
          ) : null}
          <label><input type="checkbox" checked={stops?.skipWhenNothingToDo ?? true} onChange={(e) => actions.setStopOptions({ skipWhenNothingToDo: e.target.checked })} /> Pass priority whenever I can't do anything</label>
          <label title="Clicking it declares the attack straight away; off, it selects them all for you to adjust first"><input type="checkbox" checked={prefs.attackAllAtOnce} onChange={(e) => actions.setPrefs({ attackAllAtOnce: e.target.checked })} /> "Attack with all" attacks at once</label>
          <label title="The largest cards on the battlefield are drawn; they still shrink where a row wouldn't fit">Battlefield card size {prefs.cardSize}px
            <input type="range" min={80} max={360} step={5} value={prefs.cardSize} onChange={(e) => actions.setPrefs({ cardSize: Number(e.target.value) })} />
          </label>
          <label>Playmat brightness {matBrightness}%
            <input type="range" min={30} max={150} step={5} value={matBrightness} onChange={(e) => actions.setMatBrightness(Number(e.target.value))} />
          </label>
          {staked && !peek ? null : <label className="debug"><input type="checkbox" checked={reveal} onChange={(e) => void actions.setRevealAll(e.target.checked)} /> Debug: reveal all hidden cards</label>}
        </div>
      ) : null}
    </div>
  )
}

/**
 * MTGO's left+right click: holding both buttons on a card shows it large where it is; letting go does nothing else (no
 * cast, no selection). Still holding them, moving off the card hides it, and onto another card shows that one instead
 * (beside the pointer where it entered, then still).
 */
function useBigPreview() {
  const actions = useDuelActions()
  useEffect(() => {
    // Mouse events, not pointer events: a pointer event fires "down" only for the first button of a chord (the second
    // press is a pointermove), while mousedown and mouseup fire for each button. Left and right held together, pressed in
    // either order, show the card large; it stays until both are released, in either order. Nothing that follows (the
    // click of the left button, the context menu of the right) reaches the card.
    let showing = false
    let swallow = false
    // The card shown while both buttons are held (none, between cards).
    let shownKey: string | null = null
    const keyOf = (card: { object?: number; cardName?: string } | null) => (card ? `${card.object ?? ''}:${card.cardName ?? ''}` : null)
    const cardAt = (target: EventTarget | null) => {
      const el = target instanceof Element ? target.closest<HTMLElement>('[data-oid], [data-sid]') : null
      const oid = el?.dataset.oid ?? el?.closest<HTMLElement>('[data-sid]')?.querySelector<HTMLElement>('[data-oid]')?.dataset.oid
      const named = el?.dataset.sid ? el.querySelector('.card-name')?.textContent ?? undefined : undefined
      return oid || named ? { object: oid ? Number(oid) : undefined, cardName: oid ? undefined : named } : null
    }
    const down = (e: MouseEvent) => {
      if ((e.buttons & 3) !== 3 || showing) return
      const card = cardAt(e.target)
      if (!card) return
      showing = swallow = true
      shownKey = keyOf(card)
      e.preventDefault()
      actions.showBig({ ...card, x: e.clientX, y: e.clientY })
    }
    const move = (e: MouseEvent) => {
      if (!showing || (e.buttons & 3) !== 3) return
      const card = cardAt(e.target)
      const key = keyOf(card)
      if (key === shownKey) return
      shownKey = key
      actions.showBig(card ? { ...card, x: e.clientX, y: e.clientY } : null)
    }
    const up = (e: MouseEvent) => {
      if (!swallow) return
      e.stopPropagation()
      if ((e.buttons & 3) !== 0) return
      if (showing) actions.showBig(null)
      showing = false
      shownKey = null
      // The click (or context menu) that follows the last release isn't one on the card.
      window.setTimeout(() => { swallow = false }, 0)
    }
    const eat = (e: MouseEvent) => {
      if (!swallow) return
      e.stopPropagation()
      e.preventDefault()
    }
    window.addEventListener('mousedown', down, true)
    window.addEventListener('mouseup', up, true)
    window.addEventListener('mousemove', move, true)
    window.addEventListener('click', eat, true)
    window.addEventListener('auxclick', eat, true)
    window.addEventListener('contextmenu', eat, true)
    return () => {
      window.removeEventListener('mousedown', down, true)
      window.removeEventListener('mouseup', up, true)
      window.removeEventListener('mousemove', move, true)
      window.removeEventListener('click', eat, true)
      window.removeEventListener('auxclick', eat, true)
      window.removeEventListener('contextmenu', eat, true)
    }
  }, [actions])
}

/** The card held with both buttons, as large as the window allows, beside the pointer. */
function BigPreview() {
  const big = useDuel((s) => s.ui.big)
  const object = useDuel((s) => (s.ui.big?.object != null ? s.view?.objects.find((o) => o.id === s.ui.big!.object) : undefined))
  const name = object && !object.hidden ? object.cardName ?? object.name : big?.cardName
  const entry = useCard(name)
  const face = faceOf(entry, object?.name ?? big?.cardName, object?.backFace)
  const scan = scanOf(entry, face, object?.printing)
  if (!big || !(pictures.scans ? scan : name) || object?.hidden) return null
  // A split card or Room lies sideways, the way its halves read: the scan turned a quarter clockwise.
  const wide = pictures.scans && entry?.layout === 'split'
  const height = wide ? Math.min(window.innerHeight * 0.6, window.innerWidth * 0.45 * 0.716, 650) : Math.min(window.innerHeight * 0.8, 900)
  const width = wide ? height / 0.716 : height * 0.716
  // Beside the pointer, on whichever side has room, and within the window.
  const left = big.x + 20 + width < window.innerWidth ? big.x + 20 : Math.max(0, big.x - 20 - width)
  const top = Math.max(0, Math.min(window.innerHeight - height, big.y - height / 2))
  if (wide)
    return (
      <div className="big-preview big-preview-wide" style={{ left, top, width, height }}>
        <img src={scan} alt={name} style={{ width: height, height: width }} />
      </div>
    )
  if (!pictures.scans)
    return <div className="big-preview big-preview-frame" style={{ left, top, width }}><Card cardName={name} width={width} /></div>
  return <img className="big-preview" src={scan} alt={name} style={{ left, top }} />
}

/**
 * MTGO's keys: F2 pass, F4 pass until next turn, F6 pass the turn; Enter does the default thing asked (pass, keep the
 * hand, yes, done, attack or block as chosen), Escape cancels. A attacks with every creature that can, while attackers are
 * declared or straight from the first main phase. In fast mode, Ctrl pressed while the bot plays stops the game at the next priority.
 */
function useHotkeys() {
  const actions = useDuelActions()
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return
      // Keys in a dialog (the bug report) are the dialog's.
      if (e.target instanceof Element && e.target.closest('.modal')) return
      // The numpad's + passes through the end of the turn, the player's or the opponent's, stopping for nothing it needn't (F6).
      if (e.code === 'NumpadAdd' && !e.ctrlKey && !e.metaKey && !e.altKey) { e.preventDefault(); if (!e.repeat) actions.passUntil('PassTurn'); return }
      // Its - passes on through the opponent's turn too, until the player's own next turn begins.
      if (e.code === 'NumpadSubtract' && !e.ctrlKey && !e.metaKey && !e.altKey) { e.preventDefault(); if (!e.repeat) actions.passUntil('UntilMyTurn'); return }
      switch (e.key) {
        case 'F2': e.preventDefault(); actions.pass(); break
        case 'F4': e.preventDefault(); actions.passUntil('UntilNextTurn'); break
        case 'F6': e.preventDefault(); actions.passUntil('PassTurn'); break
        // A focused button takes Enter itself.
        // Ctrl+Enter passes until the turn ends (F4); a focused button takes a plain Enter itself.
        case 'Enter':
          // (Attackers or blockers being declared are declared, and Ctrl keeps priority over them.)
          if (e.ctrlKey || e.metaKey) { e.preventDefault(); if (!actions.declare()) actions.passUntil('UntilNextTurn') }
          else if (!(e.target instanceof HTMLButtonElement)) actions.submit()
          break
        case 'a': case 'A': if (!e.repeat && !e.altKey && actions.attackNow()) e.preventDefault(); break
        case 'Control': if (!e.repeat) actions.requestStop(); break
        // Held, Shift shows the last spell or ability as it was on the stack, with what it targeted.
        case 'Shift': if (!e.repeat && !e.ctrlKey && !e.metaKey) actions.showLastPlay(true); break
        case 'z': case 'Z': if (e.ctrlKey || e.metaKey) { e.preventDefault(); if (e.shiftKey) actions.redoTap(); else actions.undoTap() } break
        case 'y': case 'Y': if (e.ctrlKey || e.metaKey) { e.preventDefault(); actions.redoTap() } break
        // Escape closes what's open (a card's menu, a zone); with nothing open, it backs out of the spell or ability being targeted.
        case 'Escape': if (!actions.closeOverlays()) actions.cancel(); break
      }
    }
    const onKeyUp = (e: KeyboardEvent) => { if (e.key === 'Shift') actions.showLastPlay(false) }
    const onBlur = () => actions.showLastPlay(false)
    // The middle button does what A does: attack with everything (not the browser's scrolling); asked about the opening hand, it mulligans.
    const onMiddle = (e: MouseEvent) => {
      if (e.button !== 1 || (e.target instanceof Element && e.target.closest('.modal, .assistant-pane, input, textarea'))) return
      e.preventDefault()
      if (!actions.mulligan()) actions.attackNow()
    }
    window.addEventListener('keydown', onKey)
    window.addEventListener('keyup', onKeyUp)
    window.addEventListener('blur', onBlur)
    // The right one does what Enter does, wherever the pointer is, except to put away an open menu. (Held with the left button it shows the
    // card large; useBigPreview keeps that click from getting here.)
    const onRight = (e: MouseEvent) => {
      if (e.button !== 2 || (e.target instanceof Element && e.target.closest('.modal, .assistant-pane, input, textarea'))) return
      e.preventDefault()
      if (!actions.closeMenu()) actions.submit()
    }
    // The forward button passes through the end of the turn, as the numpad's + does, and never goes forward a page. (Chrome does that as
    // it's let go. The back button is left to the browser.)
    const onForward = (e: MouseEvent) => {
      if (e.button !== 4) return
      e.preventDefault()
      if (e.type === 'mousedown' && !(e.target instanceof Element && e.target.closest('.modal, .assistant-pane, input, textarea'))) actions.passUntil('PassTurn')
    }
    window.addEventListener('mousedown', onForward)
    window.addEventListener('mouseup', onForward)
    window.addEventListener('mousedown', onMiddle)
    window.addEventListener('contextmenu', onRight)
    return () => {
      window.removeEventListener('keydown', onKey)
      window.removeEventListener('keyup', onKeyUp)
      window.removeEventListener('blur', onBlur)
      window.removeEventListener('mousedown', onForward)
      window.removeEventListener('mouseup', onForward)
      window.removeEventListener('mousedown', onMiddle)
      window.removeEventListener('contextmenu', onRight)
    }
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
