import { useEffect, useMemo, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { usePlayer } from '../../cards/world.ts'
import { changeOf, type FormatChange } from '../../cup/api.ts'
import { fitOf, formatFor } from '../../cup/format.ts'
import { type Format, struck } from '../../cup/legal.ts'
import { CupMark } from '../../cup/Law.tsx'
import type { ScreenProps } from '../screens/screen.ts'
import { SET_NAMES } from '../../world/mobs.ts'
import { Names } from './Sign.tsx'
import './cup.css'

const list = (of: string[]) => (of.length < 2 ? of.join('') : `${of.slice(0, -1).join(', ')} and ${of.at(-1)}`)

/** What a new set has changed in the tournaments, and which of the player's cards and decks that touches. */
export default function RuleChange({ with: about, onClose, open }: ScreenProps) {
  const { since } = about as { since: number }, player = usePlayer(), released = player?.released ?? 0, { pool, values } = useCards()
  const [all, setAll] = useState<{ was: Format; is: Format; change: FormatChange | null } | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  useEffect(() => { Promise.all([formatFor(since), formatFor(released), changeOf(released, since)]).then(([was, is, change]) => setAll({ was, is, change }), e => setTrouble((e as Error).message)) }, [since, released])
  const hit = useMemo(() => (all && player ? struck(all.was, all.is, player.cards.map(c => c.name), player.decks, fitOf(player)) : null), [all, player])
  if (!all || !hit || !pool) return <div className="sheet rule-change"><p className="trouble">{trouble ?? 'Unrolling the notice\u2026'}</p></div>
  const { is, change } = all, latest = SET_NAMES[released], dear = [...hit.out].sort((a, b) => (values?.get(b)?.price ?? 0) - (values?.get(a)?.price ?? 0)), SHOWN = 12
  return (
    <div className="sheet rule-change" role="dialog" aria-label="New tournament rules">
      <div className="notice">
        <h2><CupMark /> New tournament rules</h2>
        <p>{latest} is out. Tournaments are now played by the rules of <b>{is.name}</b>. Your cards and decks are as good as ever on the road; this is only about tournaments.</p>
        {change?.left.length ? <p><b>Not allowed any more:</b> cards that were only in {list(change.left.map(s => s.name))}.</p> : null}
        {change?.banned.length ? <div className="line"><b>Banned now:</b> <Names of={change.banned} pool={pool} /></div> : null}
        {change?.restricted.length ? <div className="line"><b>Only one of each now:</b> <Names of={change.restricted} pool={pool} /></div> : null}
        <h3>Your decks</h3>
        {hit.decks.length ? <ul>{hit.decks.map(d => <li key={d.id}><CupMark not /><b>{d.name}</b> was legal, and isn’t now: {d.troubles.join(', ')}.</li>)}</ul> : <p>{hit.still ? 'Those that were legal still are.' : 'None of them was legal in tournaments before, so nothing changes for them.'}</p>}
        <h3>Your cards</h3>
        {dear.length || hit.one.length ? (
          <>
            {dear.length ? <><p>{dear.length === 1 ? 'One of your cards' : `${dear.length} of your cards`} can’t be played in tournaments any more{dear.length > SHOWN ? ', among them' : ''}:</p>
              <div className="struck" ref={evenly}>{dear.slice(0, SHOWN).map(name => { const card = pool.byName.get(name); return card ? <span key={name} className="ware"><PixelCard card={card} width={104} /></span> : null })}</div></> : null}
            {hit.one.length ? <div className="line">Of these a tournament deck may have only one: <Names of={hit.one} pool={pool} /></div> : null}
          </>
        ) : <p>None of them is affected.</p>}
        <div className="row">{hit.decks.length ? <button onClick={() => open('decks')}>Look at the decks</button> : null}<button className="go" autoFocus onClick={onClose}>Alright</button></div>
      </div>
      <Huge />
    </div>
  )
}
