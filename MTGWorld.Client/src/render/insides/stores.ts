import * as THREE from 'three'
import { cellarShell } from '../../art/stores/cellar.ts'
import { channeled, forgeShell } from '../../art/stores/forge.ts'
import { guildShell } from '../../art/stores/guild.ts'
import { Model } from '../../art/models.ts'
import { hex, lit, mix, Pixels } from '../../art/pixels.ts'
import { boatModel, duckModel, fishModel, gondolaModel, pools, tideShell } from '../../art/stores/tide.ts'
import { leaves, treeShell, winged } from '../../art/stores/tree.ts'
import { card, FRAMES } from '../../art/stores/kit.ts'
import { armModel, binsModel, carModel, cogModel, cogShell, heldModel, RAIL, WHEELS } from '../../art/stores/cog.ts'
import { camelModel, digShell, grain, jawModel } from '../../art/stores/dig.ts'
import { vendShell } from '../../art/stores/vend.ts'
import { fleeceModel, kiteModel, wools, woolShell, yarn } from '../../art/stores/wool.ts'
import type { Area } from '../../world/area.ts'
import { hash2 } from '../../world/rng.ts'
import { planName } from '../../world/shops/stores.ts'
import { INDOORS } from '../mood.ts'
import { PX } from '../skins.ts'
import { shining, Water } from '../three.ts'
import { burning } from './fire.ts'
import { type Fittings, FurnishedRoom } from './furnished.ts'
import { type InsideKind, type Kit, type Light, pixelated, shaft } from './inside.ts'

// The stores of the lands: the light each of them stands in, and what moves there.

const both = (region: number, distance: number, mood: Partial<Light>, fittings: (area: Area) => Fittings): InsideKind[] =>
  [0, 1].map(way => ({ plan: planName(region, way), distance, mood: () => ({ ...INDOORS, ...mood }), make: (area, skins) => new FurnishedRoom(area, skins, fittings(area)) }))
/** A model in a group of its own, to be moved. */
const loose = (kit: Kit, model: Parameters<Kit['add']>[0], x: number, y: number, z: number, site?: Parameters<Kit['add']>[2]) => { const g = new THREE.Group(); g.position.set(x, y, z); kit.add(model, g, site); kit.group.add(g); return g }

/** Daylight through the windows behind, falling on the floor. */
const guild = both(0, 1.3, { light: [255, 238, 204], sky: [226, 214, 214], bright: 0.8, fog: [58, 44, 40], mote: [255, 240, 190], motes: 0.6 }, area => ({
  shell: guildShell,
  more(kit) {
    const many = area.w === 17 && area.seed % 2 ? 4 : 5
    for (let i = 0; i < many; i++) { const x = 1 + ((i + 0.5) * (area.w - 2)) / many; kit.group.add(kit.soft(shaft([[x - 0.42, 2.8, 1.1], [x + 0.42, 2.8, 1.1]], [[x - 0.2, 0.03, 5.4], [x + 1.3, 0.03, 5.4]], '#fff0c0'), 0.16)) }
  },
}))

