import { useEffect, useMemo, useRef, useState } from 'react'
import { wildOf } from '../../cards/wild.ts'
import { useCards } from '../../cards/hooks.ts'
import { pixels } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { Ground, SOLID, WATER } from '../../world/area.ts'
import type { Sim } from '../../world/sim.ts'
import type { Dig, Maps as System } from '../../world/systems/maps.ts'
import type { ScreenProps } from '../screens/screen.ts'
import './wild.css'

const WIDE = 52, TALL = 34, K = 8
const NOTES = ['The X isn’t drawn to scale.', 'You are not here yet.', 'If you can read this, give it back.', 'Bring a shovel. Or hands. Hands are fine.', 'Do NOT ask the scarecrow.', 'I’ll be back for it when they’ve stopped chasing me.', 'Mind the bears. North is up, probably.', 'It’s UNDER the ground, so dig. I had to explain this to somebody once.']

/** What the ground is like about the spot, as somebody drew it who was in a hurry. */
function sketch(canvas: HTMLCanvasElement, sim: Sim, at: Dig, id: number) {
  const g = canvas.getContext('2d')!, a = sim.world, x0 = Math.floor(at.x - WIDE / 2), y0 = Math.floor(at.y - TALL / 2), ink = '#4a2f1c'
  const chance = (n: number) => { const s = Math.sin(n * 12.9898 + id * 7.1) * 43758.5453; return s - Math.floor(s) }
  const tile = (i: number, j: number) => { const x = x0 + i, y = y0 + j; return x < 0 || y < 0 || x >= a.w || y >= a.h ? -1 : y * a.w + x }
  const wet = (i: number, j: number) => { const k = tile(i, j); return k >= 0 && a.blocked[k] === WATER }
  g.clearRect(0, 0, canvas.width, canvas.height)
  g.lineCap = g.lineJoin = 'round'
  g.strokeStyle = g.fillStyle = ink
  const line = (wide: number, ...pts: [number, number][]) => { g.lineWidth = wide; g.beginPath(); pts.forEach(([x, y], i) => (i ? g.lineTo(x, y) : g.moveTo(x, y))); g.stroke() }
  for (let j = 0; j < TALL; j++) for (let i = 0; i < WIDE; i++) {
    const k = tile(i, j), x = i * K, y = j * K, r = chance(j * WIDE + i)
    if (k < 0) continue
    if (wet(i, j)) {
      g.fillStyle = '#6d9aa055'; g.fillRect(x, y, K, K); g.fillStyle = ink
      if (!wet(i, j - 1)) line(1.6, [x, y + r], [x + K, y + 1 - r])
      if (!wet(i, j + 1)) line(1.6, [x, y + K - r], [x + K, y + K])
      if (!wet(i - 1, j)) line(1.6, [x + r, y], [x, y + K])
      if (!wet(i + 1, j)) line(1.6, [x + K, y], [x + K - r, y + K])
      if (r < 0.12) line(1, [x, y + 4], [x + 3, y + 2], [x + 6, y + 4], [x + 9, y + 2])
    } else if (a.ground[k] === Ground.Road || a.ground[k] === Ground.Bridge) { if ((i + j) % 2 === 0) { g.fillStyle = '#8a5f38'; g.fillRect(x + 2 + r, y + 2, 4, 3); g.fillStyle = ink } }
    else if (tile(i, j + 1) >= 0 && a.level[k] > a.level[tile(i, j + 1)] && !wet(i, j + 1)) { line(1.5, [x, y + K], [x + K, y + K - r]); if (i % 2) line(1, [x + 3, y + K], [x + 2, y + K + 4]) }
    // Only every other tree is worth the ink.
    else if (a.blocked[k] === SOLID && r < 0.5) { line(1.2, [x + 4, y + 8], [x + 4, y + 5]); line(1.4, [x, y + 5], [x + 4, y - 3 - r * 5], [x + 8, y + 5], [x, y + 5]) }
  }
  g.textAlign = 'center'
  g.font = 'italic 600 15px "Segoe Print", "Bradley Hand", Georgia, serif'
  for (const s of a.sites) {
    const x = (s.x - x0) * K, y = (s.y - y0) * K
    if (x < 14 || y < 24 || x > canvas.width - 14 || y > canvas.height - 14 || s.kind === 'sign') continue
    g.fillStyle = '#e4cf9f'; g.fillRect(x - 11, y - 14, 22, 22); g.fillStyle = ink
    line(2, [x - 8, y + 6], [x - 8, y - 5], [x, y - 13], [x + 8, y - 5], [x + 8, y + 6], [x - 8, y + 6]); line(1.5, [x - 2, y + 6], [x - 2, y], [x + 2, y], [x + 2, y + 6])
    g.fillText(s.name, Math.max(70, Math.min(canvas.width - 70, x)), y + 24)
  }
  const x = (at.x - x0) * K, y = (at.y - y0) * K
  g.strokeStyle = '#b3261e'
  for (const s of [1, -1]) line(5, [x - 11, y - 10 * s], [x + 1, y + 1], [x + 12, y + 11 * s])
}

