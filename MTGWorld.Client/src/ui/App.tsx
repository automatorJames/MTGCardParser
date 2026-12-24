import { useEffect, useRef, useState } from 'react'
import { COLOR_ACCENT } from '../art/palette.ts'
import { Game, type Hud } from '../game.ts'
import type { Encounter } from '../world/sim.ts'

const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']
const MEETING: Record<Encounter['how'], { text: string; leave: string }> = {
  caught: { text: 'It has run you down. A duel would begin here.', leave: 'Slip away' },
  ambush: { text: 'It was lying in wait! A duel would begin here.', leave: 'Slip away' },
  challenge: { text: 'It stands its ground and waits for your challenge. A duel would begin here.', leave: 'Not yet' },
  loot: { text: 'Caught! Win the duel that would begin here, and what it carries is yours.', leave: 'Let it go' },
}

const params = new URLSearchParams(location.search)
const seed = Number(params.get('seed')) || 7
const saved = Number(params.get('color') ?? localStorage.getItem('overworld.color') ?? 4)

export function App() {
  const [playing, setPlaying] = useState(params.has('play'))
  const [color, setColor] = useState(saved >= 0 && saved < 5 ? saved : 4)
  useEffect(() => localStorage.setItem('overworld.color', String(color)), [color])
  if (playing) return <Play color={color} onLeave={() => setPlaying(false)} />
  return (
    <main className="menu">
      <h1>Overworld</h1>
      <img className="title" src="/title.jpg" alt="" />
      <div className="colors" role="radiogroup" aria-label="Your color">
        <span>Your color</span>
        {COLORS.map((name, i) => (
          <button key={name} role="radio" aria-checked={i === color} style={{ '--c': COLOR_ACCENT[i] } as React.CSSProperties} onClick={() => setColor(i)}>{name}</button>
        ))}
      </div>
      <button className="go" autoFocus onClick={() => setPlaying(true)}>Set out</button>
      <dl className="keys">
        <dt>Walk</dt><dd>WASD, arrows or left stick; click to go somewhere, hold to steer</dd>
        <dt>Jump</dt><dd>Space (gamepad A), over logs, walls and gaps</dd>
        <dt>Strike</dt><dd>F or right-click (gamepad X), to knock mobs back</dd>
        <dt>Enter, challenge</dt><dd>E (gamepad Y)</dd>
        <dt>Look</dt><dd>Wheel zooms, V changes the camera, M opens the map</dd>
      </dl>
    </main>
  )
}

function Play({ color, onLeave }: { color: number; onLeave: () => void }) {
  const host = useRef<HTMLDivElement>(null)
  const map = useRef<HTMLCanvasElement>(null)
  const game = useRef<Game | null>(null)
  const [hud, setHud] = useState<Hud | null>(null)
  const [large, setLarge] = useState(false)
  const [help, setHelp] = useState(true)
  const [said, setSaid] = useState<{ text: string; n: number } | null>(null)

  useEffect(() => {
    const g = new Game(host.current!, color, seed)
    game.current = g
    ;(window as unknown as { game: Game }).game = g
    g.map = map.current
    g.onHud = setHud
    let n = 0
    g.onSay = text => setSaid({ text, n: ++n })
    g.onKey = code => {
      if (code === 'KeyM') setLarge(v => !v)
      else if (code === 'KeyH') setHelp(v => !v)
      else if (code === 'Escape') onLeave()
    }
    return () => { g.dispose(); game.current = null }
    // The walk lasts as long as this screen does.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])
  useEffect(() => { if (game.current) game.current.largeMap = large }, [large])
  useEffect(() => {
    if (!said) return
    const t = setTimeout(() => setSaid(null), 2600)
    return () => clearTimeout(t)
  }, [said])

  const met = hud?.encounter, foe = met?.foe
  return (
    <div className="play">
      <div ref={host} className="host" />
      {hud && <div className="place" key={hud.place} style={{ '--c': COLOR_ACCENT[hud.region] } as React.CSSProperties}>{hud.place}</div>}
      <nav className="bar">
        <button onClick={onLeave}><kbd>Esc</kbd>Menu</button>
        <span className="fps">{hud?.fps ?? 0} fps</span>
      </nav>
      <canvas ref={map} className={large ? 'map large' : 'map'} width={large ? 720 : 200} height={large ? 720 : 200} />
      {help && (
        <div className="help">
          <b>WASD</b> or <b>click</b> walk · <b>Space</b> jump · <b>F</b> or <b>right-click</b> strike · <b>E</b> enter · <b>M</b> map · <b>V</b> camera · <b>H</b> hide this
        </div>
      )}
      {hud?.prompt && !foe && <button className="prompt" onClick={e => { e.currentTarget.blur(); game.current?.sim.enter() }}><kbd>E</kbd>{hud.prompt}</button>}
      {said && <div className="said" key={said.n}>{said.text}</div>}
      {met && foe?.traits && (
        <div className="meet" role="dialog" aria-label="Encounter">
          <h2>{foe.name}</h2>
          <p className="pips" aria-label={`Strength ${foe.traits.strength} of 5`}>{'\u25c6'.repeat(foe.traits.strength)}{'\u25c7'.repeat(5 - foe.traits.strength)}</p>
          <p className="life">{foe.traits.life} life</p>
          <p>{MEETING[met.how].text}</p>
          <button onClick={() => game.current?.sim.dismiss()}><kbd>E</kbd>{MEETING[met.how].leave}</button>
        </div>
      )}
    </div>
  )
}
