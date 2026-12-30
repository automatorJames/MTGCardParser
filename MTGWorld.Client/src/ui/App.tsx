import { lazy, Suspense, useEffect, useState } from 'react'
import '@fontsource/jersey-10/latin-400.css'
import '../cards/cards.css'
import { save } from '../cards/state.ts'
import { ASLEEP, current, type Player, world } from '../cards/world.ts'
import { resumed } from '../renew.ts'
import { FRESH } from '../world/first/cast.ts'
import { KNOWN } from '../world/map/seeds.ts'
import { rename } from './menu/api.ts'
import { Menu } from './menu/Menu.tsx'

// The world is by far the most of the page, and is fetched while the menu is looked at.
const play = () => import('./Play.tsx'), pack = () => import('../cards/Finds.tsx')
const Play = lazy(() => play().then(m => ({ default: m.Play }))), Pack = lazy(() => pack().then(m => ({ default: m.Pack })))

const params = new URLSearchParams(location.search)
const asked = Number(params.get('seed')) || null
/** A game asked for by its number in the address, or the one that was open when the page loaded itself anew: it is opened at once, and only the first time. */
let one = resumed() ?? (Number(params.get('game')) || null)
const saved = Number(params.get('color') ?? localStorage.getItem('overworld.color') ?? 4)

export function App() {
  const [playing, setPlaying] = useState(params.has('play')), [dealt, setDealt] = useState<Player | null>(null), [seed, setSeed] = useState(asked ?? KNOWN)
  const [color, setColor] = useState(saved >= 0 && saved < 5 ? saved : 4)
  const [figure, setFigure] = useState(localStorage.getItem('overworld.figure') === '1' ? 1 : 0)
  useEffect(() => localStorage.setItem('overworld.color', String(color)), [color])
  useEffect(() => localStorage.setItem('overworld.figure', String(figure)), [figure])
  useEffect(() => { const t = setTimeout(() => { void play(); void pack() }, 300); return () => clearTimeout(t) }, [])
  const open = async (id: number) => { setColor((await world.open(id)).color); setPlaying(true) }
  // If there is no such game, the menu stays.
  useEffect(() => { const id = one; one = null; if (id) void open(id).catch(() => {}) }, [])
  const begin = async (name: string, on: number) => {
    setSeed(on)
    try {
      const player = await world.begin(color, on, figure)
      // The first minutes are for a game that is marked as new, and only for that.
      save('world', FRESH, true)
      await rename(player.id, name).catch(() => {})
      setDealt(player)
    } catch (e) {
      // Without its server the world can still be walked in, with no cards.
      if ((e as Error).message !== ASLEEP) throw e
      world.close(); setPlaying(true)
    }
  }
  if (playing) return <Suspense fallback={null}><Play color={current()?.color ?? color} figure={current() ? current()!.figure ?? 0 : figure} world={current()?.seed ?? seed} onLeave={() => setPlaying(false)} /></Suspense>
  if (dealt) return <Suspense fallback={null}><Pack player={dealt} onDone={() => { setDealt(null); setPlaying(true) }} /></Suspense>
  return <Menu color={color} onColor={setColor} figure={figure} onFigure={setFigure} asked={asked} onBegin={begin} onOpen={open} />
}
