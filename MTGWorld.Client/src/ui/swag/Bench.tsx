import { useCallback, useEffect, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { type Copy, type Player, usePlayer, world } from '../../cards/world.ts'
import type { ScreenProps } from '../screens/screen.ts'
import './swag.css'

interface BenchView { mends: { copy: number; card: string; grade: string; coins: number }[]; copyings: { card: string; coins: number }[]; made: number; craft: number }
/** How one's own work looks to the smith, by how practiced the hand is. */
const HAND = ['You hold the brush like a spoon. They’ll come out looking like yours.', 'Better. From across a room, in the evening.', 'I couldn’t tell. I could, but I’d have to want to.']
const CAME = ['Well. It’s a card. I’d keep it away from anybody with eyes.', 'That would do, if nobody holds it up.', 'Hm. Which of these two did you bring in?']

/** At the smith's: on one side of the bench cards are pressed flat; on the other, by candlelight, some are made. */
export default function Bench({ onClose }: ScreenProps) {
  const player = usePlayer(), { pool } = useCards(), [bench, setBench] = useState<BenchView | null>(null), [side, setSide] = useState<'mend' | 'forge'>('mend'), [pick, setPick] = useState<string | number | null>(null)
  const [says, setSays] = useState('Cards? I do horseshoes. But flat is flat. Put them there, and don’t breathe on the iron.'), [busy, setBusy] = useState(false), [made, setMade] = useState<Copy | null>(null), [flat, setFlat] = useState<{ card: string; copy?: Copy } | null>(null)
  const look = useCallback(() => world.ask<BenchView>('/things/bench').then(setBench, e => setSays((e as Error).message)), [])
  useEffect(() => { void look() }, [look])
  const copyOf = (id: number) => player?.cards.flatMap(c => c.copies).find(c => c.id === id)
  const mend = bench?.mends.find(m => m.copy === pick), copying = bench?.copyings.find(c => c.card === pick), name = mend?.card ?? copying?.card, card = name ? pool?.byName.get(name) : undefined, pressed = !card && flat ? pool?.byName.get(flat.card) : undefined
  const go = async () => {
    if (busy) return
    setBusy(true); setMade(null)
    try {
      if (mend) { const p = await world.ask<Player>('/things/mend', { copy: mend.copy }); world.has(p); setFlat({ card: mend.card, copy: p.cards.find(c => c.name === mend.card)?.copies.find(c => c.id === mend.copy) }); setPick(null); setSays('There. Not new. But it can look people in the eye again.') }
      else if (copying) {
        const f = await world.ask<{ copy: number | null; card: string; craft: number; player: Player }>('/things/forge', { card: copying.card })
        world.has(f.player); setMade(f.player.cards.find(c => c.name === f.card)?.copies.find(c => c.id === f.copy) ?? null); setSays(f.copy ? CAME[f.craft] : 'That’s glue, mostly. It happens. Paper’s gone, though.')
      }
      await look()
    } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  const price = mend?.coins ?? copying?.coins ?? 0, rows = side === 'mend' ? (bench?.mends ?? []).map(m => ({ id: m.copy as string | number, card: m.card, coins: m.coins, copy: copyOf(m.copy) })) : (bench?.copyings ?? []).map(c => ({ id: c.card as string | number, card: c.card, coins: c.coins, copy: player?.cards.find(x => x.name === c.card)?.copies.find(x => !x.stored) }))
  return (
    <div className={`sheet bench ${side}`} role="dialog" aria-label="The smith's bench">
      <header><h2>{side === 'mend' ? 'The bench' : 'The other end of the bench'}</h2><button aria-pressed={side === 'mend'} onClick={() => { setSide('mend'); setPick(null); setMade(null); setSays('Under the iron with it. Slowly. It’s only paper.') }}>Press a card flat</button><button aria-pressed={side === 'forge'} onClick={() => { setSide('forge'); setPick(null); setMade(null); setSays(HAND[bench?.craft ?? 0]) }}>Make one</button><span className="grow" /><Coins n={player?.coins ?? 0} /><button className="close" onClick={onClose}>Leave the bench</button></header>
      <div className="bench-body">
        <div className="goods">
          {rows.map(r => { const c = pool?.byName.get(r.card); return c ? <button key={r.id} className={`good${pick === r.id ? ' out' : ''}`} onClick={() => { setPick(r.id); setMade(null) }}><PixelCard card={c} width={128} copy={r.copy} /><span className="price"><Coins n={r.coins} /></span></button> : null })}
          {bench && !rows.length ? <p className="quiet">{side === 'mend' ? 'Nothing you carry needs it. Come back when somebody has been unkind.' : 'One needs a card to copy from.'}</p> : null}
        </div>
        <section className="held">
          <blockquote><b>The smith</b>{says}</blockquote>
          {card ? <PixelCard card={card} width={270} copy={made ?? (mend ? copyOf(mend.copy) : player?.cards.find(x => x.name === name)?.copies.find(x => !x.stored))} /> : pressed && side === 'mend' ? <PixelCard card={pressed} width={270} copy={flat!.copy} /> : null}
          {!card ? <p className="quiet">{side === 'mend' ? 'Pick a card to have it pressed.' : 'Pick one of yours to copy from. What it makes isn’t worth anything, but it plays. Those who are sharp-eyed may notice, and then it’s a matter for the Judge.'}</p> : null}
          {made ? <p>That one is yours. The one you made, that is.</p> : null}
          {mend ? <p className="quiet">It will come out {mend.grade.toLowerCase()}, without its marks.</p> : copying ? <p className="quiet">You have made {bench!.made}. {bench!.craft < 2 ? 'The hand gets surer with each.' : 'There is little left to learn.'}</p> : null}
          {card ? <button className="go" disabled={busy || price > (player?.coins ?? 0)} onClick={() => void go()}>{mend ? 'Press it' : 'Make one'} for <Coins n={price} /></button> : null}
        </section>
      </div>
    </div>
  )
}
