import * as THREE from 'three'
import { paintBeast } from '../../art/bestiary.ts'
import { aroundIt, duck, fountainModel, galleryView, gull, loose, moatCastle, moatFloor, moatSky, noticeModel, orbFloor, orbModel, orbSky, stasisFloor, stasisSky, voidBelow, wayOut } from '../../art/paintings.ts'
import { hex, type Pixels } from '../../art/pixels.ts'
import type { Area, Site } from '../../world/area.ts'
import { FLIGHT, moatOf, UP } from '../../world/paintings/moat.ts'
import { GONE, orbOf, TABLE, TOSS, TOUCH, turned, W as TILES } from '../../world/paintings/orb.ts'
import { stasisOf, STEP_LONG } from '../../world/paintings/stasis.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { PX } from '../skins.ts'
import { shining } from '../three.ts'
import { Chest } from './chest.ts'
import { type Inside, type InsideKind, Kit, type Light, pixelated, type Skins } from './inside.ts'

// The insides of the paintings: a floor and a sky laid on with a brush, in a great gilt frame, and what each of them has.

type Frame = (sim: Sim, clock: number, dt: number) => void

/** What is in every one of them, and what helps to put in the rest. */
class Painted implements Inside {
  readonly group: THREE.Group
  readonly built: THREE.Mesh[]
  readonly kit: Kit
  readonly area: Area
  /** The chest, all of it, to be turned. */
  readonly chestAt: THREE.Object3D
  private readonly chest: Chest
  private readonly more: Frame

  constructor(area: Area, skins: Skins, floors: Pixels[], sky: Pixels, fill: (it: Painted) => Frame) {
    const kit = (this.kit = new Kit(skins, STEP)), { w, h } = area
    this.area = area; this.group = kit.group; this.built = kit.built
    const maps = floors.map(f => kit.keep(pixelated(f))), ground = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w, h)), kit.keep(new THREE.MeshLambertMaterial({ map: maps[0], alphaTest: 0.5 })))
    ground.rotation.x = -Math.PI / 2
    ground.position.set(w / 2, 0, h / 2)
    ground.receiveShadow = true
    const back = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w, sky.h / 16)), kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(sky)), fog: false })))
    back.position.set(w / 2, sky.h / 32 - 0.4, 0.4)
    this.group.add(ground, back)
    kit.add(aroundIt(w, h))
    const out = area.sites.find(s => s.kind === 'exit')!, frame = this.at(out.x, out.y)
    kit.add(wayOut(), frame, out)
    const view = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(1.5, 1.9)), kit.keep(shining(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(galleryView())) }), 0.12)))
    view.position.set(0, 1.11, 0.03)
    view.userData.site = out
    this.built.push(view)
    frame.add(view)
    for (const s of area.sites) if (s.piece === 'notice') kit.add(noticeModel(), this.at(s.x, s.y), s)
    this.chest = new Chest(kit, area.sites.find(s => s.piece === 'chest')!, area.region[0], area.prize !== undefined)
    this.chestAt = this.group.children[this.group.children.length - 1]
    const more = fill(this)
    this.more = (sim, clock, dt) => { if (maps.length > 1) (ground.material as THREE.MeshLambertMaterial).map = maps[Math.floor(clock * 1.6) % maps.length]; more(sim, clock, dt) }
  }

  at(x: number, y: number, up = 0): THREE.Group { const g = new THREE.Group(); g.position.set(x, up, y); this.group.add(g); return g }

  /** A cutout that stands on its feet, or about its middle, with as many pictures as it moves through. */
  cutout(pictures: Pixels[], size = 1, site?: Site, middle = false): { mesh: THREE.Mesh; show(n: number): void; high: number } {
    const { kit } = this, w = (pictures[0].w / PX) * size, h = (pictures[0].h / PX) * size * (middle ? 1 : 1.15), g = kit.keep(new THREE.PlaneGeometry(w, h))
    if (!middle) g.translate(0, h / 2, 0)
    const all = pictures.map(p => kit.keep(new THREE.MeshLambertMaterial({ map: kit.keep(pixelated(p)), alphaTest: 0.5, side: THREE.DoubleSide }))), mesh = new THREE.Mesh(g, all[0])
    mesh.castShadow = true
    if (site) { mesh.userData.site = site; this.built.push(mesh) }
    this.group.add(mesh)
    return { mesh, high: h, show: n => { mesh.material = all[n % all.length] } }
  }

  frame(sim: Sim, clock: number, dt: number) { this.chest.frame(sim.chestOpen, clock, dt, sim.player); this.more(sim, clock, dt) }
  dispose() { this.kit.dispose() }
}

const mood = (light: string, sky: string, fog: string, mote: string, more: Partial<Light> = {}): (() => Light) => () => ({ light: hex(light), sky: hex(sky), fog: hex(fog), mote: hex(mote), bright: 1, haze: 0.1, moteFall: 0.05, motes: 0.4, ...more })

