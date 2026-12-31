import * as THREE from 'three'
import { cellarManner } from '../../art/stores/cellar.ts'
import { forgeManner } from '../../art/stores/forge.ts'
import { guildManner, windows } from '../../art/stores/guild.ts'
import { UP } from '../../art/stores/house.ts'
import { Model } from '../../art/models.ts'
import { hex, lit, mix, Pixels } from '../../art/pixels.ts'
import { boatModel, DIVE, duckModel, fishModel, gondolaModel, pools, tideManner } from '../../art/stores/tide.ts'
import { BEAM } from '../../art/stores/odds/blue.ts'
import { DOOR, doorModel, eyesModel, leaves, treeManner } from '../../art/stores/tree.ts'
import { card, FRAMES } from '../../art/stores/kit.ts'
import { armModel, binsModel, carModel, cogModel, cogManner, heldModel, RAIL, WHEELS } from '../../art/stores/cog.ts'
import { camelModel, digManner, flyModel, grain, jawModel, ringModel, wingsModel } from '../../art/stores/dig.ts'
import { vendManner } from '../../art/stores/vend.ts'
import { fleeceModel, kiteModel, PANE, panes, wools, woolManner, yarn } from '../../art/stores/wool.ts'
import { hash2 } from '../../world/rng.ts'
import { planName } from '../../world/shops/stores.ts'
import { ShopInside, type ShopFittings, watching } from './shop.ts'
import { INDOORS } from '../mood.ts'
import { PX } from '../skins.ts'
import { shining, Water } from '../three.ts'
import { burning } from './fire.ts'
import { type InsideKind, type Kit, type Light, pixelated, shaft } from './inside.ts'

// The stores of the lands: the light each of them stands in, and what moves there.

/** A land's shops: the light in them, how they are built, and what moves there. All are seen from the same distance, a room at a time. */
const shops = (region: number, mood: Partial<Light>, fittings: ShopFittings): InsideKind => ({ plan: planName(region), distance: 1.18, aim: watching, mood: () => ({ ...INDOORS, ...mood }), make: (area, skins) => new ShopInside(area, skins, fittings) })
/** A model in a group of its own, to be moved. */
const loose = (kit: Kit, model: Parameters<Kit['add']>[0], x: number, y: number, z: number, site?: Parameters<Kit['add']>[2]) => { const g = new THREE.Group(); g.position.set(x, y, z); kit.add(model, g, site); kit.group.add(g); return g }

/** Daylight through the windows behind, falling on the floor. */
const guild = shops(0, { light: [255, 238, 204], sky: [226, 214, 214], bright: 0.8, fog: [58, 44, 40], mote: [255, 240, 190], motes: 0.6 }, {
  manner: guildManner,
  more(kit, rooms) {
    for (const r of rooms.shop.rooms) {
      const many = windows(r.w, r.look), y = r.level > 1 ? UP : 0
      for (let i = 0; i < many; i++) { const x = r.x + 1 + ((i + 0.5) * (r.w - 2)) / many, z = r.y; kit.group.add(kit.soft(shaft([[x - 0.42, y + 2.6, z + 1.1], [x + 0.42, y + 2.6, z + 1.1]], [[x - 0.2, y + 0.03, z + 5.2], [x + 0.9, y + 0.03, z + 5.2]], '#fff0c0'), 0.15)) }
    }
  },
})

