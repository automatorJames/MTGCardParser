import { useEffect, useState } from 'react'
import { useDuel, useNextCards } from '@duel/duel'
import type { Things } from './copies/Worn.tsx'
import { GUARDIANS } from '../world/guardians/index.ts'
import { LODGERS } from '../world/guardians/lodgers.ts'
import { bountiesOf, payOf, toldPay } from '../ui/bounties/api.ts'
import { Three } from '../ui/bounties/Three.tsx'
import { mended, told, wronged } from '../ui/widgets/things.tsx'
import { Confetti, Fuller } from './Cheer.tsx'
import { useCards } from './hooks.ts'
import { need } from './lacks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { ask, type Copy, current, type Duel, mine, type Outcome, type Player } from './world.ts'
import { how } from './ending.ts'
import './ending.css'

/** What the duel came to: the outcome, and what the player has now, which the rest of the game only hears of once they have got up. */
export interface Came extends Outcome { player: Player }
const saltOf = (p: Player | null) => (p?.parts?.things as Things | undefined)?.salt ?? null

/**
 * The end of a duel for an ante, told at the table: the one card that changed hands, the coins there were for
 * it, the pick of another card if it was the first such creature beaten, and what a sore one did besides. All that comes of a duel is told here, so that nothing
 * opens over the world once the player is back in it. Enter gets up, unless there is a card to pick: then picking it is the only way up.
 */
