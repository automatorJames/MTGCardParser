import * as THREE from 'three'
import * as art from '../../art/nooks/dry.ts'
import { hex, lit, mix, Pixels } from '../../art/pixels.ts'
import { flowers } from '../../world/nooks/words.ts'
import { NOOK_HIDES } from '../../world/nooks/hides.ts'
import { burning } from '../insides/fire.ts'
import { pixelated, shaft } from '../insides/inside.ts'
import type { Scene } from './scene.ts'

/** How something swings that was knocked so many seconds ago. */
export const swing = (age: number, wide: number, fast: number, long: number) => (age < long ? Math.sin(age * fast) * wide * (1 - age / long) ** 2 : 0)

/** Four gardeners, who are never where one last saw them. */
export const statues: Scene = s => {
  s.part(art.gardenModel()); s.part(art.plinthModel())
  const all = [0, 1, 2, 3].map(i => { const g = s.part(null); return { g, poses: [0, 1, 2].map(p => s.part(art.gardenerModel(i, p), 0, 0, 0, g)), turn: 0, step: 0 } })
  // What the first of them has for whoever has been polite.
  const card = new THREE.Mesh(s.kit.keep(new THREE.BoxGeometry(0.15, 0.21, 0.015)), s.kit.keep(new THREE.MeshLambertMaterial({ color: 0x8a5a34, emissive: 0x5a3a18 })))
  card.position.set(0.08, 0.86, 0.66); card.rotation.x = -0.5; all[0].poses[2].add(card)
  const glint = s.light(s.stuff.gleam, 0xffe6a0), star = s.sheet(glint, 0.4, 0.4, 0.14, 0.98, 0.72, false, all[0].poses[2])
  return ({ n, clock, dt, empty }) => n.statues.forEach((o, i) => {
    const { g, poses } = all[i], x = o.x - s.site.x, z = o.y - s.site.y, moved = Math.hypot(x - g.position.x, z - g.position.z)
    all[i].step += moved * 9
    // On tiptoe, from one foot to the other.
    g.position.set(x, o.pose ? Math.abs(Math.sin(all[i].step)) * 0.05 : 0.08, z)
    const to = Math.PI / 2 - o.faces, off = Math.atan2(Math.sin(to - all[i].turn), Math.cos(to - all[i].turn))
    all[i].turn += off * Math.min(1, dt * 9)
    g.rotation.set(0, all[i].turn, moved > 0.0005 ? Math.sin(all[i].step) * 0.09 : 0)
    poses.forEach((p, k) => { p.visible = k === o.pose })
    if (i) return
    card.visible = star.visible = !empty && n.caught
    star.scale.setScalar(0.28 + Math.sin(clock * 5) * 0.12)
  })
}

/** A stair to where the moon is by day, and only the dark by night. */
export const moonpool: Scene = s => {
  s.part(art.stairModel())
  const reeds = [[-1.75, 0.35], [1.8, 0.3], [-1.6, -1.2], [1.65, -1.25], [-0.75, -1.85], [0.7, -1.9], [-1.95, 1.15], [2.0, 1.2]].map(([x, z], i) => s.part(art.reedsModel(i), x, 0, z))
  const glow = s.kit.soft(shaft([[-0.38, 0.08, 0.08], [0.38, 0.08, 0.08]], [[-0.38, 1.1, 0.08], [0.38, 1.1, 0.08]], '#a9c8ff'), 0.8), spill = s.kit.soft(shaft([[-0.36, 0.07, 0.44], [0.36, 0.07, 0.44]], [[-0.8, 0.07, 1.75], [0.8, 0.07, 1.75]], '#b8d0ff'), 0.4)
  s.group.add(glow, spill)
  // Moths don't come to it, but its own light does get up and look out now and then.
  const motes = Array.from({ length: 6 }, () => { const m = s.light(s.stuff.gleam, 0xcfe0ff); return { m, mesh: s.sheet(m, 0.12, 0.12, 0, 0, 0) } })
  return ({ clock, dark }) => {
    const day = 1 - dark, breath = 0.75 + Math.sin(clock * 0.8) * 0.25
    reeds.forEach((g, i) => { g.rotation.z = Math.sin(clock * 0.9 + i * 1.3) * 0.05 + Math.sin(clock * 2.3 + i) * 0.012 })
    ;(glow.material as THREE.MeshBasicMaterial).opacity = 0.12 + day * 0.85 * breath
    ;(spill.material as THREE.MeshBasicMaterial).opacity = day * 0.5 * breath
    motes.forEach(({ m, mesh }, i) => { const t = (clock * 0.13 + i / 6) % 1; mesh.position.set(Math.sin(i * 2.4 + t * 5) * 0.32, 0.25 + t * 1.5, 0.5 + t * 0.35); m.opacity = Math.sin(t * Math.PI) * 0.9 * day })
  }
}