/** The sea, in the store and all about it, and everything that floats. */
const tide = shops(1, { light: [255, 226, 190], sky: [120, 176, 210], bright: 0.66, fog: [14, 40, 62], mote: [180, 240, 255], moteFall: -0.12, motes: 0.55 }, {
  manner: tideManner, without: ['tide gondola'],
  more(kit, rooms) {
    const { area, shop, X, Z, h } = rooms, wet = pools(h).map(([a, b, c, d]) => [Math.min(X(a), X(c + 1)), Z(b), Math.max(X(a), X(c + 1)) - 1, Z(d)]), level = new Uint8Array(area.w * area.h).fill(1), about = { ...area, level }
    // One of the other rooms may have a pool too, for the diving bell.
    const dive = shop.rooms.find(r => r.name === 'dive'), under = dive ? [[shop.mirrored ? dive.x + dive.w - 1 - DIVE[2] : dive.x + DIVE[0], dive.y + DIVE[1], shop.mirrored ? dive.x + dive.w - 1 - DIVE[0] : dive.x + DIVE[2], dive.y + DIVE[3]]] : []
    for (const [x0, y0, x1, y1] of [...wet, ...under]) for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) level[y * area.w + x] = 0
    // And all round the ground floor, or there would be foam about nothing.
    for (let y = shop.ground; y < area.h; y++) for (let x = 0; x < area.w; x++) if (!x || x === area.w - 1 || y === area.h - 1) level[y * area.w + x] = 0
    const water = new Water(-0.24, PX)
    kit.keep(water.stuff)
    for (const m of [water.over(about, 0, 0, area.w, area.h), water.sea(about)]) if (m) { kit.keep(m.geometry); kit.group.add(m) }
    const boats: THREE.Group[] = []
    if (wet.length > 1) wet.forEach(([x0, y0, x1, y1], i) => { boats.push(loose(kit, boatModel(shop.tone, i), (x0 + x1 + 1) / 2, -0.12, (y0 + y1 + 1) / 2 - 0.35 + i * 0.4)) })
    else { const site = area.sites.find(s => s.piece === 'tide gondola')!; boats.push(loose(kit, gondolaModel(shop.tone), site.x, -0.08, site.y, site)) }
    const duck = loose(kit, duckModel(), 0, 0, 0), [[x0, y0, x1, y1]] = wet
    const tank = area.sites.find(s => s.piece === 'tide tank' || s.piece === 'tide great tank')!, big = tank.piece === 'tide great tank'
    const fish = (big ? [[2.4, '#4a78c8'], [0.6, '#f0a040'], [0.6, '#f0a040'], [0.6, '#f07a50']] : [[0.75, '#f08a3a']]).map(([k, c]) => loose(kit, fishModel(k as number, hex(c as string)), tank.x, 1, tank.y))
    // Shoals go by behind the panes of an aquarium, and now and then something much larger; and the beams of the lighthouse's lamp go round, with a patch of light on the floor before them.
    const seas = shop.rooms.filter(r => r.look === 'deep').flatMap(r => [...Array.from({ length: 9 }, (_, i) => ({ k: 0.42 + (i % 3) * 0.14, c: ['#f0a040', '#f4d25a', '#f07a6a'][i % 3], y: 0.85 + hash2(i, 3, 8) * 1.35, v: (0.35 + hash2(i, 5, 8) * 0.3) * (i % 2 ? 1 : -1) })), { k: 2.6, c: '#24507a', y: 1.6, v: 0.42 }].map((o, i) => ({ ...o, r, i, fish: loose(kit, fishModel(o.k, hex(o.c)), 0, 0, r.y + 1.035) })))
    for (const { fish: f } of seas) f.scale.z = 0.12
    const lens = shop.furniture.find(f => f.piece === 'odd tide lens'), beams = lens ? [0, 1].map(() => { const g = new THREE.Group(), ray = (y0: number, y1: number, z: number) => shaft([[0.6, y0, 0], [0.6, y1, 0]], [[8.5, y0 - 0.9, z], [8.5, y1 + 0.4, z]], '#fff2c0'); for (const z of [-0.7, 0, 0.7]) g.add(kit.soft(ray(-0.28, 0.28, z), 0.26)); g.position.set(lens.at[0], UP + 1.2, lens.at[1]); kit.group.add(g); return g }) : []
    const patch = lens ? beams.map(() => { const m = kit.soft(new THREE.CircleGeometry(1.15, 24).rotateX(-Math.PI / 2), 0.3), n = m.geometry.getAttribute('position').count; m.geometry.setAttribute('color', new THREE.Float32BufferAttribute(Array.from({ length: n }, (_, i) => (i ? [0, 0, 0] : [1, 0.94, 0.72])).flat(), 3)); kit.group.add(m); return m }) : [], top = lens && shop.rooms.find(r => r.y < shop.ground && lens.at[0] > r.x && lens.at[0] < r.x + r.w)!
    return (_, clock, dt) => {
      water.tick(dt)
      for (const { fish: f, r, i, y, v, k } of seas) { const span = r.w - 2 + (k > 2 ? 14 : 1), u = ((((clock * v + i * 3.1) % span) + span) % span) - (k > 2 ? 1 : 0.5); f.visible = u > k * 0.32 && u < r.w - 2 - k * 0.32; f.position.x = r.x + 1 + u; f.position.y = (r.level > 1 ? UP : 0) + (k > 2 ? Math.sin(Math.max(0, Math.min(1, u / (r.w - 2))) * Math.PI) * y : y + Math.sin(clock * 0.8 + i) * 0.07); f.rotation.y = v > 0 ? 0 : Math.PI }
      beams.forEach((b, i) => {
        const a = clock * BEAM + i * Math.PI, out = Math.sin(a); b.rotation.y = -a; b.visible = out > -0.1
        // No farther than the wall on that side.
        const side = Math.cos(a), room = side < 0 ? lens!.at[0] - top!.x - 1 : top!.x + top!.w - 1 - lens!.at[0]; b.scale.x = Math.min(1, room / (8.5 * Math.abs(side) + 0.001))
        const x = lens!.at[0] + Math.cos(a) * 4.6, z = lens!.at[1] + out * 3.1; patch[i].position.set(x, UP + 0.035, z); patch[i].visible = z > top!.y + 1.9 && x > top!.x + 1.6 && x < top!.x + top!.w - 1.6
      })
      boats.forEach((b, i) => { b.position.y = -0.1 + Math.sin(clock * 1.1 + i * 2) * 0.035; b.rotation.z = Math.sin(clock * 0.8 + i) * 0.025; b.rotation.x = Math.sin(clock * 1.3 + i * 1.7) * 0.035 })
      // The duck goes round and round, close to the edge.
      const a = clock * 0.22, u = 1 / Math.max(Math.abs(Math.cos(a)), Math.abs(Math.sin(a))), rx = (x1 + 1 - x0) / 2 - 0.35, ry = (y1 + 1 - y0) / 2 - 0.3, x = Math.cos(a) * Math.min(1.12, u) * rx, z = Math.sin(a) * Math.min(1.12, u) * ry
      duck.position.set((x0 + x1 + 1) / 2 + Math.max(-rx, Math.min(rx, x)), -0.22 + Math.sin(clock * 2.3) * 0.015, (y0 + y1 + 1) / 2 + Math.max(-ry, Math.min(ry, z))); duck.rotation.set(Math.sin(clock * 2.1) * 0.1, -a - Math.PI / 2, 0)
      fish.forEach((f, i) => { const wide = big ? 1.7 - (i ? 0 : 0.4) : 0.42, t = clock * (i ? 0.5 + i * 0.11 : 0.24) + i * 1.9, c = Math.cos(t); f.position.set(tank.x + Math.sin(t) * wide, (big ? 1.35 : 0.98) + Math.sin(clock * 0.9 + i * 2) * 0.12 + (i ? (i - 2) * 0.32 : 0), tank.y + (i ? 0.1 : 0)); f.rotation.y = c > 0 ? 0 : Math.PI })
    }
  },
})

