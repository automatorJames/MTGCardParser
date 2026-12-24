import { type Area, blockHeight, Ground, type House, levelAt, type Prop, type Site } from '../world/area.ts'
import type { Actor, Sim } from '../world/sim.ts'
import { paintCharacter, SPRITE_H, SPRITE_W, type View } from '../art/characters.ts'
import { groundColor, type Tile, tileOf, WATER } from '../art/ground.ts'
import { dungeonSprite, houseSprite, keepSprite, townSprite } from '../art/isoBuildings.ts'
import { lit, Pixels } from '../art/pixels.ts'
import { MOODS } from '../art/palette.ts'
import { plant, type Sprite, variantOf } from '../art/plants.ts'
import { css, MoodBlend } from './mood.ts'
import type { StyleView } from './view.ts'

// Style 1: hand-pixelled 2:1 isometric tiles on a plain 2D canvas, drawn small and scaled up by whole pixels.

const TW = 16, TH = 8, LIFT = 8, SIDE = 20

interface Thing { sprite: Sprite; x: number; y: number; z: number; key: number; footprint?: { x: number; y: number; w: number; d: number }; shadow: number }

const images = new WeakMap<Pixels, HTMLCanvasElement>()
const image = (p: Pixels) => {
  let c = images.get(p)
  if (!c) images.set(p, (c = p.canvas()))
  return c
}

export class Iso2D implements StyleView {
  private readonly canvas: HTMLCanvasElement
  private readonly ctx: CanvasRenderingContext2D
  private readonly small = document.createElement('canvas')
  private readonly g: CanvasRenderingContext2D
  private area!: Area
  private tiles: Tile[] = []
  private rows: Thing[][] = []
  private readonly painted = new Map<string, HTMLCanvasElement>()
  private readonly people = new Map<string, HTMLCanvasElement>()
  private readonly shadows = new Map<number, HTMLCanvasElement>()
  private scale = 3
  private camX = 0
  private camY = 0
  private leadX = 0
  private leadY = 0
  private readonly mood = new MoodBlend()
  private motes = Array.from({ length: 70 }, () => ({ x: Math.random(), y: Math.random(), s: Math.random() }))
  private clock = 0

  constructor(host: HTMLElement) {
    this.canvas = document.createElement('canvas')
    host.appendChild(this.canvas)
    this.ctx = this.canvas.getContext('2d', { alpha: false })!
    this.g = this.small.getContext('2d', { alpha: false })!
  }

  load(area: Area) {
    this.area = area
    this.mood.reset()
    this.leadX = this.leadY = 0
    this.tiles = Array.from({ length: area.w * area.h }, (_, k) => tileOf(area, k % area.w, (k / area.w) | 0))
    this.rows = Array.from({ length: area.w + area.h + 2 }, () => [])
    const add = (t: Thing) => this.rows[Math.max(0, Math.floor(t.key))]?.push(t)
    for (const p of area.props) add(this.prop(p))
    for (const s of area.sites) { const t = this.site(s); if (t) add(t) }
    for (const h of area.houses) add(this.house(h))
  }

  private prop(p: Prop): Thing {
    const big = { oak: 11, pine: 9, dead: 8, palm: 7, rock: 8, peak: 18, bush: 6, well: 12, stall: 12, lamp: 3, grave: 5 } as Partial<Record<Prop['type'], number>>
    return { sprite: plant(p.type, p.region, variantOf(p.v)), x: p.x, y: p.y, z: blockHeight(this.area, p.x, p.y), key: p.x + p.y, shadow: big[p.type] ?? 0 }
  }
  private site(s: Site): Thing | null {
    const make = (sprite: Sprite, half: number): Thing =>
      ({ sprite, x: s.x, y: s.y, z: 1, key: s.x + s.y, footprint: { x: s.x - half, y: s.y - half, w: half * 2, d: half * 2 }, shadow: 0 })
    if (s.kind === 'town') return make(townSprite(s.region, s.v), 1.4)
    if (s.kind === 'keep') return make(keepSprite(s.region), 2.2)
    if (s.kind === 'dungeon') return make(dungeonSprite(s.region), 0.8)
    return null
  }
  private house(h: House): Thing {
    return { sprite: houseSprite(h.region, h.w, h.d, h.floors, h.v), x: h.x, y: h.y, z: 1, key: h.x + h.y + (h.w + h.d) / 2, footprint: { x: h.x, y: h.y, w: h.w, d: h.d }, shadow: 0 }
  }

