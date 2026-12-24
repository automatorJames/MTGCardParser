import { useEffect, useRef, useState } from 'react'
import { COLOR_ACCENT } from '../art/palette.ts'
import { Game, type Hud } from '../game.ts'
import { SettingsPanel } from './SettingsPanel.tsx'

const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']
const params = new URLSearchParams(location.search)
const seed = Number(params.get('seed')) || 7
const saved = Number(params.get('color') ?? localStorage.getItem('overworld.color') ?? 4)

export function App() {
  const [playing, setPlaying] = useState(params.has('play'))
  const [tuning, setTuning] = useState(false)
  const [color, setColor] = useState(saved >= 0 && saved < 5 ? saved : 4)
  useEffect(() => localStorage.setItem('overworld.color', String(color)), [color])
  if (playing) return <Play color={color} onLeave={() => setPlaying(false)} />
  return (
    <main className="menu">
      <h1>Overworld</h1>
      {/* All five are there from the start, so that changing color fades from one to the next with nothing to wait for. */}
      <div className="title">
        {COLORS.map((name, i) => <img key={name} src={`/title/${name.toLowerCase()}.jpg`} alt="" className={i === color ? 'shown' : undefined} />)}
      </div>
      <div className="colors" role="radiogroup" aria-label="Your color">
        <span>Your color</span>
        {COLORS.map((name, i) => (
          <button key={name} role="radio" aria-checked={i === color} style={{ '--c': COLOR_ACCENT[i] } as React.CSSProperties} onClick={() => setColor(i)}>{name}</button>
        ))}
      </div>
      <div className="start">
        <button className="go" autoFocus onClick={() => setPlaying(true)}>Set out</button>
        <button onClick={() => setTuning(true)}>Settings</button>
      </div>
      {tuning && <SettingsPanel onClose={() => setTuning(false)} />}
      <dl className="keys">
        <dt>Move</dt><dd>Hold the left button to walk towards the cursor, then steer as with a joystick: push the mouse the way you want to go. The faint ring is the stick, and follows along. Or click where to go. Hold Ctrl to go slowly</dd>
        <dt>Attack, enter</dt><dd>Right button. The slash goes ahead of you, or towards the cursor if you aren't holding left, and a push of the mouse turns it, even behind you, while you run on. Press it as an ambusher springs to parry. In town it holds out a hand, to talk to people and look at things</dd>
        <dt>Jump</dt><dd>Space, up onto higher ground and over logs, walls and gaps. It also calls off a walk you clicked</dd>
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
  const [tuning, setTuning] = useState(false)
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

  // The world waits while one looks at the settings, and shows each change as it is made.
  useEffect(() => { game.current?.hold(tuning) }, [tuning])
  const foe = hud?.encounter?.foe
  return (
    <div className="play" onContextMenu={e => e.preventDefault()}>
      <div ref={host} className="host" />
      {hud && <div className="place" key={hud.place} style={{ '--c': COLOR_ACCENT[hud.region] } as React.CSSProperties}>{hud.place}</div>}
      <nav className="bar">
        <button onClick={onLeave}><kbd>Esc</kbd>Menu</button>
        <button onClick={e => { e.currentTarget.blur(); setTuning(v => !v) }}>Settings</button>
        <span className="fps">{hud?.fps ?? 0} fps</span>
      </nav>
      <canvas ref={map} hidden={hud?.indoors} className={large ? 'map large' : 'map'} width={large ? 1000 : 200} height={large ? 1000 : 200} />
      {tuning && <SettingsPanel onClose={() => setTuning(false)} />}
      {help && (
        <div className="help">
          <b>Hold left</b> and push the mouse to steer, like a joystick, or <b>click</b> where to go · <b>Ctrl</b> slow · <b>Right</b> attack or enter, and turn the slash with the mouse · in town, <b>right</b> talks and looks · <b>Space</b> jump · <b>M</b> map · <b>V</b> camera · <b>H</b> hide this
        </div>
      )}
      {hud?.town && <button className="exit" onClick={e => { e.currentTarget.blur(); game.current?.leave() }}>Exit {hud.town}</button>}
      {hud?.prompt && !foe && <div className="prompt"><kbd>Right-click</kbd>{hud.prompt}</div>}
      {said && <div className="said" key={said.n}>{said.text}</div>}
      {foe?.traits && (
        <div className="meet" role="status">
          <h2>{foe.name}</h2>
          <p className="pips" aria-label={`Strength ${foe.traits.strength} of 5`}>{'\u25c6'.repeat(foe.traits.strength)}{'\u25c7'.repeat(5 - foe.traits.strength)}</p>
          <p className="life">{foe.traits.life} life</p>
          <p>Caught you, tee hee</p>
        </div>
      )}
    </div>
  )
}