/** Flames that stand at these spots, each so large, and flicker. */
function flames(kit: Kit, at: [number, number, number, number][]) {
  const { pictures, sheet } = burning(kit), all = at.map(([x, y, z, k]) => { const m = new THREE.Mesh(sheet, pictures[0]); m.position.set(x, y, z); m.scale.setScalar(k); kit.group.add(m); return m })
  return (clock: number) => all.forEach((f, i) => { f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]; f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.14) })
}

/** Hardly any light but what burns, and something in the dark that blinks. */
const cellar = shops(2, { light: [196, 176, 236], sky: [120, 104, 156], bright: 0.42, fog: [14, 10, 20], mote: [170, 240, 150], moteFall: -0.05, motes: 0.5 }, {
  manner: cellarManner,
  more(kit, rooms) {
    const eye = kit.keep(new THREE.PlaneGeometry(0.06, 0.075)), stuff = kit.keep(new THREE.MeshBasicMaterial({ color: 0xffe26a })), { X, Z, w } = rooms, bays = Math.max(2, Math.round((w - 2) / 3.25))
    const pairs = [0, bays - 1].map((b, i) => { const g = new THREE.Group(); g.position.set(X(1 + (b + 0.5) * ((w - 2) / bays)) + (i ? 0.35 : -0.3), 1.75, Z(1.03)); for (const s of [-1, 1]) { const m = new THREE.Mesh(eye, stuff); m.position.x = s * 0.07; g.add(m) } kit.group.add(g); return g })
    return (_, clock) => pairs.forEach((g, i) => { const t = (clock + i * 2.7) % 6.4; g.visible = t < 4.4; g.scale.y = t < 0.1 || (t > 2 && t < 2.12) ? 0.15 : 1; g.position.y = 1.75 + Math.sin(clock * 0.4 + i) * 0.06 })
  },
})

