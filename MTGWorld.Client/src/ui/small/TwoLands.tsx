import { useSyncExternalStore } from 'react'
import { settings } from '../../settings.ts'
import './two-lands.css'

/** Whether duels on the road begin with two lands in play: in the menu, where a game is begun, and among the settings. */
export function TwoLands() {
  const { lands } = useSyncExternalStore(settings.subscribe, settings.get)
  return (
    <div className="two-lands">
      <label><input type="checkbox" checked={lands} onChange={e => settings.set({ lands: e.target.checked })} />Start with two lands in play</label>
      <p>{lands ? 'Both sides do, to speed up play.' : 'Neither side does now.'} This is only for duels out in the world. Booster drafts and tournaments always start with none, and a boss may bring lands of its own. You can change this in the settings at any time.</p>
    </div>
  )
}
