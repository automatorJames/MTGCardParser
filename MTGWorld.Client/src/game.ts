import { Input } from './input.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
import { Pacer } from './pacer.ts'
import { settings } from './settings.ts'
import { WHIP, Whip } from './whip.ts'
import { type Encounter, Sim, SLASH, type Steer } from './world/sim.ts'

export interface Hud {
  place: string
  region: number
  prompt: string | null
  encounter: Encounter | null
  fps: number
}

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
  private readonly input: Input
  private readonly watch: ResizeObserver
  /** The hand's try at striking behind after a blow, and where the player was headed as it began. */
  private whip: { hand: Whip; steer: Steer } | null = null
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
    this.input.onLeft = () => this.goToCursor()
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
  }

  /** Holds the world still and stops listening to the player, or goes on. */
  hold(on: boolean) {
    this.held = on
    this.input.enabled = !on
    if (on) { this.sim.stop(); this.whip = null }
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
    const steer = this.steer()
    this.sim.act(this.aim())
    this.input.trail = []
    this.whip = this.sim.flickable === null ? null : { hand: new Whip(performance.now() / 1000), steer }
  }

  /** Follows the cursor through a try at striking behind. While it is away from the front the player runs on as they were, until the try fails; then they go after it, wherever it has got to. */
  private whipping(): Steer | null {
    const run = this.sim.flickable, w = this.whip, p = this.sim.player
    if (run === null || !w) return null
    const a = this.view.project(p.x, p.y, p.z), b = this.view.project(p.x + Math.cos(run), p.y + Math.sin(run), p.z), head = this.view.project(p.x, p.y, p.z + 1.4)
    if (!a || !b || !head) return null
    const l = Math.hypot(b.x - a.x, b.y - a.y) || 1, ux = (b.x - a.x) / l, uy = (b.y - a.y) / l, tall = Math.max(1, a.y - head.y)
    const mid = (a.y + head.y) / 2
    let ahead = Infinity
    const take = (c: { x: number; y: number }, at: number) => {
      const dx = (c.x - a.x) / tall, dy = (c.y - mid) / tall
      ahead = dx * ux + dy * uy
      return w.hand.sample(ahead, dx * uy - dy * ux, at)
    }
    for (const c of this.input.trail.splice(0)) if (take(c, c.at) === 'done') break
    if (w.hand.state !== 'done' && this.input.pointer) take(this.input.pointer, performance.now() / 1000)
    if (w.hand.state === 'done') this.sim.flick()
    if (w.hand.state === 'done' || w.hand.state === 'failed') { this.whip = null; return null }
    return ahead < WHIP.home ? w.steer : null
  }

  /** Which way a blow goes: towards the cursor as seen from where the slash is drawn, which is above the ground. */
  private aim(): number | undefined {
    const c = this.input.pointer, at = c && this.view.pick(c.x, c.y), p = this.sim.player
    return at ? Math.atan2(at.y + SLASH.up / this.view.slope - p.y, at.x - p.x) : undefined
  }

  /** Sends the player to what is under the cursor. Guards stand tall, so they are looked for on the screen, not on the ground. */
  private goToCursor() {
    const c = this.input.pointer, { sim, view } = this
    if (!c) return
    const guard = sim.actors.find(a => {
      if (a.traits?.behavior !== 'guard') return false
      const feet = view.project(a.x, a.y, 0), head = view.project(a.x, a.y, 1.8 * a.size)
      return !!feet && !!head && c.y < feet.y && c.y > head.y && Math.abs(c.x - feet.x) < (feet.y - head.y) * 0.32
    })
    const at = view.pick(c.x, c.y)
    if (guard) sim.visit(guard)
    else if (at) sim.walkTo(at.x, at.y)
  }

  /** The direction in the world from the player to the cursor. */
  private toCursor(): number | undefined {
    const c = this.input.pointer, at = c && this.view.pick(c.x, c.y), p = this.sim.player
    return at ? Math.atan2(at.y - p.y, at.x - p.x) : undefined
  }

  /** While the left button is held the player goes after the cursor: at a full walk when it is some way off, slower near it, and not at all under it. */
  private steer(): Steer {
    const still = { x: 0, y: 0 }, c = this.input.pointer, p = this.sim.player
    if (!this.input.leading) return still
    this.sim.stop()
    const feet = this.view.project(p.x, p.y, p.z), head = this.view.project(p.x, p.y, p.z + 1.4)
    if (!c || !feet || !head) return still
    // Measured on the screen from the whole of the player, whose head stands well above the ground it covers.
    const tall = Math.max(1, feet.y - head.y)
    const off = Math.hypot(c.x - feet.x, c.y - Math.max(head.y, Math.min(feet.y, c.y)))
    const pace = Math.min(1, (off - tall * 0.42) / (tall * 0.7)), to = this.toCursor()
    if (pace <= 0 || to === undefined) return still
    return { x: Math.cos(to) * Math.max(0.25, pace), y: Math.sin(to) * Math.max(0.25, pace) }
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
    sim.slope = view.slope
    sim.horizon = 15 * Math.max(1, view.distance)
    if (!this.held) sim.step(dt, this.whipping() ?? this.steer())
    this.show()
    if (sim.notice) { this.onSay(sim.notice); sim.notice = null }
    if (sim.happenings.length) {
      view.react(sim.happenings)
      this.overlay.react(sim.happenings, sim)
      sim.happenings = []
    }
    view.frame(sim, dt)
    this.overlay.frame(sim, view, dt)
    // A meeting is brief, so its coming and going is shown at once.
    const news = this.met !== sim.encounter
    this.met = sim.encounter
    if (this.tick++ % 6 === 0 || news) {
      if (this.map) drawMinimap(this.map, sim, this.largeMap)
      const n = sim.near
      this.onHud({
        place: sim.placeName, region: sim.regionHere, encounter: sim.encounter, fps: this.fps,
        prompt: sim.guard ? `Challenge the ${sim.guard.name}` : n ? (n.kind === 'exit' ? 'Leave town' : n.kind === 'door' ? n.name : `Enter ${n.name}`) : null,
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
    this.stage.remove()
  }
}