/** Lava as it is seen from above, which goes round as it is moved along. */
function lava(n: number): Pixels {
  const p = new Pixels(64, 16)
  p.rect(0, 0, 64, 16, (x, y) => { const v = Math.sin(((x + n) / 64) * Math.PI * 4 + Math.sin(y * 0.8) * 1.4) + Math.sin(((x * 2) / 64) * Math.PI * 2 + y * 1.1) + hash2(x >> 1, y >> 1, 5) * 0.8; return v > 1.35 ? hex('#ffe88a') : v > 0.5 ? hex('#ffae3a') : v > -0.6 ? hex('#f2701e') : v > -1.3 ? hex('#c23e14') : mix(hex('#7a2414'), hex('#3a1a1c'), 0.4) })
  return p
}

/** By its own fires, with sparks going up. */
const forge = shops(3, { light: [255, 220, 190], sky: [176, 140, 146], bright: 0.62, fog: [34, 16, 16], mote: [255, 170, 70], moteFall: -0.9, motes: 1 }, {
  manner: forgeManner,
  more(kit, rooms) {
    const { area, X, Z, w } = rooms, pit = area.sites.find(s => s.piece === 'forge pit'), mid = X(w / 2)
    if (pit) {
      const { x, y } = pit, fire = flames(kit, [[x - 0.35, 0.18, y + 0.1, 0.9], [x + 0.32, 0.18, y - 0.1, 1.05], [x, 0.18, y + 0.32, 0.7], [mid - 0.5, 0.05, Z(1.46), 0.95], [mid + 0.45, 0.05, Z(1.46), 0.85], [mid, 0.05, Z(1.5), 1.15]])
      return (_, clock) => fire(clock)
    }
    const map = kit.keep(pixelated(lava(0))); map.wrapS = THREE.RepeatWrapping; map.repeat.set((w - 2) / 4, 1)
    const bed = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w - 2, 1.04).rotateX(-Math.PI / 2)), kit.keep(shining(new THREE.MeshBasicMaterial({ map }), 0.75)))
    bed.position.set(mid, 0.03, Z(6.5)); kit.group.add(bed)
    const fire = flames(kit, ([[1.6, 6.4, 0.5], [6.4, 6.6, 0.42], [8.3, 6.35, 0.5], [12.7, 6.5, 0.45]] as const).map(([x, z, k]) => [X(x), 0.03, Z(z), k]))
    return (_, clock) => { map.offset.x = -Math.floor(clock * 5) / 64; fire(clock) }
  },
})

/** A squirrel, facing east. */
function squirrel(): Model { const m = new Model(), c = hex('#b8683a'), r = () => 0.5; m.soft(0, 0.1, 0, 0.1, 0.08, 0.06, c, r); m.soft(0.1, 0.18, 0, 0.06, 0.055, 0.05, c, r); m.soft(-0.13, 0.2, 0, 0.06, 0.14, 0.05, lit(c, 1.25), r); for (const s of [-1, 1]) { m.box(0.1, 0.22, s * 0.03 - 0.012, 0.025, 0.045, 0.024, c); m.box(0.135, 0.19, s * 0.035 - 0.01, 0.02, 0.02, 0.02, hex('#2a2030')) } m.soft(0.17, 0.12, 0, 0.03, 0.035, 0.03, hex('#d8a05a'), r); return m }

