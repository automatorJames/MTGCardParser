import { heightOf } from './art/bestiary.ts'
import { Feet, fit, fitTwo, type Pulse, STRETCH } from './feet.ts'
import { Input } from './input.ts'
import { Lead } from './lead.ts'
import { drawMinimap, framed, SPAN, wordAt } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
import { Pacer } from './pacer.ts'
import { hasMusic, settings } from './settings.ts'
import { type Opponent, Sound } from './sound/sound.ts'
import { leaving } from './world/leaving.ts'
import { gloom, HELD } from './world/day.ts'
import { promptOf } from './world/places/index.ts'
import { type Actor, type Encounter, type Interest, isActor, Sim, SLASH, type Snapshot, type Steer, type Want } from './world/sim.ts'
import { inRow } from './world/sim/walk.ts'
import type { Night } from './world/systems/night.ts'

export interface Hud {
  place: string
  region: number
  prompt: string | null
  /** What the button says that leaves the town, house, dungeon or painting the player is in, if they are in one. */
  town: string | null
  indoors: boolean
  encounter: Encounter | null
  fps: number
}


/** One walk through the world: the loop that joins the simulation, the picture and the player's hands. */
export class Game {
  readonly sim: Sim
  onHud: (h: Hud) => void = () => {}
  onSay: (text: string) => void = () => {}
  onKey: (code: string) => void = () => {}
  /** A card found, or a shop to trade in, which is for the game's cards to see to. */
  onWant: (w: Want) => void = () => {}
  /** It is time to keep how things stand (sim.snapshot): at once, as when a place is entered or left, or when it suits. */
  onKeep: (atOnce: boolean) => void = () => {}
  private sinceKept = 0
  private keptIn: number
  private map: HTMLCanvasElement | null = null
  private readonly unmapped = new AbortController()
  /** How many tiles across the small map shows, out in the world and in a town. */
  private readonly spans = { world: SPAN.usual, town: Infinity }
  private readonly stage: HTMLElement
  private readonly view: Diorama
  private readonly overlay: Overlay
  private readonly sound = new Sound()
  private readonly input: Input
  private readonly feet = new Feet()
  private readonly lead = new Lead()
  /** Which way the player is being led, and how hard, if they are. */
  private heading: { way: number; hard: number } | null = null
  private readonly watch: ResizeObserver
  private readonly pacer = new Pacer()
  private readonly unheard: () => void
  /** Holds the world still, while it goes on being drawn. */
  private held = false
  private raf = 0
  private last = performance.now()
  private version = -1
  private tick = 0
  private met: Encounter | null = null
  private frames = 0
  private since = performance.now()
  private fps = 0
  private covered = false
  /** Whether a screen lies over the world, and whether what is seen of the world under it is out of date. */
  private shaded = false
  private stale = true

  /** from is a game to go on with, and released how many sets are out (Sim.released). */
  constructor(host: HTMLElement, color: number, seed: number, how: { from?: Snapshot; figure?: number; released?: number; fours?: readonly number[] } = {}) {
    this.sim = new Sim(seed, color, undefined, how)
    this.keptIn = this.sim.version
    this.stage = document.createElement('div')
    this.stage.className = 'stage'
    host.appendChild(this.stage)
    this.view = new Diorama(this.stage)
    this.overlay = new Overlay(host)
    this.input = new Input(this.overlay.canvas)
    this.input.onKey = c => this.key(c)
    this.input.onWheel = by => this.view.zoom(by)
    this.input.onLeft = () => { if (!this.hear()) this.goToCursor() }
    this.input.onRight = () => { if (this.sim.scene) this.hear(); else this.act() }
    this.unheard = settings.subscribe(() => this.apply())
    this.apply()
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
    addEventListener('pagehide', this.gone)
  }

  /** The page is left for good. What it had on the graphics card is given back at once, and not whenever the browser next tidies up, by when it may have been loaded several times over. */
  private readonly gone = (e: PageTransitionEvent) => { if (!e.persisted) this.dispose() }