/** Water falling: light streaks on blue, so many pixels long that they run into each other. */
function falling(): Pixels {
  const p = new Pixels(20, 64), blue = hex('#8fd0e6')
  for (let x = 0; x < 20; x++) {
    const a = (x * 37) % 64, b = 10 + ((x * 23) % 22), c = (a + 32 + ((x * 11) % 9)) % 64, pale = (x * 7) % 3
    for (let y = 0; y < 64; y++) { const on = (y - a + 64) % 64 < b || (y - c + 64) % 64 < b * 0.5; p.set(x, y, on ? lit(hex('#f2fdff'), 0.96 + pale * 0.02) : mix(blue, hex('#5aa8cc'), pale / 3), x === 0 || x === 19 ? (on ? 200 : 60) : on ? 240 : 205) }
  }
  return p
}
export const grotto: Scene = s => {
  s.part(art.cliffModel())
  const map = s.kit.keep(pixelated(falling())), sheet = s.kit.keep(new THREE.MeshLambertMaterial({ map, transparent: true, side: THREE.DoubleSide, emissive: 0x2a4a5a }))
  map.wrapS = map.wrapT = THREE.RepeatWrapping
  // Over the lip in a bend, and down.
  const g = s.kit.keep(new THREE.PlaneGeometry(1.24, 3.1, 4, 12)), at = g.getAttribute('position') as THREE.BufferAttribute
  for (let i = 0; i < at.count; i++) { const down = 1.55 - at.getY(i), over = Math.min(1, down / 0.5); at.setXYZ(i, at.getX(i) * (1 + down * 0.05), 2.86 - Math.max(0, down - 0.42) * 1.02 - over * over * 0.05, -0.6 + Math.sin((over * Math.PI) / 2) * 0.62 + down * 0.045) }
  g.computeVertexNormals()
  const water = new THREE.Mesh(g, sheet)
  water.receiveShadow = true
  const pool = new THREE.Mesh(s.kit.keep(new THREE.CircleGeometry(1, 20).rotateX(-Math.PI / 2)), s.kit.keep(new THREE.MeshLambertMaterial({ color: 0x5fb0c8, transparent: true, opacity: 0.88 })))
  pool.position.set(0, 0.05, 0.32); pool.scale.set(1.0, 1, 0.52); s.group.add(water, pool)
  const foam = Array.from({ length: 7 }, () => { const m = s.haze(0xffffff, 0.8); return { m, mesh: s.sheet(m, 0.3, 0.3, 0, 0, 0) } }), mist = s.smoke(0, 0.25, 0.5, 5, 0xe8f6ff, 1.1, 0.8, 0.22)
  // Where there is sun in the spray there is a bow.
  const colors = ['#ff6a5a', '#ffb04a', '#fff07a', '#7ae08a', '#6ab0ff', '#b08aff'], bow = colors.map((c, i) => s.kit.soft(arch(0.98 - i * 0.055, 0.055, c), 0.3))
  const arc = new THREE.Group(); bow.forEach(b => arc.add(b)); arc.position.set(0.55, 0.15, 0.78); arc.rotation.set(-0.25, -0.35, 0); s.group.add(arc)
  return ({ clock, dark }) => {
    map.offset.y = (clock * 1.15) % 1
    foam.forEach(({ m, mesh }, i) => { const t = (clock * 1.4 + i / 7) % 1; mesh.position.set(Math.sin(i * 2.7) * 0.55, 0.08 + Math.sin(t * Math.PI) * 0.2, 0.18 + Math.cos(i * 1.9) * 0.12 + t * 0.12); mesh.scale.setScalar(0.16 + t * 0.24); m.opacity = (1 - t) * 0.85 })
    mist(clock)
    for (const b of bow) (b.material as THREE.MeshBasicMaterial).opacity = (1 - dark) * (0.24 + Math.sin(clock * 0.7) * 0.07)
    sheet.emissive.setRGB(0.05 + dark * 0.03, 0.09 + dark * 0.07, 0.12 + dark * 0.1)
  }
}
/** A band of a circle that fades out at its feet. */
function arch(r: number, wide: number, color: string): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry(), c = new THREE.Color(color), pos: number[] = [], col: number[] = [], ix: number[] = []
  for (let i = 0; i <= 18; i++) { const a = (i / 18) * Math.PI, f = Math.sin(a) ** 0.7; for (const q of [r, r - wide]) { pos.push(Math.cos(a) * q, Math.sin(a) * q, 0); col.push(c.r * f, c.g * f, c.b * f) } if (i < 18) { const k = i * 2; ix.push(k, k + 1, k + 2, k + 1, k + 3, k + 2) } }
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3)); g.setIndex(ix)
  return g
}