/** Sun through the leaves, which come down one by one; and somebody small who has business on the counter. */
const tree = shops(4, { light: [255, 244, 200], sky: [168, 206, 150], bright: 0.84, fog: [30, 58, 44], mote: [216, 240, 140], moteFall: 0.35, motes: 0.8 }, {
  manner: treeManner,
  more(kit, rooms) {
    const { area, shop } = rooms, [leaf, bright] = leaves(shop.tone)
    for (const r of shop.rooms) if (r.w > 11 && (!r.look || r.look === 'glass')) for (const [u, k] of [[3.4, 1], [r.w - 3.8, 1.1]]) { const x = r.x + u, z = r.y, y = r.level > 1 ? UP : 0; kit.group.add(kit.soft(shaft([[x - 0.5 * k, y + 3, z + 1.6], [x + 0.5 * k, y + 3, z + 1.6]], [[x + 0.1, y + 0.03, z + 5.8], [x + 1.5 * k, y + 0.03, z + 5.8]], '#fff2b0'), 0.1)) }
    const flake = kit.keep(new THREE.PlaneGeometry(0.1, 0.07)), paint = [leaf, bright].map(c => kit.keep(new THREE.MeshLambertMaterial({ color: new THREE.Color(`rgb(${c.map(Math.round).slice(0, 3).join(',')})`), side: THREE.DoubleSide })))
    const falling = Array.from({ length: 22 }, (_, i) => { const m = new THREE.Mesh(flake, paint[i % 2]); kit.group.add(m); return m })
    const home = area.sites.find(s => s.piece === 'tree counter')!, half = shop.rooms.find(r => r.counter)!.w === 17 ? 1.5 : 2, s = loose(kit, squirrel(), home.x, 0.75, home.y - 0.3, home)
    // Where the shop goes round the trunk somebody lives in it, who opens the door a little and shuts it again.
    const trunk = area.sites.find(s => s.piece === 'tree trunk'), door = trunk && loose(kit, doorModel(shop.tone), trunk.x + DOOR.x, 0.02, trunk.y + DOOR.z + 0.045, trunk), eyes = trunk && loose(kit, eyesModel(), trunk.x + 0.06, 0.62, trunk.y + DOOR.z + 0.036, trunk)
    return (_, clock) => {
      falling.forEach((m, i) => { const t = (clock * 0.09 + hash2(i, 3, 1)) % 1, x = 1 + hash2(i, 7, 2) * (area.w - 2), z = 1.5 + hash2(i, 5, 4) * (area.h - 3), y = z < shop.ground ? UP : 0; m.visible = t < 0.72; m.position.set(x + Math.sin(clock * 0.9 + i) * 0.5, y + 3.6 - t * 5, z); m.rotation.set(clock * 1.3 + i, clock * 0.7 + i, 0) })
      if (door && eyes) { const u = clock % 9, a = u < 5 ? 0 : u < 6 ? u - 5 : u < 7.8 ? 1 : Math.max(0, 1 - (u - 7.8) * 7); door.rotation.y = -a * a * (3 - 2 * a) * 1.1; eyes.visible = a > 0.3; eyes.scale.y = u > 6.8 && u < 6.95 ? 0.1 : 1 }
      // It runs a little, and sits a little.
      const t = (clock * 0.16) % 2, run = Math.floor(t * 4) / 4 + Math.min(0.25, ((t * 4) % 1) * 0.8) , u = run < 1 ? run : 2 - run
      s.position.x = home.x - half + u * half * 2; s.position.y = 0.75 + ((t * 4) % 1 < 0.31 ? Math.abs(Math.sin(clock * 16)) * 0.06 : 0); s.rotation.y = run < 1 ? 0 : Math.PI
    }
  },
})

