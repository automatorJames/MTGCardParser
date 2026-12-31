import { useEffect, useMemo, useState } from 'react'
import type { Pool, PoolCard } from '@duel/decks/pool'
import { ManaSymbol } from '@duel/duel/components/Symbols'
import { useCards, useEscape, useWindow } from '../../cards/hooks.ts'
import { Huge } from '../../cards/Huge.tsx'
import { Coins, PixelCard, pixels } from '../../cards/PixelCard.tsx'
import { evenly } from '@duel/duel/rows'
import { type Entry, usePlayer, type Value, world } from '../../cards/world.ts'
import { entered, placed, type Precon, type PreconShelf, precons } from '../../cup/api.ts'
import { useFormat } from '../../cup/format.ts'
import { CupMark } from '../../cup/Law.tsx'
import type { ScreenProps } from '../screens/screen.ts'
import { MusicToggle } from '../Toggles.tsx'
import './cup.css'

const HUES: Record<string, [string, string]> = { W: ['#f0e4bd', '#c9b57c'], U: ['#4f86c6', '#2b4f85'], B: ['#5a4a63', '#30263a'], R: ['#c9553a', '#852f20'], G: ['#5b9150', '#33592f'] }, NONE: [string, string] = ['#a99f94', '#6d645c']
const count = (e: Entry[]) => e.reduce((n, x) => n + x.count, 0), isLand = (c: PoolCard) => c.types.includes('Land')

/** What is on the front of each box: the dearest card of the deck that isn't on another. */
function fronts(decks: Precon[], pool: Pool, values: Map<string, Value>): Map<string, string> {
  const on = new Map<string, string>(), arts = new Set<string>()
  for (const d of decks) {
    const all = d.main.flatMap(x => { const c = pool.byName.get(x.name); return c?.art && !isLand(c) ? [c] : [] }).sort((a, b) => (values.get(b.name)?.price ?? 0) - (values.get(a.name)?.price ?? 0)), art = (all.find(c => !arts.has(c.art!)) ?? all[0])?.art
    if (art) { arts.add(art); on.set(d.name, art) }
  }
  return on
}

/** A deck in its box. */
function Box({ of, art }: { of: Precon; art?: string }) {
  const hues = [...of.colors].map(c => HUES[c]).filter(Boolean), [first, last] = [hues[0] ?? NONE, hues.at(-1) ?? NONE]
  return (
    <span className={`cup-box ${of.kind}`} style={{ '--a': first[0], '--b': last[0], '--c': first[1], '--d': last[1] } as React.CSSProperties}>
      <i className="lid" /><i className="side" />
      <span className="front">{art ? <img src={`/assets/${pixels(art)}`} alt="" draggable={false} /> : null}<b>{of.name}</b></span>
    </span>
  )
}

/** The cards of a deck side by side, how many of each on them. */
function Cards({ of, pool, width }: { of: Entry[]; pool: Pool; width: number }) {
  return <div className="cup-cards" ref={evenly}>{of.map(x => { const card = pool.byName.get(x.name); return card ? <span key={x.name} className="ware"><PixelCard card={card} width={width} /><b>{'\u00d7'}{x.count}</b></span> : null })}</div>
}

