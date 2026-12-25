import * as THREE from 'three'
import * as art from '../../art/nooks/shore.ts'
import { NOOK_HIDES, tideAt } from '../../world/nooks/hides.ts'
import type { Scene } from './scene.ts'
import { swing } from './dry.ts'

/** How far under the ground the water stands. */
const WATER = -0.2

/** The palm, the mailbox, and the gull, who lifts one foot and then the other and looks at whoever comes. */
export const letters: Scene = s => {
  s.part(art.islandModel())
  const box = s.part(art.mailboxModel(), 1, 0, 0), flag = s.part(art.flagModel(), 0.18, 0.86, 0, box), { body, head, wing } = art.gullModel()
  const bird = s.part(body, 0, 1.09, 0, box), face = s.part(head, 0, 0.27, 0.12, bird), wings = [-1, 1].map(i => { const g = s.part(wing, i * 0.1, 0.21, 0.02, bird); return { g, i } })
  const [bx, bz] = NOOK_HIDES.letters!, bottle = s.part(art.bottleModel(), bx, WATER, bz), foam = ring(s)
  return ({ sim, n, clock, dt, empty }) => {
    const age = n.since.letters ?? 99, dx = sim.player.x - s.site.x - 1, dz = sim.player.y - s.site.y, near = Math.hypot(dx, dz) < 5
    flag.rotation.x = age < 2 ? -1.5 * Math.min(1, age * 5) * Math.min(1, (2 - age) * 3) : 0
    // It goes up a little when the box is opened, and comes down again in the same place.
    const up = age < 1.8 ? Math.sin((age / 1.8) * Math.PI) : 0
    bird.position.y = 1.09 + up * 0.7; wings.forEach(({ g, i }) => { g.rotation.z = up > 0.02 ? i * (1.1 + Math.sin(clock * 26) * 0.7) : 0 })
    const to = near ? Math.max(-1.4, Math.min(1.4, Math.atan2(dx, dz))) : Math.sin(clock * 0.31) > 0.3 ? 0.8 : -0.5
    face.rotation.y += (to - face.rotation.y) * Math.min(1, dt * 7); face.rotation.z = near ? Math.sin(clock * 0.8) * 0.16 : 0; face.position.y = 0.27 + Math.max(0, Math.sin(clock * 0.5)) * 0.02
    bottle.visible = !empty
    bottle.position.y = WATER + 0.03 + Math.sin(clock * 1.7) * 0.035; bottle.rotation.set(Math.sin(clock * 1.3) * 0.16 - 0.25, 0.7 + Math.sin(clock * 0.4) * 0.3, Math.sin(clock * 1.1) * 0.12)
    foam(clock)
  }
}
/** Where the sea comes up the sand and goes back, about a small island. */
function ring(s: Parameters<Scene>[0]): (clock: number) => void {
  const all = [0, 1].map(k => {
    const g = new THREE.BufferGeometry(), pos: number[] = [], ix: number[] = [], n = 48
    for (let i = 0; i <= n; i++) { const a = (i / n) * Math.PI * 2, r = 1.62 + Math.sin(a * 5 + k) * 0.05 + Math.sin(a * 3) * 0.06, sq = 1 / Math.max(Math.abs(Math.cos(a)), Math.abs(Math.sin(a))) ** 0.45; for (const w of [0, 0.09]) pos.push(Math.cos(a) * (r + w) * sq, 0, Math.sin(a) * (r + w) * sq); if (i < n) ix.push(i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3) }
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(ix)
    const m = s.kit.keep(new THREE.MeshBasicMaterial({ color: 0xf4fdff, transparent: true, depthWrite: false, side: THREE.DoubleSide })), mesh = new THREE.Mesh(s.kit.keep(g), m)
    mesh.position.y = WATER + 0.02; s.group.add(mesh)
    return { m, mesh }
  })
  return clock => all.forEach(({ m, mesh }, k) => { const t = (clock * 0.17 + k / 2) % 1; mesh.scale.setScalar(1.2 - t * 0.22); m.opacity = Math.sin(t * Math.PI) * 0.65 })
}