  /** The picture of a tile: its diamond top and the two sides that face the viewer. */
  private tile(t: Tile, frame: number): HTMLCanvasElement {
    const f = t.kind === WATER ? frame : 0
    const key = `${t.region}/${t.kind}/${t.mask}/${t.variant}/${f}`
    let c = this.painted.get(key)
    if (c) return c
    const p = new Pixels(32, 15 + SIDE)
    const mood = MOODS[t.region], wet = t.kind === WATER, bridge = t.kind === Ground.Bridge
    for (let x = 0; x < 32; x++) {
      const half = x < 16 ? x : 31 - x
      const bottom = 7 + (half >> 1)
      const deep = wet ? 0 : bridge ? 4 : SIDE
      for (let s = 0; s < deep; s++) {
        const face = x < 16 ? 0.95 : 0.66
        const band = s < 2 ? lit(mood.ground[0], face * 0.95) : (s + (x >> 3)) % 5 === 0 ? lit(mood.earth, face * 0.8) : lit(mood.earth, face)
        p.set(x, bottom + s + 1, bridge ? lit([150, 110, 70], face * 0.7) : band)
      }
    }
    for (let y = 0; y < 15; y++) {
      const half = y < 8 ? (y + 1) * 2 : (15 - y) * 2
      for (let x = 16 - half; x < 16 + half; x++) {
        const sx = (x + 0.5 - 16) / 32, sy = (y + 0.5) / 16
        const u = Math.min(0.999, Math.max(0, sy + sx)), v = Math.min(0.999, Math.max(0, sy - sx))
        p.set(x, y, groundColor(t, u, v, x, y * 2, f))
      }
    }
    this.painted.set(key, (c = p.canvas()))
    return c
  }

  private person(a: Actor): HTMLCanvasElement {
    // On this grid the screen's diagonals are the world's axes: south and east face the viewer.
    const sx = Math.cos(a.facing) - Math.sin(a.facing), sy = Math.cos(a.facing) + Math.sin(a.facing)
    const view: View = Math.abs(sx) > Math.abs(sy) * 1.9 ? 'side' : sy > -0.05 ? 'front' : 'back'
    const left = sx < 0
    const moving = Math.hypot(a.vx, a.vy) > 0.25
    const step = moving ? Math.floor(a.stride * 3.1) % 4 : 0
    const key = `${a.look}/${a.region}/${view}/${left}/${step}`
    let c = this.people.get(key)
    if (!c) {
      const p = paintCharacter(a.look, a.region, view, step, 1)
      this.people.set(key, (c = (left ? p.mirror() : p).canvas()))
    }
    return c
  }

  private shadow(r: number): HTMLCanvasElement {
    let c = this.shadows.get(r)
    if (!c) {
      const p = new Pixels(r * 2 + 2, r + 2)
      p.ellipse(r + 1, r / 2 + 1, r, r / 2, [20, 14, 34])
      for (let k = 3; k < p.data.length; k += 4) if (p.data[k]) p.data[k] = 80
      this.shadows.set(r, (c = p.canvas()))
    }
    return c
  }

