import { heightOf } from './art/bestiary.ts'
import { hex, type RGB } from './art/pixels.ts'
import { MOODS } from './art/palette.ts'
import type { Diorama } from './render/diorama.ts'
import { hash2 } from './world/rng.ts'
import type { Feet } from './feet.ts'
import { placeOf } from './world/places/index.ts'
import { type Actor, type Happening, type Interest, isActor, type Sim, SURFACE } from './world/sim.ts'

// Marks drawn flat over the world: names, warnings, where one is headed, and dust, leaves and sparks.

interface Bit { x: number; y: number; up: number; vx: number; vy: number; vup: number; age: number; life: number; size: number; color: RGB }

const DUST: RGB = [255, 246, 225], SPARK = hex('#ffe08a'), LOOT_COLOR = ['', '#ffffff', '#bfe3ff', '#ffe066', '#ff9a4d'], STEEL = hex('#dfe6f0'), SPLASH = hex('#d8f4ff'), SOOT = hex('#3a323e'), CLAY = hex('#c8744a'), STEAM: RGB = [244, 244, 250]
/** What an angry mob mutters. */
const HURT = ['Ow! Fine!', 'Not worth it!', 'I give up!', 'Meanie!'], FAR = ['Too far!', 'Bah, forget it.', 'I\u2019m going home.', 'Not past here.']
const STRAINS = ['Nngh!', 'Hup!', 'Tight fit!', 'Squeeze!'], TAUNTS = ['Phew!', 'Hee hee!', 'Too slow!', 'Made it!'], GRUMBLES = ['Grr!', 'Hmph!', 'No fair!', 'Hey!', 'Come here!', 'Bah!']

/** How high over the ground a name is written so as to clear what it names. */
function topOf(o: Interest): number {
  if (isActor(o)) return heightOf(o.look) * o.size + 0.1 + o.z
  return o.tall ?? placeOf(o).tall ?? 2.3
}

export class Overlay {
  readonly canvas = document.createElement('canvas')
  /** What to draw with, in pixels of the screen (Diorama.project says where a spot of the world is on it). */
  readonly g = this.canvas.getContext('2d')!
  private bits: Bit[] = []
  /** Whether dust, leaves and sparks are shown. */
  particles = true
  /** Words that rise from where something happened. */
  private cries: { text: string; x: number; y: number; age: number; up?: number; size?: number; color?: string }[] = []
  /** Rings spreading over water. */
  private ripples: { x: number; y: number; age: number; far: number }[] = []
  private clock = 0

  constructor(host: HTMLElement) {
    this.canvas.className = 'overlay'
    host.appendChild(this.canvas)
  }

  /** Throws up so many bits of a color from a spot, so fast to the sides and upwards, each so many pixels across, from so high. */
  burst(x: number, y: number, n: number, color: RGB, speed: number, lift: number, size = 5, up = 0.15) {
    if (!this.particles) return
    for (let i = 0; i < n; i++) {
      const a = Math.random() * 6.28, s = speed * (0.4 + Math.random() * 0.6)
      this.bits.push({ x, y, up, vx: Math.cos(a) * s, vy: Math.sin(a) * s, vup: lift * (0.4 + Math.random() * 0.8), age: 0, life: 0.35 + Math.random() * 0.35, size: size * (0.6 + Math.random() * 0.8), color })
    }
  }

  /** A word that rises from a spot, from so high, and is gone within a second. */
  cry(text: string, x: number, y: number, how: { up?: number; size?: number; color?: string } = {}) { this.cries.push({ text, x, y, age: 0, ...how }) }

  /** A ring spreading over water. */
  ripple(x: number, y: number, far: number) { this.ripples.push({ x, y, age: 0, far }) }

