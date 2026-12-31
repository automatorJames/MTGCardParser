import { useCallback, useEffect, useMemo, useState } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { Mark } from '../../cards/Copies.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { usePlayer } from '../../cards/world.ts'
import type { Bounty } from '../../world/bounties/written.ts'
import { cardsOf, sinceThen } from '../../world/bounties/causes.ts'
import type { Bounties, Hanging as At, Held } from '../../world/systems/bounties.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { type Board as Notices, board, drop, hand, many, type Offer, take, useBounties } from './api.ts'
import './bounties.css'
import { Pic } from './Pic.tsx'
import { paysFor, Reward } from './Reward.tsx'

const KIND: Record<Bounty['kind'], string> = { hunt: 'Wanted', fetch: 'Lost', collect: 'Cards sought' }
const WHERE = { dungeon: 'Last seen in a dungeon', house: 'Left in somebody\u2019s cottage', wreck: 'Washed up by a wreck', courier: 'A courier has it, and runs', castle: 'Somewhere by a castle', open: 'Somewhere out of doors' } as const
/** Where to go for it: those with a cause in this world say so by name. */
const place = (b: Bounty) => b.place ?? (b.kind === 'fetch' ? WHERE[b.where] : null)
const task = (b: Bounty) => b.kind === 'hunt' ? `Beat ${b.name} in a duel` : b.kind === 'fetch' ? place(b)! : `Bring ${many(b.wants.count)}${'different' in b.wants && b.wants.different ? ' different' : ''} ${cardsOf(b.wants)}`

