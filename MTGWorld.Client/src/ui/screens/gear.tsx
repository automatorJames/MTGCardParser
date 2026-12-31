import { useEffect, useState } from 'react'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer, world } from '../../cards/world.ts'
import { paying } from '../../sound/noises/trade.ts'
import { cameBy, fetches, GEAR, type Goods, gearOf, ownedGear } from '../../world/gear/goods.ts'
import { Card, GearPicture, useWorn, whereabouts } from '../gear/parts.tsx'
import { Hero } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

/** Puts those on, and nothing else. The sound is of what was done. */
const wear = async (game: ScreenProps['game'], slots: (string | null)[], on: boolean) => { await world.change('/gear/wear', 'POST', { slots }); game.sim.happen(on ? 'equip' : 'unequip', game.sim.player) }

/** The buttons for one piece the player has: to put it on, in place of which, or to take it off. */
function Wearing({ of, game, onTrouble }: { of: Goods; game: ScreenProps['game']; onTrouble(text: string | null): void }) {
  const worn = useWorn(), [busy, setBusy] = useState(false), at = worn.indexOf(of.key), free = worn.indexOf(null)
  const put = (slot: number, key: string | null) => { setBusy(true); onTrouble(null); wear(game, worn.map((k, i) => (i === slot ? key : k)), !!key).catch(e => onTrouble((e as Error).message)).finally(() => setBusy(false)) }
  if (at >= 0) return <button disabled={busy} onClick={() => put(at, null)}>Take it off</button>
  if (free >= 0) return <button className="go" disabled={busy} onClick={() => put(free, of.key)}>Equip</button>
  return <>{worn.map((k, i) => <button key={k} className="go" disabled={busy} onClick={() => put(i, of.key)}>Equip in place of the {gearOf(k!)!.name}</button>)}</>
}

function Equipment({ onClose, game }: ScreenProps) {
  const player = usePlayer(), worn = useWorn(), owned = ownedGear(player), has = new Map(owned.map(o => [o.key, o])), [picked, setPicked] = useState<string | null>(() => worn.find(k => k) ?? null), [trouble, setTrouble] = useState<string | null>(null)
  const pick = (key: string) => { setPicked(key); setTrouble(null) }
  const of = picked ? gearOf(picked) : undefined, mine = of && has.get(of.key), rest = GEAR.filter(g => !has.has(g.key))
  /** Twice on a piece puts it on where there is room, or takes it off. */
  const toggle = (key: string) => {
    const at = worn.indexOf(key), to = at >= 0 ? at : worn.indexOf(null)
    if (!has.has(key)) return
    if (to < 0) return setTrouble('Both slots are taken. Choose what it takes the place of.')
    wear(game, worn.map((k, i) => (i === to ? (at >= 0 ? null : key) : k)), at < 0).catch(e => setTrouble((e as Error).message))
  }
  return (
    <div className="sheet equipment" role="dialog" aria-label="Equipment">
      <header><h2>Equipment</h2><span className="quiet">You can wear two things at a time. At the tables of a card shop, against guardians and at drafts they don’t count.</span><span className="grow" /><button className="close" onClick={onClose}>Close</button></header>
      <div className="fitting">
        <section className="dressed">
          <div className="stand"><Hero region={game.sim.color} figure={game.sim.player.variant} k={4} /></div>
          <div className="slots">
            {worn.map((k, i) => { const g = k ? gearOf(k) : undefined; return <button key={i} className={`slot${g ? ` t${g.tier}` : ''}`} aria-pressed={!!g && picked === k} disabled={!g} onClick={() => g && pick(g.key)} onDoubleClick={() => g && toggle(g.key)}>{g ? <><GearPicture of={g.key} k={3} /><b>{g.name}</b></> : <span>Empty</span>}</button> })}
          </div>
        </section>
        <section className="rack" aria-label="All equipment">
          <h3>Yours <small>{owned.length} of {GEAR.length}</small></h3>
          <div className="pieces">
            {owned.map(o => gearOf(o.key)!).map(g => <button key={g.key} className={`t${g.tier}`} aria-pressed={picked === g.key} title={g.name} aria-label={g.name} onClick={() => pick(g.key)} onDoubleClick={() => toggle(g.key)}><GearPicture of={g.key} k={2} />{worn.includes(g.key) ? <i>on</i> : null}</button>)}
          </div>
          <h3>Still to be found <small>{rest.length}</small></h3>
          <div className="pieces">
            {rest.map(g => <button key={g.key} className="unknown" aria-pressed={picked === g.key} title={g.name} aria-label={g.name} onClick={() => pick(g.key)}><GearPicture of={g.key} k={2} dark /></button>)}
          </div>
        </section>
        <section className="about">
          {of ? <>
            <Card of={of} dark={!mine} />
            <p className="quiet">{mine ? cameBy(mine) : whereabouts(of)}</p>
            {trouble ? <p className="trouble">{trouble}</p> : null}
            {mine ? <Wearing of={of} game={game} onTrouble={setTrouble} /> : null}
          </> : <p className="quiet">Pick a piece to see what it does.</p>}
        </section>
      </div>
    </div>
  )
}

