import { useMemo, useState } from 'react'
import { useCards, useEscape, useWindow } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { FREE, type Player, usePlayer } from '../../cards/world.ts'
import { evening, type Word } from '../../world/first/family.ts'
import { doing, gearOf, ownedGear } from '../../world/gear/goods.ts'
import { firstOf } from '../../world/systems/first.ts'
import { Doing, GearPicture } from '../gear/parts.tsx'
import type { ScreenProps } from '../screens/screen.ts'
import { Portrait } from '../shop/Keeper.tsx'
import './first.css'

/** The loose cards that came with the deck: as the server said when the game was begun, or, with the page opened anew since, those that aren't in the deck. */
function loose(player: Player | null): string[] {
  if (player?.extras) return player.extras
  const main = new Map(player?.decks[0]?.main.map(e => [e.name, e.count]))
  return player?.cards.flatMap(c => Array.from({ length: Math.max(0, c.count - (main.get(c.name) ?? 0)) }, () => c.name)) ?? []
}

/** The evening a new game begins with: the player's parents tell what goes on out there, and hand over the deck, the loose cards and the heirloom. */
export function Family({ onClose, game: { sim } }: ScreenProps) {
  const player = usePlayer(), [at, setAt] = useState(0), [dark, setDark] = useState(false)
  const starter = player && gearOf(ownedGear(player).find(o => o.how === 'starter')?.key ?? ''), words = useMemo(() => evening(sim.color, starter ? { name: starter.name, does: doing(starter.does).map(d => d.text).join(' ') } : null), [sim, starter])
  const word = words[at], last = at === words.length - 1
  const bed = () => {
    if (dark) return
    setDark(true)
    setTimeout(() => { firstOf(sim).heard(sim); onClose() }, 1700)
  }
  const next = () => { if (last) bed(); else setAt(at + 1) }
  useEscape(() => {})
  if (dark) return <div className="nighttime" aria-live="polite">Z z z</div>
  return (
    <div className="family" role="dialog" aria-label="At home">
      <Handed gives={word.gives} player={player} gear={starter?.key} />
      <div className="said-by">
        {(['father', 'mother'] as const).map(who => <div key={who} className={`parent ${who}${word.who === who ? ' speaks' : ''}`}><Portrait look={who} region={sim.color} k={4} /></div>)}
        <blockquote key={at}><b>{word.who === 'father' ? 'Father' : 'Mother'}</b><span>{word.says}</span></blockquote>
      </div>
      <div className="row"><button className="skip" onClick={bed}>Skip this</button><button className="go" key={at} autoFocus onClick={next}>{last ? 'Go to bed' : word.gives ? 'Thank you!' : 'Go on'}</button></div>
    </div>
  )
}

/** What is handed over along with what is said. */
function Handed({ gives, player, gear }: { gives: Word['gives']; player: Player | null; gear?: string }) {
  const { pool, values } = useCards(), { h } = useWindow(), deck = player?.decks[0], piece = gear ? gearOf(gear) : undefined
  // Two rows of them, and the words above and below, in a low window too.
  const low = Math.max(70, Math.floor(((h - 420) / 2 - 10) * 63 / 88))
  const show = (name: string, n: number, i: number, wide: number) => { const card = pool?.byName.get(name); return <div key={`${name}/${i}`} style={{ animationDelay: `${i * 45}ms` }}>{card ? <PixelCard card={card} width={Math.min(wide, low)} /> : null}{n > 1 ? <span className="times">×{n}</span> : null}</div> }
  if (gives === 'deck' && deck) {
    const lands = deck.main.filter(e => FREE.has(e.name))
    return <div className="handed"><h2>{deck.name}</h2><div className="dealt" ref={evenly}>{deck.main.filter(e => !FREE.has(e.name)).map((e, i) => show(e.name, e.count, i, 108))}</div><p>With {lands.map(e => `${e.count} ${e.name}`).join(' and ')}, that makes a deck of {deck.main.reduce((n, e) => n + e.count, 0)}.</p></div>
  }
  if (gives === 'extras' && player) {
    const cards = loose(player).map(name => ({ name, rarity: values?.get(name)?.rarity ?? 0 })).sort((a, b) => b.rarity - a.rarity)
    return <div className="handed"><h2>{cards.length} more cards</h2><div className="dealt" ref={evenly}>{cards.map((c, i) => show(c.name, 1, i, 122))}</div><p>You can put them in your deck under Decks, at the top of the screen.</p></div>
  }
  if (gives === 'heirloom' && piece) return <div className="handed heirloom"><GearPicture of={piece.key} k={7} /><h2>{piece.name}</h2><Doing of={piece} /><p>You are wearing it already. You can see it under Equipment, at the top of the screen.</p></div>
  return <div className="handed" />
}