/** The sea, in the store and all about it, and everything that floats. */
const tide = both(1, 1.22, { light: [255, 226, 190], sky: [120, 176, 210], bright: 0.66, fog: [14, 40, 62], mote: [180, 240, 255], moteFall: -0.12, motes: 0.55 }, area => ({
  shell: tideShell, without: ['tide gondola'],
  more(kit) {
    const wet = pools(area.h), level = new Uint8Array(area.w * area.h).fill(1), about = { ...area, level }
    for (const [x0, y0, x1, y1] of wet) for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) level[y * area.w + x] = 0
    // And all round it, or there would be foam about nothing.
    for (let y = 0; y < area.h; y++) for (let x = 0; x < area.w; x++) if (!x || !y || x === area.w - 1 || y === area.h - 1) level[y * area.w + x] = 0
    const water = new Water(-0.24, PX)
    kit.keep(water.stuff)
    for (const m of [water.over(about, 0, 0, area.w, area.h), water.sea(about)]) if (m) { kit.keep(m.geometry); kit.group.add(m) }
    const boats: THREE.Group[] = []
    if (wet.length > 1) wet.forEach(([x0, y0, x1, y1], i) => { boats.push(loose(kit, boatModel(area.seed, i), (x0 + x1 + 1) / 2, -0.12, (y0 + y1 + 1) / 2 - 0.35 + i * 0.4)) })
    else { const site = area.sites.find(s => s.piece === 'tide gondola')!; boats.push(loose(kit, gondolaModel(area.seed), site.x, -0.08, site.y, site)) }
    const duck = loose(kit, duckModel(), 0, 0, 0), [[x0, y0, x1, y1]] = wet
    const tank = area.sites.find(s => s.piece === 'tide tank' || s.piece === 'tide great tank')!, big = tank.piece === 'tide great tank'
    const fish = (big ? [[2.4, '#4a78c8'], [0.6, '#f0a040'], [0.6, '#f0a040'], [0.6, '#f07a50']] : [[0.75, '#f08a3a']]).map(([k, c]) => loose(kit, fishModel(k as number, hex(c as string)), tank.x, 1, tank.y))
    return (_, clock, dt) => {
      water.tick(dt)
      boats.forEach((b, i) => { b.position.y = -0.1 + Math.sin(clock * 1.1 + i * 2) * 0.035; b.rotation.z = Math.sin(clock * 0.8 + i) * 0.025; b.rotation.x = Math.sin(clock * 1.3 + i * 1.7) * 0.035 })
      // The duck goes round and round, close to the edge.
      const a = clock * 0.22, u = 1 / Math.max(Math.abs(Math.cos(a)), Math.abs(Math.sin(a))), rx = (x1 + 1 - x0) / 2 - 0.35, ry = (y1 + 1 - y0) / 2 - 0.3, x = Math.cos(a) * Math.min(1.12, u) * rx, z = Math.sin(a) * Math.min(1.12, u) * ry
      duck.position.set((x0 + x1 + 1) / 2 + Math.max(-rx, Math.min(rx, x)), -0.22 + Math.sin(clock * 2.3) * 0.015, (y0 + y1 + 1) / 2 + Math.max(-ry, Math.min(ry, z))); duck.rotation.set(Math.sin(clock * 2.1) * 0.1, -a - Math.PI / 2, 0)
      fish.forEach((f, i) => { const wide = big ? 1.7 - (i ? 0 : 0.4) : 0.42, t = clock * (i ? 0.5 + i * 0.11 : 0.24) + i * 1.9, c = Math.cos(t); f.position.set(tank.x + Math.sin(t) * wide, (big ? 1.35 : 0.98) + Math.sin(clock * 0.9 + i * 2) * 0.12 + (i ? (i - 2) * 0.32 : 0), tank.y + (i ? 0.1 : 0)); f.rotation.y = c > 0 ? 0 : Math.PI })
    }
  },
}))

/** Flames that stand at these spots, each so large, and flicker. */
function flames(kit: Kit, at: [number, number, number, number][]) {
  const { pictures, sheet } = burning(kit), all = at.map(([x, y, z, k]) => { const m = new THREE.Mesh(sheet, pictures[0]); m.position.set(x, y, z); m.scale.setScalar(k); kit.group.add(m); return m })
  return (clock: number) => all.forEach((f, i) => { f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]; f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.14) })
}

