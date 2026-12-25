import { useEffect, useMemo, useRef, useState } from 'react'
import { Mark, setName } from '../../cards/Copies.tsx'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { ask, keep, mine, type Player, usePlayer } from '../../cards/world.ts'
import type { Swapping } from '../../world/systems/collectors.ts'
import { collectorsOf } from '../../world/systems/collectors.ts'
import { COLLECTORS, ENOUGH, FEWEST, FRIEND, levelOf, MOST } from '../../world/trade/collectors.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Keeper } from './Keeper.tsx'
import './shop.css'

interface Offer { id: number; name: string; set: string; foil: boolean; worth: number }
/** A collector as the server tells of them. Counts is what each copy of the player's that they would take counts for, by its id. */
interface Told { key: string; town: number; swaps: number; done: boolean; offers: Offer[]; counts: Record<number, number>; gift: Offer | null }
const any = <T,>(of: T[]): T => of[Math.floor(Math.random() * of.length)]

/** How a collector takes what lies before them, from nothing at all to more than enough. */
const FACES = ['Now click your own cards to offer them.', 'That isn\u2019t nearly enough yet.', 'That isn\u2019t quite enough yet.', 'Nearly enough. One more small one?', 'That\u2019s a fair swap.', 'That\u2019s more than enough.']

