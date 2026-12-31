import { lazy, Suspense, useCallback, useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { COLOR_ACCENT } from '../art/palette.ts'
import { Arrival } from '../cards/Arrival.tsx'
import { aside, type Coming, queue } from '../cards/arriving.ts'
import { Ante, type Foe, type Settled } from '../cards/Finds.tsx'
import { tallies } from '../books/complete.ts'
import { EditDeck } from '../cards/EditDeck.tsx'
import { STILL } from '../cards/found.ts'
import { useEscape } from '../cards/hooks.ts'
import { Coins } from '../cards/PixelCard.tsx'
import { insist } from '../cards/insist.ts'
import { beforeHiding, load, save } from '../cards/state.ts'
import { current, type Duel, usePlayer, world } from '../cards/world.ts'
import { Game, type Hud } from '../game.ts'
import { settings } from '../settings.ts'
import { EMPTIED, FLIGHT, sayOfChest, unopen } from '../world/sim/places.ts'
import { MEETING, settled as setRight, type Snapshot } from '../world/sim.ts'
import { whenSkipped } from './aids/skipping.ts'
import { walking } from './aids/where.ts'
import { ASKS } from './asks/index.ts'
import { picksOf, since, takePick } from './bounties/api.ts'
import { buttons, isQuiet, openAtOnce, screenOf } from './screens/index.tsx'
import type { Screen, ScreenProps } from './screens/screen.ts'
import { SettingsPanel } from './SettingsPanel.tsx'
import { Silent } from './Silent.tsx'
import { MusicToggle } from './Toggles.tsx'
import { WIDGETS } from './widgets/index.ts'
import type { Told } from '../cards/Table.tsx'

// The duel is large, and is fetched while the ante is looked at.
const table = () => import('../cards/Table.tsx'), Table = lazy(table)
/** How many sets were out in games from before they came out one at a time, by the place of the latest: up to Ice Age. */
const BEFORE = 6

/** The screen that is open, and what it was opened with. */
interface Panel { screen: Screen; with?: unknown }
/** A duel, from the laying down of the ante on. Without a foe they have sat down to it. deck says that the deck was changed at the ante: "open" while it still is being, and "behind" where the server hasn’t heard of it. */
interface Dueling { duel: Duel; foe: Foe | null; deck?: 'open' | 'behind' | 'done' }

/** The walk through the world, with whatever is over it. */
export function Play({ color, figure, world: seed, onLeave }: { color: number; figure: number; world: number; onLeave: () => void }) {
  const host = useRef<HTMLDivElement>(null)
  const map = useRef<HTMLCanvasElement>(null)
  const game = useRef<Game | null>(null), opens = useRef<(screen: string, with_?: unknown) => void>(() => {})
  const [hud, setHud] = useState<Hud | null>(null)
  const { teleport } = useSyncExternalStore(settings.subscribe, settings.get)
  const [help, setHelp] = useState(true)
  const [tuning, setTuning] = useState(false)
  const [said, setSaid] = useState<{ text: string; n: number } | null>(null)
  const player = usePlayer(), [panel, setPanel] = useState<Panel | null>(() => { const screen = current()?.duel ? null : openAtOnce(current()); return screen ? { screen, with: undefined } : null }), [finds, setFinds] = useState<Coming[]>([]), [settled, setSettled] = useState<Settled | null>(null)
  const [dueling, setDueling] = useState<Dueling | null>(() => { const duel = current()?.duel; return duel ? { duel, foe: duel.waiting ?? null } : null })
  /** What they are to play with, as soon as the server has said so: only it knows with how much life anyone sits down. */
  const [facing, setFacing] = useState<Duel | null>(null)
  const [silent, setSilent] = useState(false), leaving = useRef(false)
  const shut = useCallback(() => setPanel(null), []), gone = useCallback((n: number) => setFinds(f => f.filter(x => x.n !== n)), []), unsettle = useCallback(() => setSettled(null), [])

  useEffect(() => {
    const g = new Game(host.current!, color, seed, { figure, released: (current() as { released?: number } | null)?.released ?? BEFORE, fours: tallies(current()).map(t => t.four / 100), from: setRight(load<Snapshot>('world'), (current()?.parts?.once as string[] | undefined) ?? [], !!current()?.duel) })
    game.current = g
    walking(g.sim)
    ;(window as unknown as { game: Game }).game = g
    g.mapOn(map.current!)
    g.onHud = setHud
    let n = 0
    g.onSay = text => setSaid({ text, n: ++n })
    let found = 0
    const open = (name: string, with_?: unknown) => {
      const screen = screenOf(name)
      if (!screen) { console.error(`There is no screen called ${name} (ui/screens).`); return }
      if (screen.show ? screen.show(current()) : current()) setPanel({ screen, with: with_ })
      else g.onSay('There are no cards in this game. They need the game\u2019s server, and a game begun from the menu.')
    }
    opens.current = open
    const keep = () => save('world', g.sim.snapshot(), true)
    g.onKeep = atOnce => save('world', g.sim.snapshot(), atOnce)
    beforeHiding.add(keep)
    g.onWant = w => {
      if (w.kind === 'open') open(w.screen, w.with)
      else if (w.kind === 'trade') open('shop', w)
      else if (w.kind === 'ask') void Promise.resolve(ASKS[w.ask]?.(w.with, { game: g, say: g.onSay, open, opened: chest => { setFinds(all => aside(all, chest)); setSaid(null) }, found: (card, coins, line, chest) => { const one = { n: ++found, card, coins, line, chest }; setFinds(all => queue(all, one)) } })).catch(e => g.onSay((e as Error).message))
      else if (w.kind === 'ante') {
        if (!current()) return
        // They are made to sit down together at once, but the player sees for a moment who it is.
        g.duel({ deck: w.deck, strength: w.strength, place: w.place, by: w.by })
        void table()
        setFacing(null)
        Promise.all([world.duel(w).then(d => { setFacing(d); return d }), new Promise(f => setTimeout(f, MEETING * 1000))]).then(([duel]) => setDueling({ duel, foe: duel.older ? duel.waiting ?? null : w }), e => { g.onSay((e as Error).message); g.dueled(null) })
      }
      else if (current()) {
        // What was in a chest is told as it gets to the player; and if the server doesn't answer, it is in there still.
        const { chest } = w, foe = g.sim.encounter?.foe, at = foe ? { x: foe.x, y: foe.y } : null, site = chest ? g.sim.area.sites.find(s => s.piece === 'chest') : undefined, flown = new Promise(f => setTimeout(f, chest ? FLIGHT * 1000 : 0))
        world.find(w.rarity, w.place).then(async f => { await flown; if (chest) sayOfChest(g.sim, f ? '' : EMPTIED, site); if (f) { const one = { n: ++found, at, chest, ...f }; setFinds(all => queue(all, one)) } else if (!chest) g.onSay('There is nothing left here. You have already taken it.') },
          e => { if (chest) unopen(g.sim, chest); g.onSay(`${(e as Error).message}${chest ? ` ${STILL}` : ''}`) })
      }
    }
    g.onKey = code => {
      if (code === 'KeyM') open('map')
      else if (code === 'KeyH') setHelp(v => !v)
      // Someone who is speaking is let off first.
      else if (code === 'Escape') { if (g.sim.speech) g.sim.speech = null; else onLeave() }
    }
    // A duel that was over before its table was left, as when the page was closed on it, is told of now.
    const p = current()
    if (p && !p.duel) {
      const last = p.last ?? null
      g.sim.settle(last)
      if (last && last.id !== load<number>('dueled')) {
        save('dueled', last.id)
        if (last.won !== null && last.card) setSettled({ n: Date.now(), won: last.won, card: last.card, foe: last.foe ?? 'somebody' })
      }
    }
    return () => { beforeHiding.delete(keep); keep(); walking(null); g.dispose(); game.current = null }
    // The walk lasts as long as this screen does.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])
  useEffect(() => {
    if (!said) return
    const t = setTimeout(() => setSaid(null), 2600)
    return () => clearTimeout(t)
  }, [said])

  // The world waits while one looks at the settings, and shows each change as it is made.
  useEffect(() => { game.current?.hold(tuning || !!panel || !!dueling) }, [tuning, panel, dueling])
  // A pick that wasn't made at the table, as when the page was closed on it, comes before anything else.
  const due = picksOf(player).length > 0 && !!hud && !hud.encounter && !panel && !dueling && !tuning && !finds.length && !settled
  useEffect(() => { if (due) opens.current('pick') }, [due])
  const shaded = !!panel || !!dueling
  useEffect(() => { game.current?.shade(shaded) }, [shaded])
  const quiet = !!panel && isQuiet(panel.screen)
  useEffect(() => { game.current?.sit(quiet) }, [quiet])
  const playing = !!dueling && !dueling.foe
  useEffect(() => { game.current?.table(playing) }, [playing])
  /** Gets up from the table. Told: the player has seen there what became of the ante. */
  const over = async (told?: Told) => {
    if (!dueling || leaving.current) return
    // What was told at the table is settled, so there is nothing to wait for: the world is back at once.
    if (told && !dueling.duel.older) {
      since.won ||= told.won === true
      world.has(told.player)
      if (told.take) takePick(told.take.pick, told.take.name, text => game.current?.onSay(text))
      save('dueled', dueling.duel.id, true)
      game.current?.dueled(told.won)
      setDueling(null)
      return
    }
    leaving.current = true
    const g = game.current, { id, foe } = dueling.duel
    let won: boolean | null = null
    try {
      const o = await insist(() => world.leave(id), setSilent, () => game.current !== g)
      won = o.won
      since.won ||= won === true
      if (dueling.duel.older) game.current?.onSay(`That was the duel with ${foe} that you were still in the middle of.`)
      else if (won !== null && o.card) setSettled({ n: Date.now(), won, card: o.card, foe })
      else game.current?.onSay(won === null ? dueling.duel.fun ? 'Nobody won.' : 'Nobody won. You both keep your cards.' : won ? 'You won.' : 'You lost.')
    } catch (e) { if (game.current !== g) return; g?.onSay((e as Error).message) } finally { leaving.current = false }
    save('dueled', id, true)
    // How another duel went is nothing to whoever was met meanwhile.
    game.current?.dueled(dueling.duel.older ? null : won)
    setDueling(null)
  }
  /** Pays to be let off the duel whose ante is on the screen. What goes wrong is told there. */
  const payOff = async () => {
    const { duel } = dueling!
    await world.payOff(duel.id)
    game.current?.onSay(`You paid ${duel.payOff!.price} coins, so there is no duel. You keep your ${duel.yours}.`)
    game.current?.dueled(null)
    setDueling(null)
  }
  /** The deck was changed at the ante: the duel is with the deck as it is now. */
  const refit = async () => {
    const now = await world.refit(dueling!.duel.id)
    setDueling(d => d && { ...d, deck: 'done', duel: { ...d.duel, ...now, older: d.duel.older } })
    return now
  }
  const shutDeck = () => void refit().catch(e => { setDueling(d => d && { ...d, deck: 'behind' }); game.current?.onSay((e as Error).message) })
  const begin = async () => {
    const duel = dueling!.deck === 'behind' ? { ...dueling!.duel, ...await refit() } : dueling!.duel
    setDueling({ duel, foe: null })
  }
  // A duel skipped, by whoever is working on the game: it never was.
  useEffect(() => whenSkipped(now => {
    if (now) world.has(now)
    if (!dueling) return
    save('dueled', dueling.duel.id, true)
    if (dueling.duel.older) game.current?.dueled(null); else game.current?.skipped()
    setDueling(null)
  }), [dueling])
  const foe = hud?.encounter?.foe, inside = game.current?.sim.area
  const way = inside?.deep ? `Back to the ${inside.name.replace(/^The /, '')}` : undefined
  return (
    <div className="play" onContextMenu={e => e.preventDefault()}>
      <div ref={host} className="host" />
      {/* What stands at the edge: the widgets put theirs into these too (Edge.tsx). */}
      <div className="edge">
        <nav className="bar">
          <button onClick={onLeave}><kbd>Esc</kbd>Menu</button>
          <button data-settings onClick={e => { e.currentTarget.blur(); setTuning(v => !v) }}>Settings</button>
          <MusicToggle />
          {buttons.filter(s => (s.show ? s.show(player) : player)).map(s => <button key={s.name} onClick={() => setPanel({ screen: s })}>{s.button!.label}</button>)}
          {player && <Coins n={player.coins} />}
          <span className="fps">{hud?.fps ?? 0} fps</span>
        </nav>
        <div className="left">
          {help && (
            <div className="help">
              <b>Hold left</b> or <b>click</b> to walk · <b>Right</b> attack or enter, and point the slash with the cursor · in town, <b>right</b> talks and looks · <b>Space</b> or the mouse’s <b>forward button</b> jump · <b>M</b> map · <b>V</b> camera · <b>H</b> hide this
            </div>
          )}
        </div>
        <div className="top">{hud && <div className="place" key={hud.place} style={{ '--c': COLOR_ACCENT[hud.region] } as React.CSSProperties}>{hud.place}</div>}</div>
        <div className="right"><canvas ref={map} hidden={hud?.indoors} className={`map${teleport ? ' there' : ''}`} width={200} height={200} /></div>
        <div className="foot">
          {said && <div className="said" key={said.n}>{said.text}</div>}
          {hud?.prompt && !foe && <div className="prompt"><kbd>Right-click</kbd>{hud.prompt}</div>}
        </div>
        {hud?.town && <button className="exit" onClick={e => { e.currentTarget.blur(); game.current?.leave() }}>{hud.town}</button>}
      </div>
      {hud && game.current && WIDGETS.map(({ name, component: C }) => <C key={name} game={game.current!} hud={hud} player={player} />)}
      {tuning && <SettingsPanel game={game.current} onClose={() => setTuning(false)} />}
      {/* A card that comes is seen to come: not under a screen that is open or while two meet, but after it. */}
      {shaded || hud?.encounter || !game.current ? null : finds[0] ? <Arrival key={finds[0].n} of={finds[0]} game={game.current} onGone={() => gone(finds[0].n)} /> : settled && <Arrival key={settled.n} of={{ n: settled.n, card: settled.card, coins: 0 }} foe={settled.foe} lost={!settled.won} game={game.current} onGone={unsettle} />}
      {dueling?.foe && (dueling.deck === 'open' ? <EditDeck back="Back to the ante" staked={dueling.duel.fun ? undefined : dueling.duel.yours} onClose={shutDeck} />
        : <Ante duel={dueling.duel} foe={dueling.foe} onBegin={begin} onDeck={dueling.duel.lands || dueling.deck ? () => setDueling(d => d && { ...d, deck: 'open' }) : undefined} onPay={payOff} onRolled={now => setDueling(d => d && { ...d, duel: { ...d.duel, ...now } })} />)}
      {dueling && !dueling.foe && <Suspense fallback={<div className="sheet"><p className="trouble">Shuffling…</p></div>}><Table duel={dueling.duel} onOver={told => void over(told)} exit={way} /></Suspense>}
      {dueling && silent && <Silent onLeave={onLeave} />}
      {panel && game.current && <Opened key={panel.screen.name} {...panel} game={game.current} onClose={shut} open={opens.current} say={game.current.onSay} />}
      {foe?.traits && !dueling && (
        <div className="meet" role="status">
          <h2>{foe.name}</h2>
          <p className="pips" aria-label={`Strength ${foe.traits.strength} of 5`}>{'\u25c6'.repeat(foe.traits.strength)}{'\u25c7'.repeat(5 - foe.traits.strength)}</p>
          <p className="life">{facing?.them ? `${facing.them.life} life` : '\u00a0'}</p>
          <p>{hud?.encounter?.how === 'challenge' ? 'A duel? So be it!' : 'Caught you! Now we duel!'}</p>
        </div>
      )}
    </div>
  )
}

function Opened({ screen, ...props }: { screen: Screen } & ScreenProps) {
  const { onClose } = props, C = screen.component
  useEscape(screen.ownEscape ? () => {} : onClose)
  return <Suspense fallback={<div className="sheet"><p className="trouble">{screen.waiting ?? 'One moment\u2026'}</p></div>}><C {...props} /></Suspense>
}