/** Hardly any light but what burns, and something in the dark that blinks. */
const cellar = both(2, 1.0, { light: [196, 176, 236], sky: [120, 104, 156], bright: 0.42, fog: [14, 10, 20], mote: [170, 240, 150], moteFall: -0.05, motes: 0.5 }, area => ({
  shell: cellarShell,
  more(kit) {
    const eye = kit.keep(new THREE.PlaneGeometry(0.06, 0.075)), stuff = kit.keep(new THREE.MeshBasicMaterial({ color: 0xffe26a })), bays = area.w > 11 ? 4 : 3
    const pairs = [0, bays - 1].map((b, i) => { const g = new THREE.Group(); g.position.set(1 + (b + 0.5) * ((area.w - 2) / bays) + (i ? 0.35 : -0.3), 1.75, 1.03); for (const s of [-1, 1]) { const m = new THREE.Mesh(eye, stuff); m.position.x = s * 0.07; g.add(m) } kit.group.add(g); return g })
    return (_, clock) => pairs.forEach((g, i) => { const t = (clock + i * 2.7) % 6.4; g.visible = t < 4.4; g.scale.y = t < 0.1 || (t > 2 && t < 2.12) ? 0.15 : 1; g.position.y = 1.75 + Math.sin(clock * 0.4 + i) * 0.06 })
  },
}))

/** Lava as it is seen from above, which goes round as it is moved along. */
function lava(n: number): Pixels {
  const p = new Pixels(64, 16)
  p.rect(0, 0, 64, 16, (x, y) => { const v = Math.sin(((x + n) / 64) * Math.PI * 4 + Math.sin(y * 0.8) * 1.4) + Math.sin(((x * 2) / 64) * Math.PI * 2 + y * 1.1) + hash2(x >> 1, y >> 1, 5) * 0.8; return v > 1.35 ? hex('#ffe88a') : v > 0.5 ? hex('#ffae3a') : v > -0.6 ? hex('#f2701e') : v > -1.3 ? hex('#c23e14') : mix(hex('#7a2414'), hex('#3a1a1c'), 0.4) })
  return p
}

/** By its own fires, with sparks going up. */
const forge = both(3, 1.16, { light: [255, 220, 190], sky: [176, 140, 146], bright: 0.62, fog: [34, 16, 16], mote: [255, 170, 70], moteFall: -0.9, motes: 1 }, area => ({
  shell: forgeShell,
  more(kit) {
    const pit = area.sites.find(s => s.piece === 'forge pit'), crane = area.sites.find(s => s.piece === 'forge crane')
    if (!channeled(area.seed) || !crane) {
      const { x, y } = pit!, fire = flames(kit, [[x - 0.35, 0.18, y + 0.1, 0.9], [x + 0.32, 0.18, y - 0.1, 1.05], [x, 0.18, y + 0.32, 0.7], [area.w / 2 - 0.5, 0.05, 1.46, 0.95], [area.w / 2 + 0.45, 0.05, 1.46, 0.85], [area.w / 2, 0.05, 1.5, 1.15]])
      return (_, clock) => fire(clock)
    }
    const map = kit.keep(pixelated(lava(0))); map.wrapS = THREE.RepeatWrapping; map.repeat.set((area.w - 2) / 4, 1)
    const bed = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(area.w - 2, 1.04).rotateX(-Math.PI / 2)), kit.keep(shining(new THREE.MeshBasicMaterial({ map }), 0.75)))
    bed.position.set(area.w / 2, 0.03, 6.5); kit.group.add(bed)
    const fire = flames(kit, [[1.6, 0.03, 6.4, 0.5], [6.4, 0.03, 6.6, 0.42], [8.3, 0.03, 6.35, 0.5], [12.7, 0.03, 6.5, 0.45]])
    return (_, clock) => { map.offset.x = -Math.floor(clock * 5) / 64; fire(clock) }
  },
}))

/** A squirrel, facing east. */
function squirrel(): Model { const m = new Model(), c = hex('#b8683a'), r = () => 0.5; m.soft(0, 0.1, 0, 0.1, 0.08, 0.06, c, r); m.soft(0.1, 0.18, 0, 0.06, 0.055, 0.05, c, r); m.soft(-0.13, 0.2, 0, 0.06, 0.14, 0.05, lit(c, 1.25), r); for (const s of [-1, 1]) { m.box(0.1, 0.22, s * 0.03 - 0.012, 0.025, 0.045, 0.024, c); m.box(0.135, 0.19, s * 0.035 - 0.01, 0.02, 0.02, 0.02, hex('#2a2030')) } m.soft(0.17, 0.12, 0, 0.03, 0.035, 0.03, hex('#d8a05a'), r); return m }