  private apply() {
    const s = settings.get()
    this.view.apply(s)
    this.overlay.particles = s.particles
    this.pacer.cap = s.cap
    this.sound.apply({ music: hasMusic(s) ? s.music : 0, sounds: s.sounds })
    this.sim.peace(!s.mobs)
    this.sim.held = s.day === 'passes' ? null : HELD[s.day]
  }

  private get span(): number { return this.spans[this.sim.area.kind === 'town' ? 'town' : 'world'] }

  /** Draws the map on this from now on. The wheel over it brings it nearer or further, and the land stays as it is; and a click goes there, for whoever is working on the game. */
  mapOn(c: HTMLCanvasElement) {
    this.map = c
    const { signal } = this.unmapped
    c.addEventListener('wheel', e => {
      e.preventDefault()
      const { area } = this.sim, whole = Math.max(area.w, area.h)
      if (!e.deltaY) return
      this.spans[area.kind === 'town' ? 'town' : 'world'] = Math.max(SPAN.least, Math.min(whole, Math.min(whole, this.span) * (e.deltaY < 0 ? 0.8 : 1.25)))
      drawMinimap(c, this.sim, this.span)
    }, { signal, passive: false })
    c.addEventListener('pointermove', e => { const k = c.width / c.clientWidth; c.title = wordAt(this.sim, c.width, this.span, e.offsetX * k, e.offsetY * k) }, { signal })
    c.addEventListener('click', e => {
      if (!settings.get().teleport || this.held) return
      const { area, player } = this.sim, { ox, oy, s } = framed(area, player.x, player.y, c.width, this.span), k = c.width / c.clientWidth
      this.beam(ox + (e.offsetX * k) / s, oy + (e.offsetY * k) / s)
    }, { signal })
  }

  /** Puts the player down at a spot, for whoever is working on the game. */
  beam(x: number, y: number) { if (this.sim.teleport(x, y)) this.view.fresh = true }

  /** The music, if there is any and steps and jumps are to keep to it. */
  private get pulse(): Pulse | null { return settings.get().beat ? this.sound.pulse : null }

  /** What time it is, or is held at. */
  get hour(): number { return this.sim.hour }

  /** Holds the world still and stops listening to the player, or goes on. */
  hold(on: boolean) {
    this.held = on
    this.input.enabled = !on
    if (on) this.sim.stop()
  }

  /** The player sits down to a duel, over which nothing is seen of the world, so nothing of it is drawn; or gets up from it. */
  table(on: boolean) {
    this.covered = on
    this.sound.table(on)
  }

  /** A screen is opened over the world, or shut. What shows of the world beneath it is a still picture: drawing it on and on would leave a slow machine no time for the screen itself. */
  shade(on: boolean) {
    this.shaded = on
    this.stale = true
  }

  /** The player sits down to something they may be a while over, which has the quiet music, or gets up from it. */
  sit(on: boolean) { this.sound.sit(on) }

  /** Makes a noise of the page's own, by its name in sound/noises. force says how much of it, however that one takes it. */
  noise(name: string, force = 1) { this.sound.noise(name, force) }
  /** A few notes going up, out of the chord the land's music is on: for a card that comes, and more of them for a rarer one. */
  chime(much: number) { this.sound.chime(much) }
  /** Where a spot of the world is on the screen, so high above the ground. */
  spot(x: number, y: number, up: number) { return this.view.project(x, y, up) }

  /** The two who have met are to have a duel, and the world waits for it. Until it begins there is music to look each other in the eye by. */
  duel(who: Opponent) {
    const foe = this.sim.encounter?.foe
    this.sim.duel()
    this.sound.face({ ...who, look: foe?.look, name: foe?.name }, this.sim)
  }

  /** The duel is over, or came to nothing. */
  dueled(won: boolean | null) {
    this.sim.dismiss(won === true)
    this.sound.part()
    this.onKeep(true)
    if (won !== null) this.sound.outcome(won)
  }

  /** The duel never was: nothing is told of it, and whoever it was with is out of the way. */
  skipped() {
    this.sim.skip()
    this.sound.part()
    this.onKeep(true)
  }

