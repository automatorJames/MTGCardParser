import { useEffect } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { letterOf } from '../../world/factions/letter.ts'
import { guideOf } from '../../world/systems/guide.ts'
import type { Screen, ScreenProps } from './screen.ts'
import './letter.css'

/** What a town in trouble has written. It lies about until it is wanted, and stops nobody. */
function Letter({ game: { sim }, onClose, open }: ScreenProps) {
  const it = letterOf(sim)
  useEffect(() => { if (it) guideOf(sim).first(it.key); else onClose() }, [it, sim, onClose])
  if (!it) return null
  return (
    <div className="sheet town-letter" role="dialog" aria-label={`A letter from ${it.town}`} onClick={e => { if (e.target === e.currentTarget) onClose() }}>
      <div className="paper" style={{ '--c': COLOR_ACCENT[it.region] } as React.CSSProperties}>
        <i className="seal" aria-hidden="true" />
        <h2>From {it.town}</h2>
        {it.lines.map(l => <p key={l}>{l}</p>)}
        <p className="signed">{it.closing}</p>
        <div className="answers"><button className="go" autoFocus onClick={() => open('map', { at: it.at })}>Where is that?</button><button onClick={onClose}>Put it away</button></div>
      </div>
    </div>
  )
}

export const letter: Screen = { name: 'letter', show: () => true, component: Letter }
