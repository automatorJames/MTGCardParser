import { Input } from './input.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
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
  private pressed: { x: number; y: number; steer: Steer } | null = null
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
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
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
    // Where the cursor was and where the player was headed, in case a flick follows.
    this.pressed = this.input.pointer && { ...this.input.pointer, steer: this.steer() }
    this.sim.act(this.aim())
  }

  /** Watches for the cursor being thrown back against the way the player runs, just after a blow. Until it is clear whether it was, they run on as they were. */
  private flicking(): Steer | null {
    const run = this.sim.flickable, from = this.pressed, c = this.input.pointer, p = this.sim.player
    if (run === null || !from || !c) return null
    const a = this.view.project(p.x, p.y, p.z), b = this.view.project(p.x + Math.cos(run), p.y + Math.sin(run), p.z), head = this.view.project(p.x, p.y, p.z + 1.4)
    if (!a || !b || !head) return null
    const l = Math.hypot(b.x - a.x, b.y - a.y) || 1, dx = c.x - from.x, dy = c.y - from.y
    const back = -(dx * (b.x - a.x) + dy * (b.y - a.y)) / l
    if (back > (a.y - head.y) * 0.6 && back > Math.hypot(dx, dy) * 0.7) this.sim.flick()
    return back > 10 ? from.steer : null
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
    if (!this.input.leading) return { ...still, released: true }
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
    sim.step(dt, this.flicking() ?? this.steer())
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
    this.input.dispose()
    this.view.dispose()
    this.overlay.dispose()
    this.stage.remove()
  }
}
