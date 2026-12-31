import { type PointerEvent, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { type Gate, gateOf, TOLL } from '../../world/robbers/gates.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { settings } from '../../settings.ts'
import { LANDS, type Site, type Territory } from '../../world/area.ts'
import { held, holder, pushOf } from '../../world/factions/board.ts'
import { fill, midway, SIDES } from '../../world/factions/words.ts'
import { lodgerOf, lordOf, postOf } from '../../world/guardians/index.ts'
import { rivalsOut } from '../../world/mobs.ts'
import { chartOf } from '../../world/systems/chart.ts'
import { linksOf, MOST_LINKS } from '../../world/systems/links.ts'
import { inWords, realm } from '../../world/systems/territories.ts'
import { tidingsOf } from '../../world/systems/tidings.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { Next } from './Next.tsx'
import { drawChart, type Look, type Pointed, pointedAt, whereabouts } from './chart.ts'
import './map.css'

const MOST = 9
const WHAT: Record<string, string> = { town: 'A town', keep: 'A keep', castle: 'A castle', dungeon: 'A dungeon', shrine: 'A ring of stones', landmark: 'A sight', pass: 'A gate', home: 'Your parents\u2019 house' }

/** The big map: whose land is whose, where one is, and what is afoot. */
export default function MapScreen({ with: w, game, onClose }: ScreenProps) {
  const { sim } = game, list = sim.world.territories!, canvas = useRef<HTMLCanvasElement>(null), look = useRef<Look>({ x: sim.world.w / 2, y: sim.world.h / 2, zoom: 0 }), drag = useRef<{ x: number; y: number; far: number } | null>(null)
  const point = useRef<Pointed>(null), [tip, setTip] = useState<{ of: NonNullable<Pointed>; x: number; y: number } | null>(null)
  const { board } = realm(sim), { towns, threat } = linksOf(sim), news = tidingsOf(sim).all

  const least = () => { const c = canvas.current!; return Math.min(c.width, c.height) / (sim.world.w + 8) }
  const bound = useCallback((l: Look): Look => {
    const c = canvas.current!, zoom = Math.max(least(), Math.min(MOST, l.zoom)), half = (n: number, all: number) => (n / zoom >= all ? null : n / zoom / 2)
    const keep = (at: number, h: number | null, all: number) => (h === null ? all / 2 : Math.max(h - 5, Math.min(all - h + 5, at)))
    return { zoom, x: keep(l.x, half(c.width, sim.world.w), sim.world.w), y: keep(l.y, half(c.height, sim.world.h), sim.world.h) }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => {
    const c = canvas.current!, g = c.getContext('2d')!, fit = () => { c.width = c.clientWidth; c.height = c.clientHeight; look.current = bound(look.current) }, watch = new ResizeObserver(fit), began = performance.now()
    fit()
    // Opened to show where something is.
    if ((w as { at?: { x: number; y: number } } | undefined)?.at) find((w as { at: { x: number; y: number } }).at)
    watch.observe(c)
    let raf = 0
    const loop = (now: number) => { raf = requestAnimationFrame(loop); drawChart(g, sim, look.current, c.width, c.height, (now - began) / 1000, point.current) }
    raf = requestAnimationFrame(loop)
    /** The wheel brings nearer what is under the cursor. */
    const wheel = (e: WheelEvent) => {
      e.preventDefault()
      const l = look.current, zoom = Math.max(least(), Math.min(MOST, l.zoom * (e.deltaY < 0 ? 1.25 : 0.8))), u = e.offsetX - c.width / 2, v = e.offsetY - c.height / 2
      look.current = bound({ zoom, x: l.x + u / l.zoom - u / zoom, y: l.y + v / l.zoom - v / zoom })
    }
    c.addEventListener('wheel', wheel, { passive: false })
    const key = (e: KeyboardEvent) => { if (e.code === 'KeyM') { e.stopPropagation(); onClose() } }
    window.addEventListener('keydown', key, true)
    return () => { cancelAnimationFrame(raf); watch.disconnect(); c.removeEventListener('wheel', wheel); window.removeEventListener('keydown', key, true) }
  }, [sim, bound, onClose])

  const move = (e: PointerEvent) => {
    const c = canvas.current!, d = drag.current, { offsetX: x, offsetY: y } = e.nativeEvent, l = look.current
    if (d) {
      d.far += Math.hypot(x - d.x, y - d.y)
      look.current = bound({ ...l, x: l.x - (x - d.x) / l.zoom, y: l.y - (y - d.y) / l.zoom })
      d.x = x; d.y = y
    }
    const at = d && d.far > 4 ? null : pointedAt(sim, l, c.width, c.height, x, y)
    point.current = at
    setTip(at && { of: at, x, y })
  }
  const up = (e: PointerEvent) => {
    const c = canvas.current!, l = look.current, still = drag.current && drag.current.far < 4, { offsetX: x, offsetY: y } = e.nativeEvent
    drag.current = null
    if (still && settings.get().teleport && !sim.trail.length) { game.beam(l.x + (x - c.width / 2) / l.zoom, l.y + (y - c.height / 2) / l.zoom); onClose() }
  }
  const find = (at: { x: number; y: number }) => { look.current = bound({ x: at.x, y: at.y, zoom: Math.max(look.current.zoom, 4) }) }
  const seen = useMemo(() => { const { seen } = chartOf(sim); return Math.round((seen.reduce((n, v) => n + v, 0) / seen.length) * 100) }, [sim])
  const siteOf = (id: number) => sim.world.sites.find(s => s.id === id)!, days = threat && threat.due - sim.day

  return (
    <div className="sheet chart" role="dialog" aria-label="The map">
      <div className="land">
        <canvas ref={canvas} onPointerMove={move} onPointerDown={e => { e.currentTarget.setPointerCapture(e.pointerId); drag.current = { x: e.nativeEvent.offsetX, y: e.nativeEvent.offsetY, far: 0 } }} onPointerUp={up} onPointerLeave={() => { point.current = null; setTip(null) }} />
        {tip && <Tip {...tip} sim={sim} />}
      </div>
      <aside>
        <header><h2>Day {sim.day + 1}</h2><small>{seen}% of the world seen</small><button className="close" onClick={onClose}>Close</button></header>
        <Next sim={sim} onFind={find} />
        <section>
          <h3>Who has what</h3>
          <ul className="sides">{LANDS.map(side => {
            const n = held(board, side), c = board.campaign, at = c?.by === side ? list[c.at - 1] : null
            return (
              <li key={side} style={{ '--c': COLOR_ACCENT[side] } as React.CSSProperties}>
                <b>{fill('{by}', { by: SIDES[side] })}</b>
                <span className="flags" role="img" aria-label={`${n} patches besides its own heart`} title={`${n === 1 ? 'A flag' : 'Flags'} for each stretch of land it holds beside its own. They change hands at dawn.`}>{Array.from({ length: n }, (_, i) => <i key={i} />)}</span>
                <span className="push" role="meter" aria-label="How hard it is pushing" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(pushOf(board, side) * 100)} title="How hard it is pushing. Beating its creatures wears it down"><i style={{ width: `${pushOf(board, side) * 100}%` }} /></span>
                {at && c && <button className="march" onClick={() => find(at)}>On its way to {midway(at.name)}. {fill('{n} more of its creatures beaten turns it back.', { n: inWords(c.left) })}</button>}
              </li>
            )
          })}</ul>
        </section>
        <section>
          <h3>Friends of yours</h3>
          <p className="life" aria-label={`${Math.min(MOST_LINKS, towns.size)} of ${MOST_LINKS}`}>{Array.from({ length: MOST_LINKS }, (_, i) => <span key={i} className={i < towns.size ? 'on' : ''}>{'\u2665'}</span>)}<small>{towns.size ? `${Math.min(MOST_LINKS, towns.size)} more life in duels on the road${towns.size < 3 ? ', and a card more against guardians' : towns.size < MOST_LINKS ? ', and two cards more against guardians' : ', and two cards and a land more against guardians'}` : 'A town you help gives you a life in duels on the road, and a card more against guardians'}</small></p>
          <ul className="friends">
            {threat && <li className="trouble"><button className="plain" onClick={() => find(siteOf(threat.town))}><b>{siteOf(threat.town).name}</b> The {threat.name} is at the gate. {days === 1 ? 'One day' : fill('{n} days', { n: inWords(days!) })} left.</button></li>}
            {[...towns.keys()].filter(id => id !== threat?.town).map(id => <li key={id}><button className="plain" onClick={() => find(siteOf(id))}><b>{siteOf(id).name}</b></button></li>)}
          </ul>
        </section>
        <section className="news">
          <h3>Of late</h3>
          {news.length ? <ul>{[...news].reverse().slice(0, 14).map((p, i, all) => <li key={i} style={{ '--c': p.color === null ? '#8a7a66' : COLOR_ACCENT[p.color] } as React.CSSProperties}>{p.day !== all[i - 1]?.day && <small>Day {p.day + 1}</small>}{p.text}</li>)}</ul> : <p>Nothing yet. News comes at dawn.</p>}
        </section>
        <footer><button onClick={() => find(whereabouts(sim))}>Where am I?</button><span>Wheel to look closer, hold and drag to move</span></footer>
      </aside>
    </div>
  )
}

function Tip({ of, x, y, sim }: { of: NonNullable<Pointed>; x: number; y: number; sim: ScreenProps['game']['sim'] }) {
  return <div className="tip" style={{ left: x, top: y, transform: `translate(${x > 560 ? 'calc(-100% - 16px)' : '16px'}, ${y > 480 ? 'calc(-100% - 8px)' : '14px'})` }}>{'site' in of ? <AboutSite s={of.site} sim={sim} /> : <AboutLand t={of.territory} sim={sim} />}</div>
}

const AFTER_DARK: Record<Gate, string> = { free: 'Lets anyone in after dark.', toll: `Lets you in after dark for ${TOLL} coins.`, shut: 'Shut after dark, and without lanterns.' }
function AboutSite({ s, sim }: { s: Site; sim: ScreenProps['game']['sim'] }) {
  const t = s.territory ? sim.world.territories![s.territory - 1] : null, by = t && SIDES[holder(realm(sim).board, t)], { towns, threat } = linksOf(sim)
  return (
    <>
      <b>{s.name}</b>
      <p>{WHAT[s.kind] ?? 'A place'}{t ? `${s.kind === 'castle' || s.kind === 'keep' ? ' of' : ' in'} ${midway(t.name)}` : ' on nobody\u2019s land'}{s.pass ? (s.pass.closed ? ', barred' : ', open') : ''}.</p>
      {s.kind === 'castle' && <p>{fill('{by}’s banner flies over it.', { by: by! })}</p>}
      {s.kind === 'keep' && <AboutKeep s={s} beaten={sim.beaten} />}
      {towns.has(s.id) && <p className="friend">{'\u2665'} A friend of yours since day {towns.get(s.id)!.since + 1}.</p>}
      {s.kind === 'town' && <p>{AFTER_DARK[gateOf(sim, s)]}</p>}
      {threat?.town === s.id && <p className="bad">The {threat.name} is at the gate.</p>}
    </>
  )
}

/** Who is still to be beaten in a keep. */
function AboutKeep({ s, beaten }: { s: Site; beaten: ReadonlySet<string> }) {
  const lord = lordOf(s.region), lodger = lodgerOf(s.region), won = beaten.has(postOf(lord))
  return <p>{won ? `You have beaten ${lord.name}.` : `${lord.name} holds court at the end of it.`} {beaten.has(postOf(lodger)) ? `${lodger.name} is gone.` : `${lodger.name}, who guards a trove, is ${won ? 'still in there' : 'somewhere in there too'}.`}</p>
}

function AboutLand({ t, sim }: { t: Territory; sim: ScreenProps['game']['sim'] }) {
  const { board } = realm(sim), side = holder(board, t), guests = board.guests[t.id], lives = guests?.of ?? side, since = board.since[t.id]
  const folk = rivalsOut(sim.released)[lives].map(k => k.name), some = folk.filter((_, i) => i % Math.max(1, Math.floor(folk.length / 4)) === 0).slice(0, 4)
  return (
    <>
      <b>{t.name}</b>
      <p>{t.heart ? fill('The heart of {by}’s land. It never changes hands.', { by: SIDES[side] }) : fill(since > 0 ? `{by} has had it since day ${since + 1}.` : '{by} has always had it.', { by: SIDES[side] })}</p>
      {board.quiet[t.id] ? <p className="bad">Hunted out. Nobody is about.</p> : <p>You may meet: {some.join(', ')}.</p>}
      {guests && <p className="bad">{fill('{by} has sent its bigger ones.', { by: SIDES[guests.of] })}</p>}
      {board.campaign?.at === t.id && <p className="bad">{fill('{by} is coming for it.', { by: SIDES[board.campaign.by] })}</p>}
    </>
  )
}