/** Sun through the leaves, which come down one by one; and somebody small who has business on the counter. */
const tree = both(4, 1.12, { light: [255, 244, 200], sky: [168, 206, 150], bright: 0.84, fog: [30, 58, 44], mote: [216, 240, 140], moteFall: 0.35, motes: 0.8 }, area => ({
  shell: treeShell,
  more(kit) {
    const wide = winged(area.w), [leaf, bright] = leaves(area.seed)
    for (const [x, k] of wide ? [[3.2, 1], [13, 1.1], [8.6, 0.7]] : [[3.4, 1], [9.2, 1.1]]) kit.group.add(kit.soft(shaft([[x - 0.5 * k, 3.6, 1.6], [x + 0.5 * k, 3.6, 1.6]], [[x + 0.1, 0.03, 6.4], [x + 1.7 * k, 0.03, 6.4]], '#fff2b0'), 0.15))
    const flake = kit.keep(new THREE.PlaneGeometry(0.1, 0.07)), paint = [leaf, bright].map(c => kit.keep(new THREE.MeshLambertMaterial({ color: new THREE.Color(`rgb(${c.map(Math.round).slice(0, 3).join(',')})`), side: THREE.DoubleSide })))
    const falling = Array.from({ length: 12 }, (_, i) => { const m = new THREE.Mesh(flake, paint[i % 2]); kit.group.add(m); return m })
    const home = area.sites.find(s => s.piece === 'tree counter')!, half = wide ? 1.5 : 2, s = loose(kit, squirrel(), home.x, 0.75, home.y - 0.3, home)
    return (_, clock) => {
      falling.forEach((m, i) => { const t = (clock * 0.09 + hash2(i, 3, 1)) % 1, x = 1 + hash2(i, 7, 2) * (area.w - 2); m.position.set(x + Math.sin(clock * 0.9 + i) * 0.5, 3.6 - t * 5, 1.5 + hash2(i, 5, 4) * (area.h - 2)); m.rotation.set(clock * 1.3 + i, clock * 0.7 + i, 0) })
      // It runs a little, and sits a little.
      const t = (clock * 0.16) % 2, run = Math.floor(t * 4) / 4 + Math.min(0.25, ((t * 4) % 1) * 0.8) , u = run < 1 ? run : 2 - run
      s.position.x = home.x - half + u * half * 2; s.position.y = 0.75 + ((t * 4) % 1 < 0.31 ? Math.abs(Math.sin(clock * 16)) * 0.06 : 0); s.rotation.y = run < 1 ? 0 : Math.PI
    }
  },
}))

/** Cold light and small colored lamps; and where there is a belt, cards that ride along it. */
const vend = both(8, 1.12, { light: [214, 236, 255], sky: [156, 172, 206], bright: 0.68, fog: [18, 22, 32], mote: [150, 230, 255], moteFall: 0, motes: 0.3 }, area => ({
  shell: vendShell,
  more(kit) {
    const belt = area.sites.find(s => s.piece === 'vend belt'), n = belt ? 13 : 0, k = 4.1
    const cards = Array.from({ length: n }, (_, i) => { const m = new Model(); card(m, 0, 0, 0, i % 5 === 3 ? null : FRAMES[i % 6], i % 4 === 1, 1.7); return loose(kit, m, 0, 0.725, belt!.y, belt) })
    // One of them waves.
    return (_, clock) => cards.forEach((c, i) => { c.position.x = belt!.x + k - ((clock * 0.35 + (i / n) * k * 2) % (k * 2)); c.rotation.z = i === 5 ? Math.max(0, Math.sin(clock * 5)) * 0.35 : 0; c.rotation.y = hash2(i, 2, 9) * 0.5 - 0.25 })
  },
}))