/** Cold light and small colored lamps; and where there is a belt, cards that ride along it. */
const vend = shops(8, { light: [214, 236, 255], sky: [156, 172, 206], bright: 0.68, fog: [18, 22, 32], mote: [150, 230, 255], moteFall: 0, motes: 0.3 }, {
  manner: vendManner,
  more(kit, rooms) {
    const belt = rooms.area.sites.find(s => s.piece === 'vend belt'), n = belt ? 13 : 0, k = 4.1
    const cards = Array.from({ length: n }, (_, i) => { const m = new Model(); card(m, 0, 0, 0, i % 5 === 3 ? null : FRAMES[i % 6], i % 4 === 1, 1.7); return loose(kit, m, 0, 0.725, belt!.y, belt) })
    // One of them waves.
    return (_, clock) => cards.forEach((c, i) => { c.position.x = belt!.x + k - ((clock * 0.35 + (i / n) * k * 2) % (k * 2)); c.rotation.z = i === 5 ? Math.max(0, Math.sin(clock * 5)) * 0.35 : 0; c.rotation.y = hash2(i, 2, 9) * 0.5 - 0.25 })
  },
})

/** Kites that pull at their strings under the roof, for those who fly them; Duchess, who breathes, or the ball, that turns; and far off, now and then, a storm in the windows. */
const wool = shops(5, { light: [255, 226, 214], sky: [176, 152, 206], bright: 0.72, fog: [40, 28, 50], mote: [255, 232, 240], moteFall: 0.08, motes: 0.7 }, {
  manner: woolManner,
  more(kit, rooms) {
    const { area, shop } = rooms, find = (piece: string) => area.sites.find(s => s.piece === piece), sheep = find('wool sheep'), ball = find('wool ball'), loom = find('wool loom')
    const flown = shop.rooms.filter(r => r.name === 'winders' || r.name === 'kites').flatMap(r => Array.from({ length: r.name === 'kites' ? 4 : 2 }, (_, i) => ({ r, i, k: loose(kit, kiteModel(i + (r.level > 1 ? 1 : 0), shop.tone), 0, 0, 0) })))
    const m = new Model(); if (ball) yarn(m, 0, 0, 0, 1.28, wools(shop.tone)[0], 34)
    const big = sheep ? loose(kit, fleeceModel(), sheep.x, 0, sheep.y, sheep) : ball && loose(kit, m, ball.x, 1.22, ball.y, ball)
    const s = new Model(); s.tube([-0.14, 0, 0], [0.14, 0, 0], 0.045, 0.045, 6, hex('#f0c040')); const shuttle = loom && loose(kit, s, loom.x, 1.72, loom.y + 0.04)
    // One pane of light for all windows: it is the same sky.
    const flash = kit.keep(new THREE.MeshBasicMaterial({ color: 0xfff4d8, transparent: true, opacity: 0, depthWrite: false })), round = kit.keep(new THREE.CircleGeometry(0.47, 20))
    for (const r of shop.rooms) for (const x of panes(r.name, r.w, r.level > 1 || shop.ground === 0)) { const o = new THREE.Mesh(round, flash); o.position.set(shop.mirrored ? r.x + r.w - x : r.x + x, (r.level > 1 ? UP : 0) + PANE, r.y + 1.068); kit.group.add(o) }
    return (_, clock) => {
      flown.forEach(({ r, i, k }) => { const up = r.level > 1, n = up ? 4 : 2, u = up ? 1.7 + (i * (Math.min(r.w, 15) - 3.4)) / (n - 1) : 4.9 + i * 7.6; k.position.set((shop.mirrored ? r.x + r.w - u : r.x + u) + Math.sin(clock * 0.7 + i * 2) * 0.2, (up ? UP + 2.55 : 2.1) + Math.sin(clock * 1.1 + i * 1.7) * 0.1, r.y + (up ? 1.7 : 1.5) + (i % 2) * 0.3); k.rotation.set(-0.35 + Math.sin(clock * 0.9 + i) * 0.15, 0, Math.sin(clock * 1.3 + i * 2.1) * 0.32) })
      if (sheep && big) { const u = (clock * 0.24) % 1, up = u < 0.4 ? Math.sin((u / 0.4) * (Math.PI / 2)) : Math.cos(((u - 0.4) / 0.6) * (Math.PI / 2)); big.scale.set(1 + up * 0.018, 1 + up * 0.065, 1 + up * 0.018) } else if (big) big.rotation.y = clock * 0.16
      if (shuttle) { const t = (clock * 0.55) % 2; shuttle.position.x = loom.x - 0.72 + Math.min(1, Math.max(0, (t < 1 ? t : 2 - t) * 1.4 - 0.2)) * 1.44 }
      const t = clock % 9.7; flash.opacity = t < 0.9 ? Math.max(0, Math.sin(t * 7) * 0.55 * (1 - t / 0.9)) : 0
    }
  },
})

