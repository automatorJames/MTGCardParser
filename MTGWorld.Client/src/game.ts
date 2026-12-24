import { Feet, fit, type Pulse, STRETCH } from './feet.ts'
import { Input } from './input.ts'
import { REST } from './stick.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
import { Pacer } from './pacer.ts'
import { settings } from './settings.ts'
import { Sound } from './sound/sound.ts'
import { gloom, HELD } from './world/day.ts'
import { type Encounter, type Interest, isActor, Sim, SLASH, type Steer } from './world/sim.ts'

export interface Hud {
  place: string
  region: number
  prompt: string | null
  /** The town, house or dungeon the player is in, if they are in one, as one would say where they are leaving. */
  town: string | null
  indoors: boolean
  encounter: Encounter | null
  fps: number
}

const theName = (name: string) => `the ${name.replace(/^The /, '')}`

/** One walk through the world: the loop that joins the simulation, the picture and the player's hands. */
export class Game {
  readonly sim: Sim
  onHud: (h: Hud) => void = () => {}
  onSay: (text: string) => void = () => {}
  onKey: (code: string) => void = () => {}
  map: HTMLCanvasElement | null = null
  largeMap = false
  private readonly stage: HTMLElement
  private readonly view: Diorama
  private readonly overlay: Overlay
  private readonly sound = new Sound()
  private readonly input: Input
  private readonly feet = new Feet()
  /** Whether the blow being struck was begun while the player was being led, and so is turned by how the mouse moves. */
  private led = false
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

  constructor(host: HTMLElement, color: number, seed: number) {
    this.sim = new Sim(seed, color)
    this.stage = document.createElement('div')
    this.stage.className = 'stage'
    host.appendChild(this.stage)
    this.view = new Diorama(this.stage)
    this.overlay = new Overlay(host)
    this.input = new Input(this.overlay.canvas)
    this.input.onKey = c => this.key(c)
    this.input.onWheel = by => this.view.zoom(by)
    this.input.onLeft = () => { this.goToCursor(); this.takeHold() }
    this.input.onRight = () => this.act()
    this.unheard = settings.subscribe(() => this.apply())
    this.apply()
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
  }

  private apply() {
    const s = settings.get()
    this.view.apply(s)
    this.overlay.particles = s.particles
    this.pacer.cap = s.cap
    this.sound.apply(s)
    this.sim.peace(!s.mobs)
  }

  /** The music, if steps and jumps are to keep to it. */
  private get pulse(): Pulse | null { return settings.get().beat ? this.sound.pulse : null }

  /** What time it is, or is held at. */
  get hour(): number { const { day } = settings.get(); return day === 'passes' ? this.sim.hour : HELD[day] }

  /** Holds the world still and stops listening to the player, or goes on. */
  hold(on: boolean) {
    this.held = on
    this.input.enabled = !on
    if (on) { this.input.release(); this.sim.stop() }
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

  private act() {
    const { input } = this
    // Struck while the player is being led, a blow goes ahead to begin with, and the least flick sends it elsewhere.
    if (input.leading && !this.led) input.blade.start(input.way.bearing, REST)
    this.sim.act(this.aim())
    // From this very moment, or the start of the flick would turn the player.
    input.striking = this.led = input.leading && this.sim.sinceSwing < SLASH.time
  }

  /** An angle on the ground as it looks on the screen, where the ground is seen aslant; and the other way about. */
  private onScreen(a: number): number { return Math.atan2(Math.sin(a) * this.view.squat, Math.cos(a)) }
  private onGround(a: number): number { return Math.atan2(Math.sin(a) / this.view.squat, Math.cos(a)) }

  /** Which way a blow goes: towards the cursor as seen from where the slash is drawn, which is above the ground. */
  private aim(): number | undefined {
    const pushed = this.led ? this.input.blade.bearing : this.input.leading ? this.input.way.bearing : null
    if (pushed !== null) return this.onGround(pushed)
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
      ...sim.actors.filter(a => (a.lines.length || a.traits?.behavior === 'guard') && covers(a.x, a.y, 1.8 * a.size, 0.32)),
      // Furniture is solid, and found by its own shape.
      ...sim.area.sites.filter(s => s.kind === 'thing' && !s.piece && covers(s.x, s.y, 2, 0.5)),
    ].filter(o => !wall || o.y > wall.y - 0.1)
    // What stands nearest the viewer is in front.
    return found.sort((a, b) => b.y - a.y)[0] ?? wall?.site ?? null
  }

  /** Sends the player to what is under the cursor. */
  private goToCursor() {
    const c = this.input.pointer, it = this.under(), at = c && this.view.pick(c.x, c.y)
    if (it) this.sim.visit(it)
    else if (at) this.sim.walkTo(at.x, at.y)
  }

  /** Takes hold of the stick, pushed towards the cursor as seen from the player, so that a press sets off that way; or at rest, if it is right over them. */
  private takeHold() {
    const c = this.input.pointer, at = c && this.view.pick(c.x, c.y), p = this.sim.player
    const x = at ? at.x - p.x : 0, y = at ? at.y - p.y : 0
    this.input.way.start(Math.hypot(x, y) > 0.5 ? this.onScreen(Math.atan2(y, x)) : null)
  }