/** Kites that pull at their strings under the roof, and Duchess, who breathes; or the ball, that turns. */
const wool = both(5, 1.1, { light: [255, 226, 214], sky: [176, 152, 206], bright: 0.72, fog: [40, 28, 50], mote: [255, 232, 240], moteFall: 0.08, motes: 0.7 }, area => ({
  shell: woolShell,
  more(kit) {
    const kites = [0, 1, 2, 3].map(i => loose(kit, kiteModel(i, area.seed), 0, 0, 0)), sheep = area.sites.find(s => s.piece === 'wool sheep'), ball = area.sites.find(s => s.piece === 'wool ball'), loom = area.sites.find(s => s.piece === 'wool loom')!
    const m = new Model(); if (ball) yarn(m, 0, 0, 0, 1.28, wools(area.seed)[0], 34)
    const big = sheep ? loose(kit, fleeceModel(), sheep.x, 0, sheep.y, sheep) : loose(kit, m, ball!.x, 1.22, ball!.y, ball)
    const s = new Model(); s.tube([-0.14, 0, 0], [0.14, 0, 0], 0.045, 0.045, 6, hex('#f0c040')); const shuttle = loose(kit, s, loom.x, 1.72, loom.y + 0.04)
    return (_, clock) => {
      kites.forEach((k, i) => { k.position.set(1.8 + (i * (area.w - 3.6)) / 3 + Math.sin(clock * 0.7 + i * 2) * 0.22, 2.5 + Math.sin(clock * 1.1 + i * 1.7) * 0.1, 2.0 + (i % 2) * 0.35); k.rotation.set(-0.35 + Math.sin(clock * 0.9 + i) * 0.15, 0, Math.sin(clock * 1.3 + i * 2.1) * 0.32) })
      if (sheep) { const u = (clock * 0.24) % 1, up = u < 0.4 ? Math.sin((u / 0.4) * (Math.PI / 2)) : Math.cos(((u - 0.4) / 0.6) * (Math.PI / 2)); big.scale.set(1 + up * 0.018, 1 + up * 0.065, 1 + up * 0.018) } else big.rotation.y = clock * 0.16
      const t = (clock * 0.55) % 2; shuttle.position.x = loom.x - 0.72 + Math.min(1, Math.max(0, (t < 1 ? t : 2 - t) * 1.4 - 0.2)) * 1.44
    }
  },
}))

/** Hot light through the cloth, a little of the roof coming down, and somebody at the window who is always chewing. */
const digging = both(6, 1.1, { light: [255, 242, 212], sky: [190, 214, 206], bright: 0.92, fog: [74, 58, 42], mote: [255, 236, 180], moteFall: 0.2, motes: 0.9 }, area => ({
  shell: digShell,
  more(kit) {
    const at = area.sites.find(s => s.piece === 'dig window')!, camel = loose(kit, camelModel(), at.x, 1.05, at.y + 0.28, at), jaw = loose(kit, jawModel(), 0, 0, 0, at), pit = area.sites.find(s => s.piece === 'dig pit' || s.piece === 'dig pool')!
    const falls = Array.from({ length: 9 }, (_, i) => loose(kit, grain(0.018 + (i % 3) * 0.008), 0, 0, 0)), heap = new Model(); heap.tube([0, 0, 0], [0, 0.26, 0], 0.42, 0.03, 12, hex('#e8d8b0')); loose(kit, heap, pit.x - 3.1, 0, 2.1)
    for (const [x, k] of [[3.4, 1], [area.w - 3.6, 0.8]]) kit.group.add(kit.soft(shaft([[x - 0.5 * k, 3.2, 1.6], [x + 0.5 * k, 3.2, 1.6]], [[x + 0.1, 0.03, 6.8], [x + 1.6 * k, 0.03, 6.8]], '#fff0c0'), 0.17))
    return (_, clock) => {
      camel.position.y = 1.05 + Math.sin(clock * 0.8) * 0.04; camel.rotation.y = Math.sin(clock * 0.31) * 0.4
      const chew = clock * 3.1; jaw.position.set(at.x + Math.cos(chew) * 0.045, camel.position.y - 0.03 - Math.max(0, Math.sin(chew)) * 0.07, at.y + 0.28); jaw.rotation.y = camel.rotation.y
      falls.forEach((g, i) => { const u = (clock * 1.3 + i / 9) % 1; g.visible = clock % 11 < 7; g.position.set(pit.x - 3.1 + Math.sin(i * 2.4) * 0.05, 3 * (1 - u * u) + 0.2, 2.1 + Math.cos(i * 2.4) * 0.05) })
    }
  },
}))