/** Moat: a castle in its water, two bears who can't get at it, a duck, and a goblin balloon. */
export const paintedMoat: InsideKind = {
  plan: 'painted moat', distance: 1.05, mood: mood('#ffe6b0', '#c8c0b0', '#4a3a26', '#fff0b0', { bright: 1.05 }),
  make: (area, skins) => new Painted(area, skins, [moatFloor(0), moatFloor(1)], moatSky(), it => {
    it.kit.add(moatCastle())
    const m = moatOf(area), balloon = it.cutout([0, 1].map(i => paintBeast('goblinBalloonBrigade', 'front', i)), 1.25, m.balloon)
    const bears = area.sites.filter(s => s.piece === 'bear').map((s, i) => { const b = it.cutout([0, 1].map(n => paintBeast('grizzlyBears', i ? 'side' : 'front', n)), 1, s); b.mesh.position.set(s.x, 0, s.y); if (i) b.mesh.scale.x = -1; return b })
    const swims = it.cutout([duck()], 0.9)
    return (_, clock) => {
      const { t, balloon: { x, y } } = m, up = t === null ? Math.abs(Math.sin(clock * 1.3)) * 0.06 : UP * Math.min(1, Math.sin(t * Math.PI) * 1.5) + 1.35 * Math.min(1, t * 8, (1 - t) * 8)
      balloon.mesh.position.set(x + (t === null ? 0.9 : 0), up, y + (t === null ? 0.05 : -0.05))
      balloon.mesh.rotation.z = t === null ? Math.sin(clock * 0.9) * 0.03 : Math.sin(t * FLIGHT * 1.6) * 0.12
      balloon.show(Math.floor(clock * (t === null ? 1.5 : 5)) % 2)
      bears.forEach((b, i) => b.show(Math.floor(clock * 0.9 + i * 0.5) % 2))
      const lap = Math.sin(clock * 0.13), ahead = Math.cos(clock * 0.13) >= 0 ? 1 : -1
      swims.mesh.position.set(13 + lap * 6.6, -0.1 + Math.sin(clock * 2) * 0.03, 11.7)
      swims.mesh.scale.x = ahead
    }
  }),
}

/** Stasis: everyone tapped, drops and birds hung in the air, and cards on the wind. */
export const paintedStasis: InsideKind = {
  plan: 'painted stasis', distance: 1.05, mood: mood('#b8bcff', '#8f86c8', '#1c1a3a', '#e8e0ff', { bright: 0.95, moteFall: 0, motes: 0.5 }),
  make: (area, skins) => new Painted(area, skins, [stasisFloor()], stasisSky(), it => {
    const s = stasisOf(area), fountain = area.sites.find(o => o.piece === 'fountain')!, folk = area.sites.filter(o => o.tall === 1.7)
    it.kit.add(fountainModel(), it.at(fountain.x, fountain.y), fountain)
    const people = folk.map(o => { const c = it.cutout([0, 1].map(n => paintBeast(o.piece!, 'front', n)), 1, o); return { ...c, o } })
    const drop = it.kit.keep(new THREE.BoxGeometry(0.07, 0.07, 0.07)), wet = it.kit.keep(new THREE.MeshBasicMaterial({ color: 0xc8ecff }))
    const drops = Array.from({ length: 42 }, (_, i) => { const m = new THREE.Mesh(drop, wet); it.group.add(m); return { m, a: i * 2.4, t: (i * 0.618) % 1 } })
    const cards = s.cards.map(() => it.cutout([loose()], 0.62, undefined, true).mesh)
    const birds = [[5, 4.4, 5], [6.6, 4.9, 4.4], [15.5, 4.5, 4], [17.4, 5.2, 5.5], [13, 5.4, 3]].map(([x, up, y]) => { const b = it.cutout([gull()], 0.8, undefined, true).mesh; b.position.set(x, up, y); return { b, x, up } })
    const mage = folk.find(o => o.piece === 'prodigalSorcerer')!, ping = new THREE.Mesh(it.kit.keep(new THREE.SphereGeometry(0.11, 6, 5)), it.kit.keep(shining(new THREE.MeshBasicMaterial({ color: 0xffa040 }), 1)))
    it.group.add(ping)
    return (_, clock, dt) => {
      const since = s.since, runs = since !== null && since < STEP_LONG, up = since === null ? 0 : Math.min(1, since / 0.45), ease = 1 - (1 - up) ** 3 * Math.cos(up * 5)
      for (const [i, p] of people.entries()) {
        // Tapped is turned a quarter to the right, as everywhere.
        const a = (1 - ease) * -Math.PI / 2
        p.mesh.rotation.z = a
        p.mesh.position.set(p.o.x + Math.sin(a) * p.high * 0.5, 0.42 * (1 - ease), p.o.y)
        p.show(runs ? Math.floor(clock * 5 + i) % 2 : 0)
      }
      it.chestAt.rotation.z = (1 - ease) * -Math.PI / 2
      it.chestAt.position.y = (1 - ease) * 0.42
      for (const d of drops) { if (runs) d.t = (d.t + dt * 0.9) % 1; const r = 0.3 + d.t * 0.5; d.m.position.set(fountain.x + Math.cos(d.a) * r, 1.4 + d.t * 0.9 - d.t * d.t * 1.85, fountain.y + Math.sin(d.a) * r) }
      s.cards.forEach((c, i) => { const m = cards[i]; m.visible = !c.caught; m.position.set(c.x, c.z, c.y); m.rotation.set(Math.sin(s.clock * 1.9 + i) * 0.7, s.clock * 2.2 + i, Math.sin(s.clock * 1.3 + i * 2) * 0.5) })
      for (const { b, x, up: high } of birds) { const gone = since === null ? 0 : Math.min(since, STEP_LONG); b.position.x = x + gone * 1.6; b.position.y = high + gone * 0.5 + (runs ? Math.sin(clock * 9 + x) * 0.12 : 0) }
      ping.position.set(mage.x + 0.7 + (since ?? 0) * 5, 0.95, mage.y + 0.1)
      ping.visible = since === null || since < 1.1
    }
  }),
}

