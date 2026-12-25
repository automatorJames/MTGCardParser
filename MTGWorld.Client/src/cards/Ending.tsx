import { useEffect, useState } from 'react'
import { useDuel } from '@duel/duel'
import type { Things } from './copies/Worn.tsx'
import { GUARDIANS } from '../world/guardians/index.ts'
import { mended, told, wronged } from '../ui/widgets/things.tsx'
import { useCards } from './hooks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { ask, type Copy, current, type Duel, mine, type Outcome, type Player } from './world.ts'
import { how } from './ending.ts'
import './ending.css'

/** What the duel came to: the outcome, and what the player has now, which the rest of the game only hears of once they have got up. */
interface Came extends Outcome { player: Player }
const saltOf = (p: Player | null) => (p?.parts?.things as Things | undefined)?.salt ?? null

/**
 * The end of a duel for an ante, told at the table: the two cards that lay there, one of them changing hands, the coins there were for
 * it, and what a sore one did besides. Everything is there at once, and Enter gets up.
 */
export function Ending({ duel, exit, onTold, onLook, onLeave }: { duel: Duel; exit: string; onTold: () => void; onLook: () => void; onLeave: () => void }) {
  const view = useDuel(s => s.view), winner = useDuel(s => s.status?.games.at(-1)?.winnerSeat ?? null), turns = useDuel(s => s.status?.games.at(-1)?.turns ?? 0), // (Whoever loses has a line in the log that says to what. Giving up leaves none.)
    gaveUp = useDuel(s => !s.log.some(l => /^You lost \(/.test(l.text)))
  const won = winner === null ? null : winner === 0, [came, setCame] = useState<Came | null>(null), [failed, setFailed] = useState(false), { pool } = useCards()
  // The duel is settled as it ends; asked again as one gets up, it answers the same.
  useEffect(() => {
    let here = true
    ask<Came>(mine(`/duels/${duel.id}/leave`), 'POST').then(c => { if (here) { const salt = saltOf(c.player); if (salt && salt.at !== saltOf(current())?.at) told.add(salt.at); setCame(c); onTold() } }, () => { if (here) setFailed(true) })
    return () => { here = false }
  }, [duel.id]) // eslint-disable-line react-hooks/exhaustive-deps

  const foe = `${duel.foe[0].toUpperCase()}${duel.foe.slice(1)}`, guardian = won === false ? GUARDIANS.find(g => g.name === duel.foe) : undefined
  const [line] = useState(() => guardian?.lines.win[Math.floor(Math.random() * guardian.lines.win.length)])
  const card = (name: string, copy?: Copy) => { const c = pool?.byName.get(name); return c ? <PixelCard card={c} width={150} copy={copy} /> : null }
  const before = current(), copyOf = (p: Player | null, name: string, id?: number | null) => p?.cards.find(c => c.name === name)?.copies.find(c => c.id === id)
  const salt = came && saltOf(came.player), sore = salt && salt.at !== saltOf(before)?.at ? salt : null, coins = came && before ? came.player.coins - before.coins : 0
  // Whichever changed hands crosses the table; a basic land isn't worth reaching for.
  const goes = came?.won === undefined || came.won === null || !came.card ? '' : came.won ? ' comes' : ' goes'
  const fresh = came?.won && came.card ? came.player.cards.find(c => c.name === came.card)?.copies.reduce((a, b) => (a.id > b.id ? a : b)) : undefined
  return (
    <div className={`modal settled${won === null ? '' : won ? ' won' : ' lost'}`} role="dialog" aria-label="The end of the duel">
      <h2>{won === null ? 'Nobody won' : won ? 'You won' : `${foe} won`}</h2>
      <p className="how">{gaveUp && won === false ? `You gave up${turns ? ` on turn ${turns}` : ''}.` : how(won, foe, turns, view)}</p>
      {line && <blockquote>“{line}”</blockquote>}
      <div className={`ante-pile${goes}`}>
        <figure className="theirs"><div>{card(duel.theirs, fresh)}</div></figure>
        <figure className="yours"><div>{card(duel.yours, copyOf(before, duel.yours, duel.copy))}</div></figure>
      </div>
      {/* The words stand still from the first: only what has to be asked for comes a moment later. */}
      <div className="what">
        {won === null ? <p>You both keep your cards.</p> : !came ? <p>{failed ? 'The game’s server isn’t answering. What the duel came to is kept.' : '\u00a0'}</p>
          : came.won ? <p>{came.card ? <><b>{came.card}</b> is yours, and your {duel.yours} comes back to you.</> : <>They had only {duel.theirs} to lose. Those are free anywhere.</>}{coins > 0 ? <> There is a purse of <Coins n={coins} /> in it too.</> : null}</p>
          : <p>{came.card ? <>{foe} keeps your <b>{came.card}</b>.</> : <>{foe} looks at your {duel.yours}, and lets you keep it.</>}</p>}
        {sore ? <div className="sore">{pool?.byName.get(sore.card) ? <PixelCard card={pool.byName.get(sore.card)!} width={84} copy={copyOf(came!.player, sore.card, sore.copy)} /> : null}<p>{wronged(sore)} {mended(sore)}</p></div> : null}
      </div>
      <div className="modal-buttons">
        <button onClick={onLook}>Look at the board</button>
        <button className="primary" autoFocus onClick={onLeave}>{exit}</button>
      </div>
    </div>
  )
}
