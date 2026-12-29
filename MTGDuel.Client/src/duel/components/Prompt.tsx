import { useState } from 'react'
import { useDuel, useDuelActions } from '../store'
import { STEPS } from '../types'
import { RulesLine } from './Symbols'
import { sortingOf } from '../sorting'
import { unassigned } from '../damage'
import { choiceText } from '../choices'

/** What the game is asking the player, MTGO's prompt box: the question and the buttons to answer it. */
/** The answers the player told the screen to remember this match, each with a way to forget it. */
export function RememberedChoices() {
  const remembered = useDuel((s) => s.remembered)
  const actions = useDuelActions()
  if (remembered.length === 0) return null
  return (
    <div className="remembered">
      <div className="rail-heading">Remembered choices</div>
      {remembered.map((r) => (
        <div key={r.text} className="remembered-line" title={r.text}>
          <span className={`remembered-answer ${r.yes ? 'yes' : 'no'}`}>{r.yes ? 'Yes' : 'No'}</span>
          <span className="remembered-text"><RulesLine text={r.text.replace(/^You may: /, '')} /></span>
          <button className="link" title="Forget: ask me next time" onClick={(e) => { e.stopPropagation(); actions.forget(r.text) }}>✕</button>
        </div>
      ))}
    </div>
  )
}

/** What the player is asked now, and (when the triggers just put on the stack were ordered for them) a way to order them. */
export function PromptBox() {
  const reorder = useDuel((s) => !!s.prompt?.reorder)
  const actions = useDuelActions()
  return (
    <>
      <PromptBody />
      {reorder && actions.transport.interactive ? (
        <button className="reorder-button" title="Your triggers went on the stack in the default order; choose the order yourself (the game goes back to where they triggered)"
          onClick={(e) => { e.stopPropagation(); actions.reorder() }}>Change stack resolution order</button>
      ) : null}
    </>
  )
}