/** The shelf of ready made decks in a shop: every one of them may be played in a tournament as it is. */
export default function Precons({ with: about, onClose, open, game }: ScreenProps) {
  const at = useMemo(() => placed(game.sim, about as Parameters<typeof placed>[1]), [game, about])
  const { pool, values, error } = useCards(), player = usePlayer(), f = useFormat(), who = useMemo(() => entered(game.sim, at), [game, at])
  const [shelf, setShelf] = useState<PreconShelf | null>(null), [name, setName] = useState<string | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [got, setGot] = useState<{ deck: number; name: string; of: string } | null>(null)
  useEscape(onClose)
  useEffect(() => { precons.shelf(who).then(setShelf, e => setTrouble((e as Error).message)) }, [who])
  const front = useMemo(() => (shelf && pool && values ? fronts(shelf.decks, pool, values) : new Map<string, string>()), [shelf, pool, values])
  const one = shelf?.decks.find(d => d.name === name) ?? shelf?.decks[0]
  // In the order one would lay them out: what one plays by its price in mana, and the lands last.
  const main = useMemo(() => (one && pool ? [...one.main].sort((a, b) => { const [x, y] = [pool.byName.get(a.name)!, pool.byName.get(b.name)!]; return Number(isLand(x)) - Number(isLand(y)) || x.manaValue - y.manaValue || a.name.localeCompare(b.name) }) : []), [one, pool])
  const have = useMemo(() => {
    const with_ = new Map(player?.cards.map(c => [c.name, c.count])), left = new Map<string, number>()
    let n = 0
    if (one && pool) for (const x of [...one.main, ...one.side]) { if (pool.byName.get(x.name)?.types.includes('Basic')) continue; const most = left.get(x.name) ?? with_.get(x.name) ?? 0, some = Math.min(most, x.count); n += some; left.set(x.name, most - some) }
    return n
  }, [one, player, pool])
  const buy = async () => {
    if (!one || busy) return
    setBusy(true); setTrouble(null)
    try { const b = await precons.buy(who, one); setShelf(b.shelf); setGot({ deck: b.deck, name: b.name, of: one.name }); game.noise('prize') } catch (e) { setTrouble((e as Error).message); precons.shelf(who).then(setShelf, () => {}) } finally { setBusy(false) }
  }
  const carry = async () => { try { await world.carry(got!.deck); setGot(null); game.noise('cardsPass') } catch (e) { setTrouble((e as Error).message) } }
  const coins = player?.coins ?? 0, { w, h } = useWindow()
  // As large as they fit without scrolling, or else as small as can still be read.
  const rows = (width: number, n: number) => Math.ceil(n / Math.floor((w - 370) / (width + 10))) * (width * 88 / 63 + 24), room = h - (h > 860 ? 300 : 260)
  const width = [190, 175, 160, 145, 130, 118].find(x => rows(x, main.length) + (one?.side.length ? 40 + rows(x, one.side.length) : 0) < room) ?? 104
  return (
    <div className="sheet precons" role="dialog" aria-label="Decks for sale">
      <header>
        <h2>Decks for sale at {who.town}</h2>
        <span className="quiet"><CupMark /> All of these are legal in tournaments{f ? ` (${f.name})` : ''}.</span>
        <span className="grow" /><MusicToggle /><Coins n={coins} /><button className="close" onClick={onClose}>Walk on</button>
      </header>
      {!shelf || !pool || !values || !one ? <p className="trouble">{trouble ?? error ?? 'Looking along the shelf\u2026'}</p> : (
        <>
          <div className="cup-shelf" role="radiogroup" aria-label="The decks">
            {shelf.decks.map(d => <button key={d.name} className="flip" role="radio" aria-checked={d === one} aria-label={d.name} onClick={() => { setName(d.name); setGot(null) }}><Box of={d} art={front.get(d.name)} /><Coins n={d.price} /></button>)}
          </div>
          <div className="cup-open">
            <section className="cup-about">
              <h3>{one.name}</h3>
              <p className="cup-colors">{[...one.colors].map(c => <ManaSymbol key={c} symbol={c} />)}<span>{one.kind === 'theme' ? 'A deck to start with' : 'A deck to win with'}</span></p>
              <p>{one.word}</p>
              <p><CupMark /> {one.until ? <>Legal in tournaments until {one.until} comes out, if nothing in it is banned before.</> : 'Legal in tournaments for as long as anybody can tell, if nothing in it is banned.'}</p>
              <p className="quiet">{count(one.main)} cards{one.side.length ? ` and a sideboard of ${count(one.side)}` : ''}. {one.had ? 'You have bought this one before.' : have ? `You already have ${have} of them besides.` : 'You have none of them yet.'}</p>
              {trouble ? <p className="bad" role="alert">{trouble}</p> : null}
              {got?.of === one.name ? (
                <div className="cup-got" role="status">
                  <p>It’s yours! {got.name} is among your decks now, and its cards are in your album.</p>
                  <button className="go" onClick={() => open('tourney', at)}>To the tournament</button>
                  {player?.deckId === got.deck ? <p className="quiet">You are carrying it.</p> : <button onClick={() => void carry()}>Carry it from now on</button>}
                </div>
              ) : <button className="go" disabled={busy || coins < one.price} onClick={() => void buy()}>{coins < one.price ? <>You have <Coins n={coins} />, and it costs <Coins n={one.price} /></> : <>Buy it for <Coins n={one.price} /></>}</button>}
            </section>
            <div className="cup-list" key={one.name}>
              <Cards of={main} pool={pool} width={width} />
              {one.side.length ? <><h4>Sideboard</h4><Cards of={one.side} pool={pool} width={width} /></> : null}
            </div>
          </div>
        </>
      )}
      <Huge />
    </div>
  )
}
