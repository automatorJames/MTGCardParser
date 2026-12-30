import { useEffect, useState } from 'react'
import type { Screen, ScreenProps } from './screen.ts'
import { letterOf } from '../../world/factions/letter.ts'
import { guideOf } from '../../world/systems/guide.ts'
import './letter.css'
import './night.css'

/** How the night went: in a bed, in the stable for want of coins, by the stove of whoever keeps the gate, in one's own bed, or not well. */
interface Went { how: 'slept' | 'stable' | 'gate' | 'home' | 'woke'; town: string; coins: number; /** It is dark already as this opens. */ dark?: boolean }

const SAYS = {
  slept: ['You slept like a log.', 'You dreamed of a dragon. It wanted to know where you had put its card.', 'The bed was short, but you slept well enough, feet and all.', 'You wake to the smell of breakfast, and somebody singing at it.', 'You slept deeply, and dreamed of shuffling.', 'The cat is on your feet, and has been for hours.', 'You dreamed of a perfect opening hand. It\u2019s gone now.', 'You counted sheep. One of them stood in the gate, and the others had to queue.'],
  stable: ['You slept in the stable. The horse took the better half of the hay.', 'You sleep in the hay. Some of it comes with you.', 'You wake with straw in your sleeves, your boots and your ears.', 'The hay was warm. The goat was warmer.'],
  gate: ['You dozed on a bench by the watch\u2019s stove. Somebody has put a coat over you.', 'The watch played cards all night, and let you win the last one.', 'You slept sitting up. Outside something went round the wall until it was light.', 'You wake by the stove in the watchhouse. There is tea, and the gate is open again.'],
  home: ['You wake in your own bed. It has got shorter, or you have got longer.', 'Your mother has put a turnip in your bag. It\u2019s for later.', 'Drip. The bucket is full again. Otherwise you slept well.', 'You wake up because your father is trying to be quiet.'],
  woke: ['The robbers knocked you out. You wake at the inn with a cold cloth on your head, and a bill.', 'The robbers knocked you out. Somebody found you by the road and carried you to the inn.'],
}

/** The hills outside the window, in steps of a few pixels, and the sun coming up behind them. */
const hills = (seed: number, high: number) => { let y = high; const pts = ['0,60']; for (let x = 0; x <= 200; x += 4) { y = Math.max(6, Math.min(high + 7, y + Math.round(Math.sin(x * 0.07 + seed) * 1.6 + Math.sin(x * 0.31 + seed * 3) * 1.2))); pts.push(`${x},${60 - y}`, `${x + 4},${60 - y}`) } return [...pts, '204,60'].join(' ') }
const Dawn = () => (
  <svg className="dawn" viewBox="0 0 200 60" preserveAspectRatio="xMidYMax slice" aria-hidden="true">
    {['#1b1630', '#33203f', '#5b2f4b', '#94474e', '#cf6d4e', '#f0a45c'].map((c, i) => <rect key={c} x="0" y={i * 9} width="200" height="60" fill={c} />)}
    <g className="sun"><rect x="94" y="22" width="12" height="20" fill="#ffe9a8" /><rect x="90" y="26" width="20" height="12" fill="#ffe9a8" /><rect x="92" y="24" width="16" height="16" fill="#ffe9a8" /></g>
    <polygon points={hills(1, 14)} fill="#3a2244" /><polygon points={hills(4, 7)} fill="#1a1228" />
  </svg>
)

const Morning = ({ with: w, onClose, open, game: { sim } }: ScreenProps) => {
  const { how, town, coins, dark } = w as Went, [says] = useState(() => SAYS[how][Math.floor(Math.random() * SAYS[how].length)])
  const [up, setUp] = useState(false), [post] = useState(() => { const l = letterOf(sim); return l && !guideOf(sim).has(l.key) ? l : null })
  useEffect(() => { if (!up) return; const t = setTimeout(onClose, 700); return () => clearTimeout(t) }, [up, onClose])
  return (
    <div className={`night-screen${dark ? ' already' : ''}${up ? ' over' : ''}`} role="dialog" aria-label="Morning" onClick={() => setUp(true)}>
      <Dawn />
      <div>
        <h2>Morning in {town}</h2>
        <p>{says}</p>
        {coins > 0 && <p className="cost">{how === 'woke' ? 'For looking after you' : how === 'gate' ? 'For opening the gate' : 'For the bed'}: {coins} coins</p>}
        {how === 'woke' && <p className="cost">The robbers kept what they had taken. Look for your cards on the shelf in any inn: you can buy them back there.</p>}
        {post ? <button className="under-door" onClick={e => { e.stopPropagation(); open('letter') }}>There’s a letter under the door, from {post.town}</button> : null}
        <button className="go" autoFocus>Get up</button>
      </div>
    </div>
  )
}

export const morning: Screen = { name: 'morning', show: () => true, component: Morning }