export function Ending({ duel, exit, onTold, onLook, onLeave }: { duel: Duel; exit: string; onTold: (came: Came) => void; onLook: () => void; onLeave: (take?: { pick: number; name: string }) => void }) {
  const view = useDuel(s => s.view), winner = useDuel(s => s.status?.games.at(-1)?.winnerSeat ?? null), turns = useDuel(s => s.status?.games.at(-1)?.turns ?? 0), // (Whoever loses has a line in the log that says to what. Giving up leaves none.)
    gaveUp = useDuel(s => !s.log.some(l => /^You lost \(/.test(l.text)))
  const won = winner === null ? null : winner === 0, [came, setCame] = useState<Came | null>(null), [failed, setFailed] = useState(false), { pool, values } = useCards()
  const [before] = useState(current), [leaving, setLeaving] = useState(false), next = useNextCards(112)
  // The duel is settled as it ends; asked again as one gets up, it answers the same.
  useEffect(() => {
    let here = true
    // (Settled, the duel is closed: what would have been drawn next is asked for before that, but nothing waits long for it.)
    Promise.race([next.fetchNow(), new Promise<void>(f => setTimeout(f, 2000))]).then(() => ask<Came>(mine(`/duels/${duel.id}/leave`), 'POST').then(c => { if (here) { const salt = saltOf(c.player); if (salt && salt.at !== saltOf(current())?.at) told.add(salt.at); const last = payOf(c.player)?.last; if (last) toldPay.add(last.id); setCame(c); onTold(c) } }, () => { if (here) setFailed(true) }))
    return () => { here = false }
  }, [duel.id]) // eslint-disable-line react-hooks/exhaustive-deps

  const foe = `${duel.foe[0].toUpperCase()}${duel.foe.slice(1)}`, guardian = won === false ? [...GUARDIANS, ...LODGERS].find(g => g.name === duel.foe) : undefined
  const [line] = useState(() => guardian?.lines.win[Math.floor(Math.random() * guardian.lines.win.length)])
  const card = (name: string, copy?: Copy) => { const c = pool?.byName.get(name); return c ? <PixelCard card={c} width={room} copy={copy} /> : null }
  const copyOf = (p: Player | null, name: string, id?: number | null) => p?.cards.find(c => c.name === name)?.copies.find(c => c.id === id)
  const salt = came && saltOf(came.player), sore = salt && salt.at !== saltOf(before)?.at ? salt : null, coins = came && before ? came.player.coins - before.coins : 0
  // Only the card that changed hands is shown, large: the one won or the one lost. There is none if nobody won, or if it was a basic land.
  const pay = payOf(came?.player ?? null), pick = came?.won && pay?.last?.first ? pay.picks.findLast(p => p.creature === pay.last!.creature) : undefined
  const done = bountiesOf(came?.player ?? null)?.held.find(h => h.ready && !bountiesOf(before)?.held.some(b => b.id === h.id && b.ready))?.bounty
  const fresh = came?.won && came.card ? came.player.cards.find(c => c.name === came.card)?.copies.reduce((a, b) => (a.id > b.id ? a : b)) : undefined
  // One they didn't have, of that set, is cheered; and so is one out of the pocket of whoever was beaten.
  const isNew = !!fresh && !!came?.card && !!need(before, came.card, fresh.set), rarity = came?.card ? Math.min(3, values?.get(came.card)?.rarity ?? 0) : 0
  const pocket = came?.player.parts?.pocket as { ante: number; card: string; set: string; copy: number } | null | undefined, dropped = came?.won && pocket && pocket.ante === duel.id && pocket.copy !== (before?.parts?.pocket as typeof pocket)?.copy ? pocket : null
  // As large as there is room for, with nothing to scroll.
  const room = Math.round(Math.max(130, Math.min(270, (innerHeight * 0.96 - 262 - (sore ? 150 : 0) - (dropped ? 122 : 0) - (isNew || dropped ? 62 : 0) - (done ? 28 : 0) - (line ? 34 : 0) - (next.drawn ? 186 : 0)) / 1.4))), small = Math.round(Math.min(room, 210, (Math.min(1080, innerWidth * 0.94) - room - 150) / 3))
  return (
    <div className={`modal settled${won === null ? '' : won ? ' won' : ' lost'}${pick ? ' picking' : ''}`} role="dialog" aria-label="The end of the duel">
      <h2>{won === null ? 'Nobody won' : won ? 'You won' : `${foe} won`}</h2>
      <p className="how">{gaveUp && won === false ? `You gave up${turns ? ` on turn ${turns}` : ''}.` : how(won, foe, turns, view)}</p>
      {line && <blockquote>“{line}”</blockquote>}
      {/* The room for it is there from the first: only what has to be asked for comes a moment later. */}
      <div className="what">
        <div className="came">
        {won === null || duel.fun ? <p>{duel.fun ? 'It was just for fun, so nobody loses a card.' : 'You both keep your cards.'}</p> : !came ? <p style={{ minHeight: failed ? undefined : room * 1.4 + 40 }}>{failed ? 'The game’s server isn’t answering. The result of the duel is kept.' : '\u00a0'}</p>
          : came.won ? came.card ? <><div className={`changed won${isNew ? ` fresh r${rarity}` : ''}`}>{card(came.card, fresh)}{isNew ? <Confetti rarity={rarity} /> : null}</div><p>You won <b>{came.card}</b> from {duel.foe.replace(/^The /, 'the ')}. {isNew ? <strong className="brand-new">New in your album!</strong> : 'It is in your album now.'}</p></> : <p>{foe} had staked only a {duel.theirs}. Basic lands are free in every card shop, so there is no card to win.</p>
          : came.card ? <><div className="changed lost">{card(came.card, copyOf(before, came.card, duel.copy))}</div><p>You lost your <b>{came.card}</b> to {duel.foe.replace(/^The /, 'the ')}.</p></> : <p>You had staked only your {duel.yours}, and you keep it.</p>}
        {dropped ? <div className="dropped">{pool?.byName.get(dropped.card) ? <PixelCard card={pool.byName.get(dropped.card)!} width={74} copy={copyOf(came!.player, dropped.card, dropped.copy)} /> : null}<p>{foe} also dropped a card out of its pocket: <b>{dropped.card}</b>. <strong className="brand-new">New in your album!</strong></p></div> : null}
        {isNew && fresh ? <Fuller set={fresh.set} came={dropped?.set === fresh.set ? 2 : 1} /> : dropped ? <Fuller set={dropped.set} /> : null}
        {coins > 0 && !duel.fun ? <p>You {came!.card ? 'also ' : ''}won <Coins n={coins} />.</p> : null}
        </div>
        {pick ? <div className="first"><p>You beat {pick.foe} for the first time. Pick one more of its cards:</p><Three cards={pick.cards} width={small} onTake={name => onLeave({ pick: pick.id, name })} /></div> : null}
      </div>
      {next.cards}
      {done ? <p className="how">The bounty “{done.name}” is done. Any town’s notice board pays you for it.</p> : null}
      {sore ? <div className="sore">{pool?.byName.get(sore.card) ? <PixelCard card={pool.byName.get(sore.card)!} width={84} copy={copyOf(came!.player, sore.card, sore.copy)} /> : null}<p>{wronged(sore)} {mended(sore)}</p></div> : null}
      <div className="modal-buttons">
        {next.button}
        <button onClick={onLook}>Look at the board</button>
{/* With the server slow there is still something to wait for, and it says so. */}
        {pick ? null : <button className="primary" autoFocus disabled={leaving} onClick={() => { setLeaving(true); onLeave() }}>{leaving ? 'One moment…' : exit}</button>}
      </div>
    </div>
  )
}
