import { useEffect, useState } from 'react'
import { type HatStock, hatsOf, small } from '../../cards/small.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { type HatWords, HAT_WORDS } from '../../world/hats/words.ts'
import { hatsOn } from '../../world/systems/hats.ts'
import { HatPicture, Hero, useClock } from '../small/Sprite.tsx'
import type { Screen, ScreenProps } from './screen.ts'

const HELLO = ['A head! Come in, come in. I\u2019d started to think they\u2019d gone out.', 'Try them. Try them all. They like the air.', 'I never forget a head. Yours is the other one.', 'People say you can\u2019t buy character. They\u2019ve never priced a hat.']
const SOLD = ['Sold! It was looking at you before you came round the corner.', 'Wear it in good health. Wear it in poor health, even. It\u2019s a hat.', 'I\u2019ll miss it. No I won\u2019t. Next!', 'You\u2019ll want to walk about a bit. Let people get used to you.']

function Hatter({ with: at, onClose, game }: ScreenProps) {
  const { town, name } = at as { town: number; name: string }, player = usePlayer(), clock = useClock(), hats = hatsOn(game.sim)
  const [stock, setStock] = useState<HatStock | null>(null), [on, setOn] = useState<HatWords | null>(null), [says, setSays] = useState(() => HELLO[Math.floor(Math.random() * HELLO.length)]), [busy, setBusy] = useState(false), [worn, setWorn] = useState(hats.worn)
  useEffect(() => { small.hats(town).then(setStock, e => setSays((e as Error).message)) }, [town])
  const mine = new Set(hatsOf(player).map(h => h.key)), coins = player?.coins ?? 0, wares = (stock?.hats ?? []).flatMap(h => { const words = HAT_WORDS.find(w => w.key === h.key); return words ? [{ ...words, price: h.price }] : [] }), price = on && wares.find(w => w.key === on.key)!.price
  const put = (hat: HatWords | null) => { hats.wear(game.sim, hat?.key ?? null); setWorn(hats.worn) }
  const buy = async () => {
    if (!on) return
    setBusy(true)
    try { await small.buyHat(on.key, town); put(on); setSays(SOLD[Math.floor(Math.random() * SOLD.length)]) } catch (e) { setSays((e as Error).message) } finally { setBusy(false) }
  }
  return (
    <div className="sheet hatter" role="dialog" aria-label="The hatter">
      <header>
        <h2>The Hatter of {name}</h2>
        {stock ? <span className="quiet">Other hats in {stock.minutesLeft === 1 ? 'a minute' : `${stock.minutesLeft} minutes`}.</span> : null}
        <span className="grow" />
        <Coins n={coins} />
        <button className="close" onClick={onClose}>Leave the hats alone</button>
      </header>
      <div className="hatter-body">
        <section className="hats" aria-label="Hats">
          {wares.map(w => (
            <button key={w.key} className="ware" aria-pressed={on?.key === w.key} onClick={() => { setOn(w); setSays(w.blurb) }} onDoubleClick={() => { if (!mine.has(w.key) && w.price <= coins) void buy() }}>
              <HatPicture hat={w.key} k={5} clock={clock} />
              <b>{w.name}</b>
              <span className="tag">{mine.has(w.key) ? 'Yours' : <Coins n={w.price} />}</span>
            </button>
          ))}
        </section>
        <section className="trying">
          <div className="glass"><Hero region={game.sim.color} hat={on?.key ?? worn} k={8} /></div>
          <blockquote><b>The Hatter</b>{says}</blockquote>
          <div className="row">
            {on && !mine.has(on.key) ? <button className="go" disabled={busy || price! > coins} onClick={() => void buy()}>{price! > coins ? 'You haven\u2019t the coins' : <>Buy for <Coins n={price!} /></>}</button> : null}
            {on && mine.has(on.key) ? <button className="go" onClick={() => put(worn === on.key ? null : on)}>{worn === on.key ? 'Take it off' : 'Put it on'}</button> : null}
            {on && !mine.has(on.key) ? <button onClick={() => { setOn(null); setSays('It looked better on the shelf. Don\u2019t tell it.') }}>Put it back</button> : null}
          </div>
        </section>
      </div>
    </div>
  )
}

/** The cart in every town where hats are sold. */
export const hatter: Screen = { name: 'hatter', component: Hatter }
