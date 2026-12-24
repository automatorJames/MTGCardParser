import { hex, type RGB } from './art/pixels.ts'
import { MOODS } from './art/palette.ts'
import type { Diorama } from './render/diorama.ts'
import { hash2 } from './world/rng.ts'
import type { Happening, Sim } from './world/sim.ts'

// Marks drawn flat over the world: names, warnings, where one is headed, and dust, leaves and sparks.

interface Bit { x: number; y: number; up: number; vx: number; vy: number; vup: number; age: number; life: number; size: number; color: RGB }

const DUST: RGB = [255, 246, 225], SPARK = hex('#ffe08a'), LOOT_COLOR = ['', '#ffffff', '#bfe3ff', '#ffe066', '#ff9a4d'], STEEL = hex('#dfe6f0'), SPLASH = hex('#d8f4ff')

export class Overlay {
  readonly canvas = document.createElement('canvas')
  private readonly g = this.canvas.getContext('2d')!
  private bits: Bit[] = []
  /** Whether dust, leaves and sparks are shown. */
  particles = true
  /** Words that rise from where something happened. */
  private cries: { text: string; x: number; y: number; age: number }[] = []
  private last = 0
  private clock = 0

  constructor(host: HTMLElement) {
    this.canvas.className = 'overlay'
    host.appendChild(this.canvas)
  }

  private burst(x: number, y: number, n: number, color: RGB, speed: number, lift: number, size = 5) {
    if (!this.particles) return
    for (let i = 0; i < n; i++) {
      const a = Math.random() * 6.28, s = speed * (0.4 + Math.random() * 0.6)
      this.bits.push({ x, y, up: 0.15, vx: Math.cos(a) * s, vy: Math.sin(a) * s, vup: lift * (0.4 + Math.random() * 0.8), age: 0, life: 0.35 + Math.random() * 0.35, size: size * (0.6 + Math.random() * 0.8), color })
    }
  }

  react(happenings: readonly Happening[], sim: Sim) {
    for (const h of happenings) {
      switch (h.kind) {
        case 'jump': this.burst(h.x, h.y, 4, DUST, 1.2, 0.6); break
        case 'die': this.burst(h.x, h.y, 16, DUST, 2.6, 2.6, 6); break
        case 'parry': this.burst(h.x, h.y, 26, SPARK, 6, 4, 6); this.cries.push({ text: 'Parried!', x: h.x, y: h.y, age: 0 }); break
        case 'spin': this.burst(h.x, h.y, 8, DUST, 2.6, 0.8); break
        case 'bolt': this.burst(h.x, h.y, 18, DUST, 3, 2, 7); this.cries.push({ text: 'Bye!', x: h.x, y: h.y, age: 0 }); break
        case 'trip': this.burst(h.x, h.y, 9, DUST, 2, 1.6); break
        case 'land': this.burst(h.x, h.y, 7, DUST, 2.2, 0.8); break
        case 'hit': this.burst(h.x, h.y, 10, SPARK, 3.5, 3); break
        case 'block': this.burst(h.x, h.y, 5, STEEL, 2.4, 2.4, 4); break
        case 'rustle': this.burst(h.x, h.y, 3, MOODS[h.region].leaf, 0.8, 1.8, 4); break
        case 'pop': this.burst(h.x, h.y, 26, MOODS[h.region].leaf, 4, 4.5, 7); break
        case 'fall': { const k = Math.floor(h.y) * sim.area.w + Math.floor(h.x); this.burst(h.x, h.y, 14, sim.area.level[k] === 0 ? SPLASH : DUST, 1.6, 3.4); break }
      }
    }
  }