/** The oak, its smoke, and the washing line of whatever has been handed in. */
export const hollow: Scene = s => {
  s.part(art.oakHouseModel())
  const bell = s.part(art.doorbellModel(), 0.52, 0.98, 0.5), smoke = s.smoke(1.12, 3.2, -0.3, 6, 0xf2ecf4, 0.55, 1.7, 0.55)
  // From one bough to the other, and it hangs through a little.
  const line = (t: number) => ({ x: -1.62 + t * 3.24, y: 2.12 - Math.sin(t * Math.PI) * 0.18, z: 0.42 }), rope = new THREE.Group()
  const cord = s.kit.keep(new THREE.BufferGeometry().setFromPoints(Array.from({ length: 13 }, (_, i) => { const p = line(i / 12); return new THREE.Vector3(p.x, p.y, p.z) })))
  rope.add(new THREE.Line(cord, s.kit.keep(new THREE.LineBasicMaterial({ color: 0xe6d6b0 })))); s.group.add(rope)
  const lost = [0, 1, 2, 3, 4, 5, 6].map(i => { const p = line(0.1 + i * 0.133); const g = s.part(art.lostModel(i), p.x, p.y, p.z); g.scale.setScalar(1.15); return g })
  return ({ n, clock }) => {
    const age = n.since.hollow ?? 99
    bell.rotation.z = Math.sin(clock * 1.1) * 0.03 + swing(age, 0.6, 14, 2.5)
    lost.forEach((g, i) => { g.rotation.z = Math.sin(clock * 1.4 + i * 0.8) * 0.13; g.rotation.y = Math.sin(clock * 0.7 + i * 1.7) * 0.3 })
    smoke(clock)
  }
}

