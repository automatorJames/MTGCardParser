import { useState } from 'react'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { SET_NAMES } from '../../world/mobs.ts'
import type { Saved } from './api.ts'
import { LONGEST, played } from './names.ts'
import { COLORS } from './Title.tsx'

export const called = (g: Saved) => g.name ?? `The ${COLORS[g.color].toLowerCase()} mage`
const setsOut = (n: number) => (n > 1 ? `${n} sets, up to ${SET_NAMES[n - 1] ?? 'the latest'}` : `Only ${SET_NAMES[0]} is out`)
function last(played: string): string {
  const when = new Date(played), days = Math.round((new Date().setHours(0, 0, 0, 0) - new Date(played).setHours(0, 0, 0, 0)) / 86400000), time = when.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })
  return days < 1 ? `today, ${time}` : days < 2 ? `yesterday, ${time}` : when.toLocaleDateString(undefined, { month: 'short', day: 'numeric' })
}

/** One saved game: going on with it, giving it another name, and forgetting it, which asks first, as there is no getting it back. */
export function SavedGame({ game: g, first, busy, onOpen, onName, onForget }: { game: Saved; first: boolean; busy: boolean; onOpen: () => void; onName: (name: string) => void; onForget: () => void }) {
  const [doing, setDoing] = useState<'name' | 'forget' | null>(null), [name, setName] = useState(''), style = { '--c': COLOR_ACCENT[g.color] } as React.CSSProperties
  const done = () => setDoing(null)
  if (doing === 'forget') return (
    <li style={style} className="asks" role="alertdialog" aria-label={`Forget ${called(g)}?`} onKeyDown={e => { if (e.key === 'Escape') done() }}>
      <p>Forget <b>{called(g)}</b>, with all {g.cards} cards? There is no getting it back.</p>
      <div><button autoFocus onClick={done}>Keep it</button><button className="grave" onClick={() => { done(); onForget() }}>Forget it for good</button></div>
    </li>
  )
  if (doing === 'name') return (
    <li style={style} className="asks">
      <form onSubmit={e => { e.preventDefault(); if (name.trim()) { onName(name.trim()); done() } }}>
        <input autoFocus aria-label="The game's name" value={name} maxLength={LONGEST} onChange={e => setName(e.target.value)} onFocus={e => e.target.select()} onKeyDown={e => { if (e.key === 'Escape') done() }} />
        <button disabled={!name.trim()}>Call it that</button><button type="button" onClick={done}>Leave it</button>
      </form>
    </li>
  )
  return (
    <li style={style}>
      <button className="on" autoFocus={first} disabled={busy} onClick={onOpen}>
        <b>{called(g)}</b>
        <span>{g.place ?? (g.name ? COLORS[g.color] : 'Somewhere')}</span>
        <span>{g.cards} cards <Coins n={g.coins} /></span>
        <small>{setsOut(g.sets)}</small>
        <small>{g.seconds > 0 ? `${played(g.seconds)} · ` : ''}{last(g.played)}</small>
      </button>
      <div className="does"><button onClick={() => { setName(called(g)); setDoing('name') }}>Rename</button><button onClick={() => setDoing('forget')}>Forget</button></div>
    </li>
  )
}