  frame(sim: Sim, view: Diorama, dt: number) {
    const { g } = this, me = sim.player
    this.clock += dt
    g.clearRect(0, 0, this.canvas.width, this.canvas.height)

    if (me.stride - this.last > 0.55 || me.stride < this.last) {
      if (this.particles && me.stride > this.last) this.bits.push({ x: me.x - Math.cos(me.facing) * 0.15, y: me.y - Math.sin(me.facing) * 0.15, up: 0.05, vx: 0, vy: 0, vup: 0.4, age: 0, life: 0.45, size: 5, color: DUST })
      this.last = me.stride
    }
    this.bits = this.bits.filter(p => (p.age += dt) < p.life)
    for (const p of this.bits) {
      p.x += p.vx * dt
      p.y += p.vy * dt
      p.up = Math.max(0.03, p.up + p.vup * dt)
      if (p.vup > 1 || p.vup < 0) p.vup -= 9 * dt
      const at = view.project(p.x, p.y, p.up)
      if (!at) continue
      const s = Math.round(p.size)
      g.fillStyle = `rgba(${p.color.map(Math.round).join()},${0.85 * (1 - p.age / p.life)})`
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
      const up = s.kind === 'keep' ? 7.2 : s.kind === 'town' ? 2.9 : s.kind === 'shrine' ? 4.3 : s.kind === 'dungeon' ? 1.9 : s.kind === 'door' ? 1.6 : 0.8
      const at = view.project(s.x, s.y, up)
      if (at) this.text(s.kind === 'exit' ? 'To the overworld' : s.name, at.x, at.y, s.kind === 'keep' ? 19 : 15, Math.min(1, (reach - d) / 2))
    }
    for (const a of sim.actors) {
      const t = a.traits
      if (!t || a.mood === 'hidden' || a.mood === 'fallen') continue
      const d = Math.hypot(a.x - me.x, a.y - me.y)
      if (d > 11) continue
      const at = view.project(a.x, a.y, a.z + 1.95 * a.size)
      if (!at) continue
      if (a.stun > 0) this.stars(at.x, at.y, a.size)
      else if (a.mood === 'notice') this.text('!', at.x, at.y - 9 - Math.sin(Math.max(0, a.timer) * 7) * 8, 28, 1, '#ff5a3c')
      // Two marks mean it is faster than the player.
      else if (a.mood === 'chase') this.text(t.pace > 1 ? '!!' : '!', at.x, at.y - 9, 24, 1, '#ff5a3c')
      if (t.behavior === 'flee') {
        if (a.mood === 'bolt' && Math.random() < dt * 40) this.burst(a.x, a.y, 1, DUST, 0.8, 1.2, 7)
        g.globalAlpha = 1
        if (a.mood === 'peek') this.sweat(at.x, at.y, view.project(a.x, a.y, a.z))
        // The better the loot, the more it glitters.
        for (let i = 0; i < 1 + t.loot; i++) {
          const n = Math.floor(this.clock * 2.5 + i / 3), p = (this.clock * 2.5 + i / 3) % 1
          const q = view.project(a.x + (hash2(n, i, 1) - 0.5) * 0.9, a.y, 0.2 + hash2(n, i, 2) * 1.2 + p * 0.3)
          if (q) this.glint(q.x, q.y, Math.sin(p * Math.PI) * (4 + t.loot), LOOT_COLOR[t.loot])
        }
        continue
      }
      const n = t.strength, w = 6
      g.globalAlpha = Math.min(1, (11 - d) / 3)
      for (let i = 0; i < n; i++) {
        const x = Math.round(at.x + (i - (n - 1) / 2) * (w + 2)), y = Math.round(at.y)
        g.fillStyle = 'rgba(20,12,28,.85)'; g.fillRect(x - w / 2 - 1, y - 1, w + 2, w + 2)
        g.fillStyle = ['#8fd06a', '#d6d65a', '#f0b040', '#f07a3a', '#e8403a'][n - 1]; g.fillRect(x - w / 2, y, w, w)
      }
      g.globalAlpha = 1
    }
    this.cue(sim, view)
    this.cries = this.cries.filter(c => (c.age += dt) < 0.9)
    for (const c of this.cries) {
      const at = view.project(c.x, c.y, 1.6 + c.age)
      if (at) this.text(c.text, at.x, at.y, 26, Math.min(1, (0.9 - c.age) * 3), '#ffe08a')
    }
  }

  /** The key to press while an ambusher is in the air, over the player's head. */
  private cue(sim: Sim, view: Diorama) {
    const p = sim.player, at = sim.ambusher && !sim.encounter ? view.project(p.x, p.y, p.z + 2.5) : null
    if (!at) return
    const { g } = this, w = 112, h = 28, x = Math.round(at.x - w / 2), y = Math.round(at.y - h / 2)
    g.fillStyle = '#1d1426'
    g.fillRect(x - 3, y - 3, w + 6, h + 9)
    g.fillStyle = '#c9b98a'
    g.fillRect(x, y, w, h + 3)
    g.fillStyle = '#fff6dc'
    g.fillRect(x, y, w, h)
    g.fillStyle = '#b3261a'
    g.font = '700 19px Georgia, serif'
    g.fillText('Right-click!', at.x, y + 20)
  }

  private glint(x: number, y: number, r: number, color = '#fff3b0') {
    const { g } = this
    g.fillStyle = color
    g.fillRect(Math.round(x - r), Math.round(y - 1), Math.round(r * 2), 2)
    g.fillRect(Math.round(x - 1), Math.round(y - r), 2, Math.round(r * 2))
  }

  /** Drops of worry flying off a head. */
  private sweat(x: number, y: number, feet: { x: number; y: number } | null) {
    const { g } = this, tall = feet ? feet.y - y : 60
    g.fillStyle = '#a9e4ff'
    for (let i = 0; i < 4; i++) {
      const p = (this.clock * 3 + i * 0.25) % 1, side = i % 2 ? 1 : -1
      g.fillRect(Math.round(x + side * tall * (0.22 + p * 0.22)), Math.round(y + tall * (0.3 - p * 0.18 + (i > 1 ? 0.1 : 0))), 4, 6)
    }
  }

  private stars(x: number, y: number, size: number) {
    for (let i = 0; i < 3; i++) {
      const a = this.clock * 6 + (i / 3) * 6.28
      this.glint(x + Math.cos(a) * 18 * size, y - 4 + Math.sin(a) * 6, 5)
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
