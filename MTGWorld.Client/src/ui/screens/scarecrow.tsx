import { useEffect, useMemo, useState } from 'react'
import { paintScarecrow } from '../../art/scarecrow.ts'
import { type Riddle, small } from '../../cards/small.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { Sprite, useClock } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** What he guesses, whatever he is asked. He is never right. */
const GUESSES = ['Is it a turnip?', 'It\u2019s a crow. It\u2019s Martin the crow, isn\u2019t it?', 'A field. No! A bigger field.', 'Is it straw? Tell me it\u2019s straw. I\u2019d be so good at it.', 'You. No, me. No... the other one.', 'Is it a hat? I bet it\u2019s a hat.', 'It\u2019s a hole. I\u2019ve got it. It\u2019s a hole. Is it a hole?', 'The number four.', 'Rain! It\u2019s usually rain.', 'My mother always said it was a gate.']
const NEVER = ['No, don\u2019t tell me. I\u2019ve got till the harvest.', 'Don\u2019t tell me the answer. Martin the crow will want to have a go first.', 'Leave it with me. I\u2019m not doing anything.', 'I\u2019ll think about it. I\u2019ve nothing else on. Ever.']
const HELLO = ['I\u2019d shake your hand, only I\u2019d never get the arm back up. Here\u2019s one for you.', 'Company! Martin, company. Right. Right. Don\u2019t rush me. Here:', 'I\u2019ve had all night to get this one right.']

function Scarecrow({ with: at, onClose, game }: ScreenProps) {
  const { name, land } = at as { name: string; land: number }, clock = useClock(2)
  const [riddle, setRiddle] = useState<Riddle | null>(null), [says, setSays] = useState(HELLO[Math.floor(Math.random() * HELLO.length)]), [tried, setTried] = useState<number[]>([]), [won, setWon] = useState<number | null>(null), [right, setRight] = useState(-1), [mine, setMine] = useState<string | null>(null), [busy, setBusy] = useState(false)
  const next = () => { setTried([]); setWon(null); setRight(-1); setMine(null); small.riddle().then(setRiddle, e => setSays((e as Error).message)) }
  useEffect(next, [])
  const of = useMemo(() => paintScarecrow(land, [0, 0, 3, 0, 1, 1, 2, 1, 0, 3][Math.floor(clock) % 10]), [land, clock])
  const guess = async (i: number) => {
    setBusy(true)
    try {
      const g = await small.guess(riddle!.riddle, i)
      setSays(g.says)
      if (g.right) { setWon(g.coins); setRight(i); game.sim.happen('landed', game.sim.player) } else { setTried([...tried, i]); game.sim.happen('junk', game.sim.player) }
    } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  const ask = () => { if (mine?.trim()) { setSays(`${GUESSES[Math.floor(Math.random() * GUESSES.length)]} ${NEVER[Math.floor(Math.random() * NEVER.length)]}`); setMine('') } }
  return (
    <div className="sheet scarecrow" role="dialog" aria-label={name}>
      <header><h2>{name}</h2><span className="quiet">{riddle ? `You have answered ${riddle.solved + (won ? 1 : 0)} of his ${riddle.of} riddles.` : ''}</span><span className="grow" /><button className="close" onClick={onClose}>Leave him to it</button></header>
      <div className="field">
        <div className="stood"><Sprite of={of} k={6} label={name} /></div>
        <div className="asks">
          <blockquote><b>{name}</b>{says}</blockquote>
          {mine !== null ? (
            <>
              <p className="riddle">Your turn: ask him a riddle. He leans in as far as he can, which isn’t far.</p>
              <div className="own"><input autoFocus maxLength={140} value={mine} placeholder="What has four legs in the morning…" onChange={e => setMine(e.target.value)} onKeyDown={e => { if (e.key !== 'Escape') e.stopPropagation(); if (e.key === 'Enter') ask() }} /><button className="go" disabled={!mine.trim()} onClick={ask}>Ask him</button></div>
              <button onClick={() => { setSays('My go!'); next() }}>Let him ask one</button>
            </>
          ) : riddle ? (
            <>
              <p className="riddle">{riddle.text}</p>
              <div className="choices">{riddle.choices.map((c, i) => <button key={c} disabled={busy || won !== null || tried.includes(i)} className={tried.includes(i) ? 'wrong' : i === right ? 'right' : undefined} onClick={() => void guess(i)}>{c}</button>)}</div>
              {won !== null ? (
                <div className="after">{won ? <span>He shakes <Coins n={won} /> out of his sleeve.</span> : <span>You had this one before. He’s pleased all the same.</span>}<button className="go" onClick={() => { setSays('Another! Martin, they want another.'); next() }}>Another</button><button onClick={() => { setSays('Oh! Nobody ever... Go on, then. I’m very good.'); setMine('') }}>Ask him one</button></div>
              ) : null}
            </>
          ) : null}
        </div>
      </div>
    </div>
  )
}

/** A scarecrow by the road, who has riddles, and all the time there is. */
export const scarecrow: Screen = { name: 'scarecrow', component: Scarecrow }
