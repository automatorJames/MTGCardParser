import { type ReactNode, useEffect, useState } from 'react'
import { beastOf } from '../../art/bestiary.ts'
import { paintSwag, SWAG } from '../../art/swag/index.ts'
import { Mark, setName, Story } from '../../cards/Copies.tsx'
import { useCards } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { current, usePlayer } from '../../cards/world.ts'
import { SELLERS, type StallKey } from '../../world/market/cast.ts'
import { ROBBERS_CAST } from '../../world/robbers/cast.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Portrait } from '../shop/Keeper.tsx'
import { Says } from '../shop/Says.tsx'
import { Creature, Sprite } from '../small/Sprite.tsx'
import { deal, fetchBack, look, type MarketView, type Pawned, shelf } from './api.ts'
import './market.css'

const any = (of: readonly string[]) => of[Math.floor(Math.random() * of.length)]
const robber = (key: string | null) => ROBBERS_CAST.find(r => r.key === key)?.name ?? 'Somebody'
const REAL = ['The card is real! Honest Abel looks more surprised than you do.', 'The card you bought is real. Honest Abel looks at his others, to see what he did wrong.'], FAKE = ['The card you bought is a fake. You see it plainly by the next lamp. Honest Abel is looking the other way.', 'The card you bought is a fake. “I call it a tribute,” says Honest Abel.']

/** One thing on a stall: what it is by, what it looks like, what it costs, and what is said of it. */
interface Item { key: string; name: string; price: number; picture: ReactNode; about: ReactNode; mark?: string; go: string; take(): Promise<string> }

