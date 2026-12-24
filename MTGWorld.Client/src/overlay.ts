import type { Sim } from './world/sim.ts'
import type { StyleView } from './styles/view.ts'

// Marks drawn over the world in the same way in every style: names, warnings, where one is headed, and dust.

interface Puff { x: number; y: number; age: number; size: number }

export class Overlay {
  readonly canvas = document.createElement('canvas')
  private readonly g = this.canvas.getContext('2d')!
  private puffs: Puff[] = []
  private last = 0
  private clock = 0

  constructor(host: HTMLElement) {
    this.canvas.className = 'overlay'
    host.appendChild(this.canvas)
  }

  frame(sim: Sim, view: StyleView, dt: number) {
    const { g } = this, me = sim.player
    this.clock += dt
    g.clearRect(0, 0, this.canvas.width, this.canvas.height)

    if (me.stride - this.last > 0.55 || me.stride < this.last) {
      if (me.stride > this.last) this.puffs.push({ x: me.x - Math.cos(me.facing) * 0.15, y: me.y - Math.sin(me.facing) * 0.15, age: 0, size: 3 + Math.random() * 3 })
      this.last = me.stride
    }
    this.puffs = this.puffs.filter(p => (p.age += dt) < 0.45)
    for (const p of this.puffs) {
      const at = view.project(p.x, p.y, 0.05 + p.age * 0.35)
      if (!at) continue
      const s = Math.round(p.size + p.age * 10)
      g.fillStyle = `rgba(255,246,225,${0.42 * (1 - p.age / 0.45)})`
      g.fillRect(Math.round(at.x - s / 2), Math.round(at.y - s / 2), s, s)
    }

    const goal = sim.path[sim.path.length - 1]
    if (goal) {
      const at = view.project(goal.x, goal.y, 0.02), r = 9 + Math.sin(this.clock * 7) * 2
      if (at) { g.strokeStyle = 'rgba(255,240,190,.9)'; g.lineWidth = 2.5; g.beginPath(); g.ellipse(at.x, at.y, r * 1.4, r * 0.8, 0, 0, 7); g.stroke() }
    }

    g.textAlign = 'center'
    for (const s of sim.area.sites) {
      const d = Math.hypot(s.x - me.x, s.y - me.y), reach = s.kind === 'door' ? 5 : s.kind === 'exit' ? 6 : 11
      if (d > reach) continue
      const up = s.kind === 'keep' ? 7.2 : s.kind === 'town' ? 2.9 : s.kind === 'dungeon' ? 1.9 : s.kind === 'door' ? 1.6 : 0.8
      const at = view.project(s.x, s.y, up)
      if (at) this.text(s.kind === 'exit' ? 'To the overworld' : s.name, at.x, at.y, s.kind === 'keep' ? 19 : 15, Math.min(1, (reach - d) / 2))
    }
    for (const a of sim.actors) {
      if (a.strength === 0) continue
      const d = Math.hypot(a.x - me.x, a.y - me.y)
      if (d > 10) continue
      const at = view.project(a.x, a.y, 1.85)
      if (!at) continue
      if (a.mood === 'chase') {
        const hop = Math.abs(Math.sin(Math.min(0, a.timer) * 7)) * 8 * Math.max(0, 1 + a.timer * 1.2)
        this.text('!', at.x, at.y - 9 - hop, 26, 1, '#ff5a3c')
      } else if (a.mood === 'dazed') this.text('\u2026', at.x, at.y - 9, 20, 0.9)
      const n = a.strength, w = 6
      g.globalAlpha = Math.min(1, (10 - d) / 3)
      for (let i = 0; i < n; i++) {
        const x = Math.round(at.x + (i - (n - 1) / 2) * (w + 2)), y = Math.round(at.y)
        g.fillStyle = 'rgba(20,12,28,.85)'; g.fillRect(x - w / 2 - 1, y - 1, w + 2, w + 2)
        g.fillStyle = ['#8fd06a', '#d6d65a', '#f0b040', '#f07a3a', '#e8403a'][n - 1]; g.fillRect(x - w / 2, y, w, w)
      }
      g.globalAlpha = 1
    }
  }

  private text(s: string, x: number, y: number, size: number, alpha: number, fill = '#fff6dc') {
    const { g } = this
    g.globalAlpha = Math.max(0, alpha)
    g.font = `700 ${size}px Georgia, serif`
    g.lineJoin = 'round'
    g.lineWidth = 4
    g.strokeStyle = 'rgba(24,14,32,.85)'
    g.strokeText(s, x, y)
    g.fillStyle = fill
    g.fillText(s, x, y)
    g.globalAlpha = 1
  }

  resize(w: number, h: number) { this.canvas.width = w; this.canvas.height = h }
  dispose() { this.canvas.remove() }
}