  /** What to pick out under the cursor, which is only done while the player stands still. */
  private hovered(): Interest | null {
    const { sim } = this, p = sim.player
    if (this.held || this.input.leading || sim.encounter || sim.path.length || !sim.grounded(p) || Math.hypot(p.vx, p.vy) > 0.15) return null
    return this.under()
  }

  /** Leaves the house, the town or the dungeon the player is in. */
  leave() { this.sim.leave() }

  private prompt(): string | null {
    const { near: n, guard, target: t, ambusher, speech, calm } = this.sim
    // An ambush is for the player to answer unprompted.
    if (ambusher || speech) return null
    if (calm) {
      if (!t) return null
      if (isActor(t)) return `Talk to ${t.name}`
      if (t.kind === 'exit') return 'Go outside'
      if (t.kind === 'door') return `Enter ${theName(t.name)}`
      return `${t.piece === 'chest' ? (this.sim.chestOpen ? 'Close' : 'Open') : (t.verb ?? 'Look at')} the ${t.name.toLowerCase()}`
    }
    if (n && this.sim.area.kind === 'dungeon') {
      const den = this.sim.area.den!
      if (n.kind === 'exit') return 'Go outside'
      if (n.piece === 'chest') return `${this.sim.chestOpen ? 'Close' : 'Open'} the chest`
      if (n.piece === 'fire' && den.fires.some(f => f.site === n && !f.lit)) return 'Strike the brazier'
      return `${n.verb ?? 'Look at'} the ${n.name.toLowerCase()}`
    }
    return guard ? `Challenge the ${guard.name}` : n ? `Enter ${n.name}` : null
  }

  /** While the left button is held the player goes the way the stick is pushed, always at the same pace. */
  private steer(): Steer {
    if (!this.input.leading) return { x: 0, y: 0, released: true }
    this.sim.stop()
    const { bearing } = this.input.way
    if (bearing === null) return { x: 0, y: 0 }
    const to = this.onGround(bearing)
    return { x: Math.cos(to), y: Math.sin(to) }
  }

  private resize() {
    const w = Math.max(1, this.stage.clientWidth), h = Math.max(1, this.stage.clientHeight)
    this.view.resize(w, h)
    this.overlay.resize(w, h)
  }

  private readonly loop = (now: number) => {
    this.raf = requestAnimationFrame(this.loop)
    if (!this.pacer.ready(now)) return
    const dt = Math.min(0.05, (now - this.last) / 1000)
    this.last = now
    this.advance(dt)
    this.frames++
    if (now - this.since > 500) { this.fps = Math.round((this.frames * 1000) / (now - this.since)); this.frames = 0; this.since = now }
  }

  /** Sees that the area drawn is the one the player is in, which everything to do with the screen relies on. */
  private show() {
    if (this.sim.version === this.version) return
    this.view.load(this.sim.area)
    this.version = this.sim.version
  }

  private advance(dt: number) {
    const { sim, view } = this
    this.show()
    const pulse = this.pulse
    if (sim.sinceSwing >= SLASH.time) this.led = false
    this.input.striking = this.led
    // A jump lasts a little longer or shorter so as to land with the music; not shorter if there is something to clear.
    sim.airs = pulse && ((natural, clearing) => fit(natural, clearing ? STRETCH.clearing : STRETCH.short, STRETCH.long, pulse))
    sim.slope = view.slope
    sim.horizon = 15 * Math.max(1, view.distance)
    if (!this.held) sim.step(dt, { ...this.steer(), aim: this.aim(), slow: this.input.slow })
    this.show()
    if (sim.notice) { this.onSay(sim.notice); sim.notice = null }
    if (sim.happenings.length) {
      view.react(sim.happenings)
      this.overlay.react(sim.happenings, sim)
      this.sound.react(sim.happenings, sim, pulse)
      sim.happenings = []
    }
    const hover = this.hovered()
    view.mark(hover)
    this.overlay.canvas.style.cursor = hover ? 'pointer' : ''
    const p = sim.player, { hour } = this
    this.feet.step(dt, sim.encounter || this.held || sim.oof !== null ? 0 : Math.hypot(p.vx, p.vy), sim.grounded(p), sim.wading, sim.area.kind === 'dungeon' && pulse ? { ...pulse, walk: null } : pulse)
    view.frame(sim, dt, this.feet.pose, hour)
    this.overlay.frame(sim, view, dt, hover, this.feet)
    if (this.input.leading && this.input.pointer) this.overlay.hub(this.input.pointer, this.input.way)
    this.sound.frame(sim, this.feet, gloom(hour) > 0.5)
    // A meeting is brief, so its coming and going is shown at once.
    const news = this.met !== sim.encounter
    this.met = sim.encounter
    if (this.tick++ % 6 === 0 || news) {
      if (this.map && sim.area.kind !== 'room' && sim.area.kind !== 'dungeon') drawMinimap(this.map, sim, this.largeMap)
      this.onHud({
        place: sim.placeName, region: sim.regionHere, encounter: sim.encounter, fps: this.fps,
        prompt: this.prompt(), town: sim.area.kind === 'town' ? sim.area.name : sim.area.kind === 'world' ? null : theName(sim.area.name), indoors: sim.area.kind === 'room' || sim.area.kind === 'dungeon',
      })
    }
  }

  dispose() {
    cancelAnimationFrame(this.raf)
    this.watch.disconnect()
    this.unheard()
    this.input.dispose()
    this.view.dispose()
    this.overlay.dispose()
    this.sound.dispose()
    this.stage.remove()
  }
}
