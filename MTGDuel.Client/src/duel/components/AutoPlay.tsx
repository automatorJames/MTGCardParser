import { AUTO_PAUSES, notch, speedText } from '../autospeed'
import { useDuel, useDuelActions } from '../store'

/** In a larger game's duel: has a bot play the player's cards, and says how fast. */
export function AutoPlay() {
  const aids = useDuel((s) => (s.status?.phase === 'playing' ? s.status.aids : null)), at = notch(useDuel((s) => s.prefs.autoSpeed)), actions = useDuelActions()
  if (!aids || !actions.transport.interactive) return null
  const on = aids.autoplay
  return (
    <div className={`auto-play${on ? ' on' : ''}`}>
      <button onClick={(e) => { e.stopPropagation(); e.currentTarget.blur(); actions.autoplay(!on) }} aria-pressed={on} title={on ? 'A bot is playing your cards. Click to play on yourself' : 'A bot plays your cards until you click again'}>
        <span aria-hidden>{on ? '⏸' : '▶▶'}</span> {on ? 'Stop auto-play' : 'Auto-play'}
      </button>
      {on ? (
        <label title="How long each move is shown">
          <span>Slow</span>
          <input type="range" min={0} max={AUTO_PAUSES.length - 1} step={1} value={at} aria-label="Speed of auto-play" aria-valuetext={speedText(at)} onChange={(e) => actions.setAutoSpeed(Number(e.target.value))} />
          <span>Max</span>
          <small>{speedText(at)}</small>
        </label>
      ) : null}
    </div>
  )
}
