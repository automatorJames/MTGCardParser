import { Input } from './input.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { Diorama } from './render/diorama.ts'
import { type Encounter, Sim } from './world/sim.ts'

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
  private raf = 0
  private last = performance.now()
  private version = -1
  private tick = 0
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
    this.input.onClick = (x, y) => {
      if (this.sim.encounter) return
      const at = this.view.pick(x, y)
      if (at) this.sim.walkTo(at.x, at.y)
    }
    this.input.onStrike = (x, y) => {
      const at = this.view.pick(x, y), p = this.sim.player
      this.sim.swing(at ? Math.atan2(at.y - p.y, at.x - p.x) : undefined)
    }
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
  }

  private key(code: string) {
    if (code === 'KeyE' || code === 'Enter') {
      if (this.sim.encounter) this.sim.dismiss()
      else this.sim.enter()
    } else if (code === 'Space') this.sim.jump()
    else if (code === 'KeyF' || code === 'KeyJ') this.sim.swing()
    else if (code === 'KeyV') this.onSay(`Camera: ${this.view.variant()}`)
    else if (code === 'Equal' || code === 'NumpadAdd') this.view.zoom(1)
    else if (code === 'Minus' || code === 'NumpadSubtract') this.view.zoom(-1)
    this.onKey(code)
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

  private advance(dt: number) {
    const { sim, view } = this
    // The camera looks north, so the screen's up is the world's north.
    const push = this.input.axis()
    let x = push.x, y = -push.y
    if (!x && !y && this.input.dragging) {
      const at = view.pick(this.input.pointer.x, this.input.pointer.y)
      if (at) {
        const dx = at.x - sim.player.x, dy = at.y - sim.player.y, d = Math.hypot(dx, dy)
        if (d > 0.25) { const s = Math.min(1, d / 1.2) / d; x = dx * s; y = dy * s }
      }
    }
    sim.step(dt, { x, y })
    if (sim.version !== this.version) { view.load(sim.area); this.version = sim.version }
    if (sim.notice) { this.onSay(sim.notice); sim.notice = null }
    if (sim.happenings.length) {
      view.react(sim.happenings)
      this.overlay.react(sim.happenings, sim)
      sim.happenings = []
    }
    view.frame(sim, dt)
    this.overlay.frame(sim, view, dt)
    if (this.tick++ % 6 === 0) {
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
