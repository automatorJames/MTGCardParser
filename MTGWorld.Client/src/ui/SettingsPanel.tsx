import { lazy, Suspense, useEffect, useRef, useSyncExternalStore } from 'react'
import { usePlayer, world } from '../cards/world.ts'
import type { Game } from '../game.ts'
import { Coin } from './aids/Coin.tsx'
import { TwoLands } from './small/TwoLands.tsx'
import { debugging, FINEST, LIGHTEST, type Settings, settings } from '../settings.ts'

/** What it costs to draw, and nothing else. */
const looks = ({ music: _, sounds: __, beat: ___, lands: ____________, day: ____, mobs: _____, teleport: ______, tunes: _______, oneClick: ________, decide: _________, skip: __________, debug: ___________, ...rest }: Settings) => rest

// The costliest first.
const EFFECTS: [keyof Settings & ('shadows' | 'bloom' | 'focus' | 'smooth' | 'particles' | 'motes' | 'solid'), string][] = [
  ['shadows', 'Shadows'],
  ['smooth', 'Smooth edges'],
  ['solid', 'Trees and rocks in 3D'],
  ['focus', 'Soft focus at the edges'],
  ['bloom', 'Glow around lights'],
  ['particles', 'Dust, leaves and sparks'],
  ['motes', 'Specks drifting in the air'],
]

/** What is asked of the world itself comes only with a game: the menu does without. */
const Latest = lazy(() => import('./aids/Latest.tsx'))

export function SettingsPanel({ game, onClose }: { /** The game that is being played, if one is. */ game?: Game | null; onClose: () => void }) {
  const player = usePlayer(), s = useSyncExternalStore(settings.subscribe, settings.get)
  const panel = useRef<HTMLElement>(null), close = useRef(onClose)
  close.current = onClose
  useEffect(() => {
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') close.current() }
    // A click outside closes it, but not one that began inside (a slider let go of past the edge), nor one on the button that opens and
    // closes it itself. Only once the click is over, so that it does nothing in the world, which stands still until then. It is listened for
    // once and for all: the game is drawn anew many times a second, and what began anew with it would forget a click halfway.
    let out = false, over = 0
    const press = (e: PointerEvent) => { const at = e.target as Element; out = !panel.current?.contains(at) && !at.closest('[data-settings]') }
    const click = () => { if (out) over = window.setTimeout(() => close.current()); out = false }
    addEventListener('keydown', key)
    addEventListener('pointerdown', press, true)
    // (Any button of the mouse will do.)
    for (const kind of ['click', 'auxclick'] as const) addEventListener(kind, click, true)
    return () => { clearTimeout(over); removeEventListener('keydown', key); removeEventListener('pointerdown', press, true); for (const kind of ['click', 'auxclick'] as const) removeEventListener(kind, click, true) }
  }, [])
  return (
    <section ref={panel} className="settings" role="dialog" aria-label="Settings">
      <h2>Settings</h2>
      {([['music', 'Music'], ['sounds', 'Sounds']] as const).map(([key, label]) => (
        <label key={key} className="pick">{label}
          <input type="range" min={0} max={100} step={5} value={key === 'music' && !s.tunes ? 0 : Math.round(s[key] * 100)} onChange={e => settings.set({ [key]: Number(e.target.value) / 100, ...(key === 'music' && { tunes: true }) })} />
        </label>
      ))}
      <label><input type="checkbox" checked={s.beat} onChange={e => settings.set({ beat: e.target.checked })} />Walk and jump to the music</label>
      <TwoLands />
      <p>Turn things off if the game runs slowly or the fan spins up.</p>
      {EFFECTS.map(([key, label]) => (
        <label key={key}><input type="checkbox" checked={s[key]} onChange={e => settings.set({ [key]: e.target.checked })} />{label}</label>
      ))}
      <label className="pick">Resolution
        <select value={s.resolution} onChange={e => settings.set({ resolution: Number(e.target.value) as Settings['resolution'] })}>
          <option value={1}>Full</option><option value={0.75}>Three quarters</option><option value={0.5}>Half</option>
        </select>
      </label>
      <label className="pick">Frame rate
        <select value={s.cap} onChange={e => settings.set({ cap: Number(e.target.value) as Settings['cap'] })}>
          <option value={0}>As fast as the screen</option><option value={60}>At most 60</option><option value={30}>At most 30</option>
        </select>
      </label>
      <label title="For trying things out: win, lose or skip a duel, see hidden cards, go anywhere at once"><input type="checkbox" checked={s.debug} onChange={e => settings.set(debugging(e.target.checked))} />Debug mode</label>
      {s.debug && <fieldset>
        <legend>Debug mode</legend>
        <label><input type="checkbox" checked={s.mobs} onChange={e => settings.set({ mobs: e.target.checked })} />Mobs</label>
        <label><input type="checkbox" checked={s.teleport} onChange={e => settings.set({ teleport: e.target.checked })} />Click the map to go there at once</label>
        <label><input type="checkbox" checked={s.decide} onChange={e => settings.set({ decide: e.target.checked })} />Win and Lose buttons in duels</label>
        <label><input type="checkbox" checked={s.skip} onChange={e => settings.set({ skip: e.target.checked })} />Skip button for duels</label>
        {player && <div className="row"><Coin much={500} game={game} get={world.grant} /></div>}
        {player && game && <Suspense fallback={null}><Latest game={game} /></Suspense>}
        <label className="pick">Time of day
          <select value={s.day} onChange={e => settings.set({ day: e.target.value as Settings['day'] })}>
            <option value="passes">Goes by</option><option value="morning">Early morning</option><option value="noon">Noon</option><option value="evening">Evening</option><option value="night">Night</option>
          </select>
        </label>
        <p>In a duel, the {'\u2699'} menu can also reveal all hidden cards.</p>
      </fieldset>}
      <div className="row">
        <button onClick={() => settings.set(looks(FINEST))}>Best looking</button>
        <button onClick={() => settings.set(looks(LIGHTEST))}>Fastest</button>
        <button className="done" autoFocus onClick={onClose}>Done</button>
      </div>
    </section>
  )
}