function PromptBody() {
  const prompt = useDuel((s) => s.prompt)
  const ui = useDuel((s) => s.ui)
  const view = useDuel((s) => s.view)
  const status = useDuel((s) => s.status)
  const prefs = useDuel((s) => s.prefs)
  const actions = useDuelActions()
  const [typed, setTyped] = useState('')
  const remember = useDuel((s) => s.ui.remember)
  const stopRequested = useDuel((s) => s.stopRequested)

  // Somebody has a bot play for them: that is what the box is about, until they take over.
  if (status?.aids?.autoplay && status.phase === 'playing')
    return (
      <div className="prompt-box waiting">
        <div className="prompt-text">Auto-play is on: a bot is playing your cards.</div>
        <div className="prompt-buttons"><button className="primary" onClick={() => actions.autoplay(false)}>I’ll play</button></div>
      </div>
    )
  if (!prompt) {
    const waitingFor = view && !view.over ? view.players.find((p) => p.id === view.priorityPlayer) : undefined
    return (
      <div className="prompt-box waiting">
        {status?.phase === 'playing' && waitingFor && waitingFor.id !== view?.viewer ? `Waiting for ${waitingFor.name}…` : status?.phase === 'starting' ? 'Starting…' : ''}
        {stopRequested ? <div className="prompt-hint">You get the next priority.</div> : null}
      </div>
    )
  }

  const objectName = (id: number | null | undefined) => view?.objects.find((o) => o.id === id)?.name
  switch (prompt.kind) {
    case 'action': {
      // Actions with no card to click (rare: a granted ability) are listed as buttons.
      const loose = (prompt.actions ?? []).filter((x) => x.kind !== 'pass' && x.object == null)
      return (
        <div className="prompt-box">
          <div className="prompt-text">{prompt.text}</div>
          {loose.map((x) => <button key={x.index} onClick={() => actions.choose(x)}>{x.text}</button>)}
          <div className="prompt-buttons">
            <button className="primary" onClick={actions.pass} title="F2">{view?.stack.length ? 'OK (resolve)' : 'Pass'}</button>
          </div>
        </div>
      )
    }
    case 'mulligan': {
      // The engine's first player goes first: game one by a coin flip, then whoever lost the last one.
      const first = prompt.player === 0
      const other = view?.players.find((x) => x.id !== prompt.player)?.name ?? 'Your opponent'
      const lastWon = status?.games[status.games.length - 1]?.winnerSeat
      const why = !status || status.gameNumber <= 1 ? 'coin flip' : lastWon == null ? null : first ? 'you lost the last game' : 'they lost the last game'
      return (
        <div className="prompt-box">
          <div className={`goes-first ${first ? 'mine' : ''}`}>{first ? 'You play first' : `${other} plays first, you draw first`}{why ? <span className="hint"> ({why})</span> : null}</div>
          <div className="prompt-text">{prompt.text}</div>
          <div className="prompt-buttons">
            <button className="primary" onClick={() => actions.yes(true)}>Keep</button>
            <button onClick={() => actions.yes(false)}>Mulligan</button>
          </div>
        </div>
      )
    }
    case 'bottom':
    case 'targets': {
      const count = ui.selected.length
      const ok = count >= prompt.min && count <= prompt.max
      const source = objectName(prompt.source)
      return (
        <div className="prompt-box">
          {source ? <div className="prompt-source">{source}</div> : null}
          <div className="prompt-text">{prompt.text}</div>
          <div className="prompt-hint">{sortingOf(prompt.text)?.hint ?? (prompt.min === prompt.max ? `Choose ${prompt.min}` : prompt.min === 0 ? `Choose up to ${prompt.max}` : `Choose ${prompt.min} to ${prompt.max}`) + ` (${count} chosen)`}</div>
          <div className="prompt-buttons">
            {prompt.min === 1 && prompt.max === 1 ? null : <button className="primary" disabled={!ok} onClick={actions.submit}>Done</button>}
            {prompt.cancelable ? <button onClick={actions.cancel} title="Escape">Cancel</button> : null}
          </div>
        </div>
      )
    }
    case 'attackers':
      return (
        <div className="prompt-box">
          <div className="prompt-text">
            {(prompt.defenders?.length ?? 0) > 1
              ? 'Declare attackers: click creatures to attack with; after each, click a planeswalker or battle for it to attack (or the player).'
              : 'Declare attackers: click creatures to attack with.'}
          </div>
          <div className="prompt-hint">Hold Ctrl as you attack to get priority for combat tricks.</div>
          {ui.attacker != null ? <div className="prompt-hint">{objectName(ui.attacker)} attacks…</div> : null}
          {Object.entries(ui.attackAt).map(([id, at]) => (
            <div key={id} className="prompt-hint">{objectName(Number(id))} attacks {objectName(at.object)}</div>
          ))}
          <div className="prompt-buttons">
            <button className={ui.attackers.length ? 'primary' : undefined} onClick={actions.submit}>{ui.attackers.length ? `Attack with ${ui.attackers.length}` : 'No attack'}</button>
            <button onClick={() => actions.attackWithAll()} title={prefs.attackAllAtOnce ? 'Attack with every creature that can (A)' : 'Select every creature that can attack (A attacks with them all at once)'}>{prefs.attackAllAtOnce ? 'Attack with All' : 'Select All'}</button>
          </div>
        </div>
      )
    case 'blockers':
      return (
        <div className="prompt-box">
          <div className="prompt-text">Declare blockers: click one of your creatures, then the attacker it blocks.</div>
          {prompt.warning ? <div className="prompt-warning" role="alert">{prompt.warning}</div> : null}
          {ui.refused ? <div className="prompt-warning" role="alert">{ui.refused}</div> : null}
          {ui.blocker != null ? <div className="prompt-hint">{objectName(ui.blocker)} blocks…</div> : null}
          <div className="prompt-buttons">
            <button className={ui.blocks.length ? 'primary' : undefined} onClick={actions.submit}>{ui.blocks.length ? `Block (${ui.blocks.length})` : 'No blocks'}</button>
          </div>
        </div>
      )
    case 'yesno':
      return (
        <div className="prompt-box">
          <div className="prompt-text"><RulesLine text={prompt.text} /></div>
          <div className="prompt-buttons">
            <button className="primary" onClick={() => actions.yes(true)}>Yes</button>
            <button onClick={() => actions.yes(false)}>No</button>
          </div>
          {actions.transport.interactive ? (
            <label className="prompt-remember" title="Answer this question the same way whenever it's asked again this match (forget it from the box at the left)">
              <input type="checkbox" checked={remember} onChange={(e) => actions.setRemember(e.target.checked)} /> Remember this choice
            </label>
          ) : null}
        </div>
      )
    case 'choose':
      return (
        <div className="prompt-box">
          <div className="prompt-text">{prompt.text}</div>
          <div className="prompt-choices">
            {(prompt.choices ?? []).map((c, i) => <button key={i} onClick={() => actions.chooseIndex(i)}><RulesLine text={choiceText(c, prompt.choices ?? [])} /></button>)}
          </div>
          {prompt.anyName && (
            <form className="prompt-name" onSubmit={(e) => { e.preventDefault(); if (typed.trim()) { actions.chooseName(typed.trim()); setTyped('') } }}>
              <input list="prompt-name-seen" placeholder="Or type any card name" value={typed} onChange={(e) => setTyped(e.target.value)} autoFocus />
              <datalist id="prompt-name-seen">{(prompt.choices ?? []).map((c) => <option key={c} value={c} />)}</datalist>
              <button className="primary" type="submit" disabled={!typed.trim()}>Name it</button>
            </form>
          )}
        </div>
      )
    case 'number': {
      const value = ui.number ?? prompt.suggested ?? prompt.min, source = objectName(prompt.source)
      return (
        <div className="prompt-box">
          {source ? <div className="prompt-source">{source}</div> : null}
          <div className="prompt-text">{prompt.text}</div>
          <div className="prompt-number">
            <input type="range" min={prompt.min} max={prompt.max} value={value} onChange={(e) => actions.setNumber(Number(e.target.value))} />
            <span>{value}</span>
          </div>
          <div className="prompt-buttons">
            <button className="primary" onClick={actions.submit}>OK</button>
            {prompt.cancelable ? <button onClick={actions.cancel} title="Escape">Cancel</button> : null}
          </div>
        </div>
      )
    }
    case 'divide': {
      const left = ui.division ? unassigned(ui.division, prompt.max) : 0
      return (
        <div className="prompt-box">
          <div className="prompt-text">{prompt.text}</div>
          <div className="prompt-hint">{left > 0 ? `${left} left to assign` : 'All assigned'}</div>
          <div className="prompt-buttons">
            <button className="primary" disabled={left !== 0} onClick={actions.submit}>Done</button>
          </div>
        </div>
      )
    }
    default:
      return (
        <div className="prompt-box">
          <div className="prompt-text">{prompt.text}</div>
          <button onClick={() => actions.chooseIndex(0)}>OK</button>
        </div>
      )
  }
}

