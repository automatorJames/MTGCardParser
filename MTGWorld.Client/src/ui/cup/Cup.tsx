import { lazy, Suspense, useEffect, useRef, useState } from 'react'
import { useCards, useEscape } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { insist } from '../../cards/insist.ts'
import { Coins } from '../../cards/PixelCard.tsx'
import { type At, cup, type CupView } from '../../cup/api.ts'
import { drafter } from '../../draft/cast.ts'
import { seat } from '../../foe/sitters.ts'
import { Hall } from '../draft/Hall.tsx'
import { OneCard, type Tile } from '../draft/parts.tsx'
import type { ScreenProps } from '../screens/screen.ts'
import { Silent } from '../Silent.tsx'
import { MusicToggle } from '../Toggles.tsx'
import { Sign } from './Sign.tsx'
import '../draft/draft.css'
import './cup.css'

const Duel = lazy(() => import('../../cards/Table.tsx'))

/** A shop's constructed tournament, from its sign to its prizes, wherever in it the player is: all of it is kept by the server, and gone on with from there. */
export default function Cup({ with: at, onClose, open, say, game }: ScreenProps) {
  const read = at as At | undefined, { pool, error } = useCards(), [view, setView] = useState<CupView | null | undefined>(undefined), [trouble, setTrouble] = useState<string | null>(null)
  const [busy, setBusy] = useState(false), [match, setMatch] = useState<string | null>(null), [choosing, setChoosing] = useState(false), [sure, setSure] = useState(false)
  useEffect(() => { cup.current().then(setView, e => setTrouble((e as Error).message)) }, [])
  useEffect(() => { if (!trouble || !view) return; const t = setTimeout(() => setTrouble(null), 3500); return () => clearTimeout(t) }, [trouble, view])
  useEffect(() => { if (!sure) return; const t = setTimeout(() => setSure(false), 4000); return () => clearTimeout(t) }, [sure])

  const act = async (what: () => Promise<CupView | null>, then?: (v: CupView | null) => void) => {
    if (busy) return
    setBusy(true)
    try { const v = await what(); setView(v); setTrouble(null); then?.(v) } catch (e) { setTrouble((e as Error).message); cup.current().then(setView, () => {}) } finally { setBusy(false) }
  }
  // While others play, one asks now and then how they are getting on.
  const waiting = !!view && view.othersPlaying && !match
  useEffect(() => { if (!waiting) return; const t = setInterval(() => { cup.current().then(setView, () => {}) }, 2500); return () => clearInterval(t) }, [waiting])
  useEffect(() => { if (!match) return; game.table(true); return () => game.table(false) }, [match, game])
  const [silent, setSilent] = useState(false), left = useRef(false)
  useEffect(() => { left.current = false; return () => { left.current = true } }, [])
  const placed = useRef<number | null | undefined>(undefined), place = view?.place
  useEffect(() => { if (placed.current === null && place) game.noise('prize'); if (view) placed.current = view.place }, [place, view, game])

  const play = () => void act(cup.play, v => { if (v?.foe) { const { region, variant } = drafter(v.foe); seat({ name: v.foe, look: 'villager', region, variant }) } setMatch(v?.match ?? null) })
  const getUp = () => void act(() => insist(cup.getUp, setSilent, () => left.current), () => setMatch(null))
  useEscape(() => { if (!match) onClose() })

  if (match) return <div className="draft-match"><Suspense fallback={<div className="sheet"><p className="trouble">Shuffling…</p></div>}><Duel duel={{ match, foe: view?.foe ?? undefined }} onOver={getUp} exit="Back to the hall" /></Suspense>{silent ? <Silent /> : null}</div>
  if (!view || !pool) return (
    <div className="sheet tourney" role="dialog" aria-label="Constructed tournament">
      <header><h2>The tournament sign</h2><span className="grow" /><MusicToggle /><button className="close" onClick={onClose}>Walk on</button></header>
      {view === undefined || !pool ? <p className="trouble">{trouble ?? error ?? 'Reading the sign\u2026'}</p>
        : read ? <Sign at={read} pool={pool} game={game} open={open} onIn={v => { setView(v); game.noise('cardsPass') }} />
        : <p className="trouble">{trouble ?? 'You aren\u2019t in a tournament. Every card shop has a sign for its own.'}</p>}
      <Huge />
    </div>
  )
  const going = view.phase !== 'over', home = () => void act(cup.leave, onClose)
  return (
    <div className="sheet draft at-hall" role="dialog" aria-label="Constructed tournament">
      {trouble ? <p className="draft-says" role="alert">{trouble}</p> : null}
      <header>
        <h2>Tournament at {view.town}</h2>
        <span className="quiet">{view.format}, best of three. You play {view.deckName}.</span>
        <span className="grow" />
        <MusicToggle />
        <Coins n={view.coins} />
        {going ? <button className="quit" disabled={busy} onClick={() => (sure ? home() : setSure(true))}>{sure ? 'Really leave? You take the last place still open' : 'Drop out'}</button> : null}
        <button className="close" onClick={onClose}>{going ? 'Step outside' : 'Close'}</button>
      </header>
      {view.keepsakes && choosing ? <Keepsakes view={view} busy={busy} tiles={view.keepsakes.flatMap((name, at) => { const card = pool.byName.get(name); return card ? [{ at, name, card, foil: false, rarity: 0, colors: card.colors, types: card.types, manaValue: card.manaValue }] : [] })}
        onTake={name => void act(() => cup.choose(name), () => { game.noise('prize'); setChoosing(false); say(`${name} goes into your album.`) })} />
        : <Hall view={{ ...view, name: `${view.format} tournament` }} packs={view.name} busy={busy} choose={view.keepsakes && 'Choose your card'} plays={seat => view.table[seat].deck} onPlay={play} onChoose={() => setChoosing(true)} onHome={home}
            onPacks={() => void act(cup.leave, () => open('packs'))}>
            <p className="quiet beside">{view.side.length ? 'Between games you can swap cards with your sideboard.' : 'You have no sideboard, so your deck stays as it is between games.'}</p>
          </Hall>}
      <Huge />
    </div>
  )
}

/** They are large enough as they lie there. */
const seen = () => {}
/** The winner takes one of three home. */
function Keepsakes({ view, tiles, busy, onTake }: { view: CupView; tiles: Tile[]; busy: boolean; onTake: (name: string) => void }) {
  const [one, setOne] = useState<string | null>(null), width = Math.floor(Math.min(270, innerWidth / 5, (innerHeight - 270) * 63 / 88))
  return (
    <div className="keeping cup-keepsakes">
      <h3>You won! Choose a card to remember it by</h3>
      <p>It will say in your album that it was first prize at {view.town}.</p>
      <div className="keep-cards">{tiles.map(t => <OneCard key={t.name} tile={t} width={width} onClick={() => setOne(t.name)} onLook={seen} className={one === t.name ? 'chosen' : one ? 'faded' : ''} />)}</div>
      <button className="go" disabled={busy || !one} onClick={() => onTake(one!)}>{one ? `Take ${one}` : 'Which one?'}</button>
    </div>
  )
}
