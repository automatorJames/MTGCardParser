import { useEffect, useState } from 'react'
import '@fontsource/jersey-10/latin-400.css'
import { COLOR_ACCENT } from '../art/palette.ts'
import '../cards/cards.css'
import { Pack } from '../cards/Finds.tsx'
import { Coins } from '../cards/PixelCard.tsx'
import { ASLEEP, current, type Player, type Summary, world } from '../cards/world.ts'
import { Play } from './Play.tsx'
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
  const [games, setGames] = useState<Summary[]>([]), [pack, setPack] = useState<Player | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false)
  // The list of games is as it was left: read again on coming back to the menu.
  useEffect(() => { if (!playing) world.players().then(g => { setGames(g); setTrouble(null) }, e => setTrouble((e as Error).message)) }, [playing])
  const open = async (id: number) => {
    setBusy(true)
    try { setColor((await world.open(id)).color); setPlaying(true) } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
  }
  const begin = async () => {
    setBusy(true)
    try { setPack(await world.begin(color, seed)) } catch (e) {
      // Without its server the world can still be walked in, with no cards.
      if ((e as Error).message === ASLEEP) { world.close(); setPlaying(true) } else setTrouble((e as Error).message)
    } finally { setBusy(false) }
  }
  const forget = async (g: Summary) => {
    try { await world.forget(g.id); setGames(games.filter(x => x !== g)) } catch (e) { setTrouble((e as Error).message) }
  }
  if (playing) return <Play color={current()?.color ?? color} world={current()?.seed ?? seed} onLeave={() => setPlaying(false)} />
  if (pack) return <Pack player={pack} onDone={() => { setPack(null); setPlaying(true) }} />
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
        <button className="go" autoFocus disabled={busy} onClick={() => void begin()}>{games.length ? 'New game' : 'Set out'}</button>
        <button onClick={() => setTuning(true)}>Settings</button>
      </div>
      {trouble && <p className="asleep">{trouble === ASLEEP ? 'The game\u2019s server is asleep, so there are no cards or shops just now. The world can still be walked.' : trouble}</p>}
      {games.length > 0 && (
        <section className="games" aria-label="Go on with">
          <h2>Go on with</h2>
          <ul>{games.map(g => <SavedGame key={g.id} game={g} busy={busy} onOpen={() => void open(g.id)} onForget={() => void forget(g)} />)}</ul>
        </section>
      )}
      {tuning && <SettingsPanel onClose={() => setTuning(false)} />}
      <dl className="keys">
        <dt>Move</dt><dd>Hold the left button to lead with the cursor, or click where to go</dd>
        <dt>Attack, enter</dt><dd>Right button. The slash follows the cursor, even behind you, while you run on. Press it as an ambusher springs to parry. In town it holds out a hand, to talk to people and look at things</dd>
        <dt>Jump</dt><dd>Space, up onto higher ground and over logs, walls and gaps. It also calls off a walk you clicked. Press it again just as you come down to go straight into another</dd>
        <dt>Look</dt><dd>Wheel zooms, and over the little map it zooms that; V changes the camera, M opens the map</dd>
      </dl>
    </main>
  )
}

function SavedGame({ game: g, busy, onOpen, onForget }: { game: Summary; busy: boolean; onOpen: () => void; onForget: () => void }) {
  // Forgetting takes a second press, as there is no getting it back.
  const [sure, setSure] = useState(false), when = new Date(g.played)
  return (
    <li style={{ '--c': COLOR_ACCENT[g.color] } as React.CSSProperties}>
      <button className="on" disabled={busy} onClick={onOpen}><b>{COLORS[g.color]}</b> {g.cards} cards <Coins n={g.coins} /> <small>{when.toLocaleDateString(undefined, { month: 'short', day: 'numeric' })}, {when.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })}</small></button>
      <button className="forget" onClick={() => (sure ? onForget() : setSure(true))} onBlur={() => setSure(false)}>{sure ? 'Really forget it?' : 'Forget'}</button>
    </li>
  )
}
