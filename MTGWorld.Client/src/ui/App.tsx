import { useEffect, useRef, useState } from 'react'
import { COLOR_ACCENT } from '../art/palette.ts'
import { Game, type Hud, STYLES } from '../game.ts'
import type { StyleId } from '../styles/view.ts'

const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']
const ABOUT: Record<StyleId, { tag: string; text: string }> = {
  iso2d: { tag: 'Isometric 2D', text: 'Hand-pixelled tiles and sprites on a flat canvas, in the manner of the 16-bit tactics games. The closest to Shandalar.' },
  iso3d: { tag: 'Isometric 3D', text: 'Low-poly models under a fixed-angle camera that can turn, drawn in outlined pixels. Press V for smoother or chunkier.' },
  hd2d: { tag: 'HD-2D', text: 'Pixel-art sprites standing in a lit 3D diorama, with shadows, glow and a shallow focus. Press V for other cameras.' },
}

const params = new URLSearchParams(location.search)
const asked = STYLES.find(s => s.id === params.get('style'))?.id ?? null
const seed = Number(params.get('seed')) || 7
const saved = Number(params.get('color') ?? localStorage.getItem('overworld.color') ?? 4)

export function App() {
  const [style, setStyle] = useState<StyleId | null>(asked)
  const [color, setColor] = useState(saved >= 0 && saved < 5 ? saved : 4)
  useEffect(() => localStorage.setItem('overworld.color', String(color)), [color])
  if (style) return <Play style={style} color={color} onStyle={setStyle} />
  return (
    <main className="menu">
      <h1>Overworld</h1>
      <p className="lede">Three ways to draw the same world. Same map, same walk, same wanderers: only the look changes, and keys 1, 2 and 3 swap it as you go.</p>
      <div className="colors" role="radiogroup" aria-label="Your colour">
        <span>Your colour</span>
        {COLORS.map((name, i) => (
          <button key={name} role="radio" aria-checked={i === color} style={{ '--c': COLOR_ACCENT[i] } as React.CSSProperties} onClick={() => setColor(i)}>{name}</button>
        ))}
      </div>
      <div className="cards">
        {STYLES.map((s, i) => (
          <button key={s.id} className="card" onClick={() => setStyle(s.id)}>
            <img src={`/previews/${s.id}.jpg`} alt="" />
            <span className="tag">{i + 1} · {ABOUT[s.id].tag}</span>
            <strong>{s.name}</strong>
            <span>{ABOUT[s.id].text}</span>
          </button>
        ))}
      </div>
      <p className="keys">Walk with <b>WASD</b>, arrows or a gamepad, or <b>click</b> to go somewhere and <b>hold</b> to steer. <b>E</b> enters a town, the <b>wheel</b> zooms, <b>M</b> opens the map, <b>Esc</b> comes back here.</p>
    </main>
  )
}

function Play({ style, color, onStyle }: { style: StyleId; color: number; onStyle: (s: StyleId | null) => void }) {
  const host = useRef<HTMLDivElement>(null)
  const map = useRef<HTMLCanvasElement>(null)
  const game = useRef<Game | null>(null)
  const [hud, setHud] = useState<Hud | null>(null)
  const [large, setLarge] = useState(false)
  const [help, setHelp] = useState(true)
  const [said, setSaid] = useState<{ text: string; n: number } | null>(null)

  useEffect(() => {
    const g = new Game(host.current!, style, color, seed)
    game.current = g
    ;(window as unknown as { game: Game }).game = g
    g.map = map.current
    g.onHud = setHud
    let n = 0
    g.onSay = text => setSaid({ text, n: ++n })
    g.onKey = code => {
      const s = STYLES.find(o => o.key === code)
      if (s) onStyle(s.id)
      else if (code === 'KeyM') setLarge(v => !v)
      else if (code === 'KeyH') setHelp(v => !v)
      else if (code === 'Escape') onStyle(null)
    }
    return () => { g.dispose(); game.current = null }
    // The walk lasts as long as this screen; a change of style is handed to it below.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])
  useEffect(() => game.current?.setStyle(style), [style])
  useEffect(() => { if (game.current) game.current.largeMap = large }, [large])
  useEffect(() => {
    if (!said) return
    const t = setTimeout(() => setSaid(null), 2600)
    return () => clearTimeout(t)
  }, [said])

  const foe = hud?.encounter?.foe
  return (
    <div className="play">
      <div ref={host} className="host" />
      {hud && <div className="place" key={hud.place} style={{ '--c': COLOR_ACCENT[hud.region] } as React.CSSProperties}>{hud.place}</div>}
      <nav className="styles">
        {STYLES.map((s, i) => <button key={s.id} aria-pressed={s.id === style} onClick={e => { e.currentTarget.blur(); onStyle(s.id) }}><kbd>{i + 1}</kbd>{s.name}</button>)}
        <button onClick={() => onStyle(null)}><kbd>Esc</kbd>Menu</button>
        <span className="fps">{hud?.fps ?? 0} fps</span>
      </nav>
      <canvas ref={map} className={large ? 'map large' : 'map'} width={large ? 720 : 200} height={large ? 720 : 200} />
      {help && (
        <div className="help">
          <b>WASD</b> or <b>click</b> walk · <b>E</b> enter · <b>wheel</b> zoom · <b>M</b> map · <b>V</b> change look{style === 'iso3d' && <> · <b>Q</b> <b>R</b> turn</>} · <b>H</b> hide this
        </div>
      )}
      {hud?.prompt && !foe && <button className="prompt" onClick={e => { e.currentTarget.blur(); game.current?.sim.enter() }}><kbd>E</kbd>{hud.prompt}</button>}
      {said && <div className="said" key={said.n}>{said.text}</div>}
      {foe && (
        <div className="meet" role="dialog" aria-label="Encounter">
          <h2>{foe.name}</h2>
          <p className="pips" aria-label={`Strength ${foe.strength} of 5`}>{'\u25c6'.repeat(foe.strength)}{'\u25c7'.repeat(5 - foe.strength)}</p>
          <p>It bars your way. A duel would begin here.</p>
          <button autoFocus onClick={() => game.current?.sim.dismiss()}>Slip away</button>
        </div>
      )}
    </div>
  )
}
