import { useEffect, useRef, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { small } from '../../cards/small.ts'
import { usePlayer } from '../../cards/world.ts'
import type { Screen, ScreenProps } from './screen.ts'

/** What people always ask, in the order in which the server knows them (Well.Answers in Small/Words.cs). */
const QUESTIONS = ['Will I ever be rich?', 'Does anybody love me?', 'What\u2019s for supper?', 'Where did I leave my keys?', 'Should I do it?', 'What\u2019s wrong with my deck?', 'What will the weather do?', 'Who ate the cake?']
const AFTER = ['The well will say no more about it.', 'You nod slowly, as if that helped.', 'It has never been wrong. It has never been clear, either.', 'A frog says, \u201cClassic.\u201d', 'You had been afraid it would say that.', 'Somewhere far down, something chuckles.']

/** Water, a long way down, in large pixels: rings spread from the middle when a coin goes in. */
function Water({ stirred }: { stirred: number }) {
  const canvas = useRef<HTMLCanvasElement>(null), since = useRef(-9)
  useEffect(() => { if (stirred) since.current = performance.now() / 1000 }, [stirred])
  useEffect(() => {
    const g = canvas.current!.getContext('2d')!, n = 72
    const draw = () => {
      const t = performance.now() / 1000, age = t - since.current
      for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
        const u = (x + 0.5 - n / 2) / (n / 2), v = (y + 0.5 - n / 2) / (n / 2), d = Math.hypot(u, v)
        if (d > 1) { g.clearRect(x, y, 1, 1); continue }
        if (d > 0.78) { const stone = (Math.floor((Math.atan2(v, u) / 6.283 + 1) * 22 + (d > 0.89 ? 0.5 : 0)) * 7) % 5, edge = d < 0.81; g.fillStyle = edge ? '#0d1420' : ['#6d6878', '#7c7687', '#605b6b', '#75707f', '#686273'][stone]; g.fillRect(x, y, 1, 1); continue }
        let wave = Math.sin(d * 13 - t * 1.6) * 0.18 + Math.sin(u * 7 + t) * 0.12
        if (age < 3.2) wave += Math.sin((d - age * 0.42) * 26) * Math.exp(-(((d - age * 0.42) / 0.16) ** 2)) * (1.5 - age * 0.4)
        const level = Math.max(0, Math.min(4, Math.round(2 + wave * 2 - d * 0.8)))
        g.fillStyle = ['#0b1830', '#10264a', '#173763', '#28548a', '#7fc4e8'][level]
        g.fillRect(x, y, 1, 1)
      }
    }
    draw()
    const i = setInterval(draw, 70)
    return () => clearInterval(i)
  }, [])
  return <canvas ref={canvas} width={72} height={72} aria-hidden="true" />
}

function WellScreen({ onClose, game }: ScreenProps) {
  const { pool } = useCards(), player = usePlayer(), coins = player?.coins ?? 0
  const [words, setWords] = useState(''), [answer, setAnswer] = useState<{ card: string; kept: boolean; n: number } | null>(null), [asked, setAsked] = useState<string | null>(null), [stirred, setStirred] = useState(0), [trouble, setTrouble] = useState<string | null>(null), busy = asked !== null && !answer
  const ask = async (n: number | null, text: string) => {
    setAsked(text); setAnswer(null); setTrouble(null); setStirred(s => s + 1)
    game.sim.happen('coindrop', game.sim.player)
    try {
      const [a] = await Promise.all([small.well(n, text), new Promise(f => setTimeout(f, 1500))])
      setAnswer({ ...a, n: Date.now() })
      game.sim.happen('welled', game.sim.player)
    } catch (e) { setTrouble((e as Error).message); setAsked(null) }
  }
  const card = answer && pool?.byName.get(answer.card)
  return (
    <div className="sheet well" role="dialog" aria-label="The well">
      <header><h2>The well</h2><span className="quiet">Ask the well a question and throw in a coin. It answers with the name of a card.</span><span className="grow" /><Coins n={coins} /><button className="close" onClick={onClose}>Step back</button></header>
      <div className="down">
        <div className="shaft">
          <Water stirred={stirred} />
          {card ? <div className="risen" key={answer.n}><PixelCard card={card} width={210} /></div> : null}
          {busy ? <p className="deep">…</p> : null}
        </div>
        <div className="asks">
          <h3>{trouble ?? (asked ? `\u201c${asked}\u201d` : 'You lean over the edge. The well is waiting for your question.')}</h3>
          <p className="echo" aria-live="polite">{answer ? <><b>{answer.card}</b><i>{answer.card.toLowerCase()}</i><small>{answer.card.toLowerCase().split(' ').pop()}</small></> : null}</p>
          <p className="quiet">{answer ? answer.kept ? 'Then the well throws you that very card! It\u2019s a little damp, and it\u2019s yours to keep.' : AFTER[answer.n % AFTER.length] : busy ? 'The coin is still falling.' : '\u00a0'}</p>
          <div className="choices">{QUESTIONS.map((q, i) => <button key={q} disabled={busy || coins < 1} onClick={() => void ask(i, q)}>{q}</button>)}</div>
          <div className="own"><input maxLength={90} value={words} placeholder="Or whatever you like" onChange={e => setWords(e.target.value)} onKeyDown={e => { if (e.key !== 'Escape') e.stopPropagation(); if (e.key === 'Enter' && words.trim() && !busy && coins) { void ask(null, words.trim()); setWords('') } }} /><button className="go" disabled={busy || !words.trim() || coins < 1} onClick={() => { void ask(null, words.trim()); setWords('') }}>Ask for <Coins n={1} /></button></div>
        </div>
      </div>
    </div>
  )
}

/** The well in every town, which answers in the names of cards. */
export const well: Screen = { name: 'well', component: WellScreen }