/** Swapping with one of the townsfolk who collect: one card out of their folder, for two to four of what they are after. */
export function CollectorScreen({ with: at, onClose, game }: ScreenProps) {
  const { who, town, day, region } = at as Swapping, is = COLLECTORS.find(c => c.key === who)!, { pool, error } = useCards(), player = usePlayer(), before = useRef(player)
  const [told, setTold] = useState<Told | null>(null), [says, setSays] = useState(''), [want, setWant] = useState<number | null>(null), [on, setOn] = useState<number[]>([]), [busy, setBusy] = useState(false), [trouble, setTrouble] = useState<string | null>(null), [got, setGot] = useState<Offer | null>(null), [gift, setGift] = useState<Offer | null>(null)
  useEffect(() => {
    let live = true
    ask<Told>(mine(`/collectors/${who}?town=${town}&day=${day}`)).then(t => { if (live) { setTold(t); setSays(t.done ? 'We\u2019ve had our swap for today. Come back tomorrow, and I\u2019ll have other cards in the folder.' : any(is.hello[levelOf(t.swaps)])) } }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [who, town, day, is])

  // Everything of the player's that would do, the ones there are too many of first, and then the least.
  const fits = useMemo(() => {
    if (!told || !player || !pool) return []
    const deck = player.decks.find(d => d.id === player.deckId), used = new Map<string, number>()
    for (const x of deck ? [...deck.main, ...deck.sideboard] : []) used.set(x.name, (used.get(x.name) ?? 0) + x.count)
    return player.cards.flatMap(p => { const card = pool.byName.get(p.name), copies = p.copies.filter(c => told.counts[c.id] !== undefined); return card ? copies.map(copy => ({ copy, card, name: p.name, free: p.copies.filter(c => !c.stored).length - (used.get(p.name) ?? 0), spare: told.counts[copy.id] > copy.worth })) : [] })
      .filter(f => f.free > 0).sort((a, b) => Number(b.spare) - Number(a.spare) || told.counts[b.copy.id] - told.counts[a.copy.id] || a.copy.id - b.copy.id)
  }, [told, player, pool])
  const offer = told?.offers.find(o => o.id === want), sum = on.reduce((n, id) => n + (told?.counts[id] ?? 0), 0), share = offer ? sum / (offer.worth * ENOUGH) : 0
  const face = !on.length ? 0 : share < 0.4 ? 1 : share < 0.75 ? 2 : share < 1 ? 3 : share < 1.35 ? 4 : 5, fair = !!offer && share >= 1 && on.length >= FEWEST
  const lay = (f: (typeof fits)[number]) => {
    if (on.includes(f.copy.id)) { setOn(on.filter(id => id !== f.copy.id)); return }
    if (on.length >= MOST) { setSays('Four cards at the most for one of mine, please. You\u2019d be cheating yourself.'); return }
    if (on.filter(id => fits.find(x => x.copy.id === id)?.name === f.name).length >= f.free) { setSays(`Your deck needs ${f.name}. I won\u2019t take that from you.`); return }
    setOn([...on, f.copy.id])
  }
  const swap = async () => {
    before.current = player
    setBusy(true)
    try {
      const { player: p, collector } = await ask<{ player: Player; collector: Told }>(mine(`/collectors/${who}`), 'POST', { offer: want, copies: on })
      keep(p); setTold(collector); setGot(offer!); setGift(collector.gift); setWant(null); setOn([])
      collectorsOf(game.sim).swapped.set(who, day)
      setSays(collector.gift ? is.gift : `${any(is.thanks)} ${is.tales[collector.swaps - 1] ?? ''}`)
    } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  const show = (o: Offer, width: number) => { const card = pool?.byName.get(o.name); return card ? <><PixelCard card={card} width={width} offered={o.set} had={got ? before.current : undefined} />{o.foil ? <Mark of={{ grade: 'Mint', foil: true }} /> : null}</> : null }
  const swaps = told?.swaps ?? 0

  return (
    <div className="sheet store collector" role="dialog" aria-label={is.name}>
      <header><h2>{is.name}</h2><span className="quiet">collects {is.collects}</span><span className="grow" />
        <span className="fondness" title={swaps ? `You have swapped ${swaps === 1 ? 'once' : `${swaps} times`}` : 'You have never swapped'} aria-label={`${swaps} swaps`}>{Array.from({ length: FRIEND }, (_, i) => <i key={i} className={i < swaps ? 'on' : ''}>{'\u2665'}</i>)}</span>
        <button className="close" onClick={onClose}>Say goodbye</button></header>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !told ? <p className="trouble">{is.name} opens the folder…</p> : (
        <div className="swapping">
          <Keeper look="villager" land={region} name={is.name} says={says} variant={is.variant} />
          {got ? (
            <div className="folder done">
              <div className="ware">{show(got, 220)}<span>yours now</span></div>
              {gift ? <div className="ware">{show(gift, 220)}<span>a present</span></div> : null}
            </div>
          ) : told.done || !told.offers.length ? <p className="quiet">The folder is shut for today. There will be other cards in it tomorrow.</p> : (
            <>
              <section className="folder" aria-label="Their folder">
                {told.offers.map(o => <button key={o.id} className={`ware${want === o.id ? ' out' : ''}`} aria-pressed={want === o.id} onClick={() => setWant(want === o.id ? null : o.id)}>{show(o, 184)}<span>{setName(pool, o.set)}</span></button>)}
              </section>
              <section className="between">
                <p aria-live="polite">{offer ? <><b>{offer.name}</b> for two to four of yours. {on.length === 1 && share >= 1 ? 'It has to be two cards at the least.' : FACES[face]}</> : `Pick a card out of the folder. You pay for it with two to four of your own ${is.collects}.`}</p>
                {offer ? <div className="balance" aria-hidden="true"><i style={{ width: `${Math.min(100, share * 74)}%` }} className={fair ? 'fair' : ''} /><b /></div> : null}
                <button className="go" disabled={busy || !fair} onClick={() => void swap()}>Swap</button>
              </section>
              <section className="yours" aria-label="Yours">
                {fits.map(f => (
                  <button key={f.copy.id} className={`ware${on.includes(f.copy.id) ? ' out' : ''}`} aria-pressed={on.includes(f.copy.id)} onClick={() => lay(f)}>
                    <PixelCard card={f.card} width={112} copy={f.copy} /><Mark of={f.copy} />
                    {f.spare ? <span className="fourth" title="You have more than three of these, so you can spare one">to spare</span> : null}
                  </button>
                ))}
                {!fits.length ? <p className="quiet">You have no card to spare that {is.name} collects.</p> : null}
              </section>
            </>
          )}
        </div>
      )}
    </div>
  )
}