  private key(code: string) {
    if (code === 'KeyE') this.sim.enter()
    else if (code === 'KeyF') this.sim.swing(this.aim())
    else if (code === 'Space') this.sim.jump()
    else if (code.startsWith('Shift')) this.act()
    else if (code === 'KeyV') this.onSay(`Camera: ${this.view.variant()}`)
    else if (code === 'Equal' || code === 'NumpadAdd') this.view.zoom(1)
    else if (code === 'Minus' || code === 'NumpadSubtract') this.view.zoom(-1)
    this.onKey(code)
  }

  /** The one button for doing things. Pointed at someone or something too far off for it, it sends the player there to do it. */
  private act() {
    const { sim } = this, pointed = this.under()
    const busy = sim.calm || sim.target || sim.guard || sim.near || sim.threatened || sim.ambusher || sim.encounter || sim.scene || sim.systems.some(s => s.prompt?.(sim))
    if (pointed && !busy) sim.visit(pointed)
    else sim.act(this.aim(), sim.calm ? pointed : null)
  }

  /** Which way a blow goes: towards the cursor as seen from where the slash is drawn, which is above the ground. */
  private aim(): number | undefined {
    const c = this.input.pointer, at = c && this.view.pick(c.x, c.y), p = this.sim.player
    if (!at) return undefined
    const x = at.x - p.x, y = at.y + SLASH.up / this.view.slope - p.y
    // Right over the player it points nowhere.
    return Math.hypot(x, y) > 0.2 ? Math.atan2(y, x) : undefined
  }

  /** What there is under the cursor to do something with. People and things stand tall, so they are looked for on the screen, not on the ground. */
  private under(): Interest | null {
    const c = this.input.pointer, { sim, view } = this
    if (!c) return null
    const covers = (x: number, y: number, tall: number, wide: number) => {
      const feet = view.project(x, y, 0), head = view.project(x, y, tall)
      return !!feet && !!head && c.y < feet.y && c.y > head.y && Math.abs(c.x - feet.x) < (feet.y - head.y) * wide
    }
    const wall = view.over(c.x, c.y)
    const found: Interest[] = [
      ...sim.actors.filter(a => (a.lines.length || a.soul || a.serves || a.traits?.behavior === 'guard') && covers(a.x, a.y, 1.8 * a.size, 0.32)).map(a => a.serves ?? a),
      // Furniture is solid, and found by its own shape.
      ...sim.area.sites.filter(s => s.kind === 'thing' && !s.piece && covers(s.x, s.y, 2, 0.5)),
    ].filter(o => !wall || o.y > wall.y - 0.1)
    // What stands nearest the viewer is in front.
    return found.sort((a, b) => b.y - a.y)[0] ?? wall?.site ?? null
  }

  /** Whether the cursor is on what somebody is saying. */
  private get onSaid(): boolean { const c = this.input.pointer, b = this.overlay.said; return !!c && !!b && c.x >= b.x && c.x <= b.x + b.w && c.y >= b.y && c.y <= b.y + b.h }

  /** A click goes on with what is being said: anywhere during a talk, and else on the bubble itself. True if that is what it did. */
  private hear(): boolean {
    const { sim } = this, of = sim.speech?.of
    if (!of || sim.encounter) return false
    if (sim.talking) { sim.hear(); return true }
    if (!this.onSaid) return false
    // Whoever has more to say in town says the next of it, as if spoken to again.
    if (sim.calm && (isActor(of) ? !of.serves && (of.lines.length > 1 || !!of.soul) : of.kind === 'thing' && (of.lines?.length ?? 0) > 1)) sim.visit(of)
    else sim.speech = null
    return true
  }

  /** Sends the player to what is under the cursor. */
  private goToCursor() {
    const c = this.input.pointer, it = this.under(), at = c && this.view.pick(c.x, c.y)
    if (it) this.sim.visit(it)
    else if (at) this.sim.walkTo(at.x, at.y)
  }

  /** What to pick out under the cursor, which is only done while the player stands still. */
  private hovered(): Interest | null {
    const { sim } = this, p = sim.player
    if (this.held || this.input.leading || sim.encounter || sim.path.length || !sim.grounded(p) || Math.hypot(p.vx, p.vy) > 0.15) return null
    return this.under()
  }