/** The tin gardener goes from one flower to the next, and what he waters lifts its head. */
export const tinman: Scene = s => {
  s.part(art.bedModel())
  const all = Array.from({ length: 9 }, (_, i) => s.part(art.flowerModel(i), -2.9 + i * 0.725, 0.22, -1)), { body, lid, can, lids } = art.tinModel(), [hx, hz] = NOOK_HIDES.tinman!
  const man = s.part(null, 0, 0, -1.85), trunk = s.part(body, 0, 0, 0, man), hat = s.part(lid, 0, 1.22, 0, trunk), shut = s.part(lids, 0, 0, 0, trunk), arm = s.part(can, 0.23, 0.74, 0.02, trunk)
  const pot = s.part(art.emptyPotModel(), hx, 0, hz), bee = s.part(null)
  const drops = Array.from({ length: 6 }, () => { const m = s.light(s.stuff.puff, 0x9fe0ff, 0.9); return { m, mesh: s.sheet(m, 0.055, 0.055, 0, 0, 0) } }), wing = s.haze(0xffffff, 0.7), yellow = s.haze(0xffc83a, 1), sheets = [s.sheet(yellow, 0.09, 0.07, 0, 0, 0, false, bee), s.sheet(wing, 0.07, 0.06, 0, 0.05, 0, false, bee)]
  let from = 0, to = 0, since = 0
  return ({ sim, n, clock, dt, dark, empty }) => {
    const many = flowers(sim.day), asleep = dark > 0.6, age = n.since.tinman ?? 99, greets = age < 3.4
    all.forEach((g, i) => { g.visible = i < many; const wet = !asleep && i === to && since > 2.6; g.rotation.z = Math.sin(clock * 1.2 + i) * 0.05; g.scale.setScalar((1 + Math.sin(i * 5) * 0.08) * (1 + (wet ? Math.sin(Math.min(1, (since - 2.6) / 1.2) * Math.PI) * 0.13 : 0))) })
    if (!asleep && !greets) since += dt
    // Two seconds from one to the next, three to water it, and back to the first after the last.
    const walk = Math.min(1, since / (0.6 + Math.abs(to - from) * 0.7)), x = -2.9 - 0.2 + (from + (to - from) * walk) * 0.725, waters = !asleep && !greets && walk >= 1 && since > 1.6
    if (since > 6 && walk >= 1) { from = to; to = (to + 1) % many; since = 0 }
    man.position.x = asleep ? -3.05 : x
    man.rotation.y = greets ? Math.atan2(sim.player.x - s.site.x - man.position.x, sim.player.y - s.site.y + 1.85) : asleep ? 0.3 : walk < 1 ? Math.sign(to - from) * 0.9 : 0
    trunk.position.y = walk < 1 && !asleep ? Math.abs(Math.sin(clock * 9)) * 0.03 : 0
    trunk.rotation.x = waters ? 0.13 : asleep ? 0.1 : 0; trunk.rotation.z = walk < 1 && !greets && !asleep ? Math.sin(clock * 9) * 0.05 : 0
    arm.rotation.x = waters ? 0.75 + Math.sin(clock * 3) * 0.05 : 0; arm.rotation.y = asleep ? -0.8 : 0
    const up = greets ? Math.min(1, age * 3, (3.4 - age) * 3) : 0
    hat.position.y = 1.22 + up * 0.34; hat.rotation.z = up * -0.35 + (asleep ? 0.18 : 0); hat.position.x = up * 0.1
    shut.visible = asleep || Math.sin(clock * 0.9) > 0.985
    drops.forEach(({ m, mesh }, i) => { const t = (clock * 1.7 + i / 6) % 1; mesh.visible = waters && since < 5.4; mesh.position.set(man.position.x + 0.43 + (i % 3 - 1) * 0.05, 0.72 - t * t * 0.45, -1.2 + t * 0.16); m.opacity = 1 - t * 0.5 })
    pot.rotation.z = empty ? 1.45 : 0; pot.position.y = empty ? 0.16 : 0
    // A bee, for whom this is all there is.
    bee.visible = !asleep
    const b = clock * 0.35, f = (Math.sin(b) * 0.5 + 0.5) * (many - 1)
    bee.position.set(-2.9 + f * 0.725 + Math.sin(clock * 2.3) * 0.16, 1.0 + Math.sin(clock * 3.1) * 0.1, -0.9 + Math.cos(clock * 1.7) * 0.14); sheets[1].scale.y = 0.03 + Math.abs(Math.sin(clock * 40)) * 0.05
  }
}