/** The stall with its awning: what lies on it, whoever keeps it, and the one thing that is being looked at. */
function Stall({ title, cloth, look: who, name, hello, coins, sections, close, bare, onClose }: { title: string; cloth: readonly [string, string]; look: string; name: string; hello: string; coins: number; sections: { title?: string; items: Item[] }[] | null; close: string; bare: string; onClose(): void }) {
  const [on, setOn] = useState<string | null>(null), [says, setSays] = useState(hello), [busy, setBusy] = useState(false), all = sections?.flatMap(s => s.items) ?? [], it = all.find(i => i.key === on)
  const take = async () => {
    if (!it) return
    setBusy(true)
    try { const said = await it.take(); setSays(said); setOn(null) } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  const pays = it?.go === 'Sell'
  return (
    <div className="sheet late-market" role="dialog" aria-label={title} style={{ '--one': cloth[0], '--two': cloth[1] } as React.CSSProperties}>
      <header><h2>{title}</h2><span className="grow" /><Coins n={coins} /><button className="close" onClick={onClose}>{close}</button></header>
      <Huge />
      <div className="late-awning" aria-hidden="true" />
      <div className="late-body">
        <div className="late-goods">
          {sections && !all.length ? <p className="quiet">{bare}</p> : null}
          {sections?.filter(s => s.items.length).map((s, n) => (
            <section key={n} aria-label={s.title}>
              {s.title ? <h3>{s.title}</h3> : null}
              <div className="late-row">
                {s.items.map(i => <button key={i.key} className={`ware${on === i.key ? ' out' : ''}`} aria-label={i.name} aria-pressed={on === i.key} onClick={() => setOn(i.key)}>{i.picture}<span className={`price${i.go !== 'Sell' && i.price > coins ? ' dear' : ''}`}><Coins n={i.price} />{i.mark ? <small>{i.mark}</small> : null}</span></button>)}
              </div>
            </section>
          ))}
        </div>
        <aside>
          <div className="late-keeper">{beastOf(who) ? <Creature look={who} k={5} /> : <Portrait look={who} region={4} k={6} whole />}<Says name={name} says={says} /></div>
          {it ? <div className="late-one"><h3>{it.name}</h3>{it.about}<button className="go" disabled={busy || (!pays && it.price > coins)} onClick={() => void take()}>{!pays && it.price > coins ? 'You haven’t the coins' : <>{it.go} for <Coins n={it.price} /></>}</button></div> : null}
        </aside>
      </div>
    </div>
  )
}

/** How a card is shown: with every flaw it has, for whoever looks closely. */
function useFace() {
  const { pool } = useCards()
  const face = (name: string, copy: { id: number; set?: string; wear: number; flaw?: string | null; foil: boolean; grade: string }, width = 172) => { const card = pool?.byName.get(name); return card ? <><PixelCard card={card} width={width} copy={copy} offered={copy.set} /><Mark of={{ grade: copy.grade, foil: copy.foil }} /></> : <span>{name}</span> }
  return { pool, face }
}

/** A stall of the night market. */
export function NightMarket({ with: at, onClose, game }: ScreenProps) {
  const { stall, night } = at as { stall: StallKey; night: number }, who = SELLERS[stall], player = usePlayer(), { pool, face } = useFace()
  const [view, setView] = useState<MarketView | null>(null), [hello] = useState(() => any(who.hello)), [trouble, setTrouble] = useState<string | null>(null)
  useEffect(() => { if (current()) look(night).then(setView, e => setTrouble((e as Error).message)); else setTrouble('No cards tonight. Not even for looking.') }, [night])
  const act = async (what: Parameters<typeof deal>[1], body: { id?: number; key?: string }) => {
    const a = await deal(night, what, body)
    setView(a.market)
    game.sim.happenAt('dealt', { x: game.sim.player.x, y: game.sim.player.y, region: 0 })
    return a
  }
  const sections: Record<Exclude<StallKey, 'soup'>, (v: MarketView) => { title?: string; items: Item[] }[]> = {
    pawn: v => [
      { title: 'Yours, once', items: v.own.map(p => mine(p, face, async () => { await act('redeem', { id: p.id }); return any(who.sold) }, setName(pool, p.set))) },
      { title: 'Somebody else’s', items: v.pawned.map(w => ({ key: `p${w.id}`, name: w.name, price: w.price, picture: face(w.name, w), go: 'Buy', about: <p>{setName(pool, w.set)}, {w.grade.toLowerCase()}. {robber(w.whose)} brought it in, and wouldn’t say where from.</p>, take: async () => { await act('pawned', { id: w.id }); return any(who.sold) } })) },
    ],
    doubt: v => [{ items: v.doubtful.map(w => ({ key: `d${w.id}`, name: w.name, price: w.price, picture: face(w.name, w), go: 'Buy', about: <><div className="late-close">{face(w.name, w, 250)}</div><p>“{setName(pool, w.set)},” says Abel, “or as good as.”</p></>, take: async () => { const a = await act('doubtful', { id: w.id }); return any(a.fake ? FAKE : REAL) } })) }],
    fence: v => [{ items: v.wanted.flatMap(w => { const pile = player?.cards.find(c => c.copies.some(x => x.id === w.copy)), x = pile?.copies.find(c => c.id === w.copy); return pile && x ? [{ key: `w${w.copy}`, name: pile.name, price: w.coins, picture: face(pile.name, x), go: 'Sell', mark: w.fake ? 'not real' : undefined, about: <Story of={x} pool={pool} />, take: async () => { await act('unwanted', { id: w.copy }); return any(who.sold) } }] : [] }) }],
    odd: v => [{ items: v.odd.map(o => { const s = SWAG[o.kind].find(x => x.key === o.key)!, p = paintSwag(o.kind, o.key); return { key: o.key, name: s.name, price: o.price, picture: <span className="late-odd">{p ? <Sprite of={p} k={Math.min(236 / p.w, 220 / p.h, 5)} /> : null}<b>{s.name}</b></span>, go: 'Buy', about: <>{p ? <Sprite of={p} k={Math.min(364 / p.w, 330 / p.h, 7)} /> : null}<p>{s.blurb}</p></>, take: async () => { await act('odd', { key: o.key }); return `${any(who.sold)} It’s with your table things.` } } }) }],
  }
  return <Stall title={who.sign} cloth={who.cloth} look={who.look} name={who.name} hello={trouble ?? hello} key={trouble} coins={player?.coins ?? 0} sections={view && stall !== 'soup' ? sections[stall](view) : trouble ? [] : null} bare={any(who.bare)} close="Back to the market" onClose={onClose} />
}

const mine = (p: Pawned, face: ReturnType<typeof useFace>['face'], take: () => Promise<string>, set: string): Item => ({ key: `o${p.id}`, name: p.name, price: p.price, picture: face(p.name, p), go: 'Buy back', mark: 'yours', about: <p>{set}, {p.grade.toLowerCase()}, just as it was. {robber(p.by)} had it. It’s worth <Coins n={p.worth} />.</p>, take })

/** The shelf at an inn: what robbers got from the player and nobody ran down, by day as well. */
export function KeptShelf({ with: at, onClose }: ScreenProps) {
  const { keeper, look: who } = at as { keeper: string; look: string }, player = usePlayer(), { pool, face } = useFace(), [own, setOwn] = useState<Pawned[] | null>(null), [trouble, setTrouble] = useState<string | null>(null)
  useEffect(() => { if (current()) shelf().then(setOwn, e => setTrouble((e as Error).message)); else setTrouble('Nothing on it but dust, and the dust is mine.') }, [])
  return <Stall key={trouble} title="Things That Turned Up" cloth={['#7a5238', '#d9b98a']} look={who} name={keeper} hello={trouble ?? 'Cards that robbers have stolen turn up here. If one is yours, you can buy it back.'} coins={player?.coins ?? 0}
    sections={own ? [{ items: own.map(p => mine(p, face, async () => { await fetchBack(p.id); setOwn(await shelf()); return 'There. It\u2019s yours again.' }, setName(pool, p.set))) }] : trouble ? [] : null} bare="Nothing of yours has turned up here." close="Leave the shelf" onClose={onClose} />
}