  react(happenings: readonly Happening[], sim: Sim) {
    for (const h of happenings) {
      switch (h.kind) {
        case 'jump': this.burst(h.x, h.y, 4, DUST, 1.2, 0.6); break
        case 'die': this.burst(h.x, h.y, 16, DUST, 2.6, 2.6, 6); break
        case 'parry': this.burst(h.x, h.y, 26, SPARK, 6, 4, 6); this.cries.push({ text: 'Parried!', x: h.x, y: h.y, age: 0 }); break
        case 'bolt': this.burst(h.x, h.y, 18, DUST, 3, 2, 7); this.cries.push({ text: 'Bye!', x: h.x, y: h.y, age: 0 }); break
        case 'trip': case 'stumble': this.burst(h.x, h.y, 9, DUST, 2, 1.6); break
        case 'land': this.burst(h.x, h.y, 5, DUST, 1.5, 0.5, 4); break
        case 'clear': this.burst(h.x, h.y, 5, SPARK, 1.1, 1.5, 4, 0.1); break
        case 'oof': this.burst(h.x, h.y, 9, DUST, 2, 1.8, 5); break
        case 'quit': { const said = h.actor.numb > 10 ? HURT : FAR; this.cries.push({ text: said[Math.floor(Math.random() * said.length)], x: h.x, y: h.y, age: -0.05, up: 2.1 * h.actor.size, size: 18, color: '#e6dcf2' }); break }
        case 'splash': {
          // A step off the bank slops; a jump throws up a crown of water.
          const f = Math.min(8, h.force)
          this.burst(h.x, h.y, Math.round(4 + f * 5), SPLASH, 0.6 + f * 0.33, f * 0.95, 4 + f * 0.6)
          if (f > 4) this.burst(h.x, h.y, 14, [255, 255, 255], 0.7, f * 1.35, 7)
          this.ripples.push({ x: h.x, y: h.y, age: 0, far: 0.7 + f * 0.17 })
          if (f > 4) this.ripples.push({ x: h.x, y: h.y, age: -0.14, far: 0.4 + f * 0.13 })
          break
        }
        case 'stamp': this.burst(h.x, h.y, 3, DUST, 1.5, 0.7, 5); break
        case 'fume': this.cries.push({ text: GRUMBLES[Math.floor(Math.random() * GRUMBLES.length)], x: h.x, y: h.y, age: 0, up: 2.5 * h.actor.size, size: 17 }); break
        case 'squeeze': case 'phew': {
          const said = h.kind === 'phew' ? TAUNTS : STRAINS
          this.cries.push({ text: said[Math.floor(Math.random() * said.length)], x: h.x, y: h.y, age: 0, up: 2.2, size: 18 })
          break
        }
        case 'chest':
          this.burst(h.x, h.y, 34, SPARK, 1.7, 5.5, 6)
          this.burst(h.x, h.y, 14, [255, 255, 255], 0.9, 7, 5)
          break
        case 'purr': for (const [u, v] of [[-0.25, 0], [0.2, 0.1], [0, 0.3]]) this.cries.push({ text: '\u2665', x: h.x + u, y: h.y, age: -v, up: 0.35, size: 22, color: '#ff8fa8' }); break
        case 'surge': this.burst(h.x, h.y, 5, DUST, 1.6, 1, 6); break
        case 'kindle': this.burst(h.x, h.y + 0.25, 7, SPARK, 0.8, 2.6, 4, 1.2); break
        case 'lit': this.burst(h.x, h.y, 34, SPARK, 2.2, 5, 6, 0.9); break
        case 'smash': this.burst(h.x, h.y, 16, CLAY, 2.8, 3, 7); this.burst(h.x, h.y, 5, hex('#f0c040'), 1.6, 4, 5); break
        case 'jingle': this.burst(h.x, h.y, 2, hex('#ffe58a'), 1, 1.6, 4); break
        // Her snores rise from her nose, and the last of them is a small one.
        case 'snore': this.cries.push({ text: 'Z', x: h.x - 2.1, y: h.y + 1.6, age: 0, up: 1.2, size: 30, color: '#d6e4ff' }); break
        case 'whistle': this.cries.push({ text: 'z\u2026', x: h.x - 2.1, y: h.y + 1.6, age: 0, up: 1.2, size: 20, color: '#d6e4ff' }); break
        case 'ah': this.cries.push({ text: ['Ah\u2026', 'Aah\u2026', 'AAAH\u2026'][Math.max(0, (sim.area.den?.dragon.voiced ?? 1) - 1)], x: h.x - 2, y: h.y + 1.6, age: 0, up: 1.5, size: 24 + (sim.area.den?.dragon.voiced ?? 1) * 5, color: '#ffb48a' }); break
        case 'sneeze':
          this.cries.length = 0
          this.cries.push({ text: 'CHOO!', x: h.x - 2, y: h.y + 1.6, age: -0.05, up: 1.6, size: 54, color: '#ff8a5c' })
          this.burst(h.x - 2, h.y + 2.4, 60, SOOT, 7, 3, 12, 0.6); this.burst(h.x - 2, h.y + 2.4, 24, SPARK, 8, 3, 6, 0.6)
          break
        case 'tame': for (const [u, v] of [[-2.5, 0], [-1.7, 0.15], [-2.1, 0.3]]) this.cries.push({ text: '\u2665', x: h.x + u, y: h.y + 1.6, age: -v, up: 1.4, size: 24, color: '#ff8fa8' }); break
        case 'wriggle': this.burst(h.x, h.y, 5, MOODS[h.region].leaf, 2, 3.4, 5); break
        case 'bounce': this.burst(h.x, h.y, 8, DUST, 2.4, 1.6, 5); this.cries.push({ text: 'Boing!', x: h.x, y: h.y, age: 0, up: 2.1 * h.actor.size, size: 20 }); break
        case 'hit': this.burst(h.x, h.y, 10, SPARK, 3.5, 3); break
        case 'block': this.burst(h.x, h.y, 5, STEEL, 2.4, 2.4, 4); break
        case 'rustle': this.burst(h.x, h.y, 1, MOODS[h.region].leaf, 0.5, 1.2, 4); break
        case 'pop': case 'ambush': this.burst(h.x, h.y, 26, MOODS[h.region].leaf, 4, 4.5, 7); break
        case 'fall': { const k = Math.floor(h.y) * sim.area.w + Math.floor(h.x); this.burst(h.x, h.y, 14, sim.area.level[k] === 0 ? SPLASH : DUST, 1.6, 3.4); break }
      }
    }
  }