/** The ribs, which ring as they are passed; and what comes, by night, if they are played to the end. */
export const whale: Scene = s => {
  s.part(art.skullModel())
  const ribs = Array.from({ length: 7 }, (_, i) => ({ g: s.part(art.ribModel(i), 0, 0, -3 + i), age: 99 })), song = spirit(s)
  let last = -1
  return now => {
    const { n, clock, dt } = now
    if (n.rib.last !== last) { last = n.rib.last; if (last >= 0) ribs[last].age = 0 }
    ribs.forEach((r, i) => { r.age += dt; const k = n.song > 0 ? Math.sin(clock * 3 - i * 0.7) * 0.02 : 0; r.g.rotation.x = swing(r.age, 0.07, 30, 1.6) + k; r.g.scale.x = 1 + swing(r.age, 0.035, 38, 1.4); r.g.position.y = swing(r.age, 0.03, 34, 1) })
    song(now)
  }
}
/** A whale of stars, about nine tiles long, that swims once over the place. */
function spirit(s: Parameters<Scene>[0]): (now: Parameters<ReturnType<Scene>>[0]) => void {
  const pts: { x: number; y: number; z: number; big: number; tail: number }[] = [], half = (t: number) => (t < 0.18 ? Math.sqrt(t / 0.18) * 0.9 : 0.9 * (1 - ((t - 0.18) / 0.82) ** 1.5) + 0.06)
  for (let i = 0; i < 330; i++) {
    const a = (i * 0.618) % 1, t = ((i * 0.7548) % 1) ** 0.9, q = a * Math.PI * 2, w = half(t) * (1 + ((i * 7) % 5) * 0.02), x = 3.6 - t * 7.6
    pts.push({ x, y: Math.sin(q) * w * (Math.sin(q) < 0 ? 0.95 : 0.78), z: Math.cos(q) * w * 1.05, big: i % 11 === 0 ? 0.2 : 0.075 + (i % 4) * 0.02, tail: t })
  }
  for (let i = 0; i < 60; i++) { const f = (i / 60) * 2 - 1, back = (i % 4) * 0.12; pts.push({ x: -4.0 - (1 - Math.abs(f)) * 0.35 - Math.abs(f) * 0.75 + back * (1 - Math.abs(f)), y: 0, z: f * 1.7, big: 0.09, tail: 1.05 + Math.abs(f) * 0.1 }) }
  for (const side of [-1, 1]) for (let i = 0; i < 26; i++) { const t = i / 26; pts.push({ x: 1.7 - t * 1.1 + (i % 3) * 0.13, y: -0.45 - t * 0.55, z: side * (0.8 + t * 1.5), big: 0.08, tail: -side * (1 + t) }) }
  // The smile, the pleats of its throat, and an eye on each side.
  for (const side of [-1, 1]) { for (let i = 0; i < 16; i++) { const t = i / 16; pts.push({ x: 3.45 - t * 2.0, y: -0.05 - Math.sin(t * 2.6) * 0.12, z: side * (0.35 + Math.sqrt(t) * 0.62), big: 0.08, tail: 0.1 }) } pts.push({ x: 1.95, y: 0.2, z: side * 0.98, big: 0.34, tail: 0.2 }) }
  const material = s.light(s.stuff.gleam, 0xbfe0ff, 0), mesh = new THREE.InstancedMesh(s.stuff.card, material, pts.length), at = new THREE.Matrix4(), turn = new THREE.Quaternion().setFromEuler(new THREE.Euler(LEANING, 0, 0)), pos = new THREE.Vector3(), size = new THREE.Vector3(), back = new THREE.Quaternion(), body = new THREE.Group()
  mesh.frustumCulled = false; body.add(mesh); s.group.add(body); mesh.setMatrixAt(0, at)
  return ({ n, clock, dark }) => {
    const left = n.song, age = 26 - left
    body.visible = left > 0
    if (!left) return
    const t = age / 26, a = -0.35 + t * 3.6
    // Round over the place in a wide bend, out of the dark and into it again.
    body.position.set(Math.cos(a) * 5.4, 3.1 + Math.sin(t * Math.PI) * 1.1 + Math.sin(clock * 0.7) * 0.15, -2.4 + Math.sin(a) * 3.4)
    body.rotation.set(Math.sin(clock * 0.5) * 0.12, Math.PI / 2 - a + Math.PI, Math.cos(t * Math.PI) * 0.14 + Math.sin(clock * 0.7) * 0.05, 'YXZ')
    material.opacity = Math.min(1, age / 3, left / 4) * (0.3 + dark * 0.7)
    back.copy(body.quaternion).invert().multiply(turn)
    pts.forEach((p, i) => {
      const beat = Math.sin(clock * 1.5 - Math.abs(p.tail) * 1.6), fin = p.tail < -0.5 || (p.tail > 1 && p.tail > 1.3)
      pos.set(p.x, p.y + (fin ? beat * 0.3 * (Math.abs(p.tail) - 1) : beat * 0.55 * Math.max(0, p.tail - 0.35) ** 1.5), p.z)
      const k = p.big * (1 + Math.sin(clock * 3 + i * 1.7) * 0.4)
      mesh.setMatrixAt(i, at.compose(pos, back, size.set(k, k, k)))
    })
    mesh.instanceMatrix.needsUpdate = true
  }
}
const LEANING = -0.62