/** The torn maps the player has: on one side a scrap of a painting, on the other where to dig. */
export function Maps({ game, onClose }: ScreenProps) {
  const { scraps } = wildOf(usePlayer()), { pool } = useCards(), system = game.sim.systems.find(s => s.name === 'maps') as System
  const [n, setN] = useState(0), ref = useRef<HTMLCanvasElement>(null), one = scraps[Math.min(n, scraps.length - 1)], at = one && system.at.get(one.id), art = one && pool?.byName.get(one.card)?.art
  useEffect(() => { if (ref.current && at) sketch(ref.current, game.sim, at, one.id) }, [game, at, one])
  // Another tear for every scrap.
  const torn = useMemo(() => { const s = one?.id ?? 0, jag = (i: number) => (Math.abs(Math.sin(i * 91.7 + s * 3.3)) * 9).toFixed(1); return `polygon(0 ${jag(0)}%, ${[...Array(9)].map((_, i) => `${(i + 1) * 10}% ${jag(i + 1)}%`).join(', ')}, 100% ${jag(20)}%, ${[...Array(9)].map((_, i) => `${100 - Number(jag(i + 30)) / 2}% ${(i + 1) * 10}%`).join(', ')}, 100% ${100 - Number(jag(40))}%, ${[...Array(9)].map((_, i) => `${90 - i * 10}% ${100 - Number(jag(i + 41))}%`).join(', ')}, 0 96%)` }, [one])
  return (
    <div className="sheet torn-maps" role="dialog" aria-label="Torn maps">
      <header><h2>Torn maps</h2><button className="close" onClick={onClose}>Close</button></header>
      {one ? (
        <div className="scrap">
          <figure className="bit"><div style={{ clipPath: torn }}>{art ? <img src={`/assets/${pixels(art)}`} alt="A torn piece of a card’s painting" /> : null}</div><figcaption>The map is drawn on a torn piece of this card. A whole one is buried where the X is. Go there and dig.</figcaption></figure>
          <figure className="back" style={{ clipPath: torn }}>
            {at ? <canvas ref={ref} width={WIDE * K} height={TALL * K} aria-label="A drawn map with an X on it" /> : <p>The ink is wet. You can read the map once you are out on the road.</p>}
            {at ? <figcaption><b>{at.paces} paces {at.way} of {at.from}</b><i>{NOTES[one.id % NOTES.length]}</i></figcaption> : null}
          </figure>
        </div>
      ) : <p className="trouble">No more maps. Somebody ought to lose another.</p>}
      {scraps.length > 1 ? <nav className="which">{scraps.map((s, i) => <button key={s.id} aria-pressed={s === one} onClick={() => setN(i)}>{['One', 'Another', 'And another'][i] ?? i + 1}</button>)}</nav> : null}
    </div>
  )
}