/** The wreck, its crew of three, and what is on the end of the chain. */
export const crabs: Scene = s => {
  s.part(art.wreckModel())
  const rag = s.part(art.ragModel(), -1.55, 1.7, -0.12), { frame, bell } = art.shipbellModel(), [bx, bz] = NOOK_HIDES.crabs!
  s.part(frame, 0.78, 0, 0.12)
  const rings = s.part(bell, 0.78, 0.84, 0.12), box = s.part(art.strongboxModel(), bx, 0, bz), links = Array.from({ length: 9 }, () => s.part(art.linkModel()))
  const crew = [0, 1, 2].map(i => { const { house, crab, leg, claw } = art.crabModel(i), g = s.part(null), home = s.part(house, 0, 0, 0, g), me = s.part(crab, 0, 0, 0, g); return { g, home, me, legs: [-1, 1].flatMap(x => [0, 1, 2].map(k => { const l = s.part(leg, x * 0.09, 0.07, 0.03 - k * 0.05, me); l.scale.x = x; return { l, x, k } })), claws: [-1, 1].map(x => { const c = s.part(claw, x * 0.09, 0.08, 0.09, me); c.scale.x = x; return { c, x } }) } })
  return ({ sim, n, clock, empty }) => {
    const rung = n.since.crabs ?? 99, tide = tideAt(sim.hour)
    rag.rotation.x = Math.sin(clock * 1.1) * 0.12 + Math.sin(clock * 2.7) * 0.05; rag.rotation.z = 0.02
    rings.rotation.x = swing(rung, 0.7, 11, 3) + Math.sin(clock * 0.9) * 0.02
    // Only the lid of it shows when the tide is out, and it knocks about below when it isn't.
    const y = empty ? WATER - 0.6 : WATER + 0.02 - tide * 0.42 + Math.sin(clock * 1.2) * 0.015
    box.position.y = y; box.rotation.set(Math.sin(clock * 0.8) * 0.05, 0.3, 0.06); box.visible = !empty
    links.forEach((g, i) => { const t = i / 8, end = empty ? WATER - 0.4 : y + 0.1; g.position.set(1.6 + (bx - 1.6) * t, 0.29 + (end - 0.29) * t - Math.sin(t * Math.PI) * 0.13, 0.48 + (bz - 0.25 - 0.48) * t); g.rotation.set(0.7, i % 2 ? 1.3 : 0, 0) })
    n.crabs.forEach((c, i) => {
      const { g, home, me, legs, claws } = crew[i], salute = rung > 0.25 && rung < 3.4, out = 1 - c.hid
      g.position.set(c.x - s.site.x, salute ? Math.abs(Math.sin(rung * 9 + i)) * 0.05 * Math.max(0, 1 - rung / 1.2) : 0, c.y - s.site.y)
      g.rotation.z = c.walks ? Math.sin(clock * 13 + i) * 0.05 : 0
      home.position.y = 0.035 * out + (c.walks ? Math.abs(Math.sin(clock * 13)) * 0.015 : 0); home.rotation.z = c.hid > 0.9 ? Math.sin(clock * 40) * 0.015 : 0
      me.scale.setScalar(0.25 + out * 0.75); me.position.set(0, -0.02 * c.hid, 0.06 * out - 0.12 * c.hid); me.visible = c.hid < 0.92
      legs.forEach(({ l, x, k }) => { l.rotation.z = c.walks ? Math.sin(clock * 15 + k * 2.1 + x) * 0.45 : 0; l.rotation.y = -x * (k - 1) * 0.5 })
      claws.forEach(({ c: q, x }) => { q.rotation.z = salute && x > 0 ? 1.25 : Math.sin(clock * 1.6 + i * 2 + x) * 0.1; q.rotation.x = salute && x > 0 ? -0.3 : 0; q.scale.set(x * (x > 0 && i === 0 ? 1.3 : 1), 1.1, 1.1) })
    })
  }
}