const HELLO = ['Two slots, and eighty things to put in them. Take your time.', 'Everything here has been owned by somebody. Most of them meant to come back for it.', 'I don\u2019t ask where it comes from. I do ask that you don\u2019t point it at me.', 'Pick it up, turn it round. If it hums, put it down slowly.', 'You look like somebody who is about to need something.']
const SOLD = ['It\u2019s yours. If it starts to talk, don\u2019t agree to anything.', 'A good choice. I was getting tired of dusting it.', 'Thank you! No returns. Well, returns at half the price.', 'Wear it in good health. That\u2019s rather what it\u2019s for.']
const BOUGHT = ['I know just who\u2019ll want that. They don\u2019t know it yet.', 'Fair enough. I\u2019ll find a place for it. Somewhere high up.', 'Half of what it costs, as I say to everyone. And then they say what you are about to say.']
const one = (of: string[]) => of[Math.floor(Math.random() * of.length)]

function Outfitter({ with: at, onClose, game }: ScreenProps) {
  const { town, name } = at as { town: number; name: string }, player = usePlayer(), worn = useWorn(), coins = player?.coins ?? 0, owned = ownedGear(player), has = new Set(owned.map(o => o.key))
  const [stock, setStock] = useState<{ wares: string[]; minutesLeft: number } | null>(null), [picked, setPicked] = useState<{ key: string; mine: boolean } | null>(null), [says, setSays] = useState(() => one(HELLO)), [busy, setBusy] = useState(false)
  useEffect(() => { world.ask<{ wares: string[]; minutesLeft: number }>(`/gear/${town}`).then(setStock, e => setSays((e as Error).message)) }, [town])
  const of = picked ? gearOf(picked.key) : undefined, sellable = owned.map(o => gearOf(o.key)!)
  const deal = (way: 'buy' | 'sell', g: Goods) => {
    setBusy(true)
    world.change(`/gear/${way}`, 'POST', { key: g.key, town }).then(() => { game.sim.happen(paying(), game.sim.player); setSays(one(way === 'buy' ? SOLD : BOUGHT)); if (way === 'sell') setPicked(null) }, e => setSays((e as Error).message)).finally(() => setBusy(false))
  }
  return (
    <div className="sheet outfitter" role="dialog" aria-label="The outfitter">
      <header>
        <h2>The Outfitter of {name}</h2>
        {stock ? <span className="quiet">Other wares in {stock.minutesLeft === 1 ? 'a minute' : `${stock.minutesLeft} minutes`}.</span> : null}
        <span className="grow" />
        <Coins n={coins} />
        <button className="close" onClick={onClose}>Leave</button>
      </header>
      <div className="cart">
        <section className="board" aria-label="For sale">
          {(stock?.wares ?? []).flatMap(k => gearOf(k) ?? []).map(g => (
            <button key={g.key} className={`ware t${g.tier}`} aria-pressed={!!picked && !picked.mine && picked.key === g.key} onClick={() => setPicked({ key: g.key, mine: false })} onDoubleClick={() => { if (!busy && !has.has(g.key) && g.price <= coins) deal('buy', g) }}>
              <GearPicture of={g.key} k={4} />
              <b>{g.name}</b>
              <span className="tag">{has.has(g.key) ? 'Yours' : <Coins n={g.price} />}</span>
            </button>
          ))}
        </section>
        <section className="talk">
          <blockquote><b>The Outfitter</b>{says}</blockquote>
          {of ? <Card of={of} k={4} /> : <p className="quiet">Pick something to see what it does.</p>}
          <div className="row">
            {of && !has.has(of.key) ? <button className="go" disabled={busy || of.price > coins} onClick={() => deal('buy', of)}>{of.price > coins ? `You need ${of.price - coins} more ${of.price - coins === 1 ? 'coin' : 'coins'}` : <>Buy for <Coins n={of.price} /></>}</button> : null}
            {of && has.has(of.key) ? <><Wearing of={of} game={game} onTrouble={t => { if (t) setSays(t) }} /><button disabled={busy} onClick={() => deal('sell', of)}>Sell for <Coins n={fetches(of)} /></button></> : null}
          </div>
        </section>
        <section className="rack" aria-label="Your equipment">
          <h3>Yours <small>{owned.length} of {GEAR.length}</small></h3>
          <div className="pieces">
            {sellable.map(g => <button key={g.key} className={`t${g.tier}`} aria-pressed={!!picked?.mine && picked.key === g.key} title={g.name} aria-label={g.name} onClick={() => setPicked({ key: g.key, mine: true })}><GearPicture of={g.key} k={2} />{worn.includes(g.key) ? <i>on</i> : null}</button>)}
            {!sellable.length ? <p className="quiet">You have no equipment yet.</p> : null}
          </div>
        </section>
      </div>
    </div>
  )
}

/** What the player wears, and everything there is to wear. */
export const equipment: Screen = { name: 'equipment', button: { label: 'Equipment', order: 55 }, component: Equipment }
/** The cart in every town where equipment is sold. */
export const outfitter: Screen = { name: 'outfitter', component: Outfitter }
