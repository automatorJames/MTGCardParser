import { useEffect, useRef, useState } from 'react'
import { Coins } from '../../cards/PixelCard.tsx'
import { type Bounties, CLOSE, type Held } from '../../world/systems/bounties.ts'
import type { WidgetProps } from '../widgets/index.ts'
import { bountiesOf, type Pay, payOf, since, toldPay } from './api.ts'
import { Edge } from '../Edge.tsx'
import './bounties.css'

const NONE: readonly Held[] = []
const FOLDED = 'bounties-folded'

/** What the player is after, small and out of the way over the map; and what a duel has paid, for a moment. It also tells the simulation what is held. */
export function Tracker({ game, player }: WidgetProps) {
  const { sim } = game, sought = sim.system<Bounties>('bounties'), mine = bountiesOf(player), pay = payOf(player), held = mine?.held ?? NONE
  const [folded, setFolded] = useState(() => localStorage.getItem(FOLDED) === 'yes')
  useEffect(() => { if (mine) sought.hold(sim, mine.held) }, [mine, sim, sought])
  useEffect(() => { if (pay?.fared) sought.fared(sim, pay.fared) }, [pay, sim, sought])
  const open = (screen: string) => { if (!sim.encounter) sim.wants.push({ kind: 'open', screen }) }
  const paid = usePaid(pay)
  const picks = pay?.picks.length ?? 0
  return (
    <>
      {paid ? <Edge side="top"><p className="wages news" key={paid.id} role="status"><Coins n={paid.coins} /> for beating {paid.foe}{paid.first ? ', the first you have beaten' : ''}</p></Edge> : null}
      {held.length || picks ? (
        <Edge side="right"><aside className={`tracker${folded ? ' folded' : ''}`} aria-label="Bounties">
          <button className="fold" aria-expanded={!folded} onClick={e => { e.currentTarget.blur(); localStorage.setItem(FOLDED, folded ? 'no' : 'yes'); setFolded(!folded) }}><i aria-hidden="true" />{held.length ? 'Bounties' : 'Yours to pick'}{folded ? <span>{[held.length || null, held.some(h => h.ready) ? 'one is done' : null, picks ? 'a card is waiting' : null].filter(Boolean).join(', ')}</span> : null}</button>
          {folded ? null : <ul>
            {picks ? <li><button className="ready" onClick={e => { e.currentTarget.blur(); open('pick') }}><b>Pick a card</b><span>One of three, for beating {pay!.picks.at(-1)!.foe}</span></button></li> : null}
            {held.map(h => <li key={h.id}><button className={h.ready ? 'ready' : undefined} title={h.bounty.notice} onClick={e => { e.currentTarget.blur(); open('bounties') }}><b>{h.bounty.name}</b><Way of={h} sought={sought} game={game} /></button></li>)}
          </ul>}
        </aside></Edge>
      ) : null}
    </>
  )
}

/** How far and which way, until one is so close that it is for the player to look about. */
function Way({ of: h, sought, game: { sim } }: { of: Held; sought: Bounties; game: WidgetProps['game'] }) {
  const b = h.bounty
  if (h.ready) return <span>{b.kind === 'collect' ? 'Hand them over at any notice board' : 'Done! Any notice board pays'}</span>
  if (b.kind === 'collect') return <span>{Math.min(h.fits?.length ?? 0, b.wants.count)} of {b.wants.count} cards</span>
  const way = sought.leadTo(sim, h.id), inside = sought.spotOf(h.id)?.inside ?? '', deeper = inside.startsWith(sim.where) && inside !== sim.where
  if (!way) return null
  if (way.here || way.far < CLOSE) return <span>{way.here ? 'It\u2019s here somewhere' : !inside ? 'Somewhere about here' : inside.includes('/door/') ? (deeper && sim.where ? 'In one of the cottages here' : 'In a cottage in this town') : 'Down there'}</span>
  return <span><i className="way-arrow" style={{ transform: `rotate(${way.way}rad)` }} aria-hidden="true" />{Math.round(way.far)} paces{b.kind === 'hunt' ? <em> · {b.creature}</em> : null}</span>
}

/** The pay for the last duel, for as long as it is news. What was told at the end of the duel isn't told again, and a pick that was put off then waits at the edge: nothing opens over the world by itself. */
function usePaid(pay: Pay | undefined): Pay['last'] {
  const known = useRef<number | null>(null), [news, setNews] = useState<Pay['last']>(null)
  useEffect(() => {
    if (!pay) return
    const id = pay.last?.id ?? 0, first = known.current === null
    if (known.current === id) return
    known.current = id
    if ((!first || since.won) && !toldPay.has(id)) setNews(pay.last)
  }, [pay])
  useEffect(() => { if (!news) return; const t = setTimeout(() => setNews(null), 5200); return () => clearTimeout(t) }, [news])
  return news
}
