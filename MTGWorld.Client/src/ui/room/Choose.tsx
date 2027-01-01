import { useEffect, useMemo, useState } from 'react'
import { type DraftView, hall, type OfferView } from '../../draft/api.ts'
import { PackPicture } from '../packs/PackPicture.tsx'

const STANDS = { picking: 'You are picking cards', building: 'You are building your deck', playing: 'You are in the tournament', over: 'It is over' }

/** Which set to draft, of all there are, and how long the matches are; or the draft one is in the middle of. */
export function Choose({ going, onGo, onLeft }: { going: DraftView | null; onGo: () => void; onLeft: () => void }) {
  const [offers, setOffers] = useState<OfferView[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [sure, setSure] = useState(false)
  const [find, setFind] = useState(''), [set, setSet] = useState<string | null>(() => localStorage.getItem('overworld.drafted')), [games, setGames] = useState(3)
  useEffect(() => { hall.offers().then(setOffers, e => setTrouble((e as Error).message)) }, [])
  const some = useMemo(() => { const words = find.trim().toLowerCase(); return (offers ?? []).filter(o => `${o.name} ${o.set} ${o.year}`.toLowerCase().includes(words)) }, [offers, find])
  const offer = offers?.find(o => o.set === set) ?? offers?.[0]
  if (going) return (
    <div className="going">
      <PackPicture set={going.set} name={going.name} scale={2} />
      <div>
        <h3>{going.name}</h3>
        <p>{STANDS[going.phase]}{going.phase === 'picking' ? `: pack ${going.round}, pick ${going.pick}` : ''}. {going.games === 3 ? 'Best of three' : 'Single games'}.</p>
        <button className="go" autoFocus onClick={onGo}>Go on with this draft</button>
        <button disabled={busy} onClick={() => { if (!sure) { setSure(true); return } setBusy(true); void hall.leave().then(onLeft, e => setTrouble((e as Error).message)).finally(() => setBusy(false)) }}>{sure ? 'Really leave it?' : 'Leave it, and draft another'}</button>
        {trouble ? <p className="bad">{trouble}</p> : null}
      </div>
    </div>
  )
  if (!offers || !offer) return <p className="trouble">{trouble ?? 'Fetching the packs…'}</p>
  const sit = async () => {
    setBusy(true); setTrouble(null)
    try { await hall.signUp('', offer.set, games, false, offer.splits[0].name); localStorage.setItem('overworld.drafted', offer.set); onGo() } catch (e) { setTrouble((e as Error).message); setBusy(false) }
  }
  const pick = (code: string) => { setSet(code); document.getElementById(`set-${code}`)?.scrollIntoView({ block: 'nearest' }) }
  return (
    <div className="choose">
      <div className="sets">
        <div className="find"><input type="search" placeholder="A set or a year" aria-label="Find a set" value={find} onChange={e => setFind(e.target.value)} /><button onClick={() => { setFind(''); const any = offers[Math.floor(Math.random() * offers.length)].set; setTimeout(() => pick(any)) }}>Any set</button></div>
        <div className="all" role="radiogroup" aria-label="The set">
          {some.map(o => <button key={o.set} id={`set-${o.set}`} role="radio" aria-checked={o === offer} onClick={() => setSet(o.set)} onDoubleClick={() => void sit()}><b>{o.name}</b><small>{o.year}</small></button>)}
          {some.length ? null : <p>There is no such set here.</p>}
        </div>
      </div>
      <div className="chosen">
        <PackPicture key={offer.set} set={offer.set} name={offer.name} scale={2} />
        <h3>{offer.name}</h3>
        <p>{new Set(offer.packs).size > 1 ? `${offer.packs.join(', then ')}. ` : `${offer.packs.length * offer.atOnce} packs each. `}{offer.cards} cards to pick, a deck of forty, and three rounds against seven others. Nobody has a land in play at the start, and there is nothing to pay or to win.</p>
        <div className="ways" role="radiogroup" aria-label="How long the matches are">
          <button role="radio" aria-checked={games === 3} onClick={() => setGames(3)}><b>Best of three</b><small>Change cards between games.</small></button>
          <button role="radio" aria-checked={games === 1} onClick={() => setGames(1)}><b>Single games</b><small>One game decides each match. Quicker.</small></button>
        </div>
        <button className="go" disabled={busy} onClick={() => void sit()}>{busy ? 'Opening the packs…' : 'Start the draft'}</button>
        {trouble ? <p className="bad">{trouble}</p> : null}
      </div>
    </div>
  )
}