/** Chaos Orb: a table of tiles over nothing, and the orb coming down on it. */
export const paintedOrb: InsideKind = {
  plan: 'painted orb', distance: 1.05, mood: mood('#e4ead2', '#94a89c', '#161d1e', '#d8a0ff', { bright: 0.95, moteFall: -0.15, motes: 0.6 }),
  make: (area, skins) => new Painted(area, skins, [orbFloor()], orbSky(), it => {
    const o = orbOf(area), [x0, y0, x1, y1] = TABLE, cols = x1 - x0 + 1, rows = y1 - y0 + 1, { kit } = it
    const below = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(cols + 9, cols + 9)), kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(voidBelow())) })))
    below.rotation.x = -Math.PI / 2
    below.position.set((x0 + x1 + 1) / 2, -3.4, (y0 + y1 + 1) / 2)
    const tiles = new THREE.InstancedMesh(kit.keep(new THREE.BoxGeometry(0.97, 0.16, 0.97)), kit.keep(new THREE.MeshLambertMaterial()), cols * rows), m = new THREE.Matrix4(), q = new THREE.Quaternion(), east = new THREE.Vector3(1, 0, 0), one = new THREE.Vector3(1, 1, 1), tint = new THREE.Color()
    tiles.castShadow = tiles.receiveShadow = true
    tiles.frustumCulled = false
    for (let i = 0; i < cols * rows; i++) tiles.setColorAt(i, tint.set((i + Math.floor(i / cols)) % 2 ? '#c9b98c' : '#8fa08c').multiplyScalar(0.92 + ((i * 7) % 5) * 0.035))
    kit.keep({ dispose: () => tiles.dispose() })
    const ball = it.at(0, 0), shade = new THREE.Mesh(kit.keep(new THREE.RingGeometry(0.86, 1, 28)), kit.keep(new THREE.MeshBasicMaterial({ color: 0x3a1030, transparent: true, depthWrite: false }))), dark = new THREE.Mesh(kit.keep(new THREE.CircleGeometry(1, 28)), kit.keep(new THREE.MeshBasicMaterial({ color: 0x140a1c, transparent: true, depthWrite: false })))
    kit.add(orbModel(), ball)
    shade.rotation.x = dark.rotation.x = -Math.PI / 2
    it.group.add(below, tiles, shade, dark)
    return (_, clock) => {
      below.rotation.z = clock * 0.05
      for (let j = 0; j < rows; j++) for (let i = 0; i < cols; i++) {
        const hit = o.hit[(y0 + j) * TILES + x0 + i], t = turned(hit), back = hit > GONE / 2
        q.setFromAxisAngle(east, t * Math.PI * (back ? -1 : 1))
        m.compose(new THREE.Vector3(x0 + i + 0.5, -0.08 - t * t * 2.2, y0 + j + 0.5), q, one)
        tiles.setMatrixAt(j * cols + i, m)
      }
      tiles.instanceMatrix.needsUpdate = true
      // Its shadow is where it will come down, and draws in as it does.
      const t = Math.min(1, o.t / TOSS), high = 4 * t * (1 - t) * 3.4
      ball.position.set(o.x, 0.7 + high, o.y)
      ball.rotation.set(t * Math.PI * 4, 0, t * Math.PI * 2 + Math.floor(o.from[0]))
      for (const s of [shade, dark]) { s.position.set(o.to[0], s === dark ? 0.02 : 0.03, o.to[1]); s.visible = o.t < TOSS }
      dark.scale.setScalar(TOUCH * t); (dark.material as THREE.MeshBasicMaterial).opacity = 0.15 + t * 0.35
      shade.scale.setScalar(TOUCH); (shade.material as THREE.MeshBasicMaterial).opacity = 0.35 + t * 0.5
    }
  }),
}
