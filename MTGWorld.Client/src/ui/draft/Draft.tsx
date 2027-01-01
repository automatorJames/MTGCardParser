import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import { useCards, useEscape } from '../../cards/hooks.ts'
import { insist } from '../../cards/insist.ts'
import { Huge } from '../../cards/Huge.tsx'
import { Coins } from '../../cards/PixelCard.tsx'
import { type DraftView, hall } from '../../draft/api.ts'
import { drafter } from '../../draft/cast.ts'
import { seat } from '../../foe/sitters.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Silent } from '../Silent.tsx'
import { ClicksToggle, MusicToggle } from '../Toggles.tsx'
import { Build, listOf } from './Build.tsx'
import { Hall, Keeping } from './Hall.tsx'
import { Large, type Look, type Looked } from './parts.tsx'
import { Poster } from './Poster.tsx'
import { DraftTable } from './Table.tsx'
import './draft.css'

const Duel = lazy(() => import('../../cards/Table.tsx'))
/** A poster read: in which town, and on what day. */
interface Read { town: string; id: number; day: number }

/** Whether one has played a match here yet: before that the server lets one go with next to nothing. */
const played = (v: DraftView) => v.rounds[0]?.tables.some(t => (t.a === 0 || t.b === 0) && t.winner !== null) ?? false