  frame(sim: Sim, dt: number) {
    const { g, area } = this, W = this.small.width, H = this.small.height, me = sim.player
    this.clock += dt
    const wave = Math.floor(this.clock * 3) % 4

    const px = Math.round((me.x - me.y) * TW), py = Math.round((me.x + me.y) * TH - blockHeight(area, me.x, me.y) * LIFT)
    const ease = 1 - Math.exp(-dt * 2.2)
    this.leadX += ((me.vx - me.vy) * TW * 0.28 - this.leadX) * ease
    this.leadY += ((me.vx + me.vy) * TH * 0.28 - this.leadY) * ease
    this.camX = px + Math.round(this.leadX) - (W >> 1)
    this.camY = py - 8 + Math.round(this.leadY) - (H >> 1)
    const { camX, camY } = this

    g.fillStyle = css(MOODS[1].water)
    g.fillRect(0, 0, W, H)

    // The ground, from the back row to the front.
    const first = Math.floor(camY / TH) - 2, last = Math.ceil((camY + H) / TH) + 5
    const lo = Math.floor(camX / TW) - 1, hi = Math.ceil((camX + W) / TW) + 1
    for (let s = Math.max(0, first); s <= Math.min(area.w + area.h - 2, last); s++)
      for (let d = lo + ((lo + s) & 1); d <= hi; d += 2) {
        const i = (s + d) >> 1, j = (s - d) >> 1
        if (i < 0 || j < 0 || i >= area.w || j >= area.h) continue
        const t = this.tiles[j * area.w + i]
        const z = t.kind === WATER ? 0.4 : t.kind === Ground.Bridge ? 1 : levelAt(area, i, j)
        if (t.kind === Ground.Bridge) g.drawImage(this.tile({ ...t, kind: WATER, mask: 0 }, wave), d * TW - TW - camX, s * TH - 3 - camY)
        g.drawImage(this.tile(t, wave), d * TW - TW - camX, s * TH - Math.round(z * LIFT) - camY)
      }

    // Everything that stands on it, sorted from back to front.
    const queue: { key: number; draw: () => void }[] = []
    const mz = blockHeight(area, me.x, me.y), chestX = px - camX, chestY = py - 12 - camY
    for (let s = Math.max(0, first - 4); s <= Math.min(this.rows.length - 1, last + 16); s++)
      for (const t of this.rows[s]) {
        const x = Math.round((t.x - t.y) * TW) - t.sprite.ax - camX
        const y = Math.round((t.x + t.y) * TH - t.z * LIFT) - t.sprite.ay - camY
        const p = t.sprite.pixels
        if (x > W || y > H || x + p.w < 0 || y + p.h < 0) continue
        const hides = t.key > me.x + me.y && (p.solid(chestX - x, chestY - y) || p.solid(chestX - x, chestY - 9 - y))
        const alpha = hides ? 0.42 : 1
        if (!t.footprint) {
          queue.push({ key: t.key, draw: () => {
            if (t.shadow) { const c = this.shadow(t.shadow); g.drawImage(c, x + t.sprite.ax - t.shadow - 1 + 2, y + t.sprite.ay - (t.shadow >> 1) - 1) }
            g.globalAlpha = alpha
            g.drawImage(image(p), x, y)
            g.globalAlpha = 1
          } })
          continue
        }
        // Something wide is cut into upright strips, each as deep as the wall at its foot, so people pass round it properly.
        const f = t.footprint, front = f.x + f.w - (f.y + f.d)
        for (let c = 0; c < p.w; c += 8) {
          const across = (x + c + 4 + camX) / TW
          const key = across < front ? across + 2 * (f.y + f.d) : 2 * (f.x + f.w) - across
          queue.push({ key: Math.max(key, f.x + f.y) - 0.1, draw: () => {
            g.globalAlpha = alpha
            g.drawImage(image(p), c, 0, 8, p.h, x + c, y, 8, p.h)
            g.globalAlpha = 1
          } })
        }
      }
    const person = (a: Actor) => {
      const z = a === me ? mz : blockHeight(area, a.x, a.y)
      const x = Math.round((a.x - a.y) * TW) - camX, y = Math.round((a.x + a.y) * TH - z * LIFT) - camY
      if (x < -20 || y < -4 || x > W + 20 || y > H + 30) return
      queue.push({ key: a.x + a.y, draw: () => {
        g.drawImage(this.shadow(6), x - 7, y - 4)
        g.drawImage(this.person(a), x - SPRITE_W / 2, y - SPRITE_H + 2)
      } })
    }
    for (const a of sim.actors) person(a)
    person(me)
    queue.sort((a, b) => a.key - b.key)
    for (const q of queue) q.draw()

    this.air(area, me, dt, W, H)

    this.ctx.imageSmoothingEnabled = false
    this.ctx.drawImage(this.small, 0, 0, W * this.scale, H * this.scale)
  }