  /** The mob under the cursor, whether or not there is anything to do with it, and also on the walk. One that lies in wait isn't given away. */
  private foe(): Actor | null {
    const c = this.input.pointer, { sim, view } = this
    if (!c || this.held || sim.encounter) return null
    const wall = view.over(c.x, c.y)
    return sim.actors.filter(a => {
      if (!a.traits || a.mood === 'hidden' || a.mood === 'fallen' || (wall && a.y <= wall.y - 0.1)) return false
      const tall = heightOf(a.look) * a.size, feet = view.project(a.x, a.y, a.z), head = view.project(a.x, a.y, a.z + tall), edge = view.project(a.x + Math.max(0.4, a.traits.girth[0], a.traits.girth[1]) * a.size, a.y, a.z)
      // A little slack all round, as it is on the move.
      return !!feet && !!head && !!edge && c.y < feet.y + 6 && c.y > head.y - 6 && Math.abs(c.x - feet.x) < Math.abs(edge.x - feet.x) + 6
    }).sort((a, b) => b.y - a.y)[0] ?? null
  }

  /** Leaves the house, the town or the dungeon the player is in. */
  leave() { this.sim.leave() }

  private prompt(): string | null {
    const { sim } = this, { near: n, guard, target: t, ambusher, speech, calm } = sim
    // An ambush is for the player to answer unprompted.
    if (ambusher || speech || sim.scene) return null
    for (const s of sim.systems) { const use = s.prompt?.(sim); if (use) return use }
    if (calm) return !t ? null : isActor(t) ? `Talk to ${t.name}` : promptOf(sim, t)
    // With something at their heels the button is for that.
    if (sim.pressed) return null
    return guard ? `Challenge the ${guard.name}` : n ? promptOf(sim, n) : null
  }

  /** While the left button is held the player goes after the cursor: at a full walk when it is some way off, slower near it, and not at all under it. */
  private steer(dt: number): Steer {
    const still = { x: 0, y: 0 }, c = this.input.pointer, p = this.sim.player
    this.heading = null
    if (!this.input.leading) { this.lead.rest(); return { ...still, released: true } }
    this.sim.stop()
    const feet = this.view.project(p.x, p.y, p.z), head = this.view.project(p.x, p.y, p.z + 1.4)
    if (!c || !feet || !head) return still
    // Measured on the screen from the whole of the player, whose head stands well above the ground it covers.
    const tall = Math.max(1, feet.y - head.y)
    const off = Math.hypot(c.x - feet.x, c.y - Math.max(head.y, Math.min(feet.y, c.y)))
    const pace = Math.min(1, (off - tall * 0.42) / (tall * 0.7)), ahead = this.lead.step(c, feet, dt), at = this.view.pick(ahead.x, ahead.y)
    if (pace <= 0 || !at) return still
    const way = Math.atan2(at.y - p.y, at.x - p.x), hard = Math.max(0.25, pace)
    this.heading = { way, hard }
    return { x: Math.cos(way) * hard, y: Math.sin(way) * hard, to: at }
  }

  private resize() {
    const w = Math.max(1, this.stage.clientWidth), h = Math.max(1, this.stage.clientHeight)
    this.view.resize(w, h)
    this.overlay.resize(w, h)
    this.stale = true
  }

  private readonly loop = (now: number) => {
    this.raf = requestAnimationFrame(this.loop)
    if (this.covered) { this.last = now; return }
    if (!this.pacer.ready(now)) return
    // A frame's time can lie a moment before the one the game began at, and nothing here is ready for a clock below nought.
    const dt = Math.max(0, Math.min(0.05, (now - this.last) / 1000))
    if (!this.shaded) this.view.took(now - this.last)
    this.last = now
    this.advance(dt)
    this.frames++
    if (now - this.since > 500) { this.fps = Math.round((this.frames * 1000) / (now - this.since)); this.frames = 0; this.since = now }
  }

  /** Sees that the area drawn is the one the player is in, which everything to do with the screen relies on. */
  private show() {
    if (this.sim.version === this.version) return
    this.sound.arrive(this.sim)
    this.view.load(this.sim.area)
    this.version = this.sim.version
    this.stale = true
  }