/** A draft from its poster to its prizes, wherever in it the player is: all of it is kept by the server, and gone on with from there. */
export default function Draft({ with: at, onClose, open, say, game }: Omit<ScreenProps, 'game'> & { /** What makes its noises, and leaves the table to a match. */ game: Pick<ScreenProps['game'], 'noise' | 'table'> }) {
  const read = at as Read | undefined, { pool, error } = useCards(), [view, setView] = useState<DraftView | null | undefined>(undefined), [trouble, setTrouble] = useState<string | null>(null)
  const [busy, setBusy] = useState(false), [match, setMatch] = useState<string | null>(null), [rebuilding, setRebuilding] = useState(false), [choosing, setChoosing] = useState(false), [sure, setSure] = useState(false), [look, setLook] = useState<Looked | null>(null)
  const noise = useCallback((name: string, force?: number) => game.noise(name, force), [game]), onLook = useCallback<Look>((tile, x = 0) => setLook(tile ? { tile, x } : null), [])
  useEffect(() => { hall.current().then(v => setView(v), e => setTrouble((e as Error).message)) }, [])
  // Said for a moment, and then the table is as it was.
  useEffect(() => { if (!trouble || !view) return; const t = setTimeout(() => setTrouble(null), 3500); return () => clearTimeout(t) }, [trouble, view])
  useEffect(() => { if (!sure) return; const t = setTimeout(() => setSure(false), 4000); return () => clearTimeout(t) }, [sure])

  const act = async (what: () => Promise<DraftView | null>, then?: (v: DraftView | null) => void) => {
    if (busy) return
    setBusy(true)
    try { const v = await what(); setView(v); setTrouble(null); then?.(v) } catch (e) { setTrouble((e as Error).message); hall.current().then(setView, () => {}) } finally { setBusy(false) }
  }
  // While others play, one asks now and then how they are getting on.
  const waiting = !!view && view.othersPlaying && !match
  useEffect(() => { if (!waiting) return; const t = setInterval(() => { hall.current().then(v => setView(v), () => {}) }, 2500); return () => clearInterval(t) }, [waiting])
  // No music over a match, and nothing to be seen of the world.
  useEffect(() => { if (!match) return; game.table(true); return () => game.table(false) }, [match, game])
  const [silent, setSilent] = useState(false), left = useRef(false)
  useEffect(() => { left.current = false; return () => { left.current = true } }, [])
  const placed = useRef<number | null | undefined>(undefined), place = view?.place
  useEffect(() => { if (placed.current === null && place) game.noise('prize'); if (view) placed.current = view.place }, [place, view, game])

  const play = () => void act(hall.play, v => { if (v?.foe) { const { region, variant } = drafter(v.foe); seat({ name: v.foe, look: 'villager', region, variant }) } setMatch(v?.match ?? null) })
  const getUp = () => void act(() => insist(hall.getUp, setSilent, () => left.current), () => setMatch(null))
  const home = () => void act(hall.leave, v => { if (!v) onClose() })
  useEscape(() => { if (!match) onClose() })

  if (match) return <div className="draft-match"><Suspense fallback={<div className="sheet"><p className="trouble">Shuffling…</p></div>}><Duel duel={{ match, foe: view?.foe ?? undefined }} onOver={getUp} exit={view?.practice ? 'Back to the table' : 'Back to the hall'} /></Suspense>{silent ? <Silent /> : null}</div>
  const over = view?.phase === 'over', going = !!view && !over, fresh = !view || over && !view.keep && !!read && view.prize === null && !view.practice
  const building = !!view && (view.phase === 'building' || rebuilding && view.canPlay)
  return (
    <div className={`sheet draft ${fresh ? 'poster-up' : building ? 'at-building' : view.phase === 'picking' ? 'at-picking' : 'at-hall'}`} role="dialog" aria-label="Draft">
      {trouble && view ? <p className="draft-says" role="alert">{trouble}</p> : null}
      <header>
        <h2>{fresh ? 'The poster by the door' : `Draft at ${view.town}`}</h2>
        {!fresh ? <span className="quiet">{view.practice ? 'Nothing to pay, and nothing to take home' : view.lent ? 'The cards are the shop\u2019s; you keep three' : played(view) ? 'What you picked is yours' : 'What you pick is yours once you have played a match'}. {view.games === 3 ? 'Best of three' : 'Single games'}.</span> : null}
        <span className="grow" />
        {view?.phase === 'picking' ? <ClicksToggle /> : null}
        <MusicToggle />
        {!fresh && !view.practice ? <Coins n={view.coins} /> : null}
        {going && !view.keep ? <button className="quit" disabled={busy} onClick={() => (sure ? home() : setSure(true))}>{sure ? (played(view) ? 'Really leave? You take the last place still open' : view.practice ? 'Really leave?' : view.lent ? 'Really? You keep nothing' : 'Really? You keep only what you picked in the first round') : 'Drop out'}</button> : null}
        <button className="close" onClick={onClose}>{fresh ? 'Walk on' : going ? view.practice ? 'Go on later' : 'Step outside' : 'Close'}</button>
      </header>
      {view === undefined || !pool ? <p className="trouble">{trouble ?? error ?? 'Pulling up a chair\u2026'}</p>
        : fresh ? (read ? <Poster {...read} onIn={v => { setView(v); noise('cardsPass') }} /> : <p className="trouble">{trouble ?? 'You aren’t in a draft. There’s a board about it by the door of every card shop.'}</p>)
        : view.phase === 'picking' ? <DraftTable view={view} pool={pool} busy={busy} onLook={onLook} noise={noise} onPick={name => void act(() => hall.pick(view, name))} />
        : building ? <Build key={`${view.id}/${view.rounds.length}`} view={view} pool={pool} busy={busy} onLook={onLook} noise={noise} onBack={view.phase === 'building' ? undefined : () => setRebuilding(false)} onDeck={m => void act(() => hall.deck(listOf(view, m)), () => setRebuilding(false))} />
        : view.keep && choosing ? <Keeping view={view} pool={pool} busy={busy} onLook={onLook} onKeep={cards => void act(() => hall.keep(cards), () => {
          // The place has been cheered and the prizes seen: from here one goes straight on.
          noise('prize'); onLook(null); say(cards.length ? 'They go into your album.' : 'The shop says thank you.')
          const { prize } = view
          void hall.leave().then(() => (prize?.packs ? open('packs') : onClose()), () => {})
        })} />
        : <Hall view={view} busy={busy} choose={view.keep && `Choose your ${view.keep.count} cards`} onPlay={play} onChange={() => setRebuilding(true)} onChoose={() => setChoosing(true)} onHome={home} onPacks={() => { const v = view; void act(async () => (v.phase === 'over' ? hall.leave() : v), () => open('packs')) }} />}
      <Huge />
      <Large at={look} width={view?.phase === 'picking' ? Math.max(190, Math.min(350, innerWidth * 0.16, innerHeight * 0.25)) : undefined} />
    </div>
  )
}
