import { type CSSProperties, useState } from 'react'
import { milestone, percent, sum, tallyOf } from '../books/complete.ts'
import { usePlayer } from './world.ts'
import './cheer.css'

// What is made of a card that was missing: paper flies, and one sees how much fuller its set is now.

const PAPER = ['#ffd98a', '#7dff7a', '#ff8fd0', '#8fd0ff', '#fff3cf']
/** Scraps of paper that burst from the middle of whatever this lies in: the rarer the card, the more. */
export function Confetti({ rarity }: { rarity: number }) {
  const [scraps] = useState(() => Array.from({ length: [16, 26, 54, 80][rarity] ?? 16 }, (_, i) => {
    const way = Math.random() * Math.PI * 2, far = 70 + Math.random() * (90 + rarity * 55)
    return { '--x': `${Math.round(Math.cos(way) * far)}px`, '--y': `${Math.round(Math.sin(way) * far * 0.8 - 50)}px`, '--turn': `${Math.round(Math.random() * 900 - 450)}deg`, '--paper': PAPER[i % PAPER.length], animationDelay: `${Math.round(Math.random() * 130)}ms` } as CSSProperties
  }))
  return <span className="confetti" aria-hidden="true">{scraps.map((s, i) => <i key={i} style={s} />)}</span>
}

/** How much of a set the player has now that a card of it has come (or several of them): the bar, with what is new of it, the numbers, and a word if there is something to cheer. */
export function Fuller({ set, came = 1 }: { set: string; came?: number }) {
  const t = tallyOf(usePlayer(), set)
  if (!t || came < 1) return null
  const have = sum(t.have), of = sum(t.of), cheer = milestone(t, came)
  return (
    <span className="fuller">
      <span className="bar" aria-hidden="true"><i style={{ width: `${((have - came) / of) * 100}%` }} /><i className="new" style={{ width: `max(3px, ${(came / of) * 100}%)` }} /></span>
      <span className="says">{t.name}: {have} of {of} cards, {percent(have, of)}%</span>
      {cheer ? <strong>{cheer}</strong> : null}
    </span>
  )
}
