import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { ASLEEP, world } from '../../cards/world.ts'
import { anotherMap, KNOWN } from '../../world/map/seeds.ts'
import { SettingsPanel } from '../SettingsPanel.tsx'
import { Looks } from '../small/Looks.tsx'
import { TwoLands } from '../small/TwoLands.tsx'
import { MusicToggle } from '../Toggles.tsx'
import type { TitleMusic } from '../../sound/title.ts'
import { games as list, rename, type Saved } from './api.ts'
import { dropMaps, MapPic } from './MapPic.tsx'
import { COLORS, LONGEST, suggest } from './names.ts'
import { SavedGame } from './Saves.tsx'
import { me as whoami, type Me } from './users.ts'
import './menu.css'

const Report = lazy(() => import('../aids/Report.tsx'))
const Room = lazy(() => import('../room/Room.tsx'))
const Users = lazy(() => import('./Users.tsx').then(m => ({ default: m.Users })))
const Title = lazy(() => import('./Title.tsx').then(m => ({ default: m.Title })))

/** How each color plays, in a breath, for whoever hasn't met them. */
const PLAYS = [
  'Many small soldiers who are strong together, and angels.',
  'Fliers, tricks, and stopping other people\u2019s spells. For the patient.',
  'Zombies and other things that won\u2019t stay dead. Strong cards, but they cost you life.',
  'Goblins, dragons and lightning. Quick duels, won by attacking.',
  'Big creatures, and soon. The easiest to begin with.',
]

interface Props {
  color: number
  onColor: (color: number) => void
  /** What the player is to look like, of the four of their color (art/heroes). */
  figure: number
  onFigure: (figure: number) => void
  /** A map asked for in the address, or null. */
  asked: number | null
  onBegin: (name: string, seed: number) => Promise<void>
  onOpen: (id: number) => Promise<void>
  /** The draft room: drafts of any set, and the records of all there have been. */
  room: boolean
  onRoom: (open: boolean) => void
}

