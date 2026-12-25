import { lazy, Suspense, useCallback, useEffect, useRef, useState, useSyncExternalStore } from 'react'
import '@fontsource/jersey-10/latin-400.css'
import { COLOR_ACCENT } from '../art/palette.ts'
import { Binder } from '../cards/Binder.tsx'
import '../cards/cards.css'
import { Ante, type Find, type Foe, Found, Pack, type Settled, Spoils } from '../cards/Finds.tsx'
import { Coins } from '../cards/PixelCard.tsx'
import { ShopScreen } from '../cards/ShopScreen.tsx'
import { ASLEEP, current, type Duel, type Player, type Summary, usePlayer, world } from '../cards/world.ts'
import { Game, type Hud } from '../game.ts'
import { settings } from '../settings.ts'
import { MEETING, type Want } from '../world/sim.ts'
import { SettingsPanel } from './SettingsPanel.tsx'

// The deck builder is large, and only fetched when it is opened.
const Decks = lazy(() => import('../cards/Decks.tsx'))
// So is the duel, which is fetched while the ante is looked at.
const table = () => import('../cards/Table.tsx'), Table = lazy(table)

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

type Panel = { is: 'binder' } | { is: 'decks' } | { is: 'shop'; with: Extract<Want, { kind: 'trade' }> }
/** A duel, from the laying down of the ante on. Without a foe it is one that was left, and is gone on with. */
interface Dueling { duel: Duel; foe: Foe | null }

function Play({ color, world: seed, onLeave }: { color: number; world: number; onLeave: () => void }) {
  const host = useRef<HTMLDivElement>(null)
  const map = useRef<HTMLCanvasElement>(null)
  const game = useRef<Game | null>(null)
  const [hud, setHud] = useState<Hud | null>(null)
  const [large, setLarge] = useState(false)
  const { teleport } = useSyncExternalStore(settings.subscribe, settings.get)
  const [help, setHelp] = useState(true)
  const [tuning, setTuning] = useState(false)
  const [said, setSaid] = useState<{ text: string; n: number } | null>(null)
  const player = usePlayer(), [panel, setPanel] = useState<Panel | null>(null), [finds, setFinds] = useState<Find[]>([]), [settled, setSettled] = useState<Settled | null>(null)
  const [dueling, setDueling] = useState<Dueling | null>(() => { const duel = current()?.duel; return duel ? { duel, foe: null } : null })
  const shut = useCallback(() => setPanel(null), []), gone = useCallback(() => setFinds(f => f.slice(1)), []), unsettle = useCallback(() => setSettled(null), [])

  useEffect(() => {
    const g = new Game(host.current!, color, seed)
    game.current = g
    ;(window as unknown as { game: Game }).game = g
    g.mapOn(map.current!)
    g.onHud = setHud
    let n = 0
    g.onSay = text => setSaid({ text, n: ++n })
    let found = 0
    g.onWant = w => {
      if (w.kind === 'trade') { if (current()) setPanel({ is: 'shop', with: w }); else g.onSay('There are no cards in this game. They need the game\u2019s server, and a game begun from the menu.') }
      else if (w.kind === 'ante') {
        if (!current()) return
        // They are made to sit down together at once, but the player sees for a moment who it is.
        g.duel()
        void table()
        Promise.all([world.duel(w), new Promise(f => setTimeout(f, MEETING * 1000))]).then(([duel]) => setDueling({ duel, foe: w }), e => { g.onSay((e as Error).message); g.dueled(null) })
      }
      else if (current()) world.find(w.rarity, w.place).then(f => { if (f) setFinds(all => [...all, { n: ++found, ...f }]); else g.onSay('You have already had what was in there.') }, e => g.onSay((e as Error).message))
    }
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
  useEffect(() => { game.current?.hold(tuning || !!panel || !!dueling) }, [tuning, panel, dueling])
  const playing = !!dueling && !dueling.foe
  useEffect(() => { game.current?.table(playing) }, [playing])
  const over = async () => {
    if (!dueling) return
    const { id, foe } = dueling.duel
    let won: boolean | null = null
    try {
      const o = await world.leave(id)
      won = o.won
      if (won !== null && o.card) setSettled({ n: Date.now(), won, card: o.card, foe })
      else game.current?.onSay(won === null ? 'Nobody won. You both keep your cards.' : won ? 'You won.' : 'You lost.')
    } catch (e) { game.current?.onSay((e as Error).message) }
    game.current?.dueled(won)
    setDueling(null)
  }
  const foe = hud?.encounter?.foe
  return (
    <div className="play" onContextMenu={e => e.preventDefault()}>
      <div ref={host} className="host" />
      {hud && <div className="place" key={hud.place} style={{ '--c': COLOR_ACCENT[hud.region] } as React.CSSProperties}>{hud.place}</div>}
      <nav className="bar">
        <button onClick={onLeave}><kbd>Esc</kbd>Menu</button>
        <button onClick={e => { e.currentTarget.blur(); setTuning(v => !v) }}>Settings</button>
        {player && <>
          <button onClick={() => setPanel({ is: 'binder' })}>Binder</button>
          <button onClick={() => setPanel({ is: 'decks' })}>Decks</button>
          <Coins n={player.coins} />
        </>}
        <span className="fps">{hud?.fps ?? 0} fps</span>
      </nav>
      <canvas ref={map} hidden={hud?.indoors} className={`map${large ? ' large' : ''}${teleport ? ' there' : ''}`} width={large ? 1000 : 200} height={large ? 1000 : 200} />
      {tuning && <SettingsPanel onClose={() => setTuning(false)} />}
      {help && (
        <div className="help">
          <b>Hold left</b> or <b>click</b> to walk · <b>Right</b> attack or enter, and point the slash with the cursor · in town, <b>right</b> talks and looks · <b>Space</b> jump · <b>M</b> map · <b>V</b> camera · <b>H</b> hide this
        </div>
      )}
      {hud?.town && <button className="exit" onClick={e => { e.currentTarget.blur(); game.current?.leave() }}>Exit {hud.town}</button>}
      {hud?.prompt && !foe && <div className="prompt"><kbd>Right-click</kbd>{hud.prompt}</div>}
      {finds[0] ? <Found find={finds[0]} onGone={gone} /> : settled && <Spoils settled={settled} onGone={unsettle} />}
      {dueling?.foe && <Ante duel={dueling.duel} foe={dueling.foe} onBegin={() => setDueling({ duel: dueling.duel, foe: null })} />}
      {dueling && !dueling.foe && <Suspense fallback={<div className="sheet"><p className="trouble">Shuffling…</p></div>}><Table duel={dueling.duel} onOver={() => void over()} /></Suspense>}
      {panel?.is === 'binder' && <Binder onClose={shut} />}
      {panel?.is === 'decks' && <Suspense fallback={<div className="sheet"><p className="trouble">Clearing the table…</p></div>}><Decks onClose={shut} /></Suspense>}
      {panel?.is === 'shop' && <ShopScreen with={panel.with} onClose={shut} />}
      {said && <div className="said" key={said.n}>{said.text}</div>}
      {foe?.traits && !dueling && (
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
