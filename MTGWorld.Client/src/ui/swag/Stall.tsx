import { useState } from 'react'
import { SWAG, type SwagKind } from '../../art/swag/index.ts'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { type Player, type Shop, usePlayer, world } from '../../cards/world.ts'
import { hash2 } from '../../world/rng.ts'
import { Pic } from './Pic.tsx'
import { carried, owns } from './swag.ts'
import './swag.css'

/** What a shop has of the swag that shops have: a good half of it, and not the same half everywhere. */
const stocked = (shop: number, kind: SwagKind, n: number) => SWAG[kind][n].from === 'shop' && hash2(shop * 7 + n, SWAG[kind][n].key.length, 91) < 0.62

/** All it needs of a shop. */
export interface Seller { id: number; sleeves: Shop['sleeves'] }
type Pick = { kind: SwagKind; key: string } | { sleeve: number }

/**
 * The shelf by the till: sleeves for the deck one carries, and swag. For any shop's screen: it needs the shop as the server told of it, and
 * says what the keeper has to say. onTraded gets the shop as it is afterwards.
 */
export function Stall({ shop, onSays, onTraded, onClose }: { shop: Seller; onSays(text: string): void; onTraded(shop: Shop): void; onClose(): void }) {
  const player = usePlayer(), { pool } = useCards(), [pick, setPick] = useState<Pick | null>({ sleeve: shop.sleeves[0]?.kind ?? 1 }), [busy, setBusy] = useState(false)
  const coins = player?.coins ?? 0, deck = [...carried().entries()].filter(([, c]) => c.length).sort((a, b) => b[1][0].worth - a[1][0].worth), show = deck[0], card = show && pool?.byName.get(show[0])
  const goods = (['mats', 'backs', 'boxes', 'dice'] as SwagKind[]).flatMap(kind => SWAG[kind].map((s, n) => ({ kind, s, n }))).filter(x => stocked(shop.id, x.kind, x.n))
  const sleeve = pick && 'sleeve' in pick ? shop.sleeves.find(s => s.kind === pick.sleeve) : undefined, good = pick && 'key' in pick ? goods.find(x => x.s.key === pick.key) : undefined
  const painted = sleeve && sleeve.kind > 3 ? SWAG.sleeves[sleeve.kind - 4] : undefined
  const buy = async () => {
    setBusy(true)
    try {
      if (sleeve) { onTraded(await world.trade(shop.id, 'sleeves', { kind: sleeve.kind })); onSays('There. Shuffle away. Not the corners, though.') }
      else if (good) { world.has(await world.ask<Player>('/things/buy', { shop: shop.id, key: good.s.key })); onSays('That’s the good one. I say that about all of them, but look at it.') }
    } catch (e) { onSays((e as Error).message) } finally { setBusy(false) }
  }
  return (
    <div className="swag-stall">
      <section className="racks">
        <h3>Sleeves, a deck’s worth</h3>
        <div className="goods sleeves">
          {shop.sleeves.map(s => (
            <button key={s.kind} className={`good${sleeve === s ? ' out' : ''}`} onClick={() => setPick({ sleeve: s.kind })}>
              {s.kind > 3 ? <Pic kind="sleeves" of={SWAG.sleeves[s.kind - 4].key} width={70} /> : <i className={`clear k${s.kind}`} />}
              <small>{s.name.replace(' sleeves', '')}</small><span className="price"><Coins n={s.price} /></span>
            </button>
          ))}
        </div>
        <h3>By the till</h3>
        <div className="goods mixed">
          {goods.map(({ kind, s }) => (
            <button key={s.key} className={`good${good?.s === s ? ' out' : ''}${owns(s.key) ? ' had' : ''}`} onClick={() => setPick({ kind, key: s.key })}>
              <Pic kind={kind} of={s.key} width={kind === 'mats' ? 174 : kind === 'backs' ? 70 : 60} />
              <span className="price">{owns(s.key) ? 'yours' : <Coins n={s.price} />}</span>
            </button>
          ))}
        </div>
      </section>
      <section className="held">
        {sleeve ? (
          <>
            {card ? <PixelCard card={card} width={250} copy={{ ...show[1][0], sleeve: sleeve.kind }} /> : null}
            <h3>{sleeve.name}</h3>
            <p>{painted?.blurb ?? ['', 'Thin, clear, and a penny each. One can hear them.', 'Black round the edges, and they shuffle like water.', 'With a gold line. Cards have been known to sigh.'][sleeve.kind]}</p>
            <p className="quiet">They take the wear of {sleeve.duels} duels, and whatever a sore loser has in mind.</p>
          </>
        ) : good ? <><Pic kind={good.kind} of={good.s.key} width={good.kind === 'mats' ? 340 : good.kind === 'backs' ? 214 : 192} /><h3>{good.s.name}</h3><p>{good.s.blurb}</p></> : null}
        {sleeve || good ? <button className="go" disabled={busy || (sleeve?.price ?? good!.s.price) > coins || (!!good && owns(good.s.key) > 0)} onClick={() => void buy()}>{good && owns(good.s.key) ? 'You have it' : <>{sleeve ? 'Sleeve my deck' : 'Buy it'} for <Coins n={sleeve?.price ?? good!.s.price} /></>}</button> : null}
        <button onClick={onClose}>Back to the cards</button>
      </section>
    </div>
  )
}
