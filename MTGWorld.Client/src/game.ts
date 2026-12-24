import { Input } from './input.ts'
import { drawMinimap } from './minimap.ts'
import { Overlay } from './overlay.ts'
import { HD2D } from './styles/hd2d.ts'
import { Iso2D } from './styles/iso2d.ts'
import { Iso3D } from './styles/iso3d.ts'
import type { StyleId, StyleView } from './styles/view.ts'
import { type Encounter, Sim } from './world/sim.ts'

export interface Hud {
  place: string
  region: number
  town: boolean
  prompt: string | null
  encounter: Encounter | null
  fps: number
}

export const STYLES: { id: StyleId; key: string; name: string; make: (host: HTMLElement) => StyleView }[] = [
  { id: 'iso2d', key: 'Digit1', name: 'Pixel isometric', make: h => new Iso2D(h) },
  { id: 'iso3d', key: 'Digit2', name: 'Low-poly isometric', make: h => new Iso3D(h) },
  { id: 'hd2d', key: 'Digit3', name: 'HD-2D diorama', make: h => new HD2D(h) },
]

/** One walk through the world. Changing style swaps the picture and leaves the walk as it was. */
export class Game {
  readonly sim: Sim
  style: StyleId
  onHud: (h: Hud) => void = () => {}
  onSay: (text: string) => void = () => {}
  onKey: (code: string) => void = () => {}
  map: HTMLCanvasElement | null = null
  largeMap = false
  paused = false
  private readonly stage: HTMLElement
  private view: StyleView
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

  constructor(host: HTMLElement, style: StyleId, color: number, seed: number) {
    this.sim = new Sim(seed, color)
    this.style = style
    this.stage = document.createElement('div')
    this.stage.className = 'stage'
    host.appendChild(this.stage)
    this.view = STYLES.find(s => s.id === style)!.make(this.stage)
    this.overlay = new Overlay(host)
    this.input = new Input(this.overlay.canvas)
    this.input.onKey = c => this.key(c)
    this.input.onWheel = by => this.view.zoom(by)
    this.input.onClick = (x, y) => {
      if (this.paused || this.sim.encounter) return
      const at = this.view.pick(x, y)
      if (at) this.sim.walkTo(at.x, at.y)
    }
    this.watch = new ResizeObserver(() => this.resize())
    this.watch.observe(host)
    this.resize()
    this.raf = requestAnimationFrame(this.loop)
  }

  setStyle(id: StyleId) {
    if (id === this.style) return
    this.view.dispose()
    this.style = id
    this.view = STYLES.find(s => s.id === id)!.make(this.stage)
    this.version = -1
    this.resize()
  }

  private key(code: string) {
    if (code === 'KeyE' || code === 'Space' || code === 'Enter') {
      if (this.sim.encounter) this.sim.dismiss()
      else if (!this.paused) this.sim.enter()
    } else if (code === 'KeyQ') this.view.turn?.(-1)
    else if (code === 'KeyR') this.view.turn?.(1)
    else if (code === 'KeyV') { const name = this.view.variant?.(); this.onSay(name ? `Look: ${name}` : 'This style has only one look.') }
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
    if (!this.paused) {
      const push = this.input.axis(), a = view.axes()
      let x = push.x * a.rx + push.y * a.ux, y = push.x * a.ry + push.y * a.uy
      if (!x && !y && this.input.dragging) {
        const at = view.pick(this.input.pointer.x, this.input.pointer.y)
        if (at) {
          const dx = at.x - sim.player.x, dy = at.y - sim.player.y, d = Math.hypot(dx, dy)
          if (d > 0.25) { const s = Math.min(1, d / 1.2) / d; x = dx * s; y = dy * s }
        }
      }
      sim.step(dt, { x, y })
    }
    if (sim.version !== this.version) { view.load(sim.area); this.version = sim.version }
    if (sim.notice) { this.onSay(sim.notice); sim.notice = null }
    view.frame(sim, dt)
    this.overlay.frame(sim, view, dt)
    if (this.tick++ % 6 === 0) {
      if (this.map) drawMinimap(this.map, sim, this.largeMap)
      const n = sim.near
      this.onHud({
        place: sim.placeName, region: sim.regionHere, town: sim.area.kind === 'town', encounter: sim.encounter, fps: this.fps,
        prompt: n ? (n.kind === 'exit' ? 'Leave town' : n.kind === 'door' ? n.name : `Enter ${n.name}`) : null,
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