/** The title: the games there are to go on with, and a new one. */
export function Menu({ color, onColor, figure, onFigure, asked, onBegin, onOpen, room, onRoom }: Props) {
  const hush = useCallback((on: boolean) => music.current?.hush(on), [])
  const [games, setGames] = useState<Saved[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [tuning, setTuning] = useState(false), [reporting, setReporting] = useState(false)
  const [me, setMe] = useState<Me | null>(null), [managing, setManaging] = useState(false)
  // Without its server there is nobody to be.
  useEffect(() => { void whoami().then(setMe, () => {}) }, [])
  const [own, setOwn] = useState<string | null>(null), [hint, setHint] = useState(() => COLORS.map((_, i) => suggest(i)))
  const [other, setOther] = useState(asked ?? 0), [fresh, setFresh] = useState(asked !== null && asked !== KNOWN), past = useRef<number[]>([])
  // The music of the color, which is fetched with all that makes it once the menu is up.
  const music = useRef<TitleMusic | null>(null), picked = useRef(color)
  useEffect(() => {
    let live = true
    void import('../../sound/title.ts').then(m => { if (live) (music.current = new m.TitleMusic()).play(picked.current) })
    return () => { live = false; music.current?.dispose(); music.current = null }
  }, [])
  useEffect(() => { picked.current = color; music.current?.play(color) }, [color])
  const failed = (e: unknown) => setTrouble((e as Error).message)
  // The list is read again on coming back to the menu, and once more a little later: the game just left may still be saying where it was.
  useEffect(() => {
    let live = true
    const read = () => list().then(g => { if (live) { setGames(g); setTrouble(null) } }, e => { if (live) { setGames(g => g ?? []); failed(e) } })
    void read()
    const again = setTimeout(read, 1200)
    return () => { live = false; clearTimeout(again); dropMaps() }
  }, [])
  const during = async (act: () => Promise<void>) => { setBusy(true); try { await act() } catch (e) { failed(e) } finally { setBusy(false) } }
  const another = () => { const n = anotherMap(Math.random(), past.current); past.current = [...past.current.slice(-40), n]; setOther(n); setFresh(true) }
  const name = own ?? hint[color], some = !!games?.length
  return (
    <main className={`menu${some ? ' kept' : ''}`}>
      <div className="title" aria-hidden="true">
        {/* All five are there from the start, so that changing color fades from one to the next with nothing to wait for. */}
        {COLORS.map((name, i) => <img key={name} src={`/title/${name.toLowerCase()}.jpg`} alt="" className={i === color ? 'shown' : undefined} />)}
        <Suspense fallback={null}><Title color={color} figure={figure} /></Suspense>
      </div>
      <h1>Overworld</h1>
      {/* Which boxes there are is known once the games have been listed. */}
      {games ? <section className="new" aria-label="A new game">
        <h2>{some ? 'Or begin anew' : 'Begin anew'}</h2>
        <div className="colors" role="radiogroup" aria-label="Your color">
          {COLORS.map((c, i) => <button key={c} role="radio" aria-checked={i === color} style={{ '--c': COLOR_ACCENT[i] } as React.CSSProperties} onClick={() => onColor(i)}>{c}</button>)}
        </div>
        <p className="plays">{PLAYS[color]}</p>
        <Looks color={color} figure={figure} onFigure={onFigure} />
        <label className="name">Your name
          <span><input value={name} maxLength={LONGEST} spellCheck={false} onChange={e => setOwn(e.target.value)} onFocus={e => e.target.select()} /><button title="Another name" aria-label="Another name" onClick={() => { setOwn(null); setHint(hint.map((h, i) => (i === color ? suggest(i, [h, ...(games ?? []).map(g => g.name)]) : h))) }}>↻</button></span>
        </label>
        <div className="maps" role="radiogroup" aria-label="The map">
          <button role="radio" aria-checked={!fresh} onClick={() => setFresh(false)}><MapPic seed={KNOWN} color={color} />The known world</button>
          <button role="radio" aria-checked={fresh} onClick={() => (other ? setFresh(true) : another())}>{other ? <MapPic seed={other} color={color} /> : <span className="map-pic unknown">?</span>}{other ? `World ${other}` : 'A new world'}</button>
        </div>
        {fresh ? <button className="another" onClick={another}>Not this one, another</button> : null}
        <TwoLands />
        <button className="go" autoFocus={!some} disabled={busy || !name.trim()} onClick={() => void during(() => onBegin(name.trim(), fresh && other ? other : KNOWN))}>{some ? 'New game' : 'Set out'}</button>
      </section> : null}
      {some ? (
        <section className="games" aria-label="Go on with">
          <h2>Go on with</h2>
          <ul>{games!.map((g, i) => (
            <SavedGame key={g.id} game={g} first={i === 0} busy={busy} onOpen={() => void during(() => onOpen(g.id))}
              onName={to => void rename(g.id, to).then(() => setGames(all => all!.map(x => (x.id === g.id ? { ...x, name: to } : x))), failed)}
              onForget={() => void world.forget(g.id).then(() => setGames(all => all!.filter(x => x.id !== g.id)), failed)} />
          ))}</ul>
        </section>
      ) : null}
      {games && !(trouble === ASLEEP) ? (
        <section className="to-room" aria-label="Booster drafts">
          <h2>Booster draft</h2>
          <p>Any set, against seven others. It is in no game and costs nothing.</p>
          <button className="go" onClick={() => onRoom(true)}>Draft and records</button>
        </section>
      ) : null}
      {room && <Suspense fallback={null}><Room onHush={hush} onClose={() => onRoom(false)} /></Suspense>}
      {trouble && <p className="asleep">{trouble === ASLEEP ? 'The game\u2019s server isn\u2019t answering, so there are no cards, shops or duels just now. You can still walk about.' : trouble}</p>}
      {tuning && <SettingsPanel onClose={() => setTuning(false)} />}
      {reporting && <Suspense fallback={null}><Report from="menu" onClose={() => setReporting(false)} /></Suspense>}
      {managing && me && <Suspense fallback={null}><Users me={me} onClose={() => setManaging(false)} /></Suspense>}
      <footer>
        <dl className="keys">
          <div><dt>Move</dt><dd>Hold the left button to lead with the cursor, or click where to go</dd></div>
          <div><dt>Attack, enter</dt><dd>Right button. The slash follows the cursor, even behind you, while you run on. If something jumps out at you, press it at that moment to parry. In town it holds out a hand, to talk to people and look at things</dd></div>
          <div><dt>Jump</dt><dd>Space, up onto higher ground and over logs, walls and gaps. It also calls off a walk you clicked. Press it again just as you come down to go straight into another</dd></div>
          <div><dt>Look</dt><dd>Wheel zooms, and over the little map it zooms that; V changes the camera, M opens the map</dd></div>
        </dl>
        <MusicToggle />
        {me?.owner && <button className="tune" onClick={() => setManaging(true)}>Users</button>}
        {me && !me.here && <span className="leave">{me.name}<button className="tune" onClick={() => location.assign('/cdn-cgi/access/logout')}>Sign out</button></span>}
        <button className="tune" onClick={() => setReporting(true)}>Report a bug</button>
        <button className="tune" data-settings onClick={() => setTuning(v => !v)}>Settings</button>
      </footer>
    </main>
  )
}