/** Ants with crumbs, a balloon that has nearly had enough, and a lantern that somebody lights. */
export const picnic: Scene = s => {
  s.part(art.picnicModel())
  const [bx, bz] = NOOK_HIDES.picnic!, shut = s.part(art.basketModel(false), bx, 0, bz), open = s.part(art.basketModel(true), bx, 0, bz), light = s.part(art.lanternModel(), 3.0, 1.5, -2.72)
  const red = s.kit.keep(new THREE.MeshLambertMaterial({ color: 0xe0485a, emissive: 0x3a0c14 })), balloon = new THREE.Mesh(s.kit.keep(new THREE.SphereGeometry(0.21, 12, 9)), red), string = s.kit.keep(new THREE.BufferGeometry().setFromPoints(Array.from({ length: 7 }, () => new THREE.Vector3()))), points = string.getAttribute('position') as THREE.BufferAttribute
  balloon.scale.y = 1.2; balloon.castShadow = true; s.group.add(balloon, new THREE.Line(string, s.kit.keep(new THREE.LineBasicMaterial({ color: 0xf4eee0 }))))
  const black = s.kit.keep(new THREE.MeshBasicMaterial({ color: 0x241a22 })), crumb = s.kit.keep(new THREE.MeshBasicMaterial({ color: 0xf0c884 })), dot = s.kit.keep(new THREE.BoxGeometry(0.05, 0.03, 0.03)), bit = s.kit.keep(new THREE.BoxGeometry(0.045, 0.04, 0.045))
  const MANY = 16, ants = Array.from({ length: MANY }, (_, i) => { const g = new THREE.Group(), a = new THREE.Mesh(dot, black); g.add(a); if (i % 2) { const c = new THREE.Mesh(bit, crumb); c.position.y = 0.04; g.add(c) } s.group.add(g); return g })
  const path = (t: number) => ({ x: 0.2 + t * 3.3, z: -0.3 + Math.sin(t * 5) * 0.34 + t * 1.6 })
  return ({ sim, clock, dark, empty }) => {
    shut.visible = !empty; open.visible = empty
    const sway = Math.sin(clock * 0.8) * 0.14, high = 1.5 + Math.sin(clock * 1.3) * 0.05
    balloon.position.set(-0.98 + sway, high, 0.32 + Math.cos(clock * 0.6) * 0.06); balloon.rotation.z = -sway * 0.7
    for (let i = 0; i < 7; i++) { const t = i / 6; points.setXYZ(i, -0.98 + sway * t * t, 0.05 + (high - 0.3) * t, 0.6 - 0.28 * t) }
    points.needsUpdate = true
    // Those with a crumb go one way, and those without it the other; and at night all of it is put off till tomorrow.
    ants.forEach((g, i) => { const t = (clock * 0.035 + i / MANY) % 1, u = i % 2 ? t : 1 - t, p = path(u), q = path(u + (i % 2 ? 0.01 : -0.01)); g.position.set(p.x, u < 0.29 ? 0.045 : 0.03, p.z + (i % 2 ? 0.04 : -0.04)); g.rotation.y = -Math.atan2(q.z - p.z, q.x - p.x); g.visible = dark < 0.6 })
    light.rotation.z = Math.sin(clock * 1.1) * 0.08
    void sim
  }
}