/** Hot light through the cloth; and in the dig a little of the roof coming down, and somebody at the window who is always chewing. Where there is water instead, rings go over it, and a dragonfly. */
const digging = shops(6, { light: [255, 242, 212], sky: [190, 214, 206], bright: 0.92, fog: [74, 58, 42], mote: [255, 236, 180], moteFall: 0.2, motes: 0.9 }, {
  manner: digManner,
  more(kit, rooms) {
    const { area, X, Z, w } = rooms, at = area.sites.find(s => s.piece === 'dig window'), pool = area.sites.find(s => s.piece === 'dig pool')
    for (const [u, k] of [[3.4, 1], [w - 3.6, 0.8]]) { const x = X(u), z = Z(0); kit.group.add(kit.soft(shaft([[x - 0.5 * k, 2.9, z + 1.6], [x + 0.5 * k, 2.9, z + 1.6]], [[x + 0.1, 0.03, z + 6.8], [x + 1.6 * k, 0.03, z + 6.8]], '#fff0c0'), 0.17)) }
    if (pool) {
      const rings = [0, 1, 2].map(() => loose(kit, ringModel(), 0, 0, 0)), fly = loose(kit, flyModel(), 0, 0, 0), wings = loose(kit, wingsModel(), 0, 0, 0)
      return (_, clock) => {
        rings.forEach((g, i) => { const u = (clock * 0.32 + i / 3) % 1; g.position.set(pool.x + 0.35, 0.036 + i * 0.002, pool.y + 0.3); g.scale.set(0.2 + u * 0.72, 1, 0.12 + u * 0.44); g.visible = u < 0.9 })
        // It hangs in the air, and is somewhere else at once.
        const n = Math.floor(clock / 2.6), u = Math.min(1, ((clock / 2.6) % 1) * 5), k = u * u * (3 - 2 * u), spot = (i: number): [number, number] => [pool.x + (hash2(i, 4, 6) - 0.5) * 2.6, pool.y + 0.1 + hash2(i, 5, 6) * 0.9], [a, b] = [spot(n - 1), spot(n)], x = a[0] + (b[0] - a[0]) * k, z = a[1] + (b[1] - a[1]) * k
        fly.position.set(x, 0.72 + Math.sin(clock * 2.1) * 0.06, z); fly.rotation.y = -Math.atan2(b[1] - a[1], b[0] - a[0]); wings.position.copy(fly.position); wings.rotation.y = fly.rotation.y; wings.scale.set(1, Math.sin(clock * 47), 1)
      }
    }
    if (!at) return
    const camel = loose(kit, camelModel(), at.x, 1.05, at.y + 0.28, at), jaw = loose(kit, jawModel(), 0, 0, 0, at)
    const falls = Array.from({ length: 9 }, (_, i) => loose(kit, grain(0.018 + (i % 3) * 0.008), 0, 0, 0)), heap = new Model(); heap.tube([0, 0, 0], [0, 0.26, 0], 0.42, 0.03, 12, hex('#e8d8b0')); loose(kit, heap, X(3.4), 0, Z(2.1))
    return (_, clock) => {
      camel.position.y = 1.05 + Math.sin(clock * 0.8) * 0.04; camel.rotation.y = Math.sin(clock * 0.31) * 0.4
      const chew = clock * 3.1; jaw.position.set(at.x + Math.cos(chew) * 0.045, camel.position.y - 0.03 - Math.max(0, Math.sin(chew)) * 0.07, at.y + 0.28); jaw.rotation.y = camel.rotation.y
      falls.forEach((g, i) => { const u = (clock * 1.3 + i / 9) % 1; g.visible = clock % 11 < 7; g.position.set(X(3.4) + Math.sin(i * 2.4) * 0.05, 2.7 * (1 - u * u) + 0.2, Z(2.1) + Math.cos(i * 2.4) * 0.05) })
    }
  },
})