/** Lamplight and steam: the wheels go round, the machine sorts, and the train comes by. */
const works = both(7, 1.14, { light: [255, 226, 184], sky: [160, 168, 160], bright: 0.68, fog: [32, 28, 24], mote: [255, 216, 160], moteFall: -0.25, motes: 0.5 }, area => ({
  shell: cogShell,
  more(kit) {
    const wheels = WHEELS.map(([x, y, k, n], i) => loose(kit, cogModel(k, n, i % 2 ? hex('#b8703a') : hex('#d8a34a')), 1 + x * (area.w - 2) , y, 1.14 + (i % 2) * 0.03)), train = [0, 1, 2, 3, 4].map(n => loose(kit, carModel(n, area.seed), 0, RAIL.y + 0.035, RAIL.z))
    const at = area.sites.find(s => s.piece === 'cog sorter')!, bins = loose(kit, binsModel(), at.x, 0.38, at.y, at), arm = loose(kit, armModel(), at.x, 0.46, at.y, at), held = FRAMES.map((_, i) => loose(kit, heldModel(i), 0, 0, 0)), long = area.w + 3
    return (_, clock) => {
      wheels.forEach((w, i) => { w.rotation.z = (clock * 0.5 * (i % 2 ? -1 : 1) * 0.62) / WHEELS[i][2] })
      train.forEach((c, i) => { const x = (clock * 0.95) % (long + 5) - i * 0.62; c.position.x = 0.4 + x; c.visible = c.position.x > 1.15 && c.position.x < area.w - 1.15; c.position.y = RAIL.y + 0.035 + Math.abs(Math.sin(clock * 9 + i)) * 0.012 })
      // It takes one from the hopper at the back, and has the right box come round to it by the time it has turned to the front.
      const every = 2.4, n = Math.floor(clock / every), u = (clock % every) / every, turn = (a: number) => a * a * (3 - 2 * a), box = (n * 5) % 6, was = ((n - 1) * 5 + 600) % 6, angle = (i: number) => Math.PI / 2 - (i / 6) * Math.PI * 2, from = angle(was), by = (((angle(box) - from) % (Math.PI * 2)) + Math.PI * 3) % (Math.PI * 2) - Math.PI
      bins.rotation.y = -(from + by * turn(Math.min(1, u * 1.6)))
      const a = u < 0.25 ? 1 : u < 0.6 ? 1 - turn((u - 0.25) / 0.35) : u < 0.75 ? 0 : turn((u - 0.75) / 0.25)
      arm.rotation.y = -Math.PI / 2 + a * Math.PI; arm.position.y = 0.46 - (u > 0.6 && u < 0.72 ? Math.sin(((u - 0.6) / 0.12) * Math.PI) * 0.12 : 0) + (a > 0.9 ? 0.12 : 0)
      held.forEach((c, i) => { c.visible = i === box && u > 0.12 && u < 0.72; if (!c.visible) return; const fall = u > 0.62 ? (u - 0.62) / 0.1 : 0; c.position.set(at.x + Math.cos(arm.rotation.y) * 0.76, arm.position.y + 0.68 - fall * 0.62, at.y - Math.sin(arm.rotation.y) * 0.76); c.rotation.y = arm.rotation.y })
    }
  },
}))

export const STORES: InsideKind[] = [...guild, ...tide, ...cellar, ...forge, ...tree, ...wool, ...digging, ...works, ...vend]