  /** The light of the land, its haze, and what drifts through it. */
  private air(area: Area, me: Actor, dt: number, W: number, H: number) {
    const { g } = this, m = this.mood.update(area, me.x, me.y, dt)
    const b = Math.min(1, m.bright)
    g.globalCompositeOperation = 'multiply'
    g.fillStyle = css([m.light[0] * b, m.light[1] * b, m.light[2] * b])
    g.fillRect(0, 0, W, H)
    const r = g.createRadialGradient(W / 2, H / 2, H * 0.3, W / 2, H / 2, W * 0.62)
    r.addColorStop(0, 'rgba(255,255,255,1)')
    r.addColorStop(1, css(m.sky))
    g.fillStyle = r
    g.fillRect(0, 0, W, H)
    g.globalCompositeOperation = 'source-over'
    const h = g.createLinearGradient(0, 0, 0, H)
    h.addColorStop(0, css(m.fog, m.haze * 0.9))
    h.addColorStop(0.55, css(m.fog, m.haze * 0.15))
    h.addColorStop(1, css(m.fog, 0))
    g.fillStyle = h
    g.fillRect(0, 0, W, H)
    const n = Math.floor(this.motes.length * m.motes)
    for (let i = 0; i < n; i++) {
      const o = this.motes[i]
      o.y += ((m.moteFall * (0.5 + o.s)) * dt) / 3
      o.x += Math.sin(this.clock * (0.5 + o.s) + i) * dt * 0.02
      const x = ((((o.x - this.camX / W) % 1) + 1) % 1) * W, y = ((((o.y - this.camY / H) % 1) + 1) % 1) * H
      g.fillStyle = css(m.mote, 0.35 + 0.5 * Math.abs(Math.sin(this.clock * 1.5 + i)))
      g.fillRect(x | 0, y | 0, o.s > 0.8 ? 2 : 1, o.s > 0.8 ? 2 : 1)
    }
  }

  resize(w: number, h: number) {
    this.canvas.width = w
    this.canvas.height = h
    this.small.width = Math.ceil(w / this.scale)
    this.small.height = Math.ceil(h / this.scale)
  }

  axes() { const s = Math.SQRT1_2; return { rx: s, ry: -s, ux: -s, uy: -s } }

  pick(px: number, py: number) {
    const u = (px / this.scale + this.camX) / TW, sy = py / this.scale + this.camY
    let z = 1
    let x = 0, y = 0
    for (let i = 0; i < 5; i++) {
      const v = (sy + z * LIFT) / TH
      x = (v + u) / 2
      y = (v - u) / 2
      z = blockHeight(this.area, x, y)
    }
    return { x, y }
  }

  project(x: number, y: number, up: number) {
    return {
      x: ((x - y) * TW - this.camX) * this.scale,
      y: ((x + y) * TH - blockHeight(this.area, x, y) * LIFT - up * 17 - this.camY) * this.scale,
    }
  }

  zoom(by: number) {
    this.scale = Math.max(2, Math.min(6, this.scale + Math.sign(by)))
    this.resize(this.canvas.width, this.canvas.height)
  }

  dispose() { this.canvas.remove() }
}