/** Lamplight and steam: the wheels go round, the machine sorts, and the train comes by. */
const works = shops(7, { light: [255, 226, 184], sky: [160, 168, 160], bright: 0.68, fog: [32, 28, 24], mote: [255, 216, 160], moteFall: -0.25, motes: 0.5 }, {
  manner: cogManner,
  more(kit, rooms) {
    const { area, shop, room, Z, w } = rooms, at = area.sites.find(s => s.piece === 'cog sorter'), wheels = (at ? [] : WHEELS).map(([x, y, k, n], i) => loose(kit, cogModel(k, n, i % 2 ? hex('#b8703a') : hex('#d8a34a')), room.x + 1 + (shop.mirrored ? 1 - x : x) * (w - 2), y, Z(1.14 + (i % 2) * 0.03))), train = [0, 1, 2, 3, 4].map(n => loose(kit, carModel(n, shop.tone), 0, RAIL.y + 0.035, Z(RAIL.z)))
    const bins = at && loose(kit, binsModel(), at.x, 0.38, at.y, at), arm = at && loose(kit, armModel(), at.x, 0.46, at.y, at), held = at ? FRAMES.map((_, i) => loose(kit, heldModel(i), 0, 0, 0)) : [], long = w + 3
    return (_, clock) => {
      wheels.forEach((w, i) => { w.rotation.z = (clock * 0.5 * (i % 2 ? -1 : 1) * 0.62) / WHEELS[i][2] })
      train.forEach((c, i) => { const x = (clock * 0.95) % (long + 5) - i * 0.62; c.position.x = room.x + 0.4 + x; c.visible = x > 0.75 && x < w - 1.55; c.position.y = RAIL.y + 0.035 + Math.abs(Math.sin(clock * 9 + i)) * 0.012 })
      if (!at || !bins || !arm) return
      // It takes one from the hopper at the back, and has the right box come round to it by the time it has turned to the front.
      const every = 2.4, n = Math.floor(clock / every), u = (clock % every) / every, turn = (a: number) => a * a * (3 - 2 * a), box = (n * 5) % 6, was = ((n - 1) * 5 + 600) % 6, angle = (i: number) => Math.PI / 2 - (i / 6) * Math.PI * 2, from = angle(was), by = (((angle(box) - from) % (Math.PI * 2)) + Math.PI * 3) % (Math.PI * 2) - Math.PI
      bins.rotation.y = -(from + by * turn(Math.min(1, u * 1.6)))
      const a = u < 0.25 ? 1 : u < 0.6 ? 1 - turn((u - 0.25) / 0.35) : u < 0.75 ? 0 : turn((u - 0.75) / 0.25)
      arm.rotation.y = -Math.PI / 2 + a * Math.PI; arm.position.y = 0.46 - (u > 0.6 && u < 0.72 ? Math.sin(((u - 0.6) / 0.12) * Math.PI) * 0.12 : 0) + (a > 0.9 ? 0.12 : 0)
      held.forEach((c, i) => { c.visible = i === box && u > 0.12 && u < 0.72; if (!c.visible) return; const fall = u > 0.62 ? (u - 0.62) / 0.1 : 0; c.position.set(at.x + Math.cos(arm.rotation.y) * 0.76, arm.position.y + 0.68 - fall * 0.62, at.y - Math.sin(arm.rotation.y) * 0.76); c.rotation.y = arm.rotation.y })
    }
  },
})

export const STORES: InsideKind[] = [guild, tide, cellar, forge, tree, vend, wool, digging, works]