/** A card's actions when it has more than one (cast it, or one of its abilities). */
export function ActionMenu() {
  const menu = useDuel((s) => s.ui.menu)
  const prompt = useDuel((s) => s.prompt)
  const actions = useDuelActions()
  if (!menu || prompt?.kind !== 'action') return null
  const options = (prompt.actions ?? []).filter((x) => x.object === menu.object)
  return (
    <div className="action-menu-backdrop" onClick={actions.closeMenu}>
      <div className="action-menu" style={{ left: menu.x, top: menu.y }} onClick={(e) => e.stopPropagation()}>
        {options.map((x) => (
          <button key={`${x.index}-${x.face ?? ''}`} className={`action-${x.kind}${x.disabled ? ' action-disabled' : ''}`} aria-disabled={x.disabled}
            title={x.disabled ? "Can't be cast now" : undefined}
            onClick={() => actions.choose(x)} onMouseEnter={() => actions.focusOption(x)} onMouseLeave={() => actions.focusOption(null)}>
            <RulesLine text={x.text} />{x.cost ? <span className="action-cost"><RulesLine text={x.cost} /></span> : null}
          </button>
        ))}
      </div>
    </div>
  )
}

/**
 * The turn's steps, MTGO's phase bar: the current step lit, and for each step two stop toggles, the upper for the
 * opponent's turn, the lower for yours. Priority at a step with no stop is passed for you.
 */
export function PhaseBar() {
  const view = useDuel((s) => s.view)
  const stops = useDuel((s) => s.stops)
  const passMode = useDuel((s) => s.passMode)
  const prompt = useDuel((s) => s.prompt)
  const actions = useDuelActions()
  // The step a hovered log line happened in.
  const logStep = useDuel((s) => s.logLine?.step)
  const active = view?.players.find((p) => p.id === view.activePlayer)
  const myTurn = view?.activePlayer === view?.viewer
  return (
    <div className="phase-bar">
      <div className="phase-turn">{view?.turn ? `Turn ${view.turn}: ${active?.name ?? ''}` : 'Opening hands'}</div>
      <div className="phase-steps">
        {STEPS.map(({ step, label }) => (
          <div key={step} className={`phase-step ${view?.step === step ? 'current' : ''} ${view?.step === step && myTurn ? 'mine' : ''} ${logStep === step ? 'log-step' : ''}`}>
            <button className={`stop theirs ${stops?.theirTurn.includes(step) ? 'on' : ''}`} title={`Stop here on the opponent's turn`} onClick={() => actions.toggleStop(step, false)} />
            <span className="phase-label">{label}</span>
            <button className={`stop mine ${stops?.myTurn.includes(step) ? 'on' : ''}`} title={`Stop here on your turn`} onClick={() => actions.toggleStop(step, true)} />
          </div>
        ))}
      </div>
      <div className="phase-pass">
        <button disabled={prompt?.kind !== 'action'} onClick={actions.pass} title="Pass priority (F2)">F2</button>
        <button className={passMode === 'UntilNextTurn' ? 'on' : ''} disabled={prompt?.kind !== 'action'} onClick={() => actions.passUntil('UntilNextTurn')} title="Pass until next turn, stopping for the opponent's spells (F4)">F4</button>
        <button className={passMode === 'PassTurn' ? 'on' : ''} onClick={() => actions.passUntil('PassTurn')} title="Pass everything until next turn, without attacking (F6, the numpad's + or the mouse's forward button)">F6</button>
        <button className={passMode === 'UntilMyTurn' ? 'on' : ''} onClick={() => actions.passUntil('UntilMyTurn')} title="Pass everything until your next turn, the opponent's turn too (the numpad's -)">−</button>
      </div>
    </div>
  )
}