/** The notices of a town, or, without one, what the player holds; or the one notice that somebody in the street holds out. */
export function Board({ with: at, onClose, say, game }: ScreenProps) {
  const town = at as At | undefined, mine = useBounties(), { sim } = game, one = town?.only
  const [hanging, setHanging] = useState<Notices | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false)
  const [giving, setGiving] = useState<Held | null>(null), [paid, setPaid] = useState<{ held: Held; given?: number } | null>(null), [leaving, setLeaving] = useState<number | null>(null)
  const held = mine?.held ?? [], most = mine?.most ?? 3

  const read = useCallback(async () => { if (town) setHanging(await board(sim, town.town)) }, [town, sim])
  useEffect(() => { read().catch(e => setTrouble((e as Error).message)) }, [read])
  const go = async (what: () => Promise<unknown>) => {
    setBusy(true); setTrouble(null)
    try { await what() } catch (e) { setTrouble((e as Error).message) }
    setBusy(false)
  }
  const pay = (h: Held, copies?: number[], given?: number) => go(async () => { await hand(h.id, copies); sim.system<Bounties>('bounties').settled(sim, h); setGiving(null); setPaid({ held: h, given }) })

  return (
    <div className="sheet bounties" role="dialog" aria-label="Bounties">
      <header>
        <h2>{one ? town.who : town ? `The notice board of ${town.name}` : 'Your bounties'}</h2>
        {mine?.done && !one ? <span className="quiet">{mine.done} done so far</span> : null}
        <button className="close" onClick={onClose}>Close</button>
      </header>
      {trouble ? <p className="oops" role="alert">{trouble}</p> : null}
      {one ? (
        <div className="bounty-one">
          <p className="asks">“{town.says}”</p>
          {hanging?.offers.filter(o => o.key === one).map(o => <Notice key={o.key} of={o} n={1}>
            <span className="bounty-choice">
              <button className="go" autoFocus disabled={busy || held.length >= most} onClick={() => void go(async () => { await take(town.town, town.name, town.land, o.key); await read(); onClose(); say(o.bounty.kind === 'collect' ? 'They wave. Any notice board will take the cards.' : 'They wave. It\u2019s marked on your map.') })}>{held.length >= most ? 'Your hands are full' : o.bounty.kind === 'collect' ? 'I\u2019ll look out for some' : 'I\u2019ll see to it'}</button>
              <button onClick={onClose}>Not now</button>
            </span>
          </Notice>)}
          {hanging && !hanging.offers.some(o => o.key === one) ? <p>They look at it again. “No, that\u2019s all settled, as of just now. Never mind!”</p> : null}
          <p className="quiet">It hangs on the notice board too, until tonight.</p>
        </div>
      ) : paid ? <Paid {...paid} onDone={() => setPaid(null)} /> : giving ? <Hand held={giving} busy={busy} onGive={(c, worth) => void pay(giving, c, worth)} onBack={() => setGiving(null)} /> : (
        <div className="bounty-body">
          {town ? (
            <div className="cork">
              {hanging?.offers.map((o, i) => <Notice key={o.key} of={o} n={i}>
                <button className="go" disabled={busy || held.length >= most} title={held.length >= most ? `You hold ${many(most)} already` : undefined} onClick={() => void go(async () => { await take(town.town, town.name, town.land, o.key); await read() })}>{held.length >= most ? 'Your hands are full' : 'Take it'}</button>
              </Notice>)}
              {hanging && !hanging.offers.length ? <p className="bare">There are no bounties on the board now. There will be new ones in the morning.</p> : null}
            </div>
          ) : null}
          <section className={`bounty-held${town && held.some(h => h.ready) ? ' due' : ''}`} aria-label="What you hold">
            <h3>{held.length ? `You hold ${many(held.length)} ${held.length === 1 ? 'bounty' : 'bounties'}${held.length < most ? `, and there is room for ${many(most - held.length)} more` : ''}` : 'You hold no bounties'}</h3>
            {held.length ? <ul>
              {held.map(h => (
                <li key={h.id} className={h.ready ? 'ready' : undefined}>
                  <span className="pic"><Pic of={h.bounty} size={80} /></span>
                  <div>
                    <b>{h.bounty.name}{h.bounty.kind === 'hunt' ? <small>, {h.bounty.title}</small> : null}</b>
                    <p>{h.ready ? h.bounty.kind === 'collect' ? 'You have what they ask for.' : 'Done!' : h.bounty.kind === 'collect' ? `${Math.min(h.fits?.length ?? 0, h.bounty.wants.count)} of ${h.bounty.wants.count} so far.` : `${task(h.bounty)}.`}</p>
                    {town ? null : <p className="words">{h.bounty.notice}</p>}
                    {sinceThen(sim, h.bounty) ? <p>{sinceThen(sim, h.bounty)}</p> : null}
                    <p className="quiet">For {h.bounty.giver.split(',')[0]} in {h.townName}{town || !h.ready ? '' : '. Any town\u2019s board will pay you'}</p>
                  </div>
                  <Reward of={h.prize} width={62} />
                  <div className="does">
                    {town && h.ready ? <button className="go" disabled={busy} onClick={() => h.bounty.kind === 'collect' ? setGiving(h) : void pay(h)}>{h.bounty.kind === 'collect' ? 'Hand them over' : 'Be paid'}</button> : null}
                    {leaving === h.id
                      ? <><button disabled={busy} onClick={() => void go(async () => { await drop(h.id); setLeaving(null) })}>Yes, give it up</button><button onClick={() => setLeaving(null)}>No</button></>
                      : <button className="faint" onClick={() => setLeaving(h.id)}>Give up</button>}
                  </div>
                </li>
              ))}
            </ul> : <p className="quiet">{town ? 'Take one, and it will be marked on your map.' : 'Every town has a notice board by its square.'}</p>}
          </section>
        </div>
      )}
    </div>
  )
}

function Notice({ of: { bounty: b, prize }, n, children }: { of: Offer; n: number; children: React.ReactNode }) {
  return (
    <article className={`bounty-notice ${b.kind} n${n}`}>
      <h3>{KIND[b.kind]}</h3>
      <div className="pic"><Pic of={b} size={128} /></div>
      <h4>{b.name}</h4>
      <p className="under">{b.kind === 'hunt' ? b.title : b.kind === 'fetch' ? b.joke : task(b)}</p>
      {b.kind === 'hunt' ? <p className="strong" aria-label={`Strength ${b.strength} of 5`}>{b.creature} <i>{'\u25c6'.repeat(b.strength)}<s>{'\u25c6'.repeat(5 - b.strength)}</s></i></p> : null}
      <p className="says">{b.notice}</p>
      <p className="by">{b.giver}</p>
      {place(b) ? <p className="where">{place(b)}.</p> : null}
      <Reward of={prize} width={92} />
      {children}
    </article>
  )
}

