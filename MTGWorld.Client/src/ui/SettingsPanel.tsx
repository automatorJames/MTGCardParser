import { useEffect, useSyncExternalStore } from 'react'
import { usePlayer, world } from '../cards/world.ts'
import { FINEST, LIGHTEST, type Settings, settings } from '../settings.ts'

/** What it costs to draw, and nothing else. */
const looks = ({ music: _, sounds: __, beat: ___, day: ____, mobs: _____, teleport: ______, tunes: _______, oneClick: ________, decide: _________, skip: __________, ...rest }: Settings) => rest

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

export function SettingsPanel({ onClose }: { onClose: () => void }) {
  const player = usePlayer(), s = useSyncExternalStore(settings.subscribe, settings.get)
  useEffect(() => {
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    addEventListener('keydown', key)
    return () => removeEventListener('keydown', key)
  }, [onClose])
  return (
    <section className="settings" role="dialog" aria-label="Settings">
      <h2>Settings</h2>
      {([['music', 'Music'], ['sounds', 'Sounds']] as const).map(([key, label]) => (
        <label key={key} className="pick">{label}
          <input type="range" min={0} max={100} step={5} value={key === 'music' && !s.tunes ? 0 : Math.round(s[key] * 100)} onChange={e => settings.set({ [key]: Number(e.target.value) / 100, ...(key === 'music' && { tunes: true }) })} />
        </label>
      ))}
      <label><input type="checkbox" checked={s.beat} onChange={e => settings.set({ beat: e.target.checked })} />Walk and jump to the music</label>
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
      <fieldset>
        <legend>Developer</legend>
        <label><input type="checkbox" checked={s.mobs} onChange={e => settings.set({ mobs: e.target.checked })} />Mobs</label>
        <label><input type="checkbox" checked={s.teleport} onChange={e => settings.set({ teleport: e.target.checked })} />Click the map to go there at once</label>
        <label><input type="checkbox" checked={s.decide} onChange={e => settings.set({ decide: e.target.checked })} />Win and Lose buttons in duels</label>
        <label><input type="checkbox" checked={s.skip} onChange={e => settings.set({ skip: e.target.checked })} />Skip button for duels</label>
        {player && <div className="row"><button onClick={() => void world.grant()}>500 coins</button></div>}
        <label className="pick">Time of day
          <select value={s.day} onChange={e => settings.set({ day: e.target.value as Settings['day'] })}>
            <option value="passes">Goes by</option><option value="morning">Early morning</option><option value="noon">Noon</option><option value="evening">Evening</option><option value="night">Night</option>
          </select>
        </label>
      </fieldset>
      <div className="row">
        <button onClick={() => settings.set(looks(FINEST))}>Best looking</button>
        <button onClick={() => settings.set(looks(LIGHTEST))}>Fastest</button>
        <button className="done" autoFocus onClick={onClose}>Done</button>
      </div>
    </section>
  )
}
