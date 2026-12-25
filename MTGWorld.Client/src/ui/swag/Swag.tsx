import { useMemo, useState } from 'react'
import { type From, SWAG, type SwagKind } from '../../art/swag/index.ts'
import { things } from '../../cards/copies/Worn.tsx'
import { useCards, useEscape } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { type Player, usePlayer, world } from '../../cards/world.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Pic } from './Pic.tsx'
import { carried, type Laid, laid, lay, owns, sleevesOn } from './swag.ts'
import './swag.css'

const KINDS: [SwagKind, string, string][] = [['mats', 'Playmats', 'Play on it'], ['backs', 'Card backs', 'Put it on the backs'], ['sleeves', 'Sleeves', 'Put your deck in them'], ['boxes', 'Deck boxes', 'Set it out'], ['dice', 'Dice', 'Set it out']]
/** Where one would have to go for a piece one hasn't got. */
const WHERE: Record<From, string> = { shop: 'Seen in a shop', guardian: 'Beat a guardian to win it', draft: 'For whoever wins a draft', set: 'Comes out with a set', night: 'Sold at the Night Market', bounty: 'Do bounties to win it' }

/** Everything one plays on, behind, in, out of and with, and the table laid with what one has chosen. */
export default function SwagScreen({ onClose }: ScreenProps) {
  const player = usePlayer(), { pool } = useCards(), [kind, setKind] = useState<SwagKind>('mats'), [on, setOn] = useState<Laid>(laid), [look, setLook] = useState<string | null>(null), [busy, setBusy] = useState(false), [says, setSays] = useState<string | null>(null)
  useEscape(onClose)
  const list = SWAG[kind], sleeve = sleevesOn(), used = kind === 'sleeves' ? sleeve : on[kind], had = things().swag.filter(s => s.kind === kind).length
  const seen = list.find(s => s.key === (look ?? used)) ?? list.find(s => owns(s.key)) ?? null, mine = !!seen && owns(seen.key) > 0
  // A few of the deck's own cards, laid out as they would be.
  const some = useMemo(() => [...carried().entries()].filter(([, c]) => c.length).slice(0, 40).sort((a, b) => b[1][0].worth - a[1][0].worth).slice(0, 4), [player])
  const use = async () => {
    if (!seen || busy) return
    if (kind !== 'sleeves') { const key = used === seen.key ? undefined : seen.key; lay(kind, key); setOn({ ...on, [kind]: key }); return }
    setBusy(true)
    try { world.has(await world.ask<Player>('/things/sleeve', { key: seen.key })); setSays('Every one of them, and not a bubble.') } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  return (
    <div className="sheet swag" role="dialog" aria-label="Your things">
      <header><h2>Your side of the table</h2><span className="quiet">Choose the mat, sleeves and dice you duel with. They change how it looks, not how it plays.</span><button className="close" onClick={onClose}>Close</button></header>
      <div className="swag-body">
        <section className="laid">
          <div className={`tabletop${on.mats ? '' : ' bare'}`}>
            {on.mats ? <Pic kind="mats" of={on.mats} width={860} /> : <p>A bare table. Card shops sell playmats.</p>}
            <div className="hand-laid">{some.map(([name, [copy]]) => { const card = pool?.byName.get(name); return card ? <PixelCard key={name} card={card} width={128} copy={copy} /> : null })}</div>
            <div className="beside">
              {on.dice ? <Pic kind="dice" of={on.dice} width={48} /> : null}
              {on.boxes ? <Pic kind="boxes" of={on.boxes} width={96} /> : null}
              <span className="library">{[0, 1, 2, 3, 4].map(i => <span key={i} style={{ left: -i * 1.5, top: -i * 2.5 }}>{sleeve ? <Pic kind="sleeves" of={sleeve} width={94} /> : on.backs ? <Pic kind="backs" of={on.backs} width={94} /> : <i className="plain-back" />}</span>)}</span>
            </div>
          </div>
          {seen ? (
            <div className="told">
              <div><h3>{seen.name}</h3><p>{seen.blurb}</p>{says ? <p className="quiet">{says}</p> : null}</div>
              {mine ? <button className="go" disabled={busy} onClick={() => void use()}>{used === seen.key && kind !== 'sleeves' ? 'Put it away' : KINDS.find(k => k[0] === kind)![2]}</button> : <p className="quiet">{WHERE[seen.from]}.</p>}
            </div>
          ) : <div className="told"><p className="quiet">Nothing here yet. Card shops sell these, and guardians give better ones when you beat them.</p></div>}
        </section>
        <section className="shelf">
          <nav>{KINDS.map(([k, name]) => <button key={k} aria-pressed={k === kind} onClick={() => { setKind(k); setLook(null); setSays(null) }}>{name}</button>)}</nav>
          <p className="quiet">{had} of {list.length}</p>
          <div className={`goods ${kind}`}>
            {[...list].sort((a, b) => Number(owns(b.key) > 0) - Number(owns(a.key) > 0)).map(s => {
              const n = owns(s.key)
              return (
                <button key={s.key} className={`good${n ? '' : ' unseen'}${seen === s ? ' out' : ''}`} onClick={() => setLook(s.key)} title={s.name}>
                  {n ? <Pic kind={kind} of={s.key} width={kind === 'mats' ? 162 : kind === 'boxes' || kind === 'dice' ? 72 : 88} /> : <span className="outline">?</span>}
                  {n > 1 ? <span className="times">×{n}</span> : null}{used === s.key ? <span className="in-use">in use</span> : null}
                </button>
              )
            })}
          </div>
        </section>
      </div>
    </div>
  )
}
