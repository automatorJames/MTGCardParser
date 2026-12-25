import { useEffect, useState } from 'react'
import type { Screen, ScreenProps } from './screen.ts'
import './night.css'

/** How the night went: in a bed, in the stable for want of coins, or not well. */
interface Went { how: 'slept' | 'stable' | 'woke'; town: string; coins: number }

const SAYS = {
  slept: ['You sleep like a log. The log is a little offended.', 'You dream of a card with no name and wake up knowing its cost.', 'The bed is short, so you sleep in installments.', 'You count sheep. One of them is a 0/1 and blocks all night.'],
  stable: ['The stable is free. The horse has the better half of it.', 'You sleep in the hay. Some of it comes with you.'],
  woke: ['You wake with a cold cloth on your head. Under it is the bill.', 'Someone found you by the road and brought you in. They have seen worse, they say, and tell you about it.'],
}

const Morning = ({ with: w, onClose }: ScreenProps) => {
  const { how, town, coins } = w as Went, [says] = useState(() => SAYS[how][Math.floor(Math.random() * SAYS[how].length)])
  const [up, setUp] = useState(false)
  useEffect(() => { if (!up) return; const t = setTimeout(onClose, 700); return () => clearTimeout(t) }, [up, onClose])
  return (
    <div className={`night-screen${up ? ' over' : ''}`} role="dialog" aria-label="Morning" onClick={() => setUp(true)}>
      <div>
        <h2>Morning in {town}</h2>
        <p>{says}</p>
        {coins > 0 && <p className="cost">{how === 'woke' ? 'For nursing and soup' : 'For the bed'}: {coins} coins</p>}
        {how === 'woke' && <p className="cost">What the robbers had, they kept. Cards have a way of turning up again.</p>}
        <button className="go" autoFocus>Get up</button>
      </div>
    </div>
  )
}

export const morning: Screen = { name: 'morning', show: () => true, component: Morning }
