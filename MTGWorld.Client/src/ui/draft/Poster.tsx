import { useEffect, useMemo, useState } from 'react'
import { Coins } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import { type DraftView, hall, type OfferView, type Prize } from '../../draft/api.ts'
import { today } from '../../draft/piles.ts'
import { cardsIn } from '../../draft/wrapper.ts'
import { PackPicture } from '../packs/PackPicture.tsx'

const NUMBERS = ['', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight']
const SPLITS: Record<string, string> = { '8-4': 'All the packs go to the two who play the final.', '4-3-2-2': 'Something for everybody in the upper half.' }
const ORDINALS = ['', 'First', 'Second', 'Third', 'Fourth', 'Fifth', 'Sixth', 'Seventh', 'Eighth']

/** What a town drafts today: which set, whose cards, how long the matches are; and what there is to win. */
export function Poster({ town, id, day, onIn }: { town: string; id: number; day: number; onIn: (v: DraftView) => void }) {
  const player = usePlayer(), [offers, setOffers] = useState<OfferView[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false)
  const [set, setSet] = useState<string | null>(null), [lent, setLent] = useState(true), [games, setGames] = useState(3), [split, setSplit] = useState(1)
  useEffect(() => { hall.offers().then(setOffers, e => setTrouble((e as Error).message)) }, [])
  const some = useMemo(() => (offers ? today(offers, id, day) : []), [offers, id, day]), offer = some.find(o => o.set === set) ?? some[0], coins = player?.coins ?? 0
  if (!offer) return <p className="trouble">{trouble ?? 'Reading the small print\u2026'}</p>
  const prizes = lent ? offer.lent.prizes : offer.splits[split].prizes, fee = lent ? offer.lent.fee : offer.fee
  const sit = async () => {
    setBusy(true); setTrouble(null)
    try { onIn(await hall.signUp(town, offer.set, games, lent, offer.splits[split].name)) } catch (e) { setTrouble((e as Error).message); setBusy(false) }
  }
  return (
    <div className="poster-back">
      <div className="poster">
        <span className="pin" /><span className="pin right" />
        <h2>Draft Today</h2>
        <p className="under">at the card shop in {town}. Eight chairs, {NUMBERS[offer.packs.length * offer.atOnce]} packs each, biscuits.</p>
        <div className="poster-in">
          <div className="sets" role="radiogroup" aria-label="What to draft">
            {some.map(o => (
              <button key={o.set} role="radio" aria-checked={o === offer} onClick={() => setSet(o.set)}>
                <PackPicture set={o.set} name={o.name} scale={some.length > 1 ? 1 : 2} /><b>{o.name}</b>
              </button>
            ))}
            {new Set(offer.packs).size > 1 ? <p className="packs-are">{offer.packs.join(', then ')}</p> : offer.atOnce > 1 ? <p className="packs-are">{NUMBERS[cardsIn(offer.set)].replace(/^./, c => c.toUpperCase())} cards to a pack, so you open two at a time</p> : null}
          </div>
          <div className="terms">
            <div className="ways" role="radiogroup" aria-label="Whose cards">
              <button role="radio" aria-checked={lent} onClick={() => setLent(true)}><b>The shop lends the cards</b><Coins n={offer.lent.fee} /><small>Draft, play, and take home three cards of your choice. The rest go back in the box.</small></button>
              <button role="radio" aria-checked={!lent} onClick={() => setLent(false)}><b>Buy the packs</b><Coins n={offer.fee} /><small>All {offer.cards} cards you pick are yours, once you have played your first match.{offer.set === 'lea' ? ' (Basic lands are free anyway.)' : ''}</small></button>
            </div>
            <div className="ways short" role="radiogroup" aria-label="How long the matches are">
              <button role="radio" aria-checked={games === 3} onClick={() => setGames(3)}><b>Best of three</b><small>Change cards between games.</small></button>
              <button role="radio" aria-checked={games === 1} onClick={() => setGames(1)}><b>Single games</b><small>One game decides each match. Quicker.</small></button>
            </div>
            {lent ? null : (
              <div className="ways short" role="radiogroup" aria-label="How the prizes are shared out">
                {offer.splits.map((s, i) => <button key={s.name} role="radio" aria-checked={i === split} onClick={() => setSplit(i)}><b>{s.name.replaceAll('-', '\u2013')}</b><small>{SPLITS[s.name]}</small></button>)}
              </div>
            )}
            <PrizeList prizes={prizes} lent={lent} />
            {lent ? <p className="dearer">Fancy a dearer card? Keep it, and pay the difference.</p> : cardsIn(offer.set) === 8 ? <p className="dearer">There are only eight cards in these packs, so there are twice as many to win.</p> : null}
          </div>
        </div>
        <footer>
          {trouble ? <p className="bad">{trouble}</p> : null}
          <button className="go" disabled={busy || coins < fee} onClick={() => void sit()}>{coins < fee ? <>You have <Coins n={coins} />, and it takes <Coins n={fee} /></> : <>Take a chair for <Coins n={fee} /></>}</button>
          <small>No ante here. Nobody loses a card.</small>
        </footer>
      </div>
    </div>
  )
}

/** The prizes by place, neighbors that get the same in one line. */
function PrizeList({ prizes, lent }: { prizes: Prize[]; lent: boolean }) {
  const lines = prizes.reduce<{ from: Prize; to: Prize }[]>((all, p) => {
    const last = all.at(-1)
    if (last && last.to.packs === p.packs && last.to.coins === p.coins && last.to.free === p.free) last.to = p
    else all.push({ from: p, to: p })
    return all
  }, []).filter(({ from }) => from.packs || from.coins || from.free), coins = lines.some(({ from }) => from.coins)
  return (
    <table className="prizes">
      <thead><tr><th>Place</th><th>Packs</th>{coins ? <th>Coins</th> : null}{lent ? <th>Your three cards, worth up to</th> : null}</tr></thead>
      <tbody>{lines.map(({ from, to }) => <tr key={from.place}><td>{ORDINALS[from.place]}{to !== from ? ` and ${ORDINALS[to.place].toLowerCase()}` : ''}</td><td>{from.packs || '\u2013'}</td>{coins ? <td>{from.coins ? <Coins n={from.coins} /> : '\u2013'}</td> : null}{lent ? <td><Coins n={from.free} /></td> : null}</tr>)}</tbody>
    </table>
  )
}
