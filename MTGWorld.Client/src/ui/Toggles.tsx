import { useSyncExternalStore } from 'react'
import { hasMusic, settings, switchMusic } from '../settings.ts'

// What can be switched from the bar at the top without going into the settings: each says how it stands.

/** Music, on or off, wherever the player is. */
export function MusicToggle() {
  const on = hasMusic(useSyncExternalStore(settings.subscribe, settings.get))
  return <button className={`toggle${on ? ' on' : ''}`} aria-pressed={on} title={on ? 'Turn the music off' : 'Turn the music on'} onClick={e => { e.currentTarget.blur(); switchMusic() }}><i aria-hidden="true" />Music: {on ? 'on' : 'off'}</button>
}

/** Whether a click on a card in a draft takes it, or only lifts it, and a second one takes it. */
export function ClicksToggle() {
  const { oneClick } = useSyncExternalStore(settings.subscribe, settings.get)
  return (
    <span className="clicks" role="group" aria-label="How to take a card">Take a card with
      {([[true, 'one click'], [false, 'two clicks']] as const).map(([one, label]) => <button key={label} className={`toggle${oneClick === one ? ' on' : ''}`} aria-pressed={oneClick === one} title={one ? 'A click takes the card at once' : 'The first click lifts the card, and the second takes it'} onClick={() => settings.set({ oneClick: one })}><i aria-hidden="true" />{label}</button>)}
    </span>
  )
}