  private advance(dt: number) {
    const { sim, view } = this
    this.show()
    const pulse = this.pulse
    // A jump lasts a little longer or shorter so as to land with the music; not shorter if there is something to clear.
    sim.airs = pulse && ((natural, clearing, atOnce, twice) => { const by = atOnce ? { ...pulse, late: 0 } : pulse; return twice ? fitTwo(natural, by) : fit(natural, clearing ? STRETCH.clearing : STRETCH.short, STRETCH.long, by) })
    sim.slope = view.slope
    // A blow goes back the way the last one came if it follows within a beat, or what a hand makes of one.
    sim.measure = pulse ? 2.3 / pulse.rate : 0.7
    sim.horizon = 15 * Math.max(1, view.distance)
    if (!this.held) sim.step(dt, { ...this.steer(dt), aim: this.aim() })
    this.show()
    if (sim.version !== this.keptIn || (this.sinceKept += dt) > 5) { this.onKeep(sim.version !== this.keptIn); this.keptIn = sim.version; this.sinceKept = 0 }
    if (sim.notice) { this.onSay(sim.notice); sim.notice = null }
    for (const w of sim.wants.splice(0)) this.onWant(w)
    // After enough hops in time the tune is played hard for as long as the row goes on, and every landing is felt.
    const roused = !!pulse && !this.held && inRow(sim)
    this.sound.rouse(roused)
    if (roused && sim.happenings.some(h => h.kind === 'land' && h.actor === sim.player)) view.jolt()
    if (sim.happenings.length) {
      view.react(sim.happenings)
      this.overlay.react(sim.happenings, sim)
      this.sound.react(sim.happenings, sim, pulse)
      for (const s of view.shows) if (s.happened) for (const h of sim.happenings) s.happened(h, this.overlay, sim)
      sim.happenings = []
    }
    const p = sim.player, { hour } = this
    this.feet.step(dt, sim.encounter || this.held || sim.oof !== null ? 0 : Math.hypot(p.vx, p.vy), sim.grounded(p), sim.wading, sim.area.kind === 'dungeon' && pulse ? { ...pulse, walk: null } : pulse)
    if (!this.shaded || this.stale) this.draw(dt, hour)
    this.sound.frame(sim, this.feet, gloom(hour) > 0.5)
    // A meeting is brief, so its coming and going is shown at once.
    const news = this.met !== sim.encounter
    this.met = sim.encounter
    if (this.tick++ % (this.shaded ? 20 : 6) === 0 || news) {
      if (this.map && !this.shaded && sim.area.kind !== 'room' && sim.area.kind !== 'dungeon') drawMinimap(this.map, sim, this.span)
      this.onHud({
        place: sim.placeName, region: sim.regionHere, encounter: sim.encounter, fps: this.fps,
        prompt: this.prompt(), town: leaving(sim), indoors: sim.area.kind === 'room' || sim.area.kind === 'dungeon',
      })
    }
  }

  private draw(dt: number, hour: number) {
    const { sim, view } = this, hover = this.hovered()
    this.stale = false
    view.mark(hover)
    this.overlay.canvas.style.cursor = hover || this.onSaid ? 'pointer' : ''
    view.light(this.input.pointer && !sim.encounter && !this.held ? view.pick(this.input.pointer.x, this.input.pointer.y) : null, dt, hour)
    view.frame(sim, dt, this.feet.pose, hour)
    // Whoever is saying something has their name over that already.
    const foe = this.foe(), says = sim.system<Night>('night').words.some(w => w.a === foe)
    this.overlay.frame(sim, view, dt, hover, says ? null : foe, this.feet)
    for (const s of view.shows) s.overlay?.(sim, this.overlay, view, dt)
    if (this.heading && !sim.encounter && !this.held) this.overlay.arrow(sim.player, this.heading.way, this.heading.hard, view)
  }

  dispose() {
    cancelAnimationFrame(this.raf)
    removeEventListener('pagehide', this.gone)
    this.watch.disconnect()
    this.unheard()
    this.unmapped.abort()
    this.input.dispose()
    this.view.dispose()
    this.overlay.dispose()
    this.sound.dispose()
    this.stage.remove()
  }
}