  frame(sim: Sim, view: Diorama, dt: number, hover: Interest | null, foe: Actor | null, feet: Feet) {
    const { g } = this, me = sim.player
    this.clock += dt
    g.clearRect(0, 0, this.canvas.width, this.canvas.height)

    if (feet.fell) {
      if (sim.wading) { this.ripples.push({ x: me.x, y: me.y, age: 0, far: 0.75 }); this.burst(me.x, me.y, 4, SPLASH, 1.3, 1.8, 4) }
      else if (this.particles) this.bits.push({ x: me.x - Math.cos(me.facing) * 0.15, y: me.y - Math.sin(me.facing) * 0.15, up: 0.05, vx: 0, vy: 0, vup: 0.4, age: 0, life: 0.45, size: 5, color: DUST })
    }
    // Soot comes off them as they go.
    if (this.particles && sim.soot > 0 && Math.random() < dt * 14) this.burst(me.x, me.y, 1, SOOT, 0.4, 0.3, 5, 0.5 + Math.random() * 0.9)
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

    this.ripples = this.ripples.filter(r => (r.age += dt) < 0.7)
    for (const r of this.ripples) {
      if (r.age < 0) continue
      const t = r.age / 0.7, wide = r.far * Math.sqrt(t), at = view.project(r.x, r.y, SURFACE), side = view.project(r.x + wide, r.y, SURFACE)
      if (!at || !side) continue
      const rx = Math.abs(side.x - at.x)
      g.strokeStyle = `rgba(226,246,255,${0.8 * (1 - t)})`
      g.lineWidth = 3 * (1 - t) + 1
      g.beginPath(); g.ellipse(at.x, at.y, rx, rx * 0.64, 0, 0, 7); g.stroke()
    }

    const goal = sim.path[sim.path.length - 1]
    if (goal) {
      const at = view.project(goal.x, goal.y, 0.02), r = 9 + Math.sin(this.clock * 7) * 2
      if (at) { g.strokeStyle = 'rgba(255,240,190,.9)'; g.lineWidth = 2.5; g.beginPath(); g.ellipse(at.x, at.y, r * 1.4, r * 0.8, 0, 0, 7); g.stroke() }
    }

    g.textAlign = 'center'
    const of = sim.speech?.of
    for (const s of sim.area.sites) {
      if (s === hover || s === of || sim.scene) continue
      // Whoever sits on it has the same name, and is told by it once.
      if (sim.actors.some(a => a.serves === s && a.name === s.name && (a.lines.length || a === foe || a === of))) continue
      const { near = 11, letters = 15 } = placeOf(s), d = Math.hypot(s.x - me.x, s.y - me.y), reach = s.kind === 'exit' && (sim.area.kind === 'room' || sim.area.kind === 'dungeon') ? 2.6 : near
      if (d > reach) continue
      const at = view.project(s.x, s.y, topOf(s))
      // What a signpost says, a line for each way.
      if (at && s.ways) s.ways.forEach((o, i) => this.text(`${o.to}, ${o.way}`, at.x, at.y - (s.ways!.length - 1 - i) * 16, letters, Math.min(1, reach - d)))
      else if (at) this.name(s.kind === 'exit' && sim.area.kind === 'town' ? 'To the overworld' : s.name, at.x, at.y, letters, Math.min(1, (reach - d) / 2), d)
    }
    // The townsfolk near by, by name.
    for (const a of sim.actors) {
      if (!(a.lines.length || (a.soul && !a.serves)) || a === hover || a === of) continue
      const d = Math.hypot(a.x - me.x, a.y - me.y), at = d < 4 ? view.project(a.x, a.y, topOf(a)) : null
      if (at) this.name(a.name, at.x, at.y, 13, Math.min(0.9, 4 - d), d)
    }
    for (const a of sim.actors) {
      const t = a.traits
      if (!t || a.mood === 'hidden' || a.mood === 'fallen') continue
      const d = Math.hypot(a.x - me.x, a.y - me.y)
      if (d > 11) continue
      const at = view.project(a.x, a.y, a.z + heightOf(a.look) * a.size)
      if (!at) continue
      if (a.stun > 0) this.stars(at.x, at.y, a.size)
      else if (a.mood === 'notice') this.text('!', at.x, at.y - 9 - Math.sin(Math.max(0, a.timer) * 7) * 8, 28, 1, '#ff5a3c')
      // Two marks mean it is gaining on the player just now, and drops of sweat that it is out of breath.
      else if (a.mood === 'chase') {
        this.text(t.pace * a.gaitPace > 1.02 ? '!!' : '!', at.x, at.y - 9, a.gait === 'surge' ? 30 : 24, 1, '#ff5a3c')
        if (a.gait === 'flag') { g.globalAlpha = 1; this.sweat(at.x, at.y, view.project(a.x, a.y, a.z)) }
      }
      else if (a.mood === 'fume') this.fury(a, at.x, at.y, dt)
      if (t.behavior === 'flee') {
        if (a.mood === 'bolt' && Math.random() < dt * 40) this.burst(a.x, a.y, 1, DUST, 0.8, 1.2, 7)
        g.globalAlpha = 1
        if (a.mood === 'peek' || a.mood === 'squeeze') this.sweat(at.x, at.y, view.project(a.x, a.y, a.z))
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
    // A mob by its name, and under that the set its card first came in, clear of the marks over its head.
    if (foe) {
      const at = view.project(foe.x, foe.y, foe.z + heightOf(foe.look) * foe.size), set = foe.traits!.set
      const y = at && Math.max(set ? 42 : 24, at.y - (foe.mood === 'notice' || foe.mood === 'chase' || foe.mood === 'fume' ? 40 : 12))
      if (at) { this.name(foe.name, at.x, y! - (set ? 17 : 0), 19, 1, -1, '#ffe08a'); if (set) this.name(set, at.x, y!, 14, 1, -2, '#d8cfe8') }
    }
    // Whoever sits on a seat that goes by their name is named once.
    if (hover && hover !== of && hover !== foe && hover.name !== foe?.name) {
      const at = view.project(hover.x, hover.y, topOf(hover))
      if (at) this.name(hover.name, at.x, at.y - 4, 18, 1, -1, '#ffe08a')
    }
    this.spell()
    this.cries = this.cries.filter(c => (c.age += dt) < 0.9)
    for (const c of this.cries) {
      if (c.age < 0) continue
      const at = view.project(c.x, c.y, (c.up ?? 1.6) + c.age)
      if (at) this.text(c.text, at.x, at.y, c.size ?? 26, Math.min(1, (0.9 - c.age) * 3), c.color ?? '#ffe08a')
    }
    this.said = null
    if (sim.speech) this.bubble(sim.speech.of, sim.speech.text, view, sim.talking)
  }

  /** Where on the screen that bubble is, if there is one. */
  said: { x: number; y: number; w: number; h: number } | null = null

  /** What someone says, or what is to be seen in a thing, in a bubble over it that stays on the screen. */
  private bubble(of: Interest, words: string, view: Diorama, more: boolean) {
    // Clear of what rises out of the chest, and of a purring cat's hearts.
    const at = view.project(of.x, of.y, topOf(of) + (!isActor(of) && (of.piece === 'chest' || of.piece === 'cat' || of.piece === 'dragon') ? 0.6 : 0))
    if (!at) return
    const { g } = this, font = '16px Georgia, serif', head = 'bold 14px Georgia, serif', high = 21
    g.font = font
    const lines = ['']
    for (const word of words.split(' ')) {
      const longer = lines[lines.length - 1] ? `${lines[lines.length - 1]} ${word}` : word
      if (g.measureText(longer).width > 250) lines.push(word)
      else lines[lines.length - 1] = longer
    }
    let w = Math.max(...lines.map(l => g.measureText(l).width))
    g.font = head
    w = Math.round(Math.max(w, g.measureText(of.name).width) + 28)
    const h = lines.length * high + 34
    const x = Math.round(Math.max(8, Math.min(this.canvas.width - w - 8, at.x - w / 2))), y = Math.round(Math.max(60, at.y - h - 8)) // (Below the bar at the top.)
    const tail = Math.round(Math.max(x + 14, Math.min(x + w - 14, at.x)))
    this.said = { x, y, w, h }
    g.fillStyle = '#1d1426'
    g.fillRect(x - 3, y, w + 6, h); g.fillRect(x, y - 3, w, h + 6); g.fillRect(tail - 8, y + h, 16, 6); g.fillRect(tail - 5, y + h + 6, 10, 4)
    g.fillStyle = '#fff6dc'
    g.fillRect(x, y, w, h); g.fillRect(tail - 5, y + h, 10, 4); g.fillRect(tail - 2, y + h + 4, 4, 3)
    g.textAlign = 'left'
    g.fillStyle = '#8a4a2a'
    g.fillText(of.name, x + 14, y + 20)
    g.font = font
    g.fillStyle = '#2a1c30'
    lines.forEach((l, i) => g.fillText(l, x + 14, y + 41 + i * high))
    // A small arrow, where a click anywhere goes on with the talk.
    if (more) { const by = y + h - 11 + (Math.sin(this.clock * 6) > 0 ? 1 : 0); g.fillStyle = '#8a4a2a'; g.fillRect(x + w - 19, by, 10, 2); g.fillRect(x + w - 17, by + 2, 6, 2); g.fillRect(x + w - 15, by + 4, 2, 2) }
    g.textAlign = 'center'
  }

  private glint(x: number, y: number, r: number, color = '#fff3b0') {
    const { g } = this
    g.fillStyle = color
    g.fillRect(Math.round(x - r), Math.round(y - 1), Math.round(r * 2), 2)
    g.fillRect(Math.round(x - 1), Math.round(y - r), 2, Math.round(r * 2))
  }

  /** A throbbing vein beside a head, and steam from the ears. */
  private fury(a: Actor, x: number, y: number, dt: number) {
    const { g } = this, s = Math.round(2 + Math.max(0, Math.sin(this.clock * 9)) * 1.6), cx = Math.round(x + 21 * a.size), cy = Math.round(y - 8)
    for (const [w, c] of [[2, '#1d1426'], [0, '#ff4a34']] as const) {
      g.fillStyle = c
      for (const u of [-1, 1]) for (const v of [-1, 1]) {
        g.fillRect(cx + u * s * 2 - s / 2 - w, cy + v * s * 2.4 - s / 2 - w - (v < 0 ? s : 0), s + w * 2, s * 2 + w * 2)
        g.fillRect(cx + u * s * 2.4 - s / 2 - w - (u < 0 ? s : 0), cy + v * s * 2 - s / 2 - w, s * 2 + w * 2, s + w * 2)
      }
    }
    if (this.particles && Math.random() < dt * (a.antic === 'huff' ? 26 : 5)) {
      const side = Math.random() < 0.5 ? -1 : 1
      this.bits.push({ x: a.x + side * 0.3 * a.size, y: a.y, up: a.z + 1.35 * a.size, vx: side * 1.3, vy: 0, vup: 0.7, age: 0, life: 0.55, size: 7, color: STEAM })
    }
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

  /** The names that are to be up in this frame, and how far off whoever bears them is. */
  private names: { s: string; x: number; y: number; size: number; alpha: number; far: number; fill?: string }[] = []

  private name(s: string, x: number, y: number, size: number, alpha: number, far: number, fill?: string) { if (alpha > 0) this.names.push({ s, x, y, size, alpha, far, fill }) }

  /** Writes the names, the nearest first: one that would lie over another goes up a little, clear of it, and if there is no room there either it is left out. */
  private spell() {
    const { g } = this, up: { l: number; r: number; t: number; b: number }[] = []
    for (const n of this.names.sort((a, b) => a.far - b.far)) {
      g.font = `700 ${n.size}px Georgia, serif`
      const half = g.measureText(n.s).width / 2 + 4
      let y = n.y
      for (let tries = 0; ; tries++) {
        const over = up.find(o => n.x - half < o.r && n.x + half > o.l && y - n.size < o.b && y + 3 > o.t)
        if (!over) { this.text(n.s, n.x, y, n.size, n.alpha, n.fill); up.push({ l: n.x - half, r: n.x + half, t: y - n.size, b: y + 3 }); break }
        y = over.t - 4
        if (tries === 2 || n.y - y > 46) break
      }
    }
    this.names = []
  }

  /** Writes something at a point of the screen, in light letters with a dark edge. */
  text(s: string, x: number, y: number, size: number, alpha: number, fill = '#fff6dc') {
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

  /** Shows on the ground before the player's feet which way they are being led, as they are what one looks at, and not the cursor. */
  arrow(p: Actor, way: number, hard: number, view: Diorama) {
    const c = Math.cos(way), s = Math.sin(way), at = (on: number, side: number) => view.project(p.x + c * on - s * side, p.y + s * on + c * side, 0.04)
    const tip = at(1.12, 0), left = at(0.82, -0.2), notch = at(0.9, 0), right = at(0.82, 0.2), { g } = this
    if (!tip || !left || !notch || !right) return
    g.save()
    g.globalAlpha = 0.35 + 0.4 * hard
    g.beginPath()
    g.moveTo(tip.x, tip.y); g.lineTo(left.x, left.y); g.lineTo(notch.x, notch.y); g.lineTo(right.x, right.y); g.closePath()
    g.lineJoin = 'round'; g.lineWidth = 3; g.strokeStyle = '#2a1f33'; g.stroke()
    g.fillStyle = '#fff6dc'; g.fill()
    g.restore()
  }

  resize(w: number, h: number) { this.canvas.width = w; this.canvas.height = h }
  dispose() { this.canvas.remove() }
}