/** The most any store gives of what a card is worth (Terms.Best on the server). */
const STORES = 0.65

/** The cards that would do, of which so many are laid out to be given away. Those one would miss least are laid out already. */
function Hand({ held, busy, onGive, onBack }: { held: Held; busy: boolean; onGive: (copies: number[], worth: number) => void; onBack: () => void }) {
  const { pool } = useCards(), player = usePlayer(), b = held.bounty as Extract<Bounty, { kind: 'collect' }>, { count } = b.wants, different = 'different' in b.wants && !!b.wants.different
  const all = useMemo(() => {
    const copies = new Map(player?.cards.flatMap(p => p.copies.map(c => [c.id, { ...c, name: p.name }] as const)))
    return (held.fits ?? []).flatMap(id => { const c = copies.get(id); return c ? [c] : [] })
  }, [held, player])
  const [chosen, setChosen] = useState<number[]>(() => { const names = new Set<string>(), out: number[] = []; for (const c of all) if (out.length < count && !(different && names.has(c.name))) { names.add(c.name); out.push(c.id) } return out })
  const deck = player?.decks.find(d => d.id === player.deckId), carried = new Set(deck?.main.map(x => x.name)), nameOf = (id: number) => all.find(c => c.id === id)?.name
  const toggle = (id: number) => setChosen(was => was.includes(id) ? was.filter(x => x !== id) : [...was.filter(x => !(different && nameOf(x) === nameOf(id))), id].slice(-count))
  const worth = all.reduce((n, c) => n + (chosen.includes(c.id) ? c.worth : 0), 0)
  return (
    <div className="handing">
      <h3>{b.name}</h3>
      <p>{held.bounty.giver.split(',')[0]} keeps these. Choose {many(count)}{different ? ' different ones' : ''}.</p>
      <div className="bounty-fits" ref={evenly}>
        {all.map(c => { const card = pool?.byName.get(c.name); return (
          <button key={c.id} className="pocket" aria-pressed={chosen.includes(c.id)} aria-label={`${c.name}, ${c.grade}`} onClick={() => toggle(c.id)}>
            <span>{card ? <PixelCard card={card} width={150} /> : null}<Mark of={c} /></span>
            <small><Coins n={c.worth} />{carried.has(c.name) ? ' In the deck you carry' : ''}</small>
          </button>
        ) })}
      </div>
      <p>{chosen.length ? <>Worth <Coins n={worth} />. A store would give you <Coins n={Math.floor(worth * STORES)} /> at the very best. {held.bounty.giver.split(',')[0]} pays <Coins n={paysFor(held.prize, worth)} />.</> : '\u00a0'}</p>
      <p className="bounty-choice"><button onClick={onBack}>Keep them</button><button className="go" disabled={busy || chosen.length !== count} onClick={() => onGive(chosen, worth)}>Give away {many(chosen.length)} of {many(count)}</button></p>
    </div>
  )
}

/** The thanks, and what was paid. */
function Paid({ held, given, onDone }: { held: Held; given?: number; onDone: () => void }) {
  const b = held.bounty
  return (
    <div className="bounty-paid" role="status">
      <div className="pic"><Pic of={b} size={128} /></div>
      <h3>{b.name}{b.kind === 'hunt' ? `, ${b.title}` : ''}</h3>
      <blockquote>{b.thanks}<footer>{b.giver}</footer></blockquote>
      <Reward of={held.prize} width={190} given={given} />
      <button className="go" autoFocus onClick={onDone}>Thank you</button>
    </div>
  )
}
