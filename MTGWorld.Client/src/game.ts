import { Input } from './input.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
import { type Encounter, Sim, type Steer } from './world/sim.ts'

/** follow: the player goes after the cursor, and the left button acts. click: the left button says where to go, or leads while it is held. */
export type MouseMode = 'follow' | 'click'
const MODE_KEY = 'overworld.mouse'

export interface Hud {
  mode: MouseMode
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
  private mode: MouseMode = localStorage.getItem(MODE_KEY) === 'click' ? 'click' : 'follow'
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
    this.input.onLeft = () => { if (this.mode === 'follow') this.act(); else this.goToCursor() }
    this.input.onJump = () => this.sim.jump()
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
  }

  private key(code: string) {
    if (code === 'KeyE') this.sim.enter()
    else if (code === 'KeyF') this.sim.swing(this.toCursor())
    else if (code === 'Space') this.toggleMouse()
    else if (code.startsWith('Shift')) this.act()
    else if (code === 'KeyV') this.onSay(`Camera: ${this.view.variant()}`)
    else if (code === 'Equal' || code === 'NumpadAdd') this.view.zoom(1)
    else if (code === 'Minus' || code === 'NumpadSubtract') this.view.zoom(-1)
    this.onKey(code)
  }

  toggleMouse() {
    this.mode = this.mode === 'follow' ? 'click' : 'follow'
    localStorage.setItem(MODE_KEY, this.mode)
    this.sim.stop()
    this.onSay(this.mode === 'follow' ? 'Mouse: you follow the cursor' : 'Mouse: click to move, or hold to lead')
  }

  private act() { this.sim.act(this.toCursor()) }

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

  /** The player goes after the cursor: at a full walk when it is some way off, slower near it, and not at all under it. */
  private steer(): Steer {
    const still = { x: 0, y: 0 }, c = this.input.pointer, p = this.sim.player
    if (this.mode === 'click') {
      if (!this.input.leading) return still
      this.sim.stop()
    }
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
    sim.step(dt, this.steer())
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
        mode: this.mode, place: sim.placeName, region: sim.regionHere, encounter: sim.encounter, fps: this.fps,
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