/** Somebody reading on the wall of a tent, in light and shade: with the page being turned, or not. */
function reader(turning: boolean): Pixels {
  const p = new Pixels(44, 22), dark = hex('#7a4a26')
  p.rect(0, 0, 44, 22, (x, y) => { const d = Math.hypot((x - 30) / 25, (y - 9) / 15); return d > 1 ? null : mix(hex('#ffe9ac'), hex('#f0a850'), d) })
  p.ellipse(15, 8, 3.4, 3.8, dark); p.rect(18, 8, 2, 1, dark); p.ellipse(13, 5, 3, 2.4, dark); p.poly([[8, 22], [10, 12], [18, 12], [21, 22]], dark); p.line(17, 14, 24, 16, dark, 2)
  p.poly([[23, 17], [25, 10], [26, 10], [25, 17]], dark); p.poly([[25, 17], [31, 12], [32, 13], [26, 18]], dark); if (turning) p.poly([[25, 17], [28, 9], [29, 9], [26, 17]], hex('#a86a38'))
  return p
}
export const camp: Scene = s => {
  s.part(art.campModel())
  const pot = s.part(art.potModel(), 2, 1.1, 0), [bx, bz] = NOOK_HIDES.camp!, boots = [s.part(art.bootModel(), bx, 0, bz), s.part(art.bootModel(), bx + 0.2, 0, bz + 0.03)], { pictures, sheet } = burning(s.kit), fires = [0, 1].map(i => { const m = new THREE.Mesh(sheet, pictures[0]); m.position.set(1.93 + i * 0.13, 0.07, 0.03 - i * 0.06); s.group.add(m); return m })
  const steam = s.smoke(2, 0.76, 0.02, 5, 0xffffff, 0.34, 0.95, 0.5), washing = [0, 1, 2].map(i => { const g = s.part(art.lostModel([1, 4, 1][i]), -3.1 - i * 0.28, 1.08 - i * 0.012, 0.58 - i * 0.03); g.scale.setScalar(1.2); return g })
  const shows = [reader(false), reader(true)].map(p => s.kit.keep(new THREE.MeshBasicMaterial({ map: s.kit.keep(pixelated(p)), transparent: true, depthWrite: false }))), wall = new THREE.Mesh(s.stuff.card, shows[0])
  // On the south slope of the roof, as steep as that is.
  wall.position.set(-1.0, 0.72, 0.03); wall.scale.set(2.3, 1.3, 1); wall.rotation.x = -Math.atan2(0.875, 1.42) ; s.group.add(wall)
  const sparks = Array.from({ length: 5 }, () => { const m = s.light(s.stuff.puff, 0xffa040); return { m, mesh: s.sheet(m, 0.04, 0.04, 0, 0, 0) } })
  return ({ n, clock, dark, empty }) => {
    fires.forEach((f, i) => { f.material = pictures[Math.floor(clock * 8 + i * 1.5) % 3]; f.scale.set(0.34 + i * 0.05, (0.42 + i * 0.08) * (1 + Math.sin(clock * 10 + i * 2) * 0.14), 1) })
    pot.rotation.z = Math.sin(clock * 0.9) * 0.03; steam(clock)
    washing.forEach((g, i) => { g.rotation.z = Math.sin(clock * 1.5 + i) * 0.14 })
    sparks.forEach(({ m, mesh }, i) => { const t = (clock * 0.5 + i * 0.2) % 1; mesh.position.set(2 + Math.sin(i * 4 + t * 5) * 0.22, 0.4 + t * 1.6, 0.08); m.opacity = (1 - t) * (0.4 + dark * 0.6) })
    boots[0].rotation.set(0, 0.2, empty ? 1.5 : 0); boots[0].position.y = empty ? 0.07 : 0; boots[1].rotation.y = -0.15
    // Look in, and the light goes out; and a while later there is somebody reading again.
    const looked = n.since.camp ?? 99
    wall.visible = dark > 0.25 && looked > 9; shows[0].opacity = shows[1].opacity = Math.min(1, dark * 1.2) * (0.92 + Math.sin(clock * 7) * 0.04)
    wall.material = clock % 11 > 10.4 ? shows[1] : shows[0]
  }
}
