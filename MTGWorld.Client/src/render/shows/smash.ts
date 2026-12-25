import * as THREE from 'three'
import { CLAY, chimeColor, PUMPKIN, SNOW, thingModel, VARIANTS, WOOD } from '../../art/marvels/things.ts'
import { hex, lit, type RGB } from '../../art/pixels.ts'
import type { Overlay } from '../../overlay.ts'
import { groundAt } from '../../world/area.ts'
import { COLD, LEAVES, OCCUPIED, type SmashKind, SMASHABLE, type Thing } from '../../world/marvels/things.ts'
import { STEP, SURFACE } from '../../world/sim/types.ts'
import { type Broken, GROWS, SHORT, smashOn } from '../../world/systems/smash.ts'
import { Shards } from '../flock.ts'
import type { Kit } from '../insides/inside.ts'
import type { Show } from './show.ts'
import { star } from './shiny.ts'

interface Standing { group: THREE.Group; body: THREE.Group[] }
const variantOf = (t: { kind: SmashKind; v: number; nth: number }) => (t.kind === 'chime' ? t.nth % 5 : t.kind === 'crate' || t.kind === 'pot' ? (t.nth + Math.floor(t.v * 3)) % VARIANTS[t.kind] : Math.floor(t.v * VARIANTS[t.kind]))
/** Models there are of each, as many as were ever needed at once. */
const PARTS: Partial<Record<SmashKind, number>> = { snowman: 2, egg: 3 }

export function smash(): Show {
  let shards: Shards | null = null, free = new Map<string, Standing[]>(), out = new Map<number, { key: string; it: Standing }>(), last = -1, first = true, spilt = -1
  const clouds: { x: number; y: number; at: number; color: string; v: number }[] = [], heads: { x: number; y: number; z: number; vx: number; vy: number; vz: number; turn: number; floor: number; it: Standing; id: number }[] = []
  const take = (kit: Kit, t: Thing): { key: string; it: Standing } => {
    const v = variantOf(t), key = `${t.kind}/${v}/${t.kind === 'chime' ? t.region : 0}`, had = free.get(key)?.pop()
    if (had) { had.group.visible = true; return { key, it: had } }
    const group = new THREE.Group(), body = Array.from({ length: PARTS[t.kind] ?? 1 }, (_, i) => { const b = new THREE.Group(); kit.add(thingModel(t.kind, v, t.region, i), b); b.visible = i === 0; group.add(b); return b })
    kit.group.add(group)
    return { key, it: { group, body } }
  }
  const give = (o: { key: string; it: Standing }) => { o.it.group.visible = false; free.set(o.key, [...(free.get(o.key) ?? []), o.it]) }

  const bits = (b: Broken, floor: number, n: number, dims: (i: number) => [number, number, number], colors: readonly RGB[], { fast = 2.2, up = 3, high = 0.45, wide = 0.22, along = 1.6, bounce = 0.35, lasts = 5 } = {}) => {
    for (let i = 0; i < n; i++) {
      const a = (i / n) * 6.283 + Math.random() * 0.6, [w, h, d] = dims(i), v = fast * (0.5 + Math.random() * 0.8)
      shards!.throw({ x: b.x + Math.cos(a) * wide * Math.random(), y: b.y + Math.sin(a) * wide * Math.random(), z: floor + b.z + 0.05 + Math.random() * high, vx: Math.cos(a) * v + Math.cos(b.way) * along, vy: Math.sin(a) * v + Math.sin(b.way) * along, vz: up * (0.5 + Math.random() * 0.8), w, h, d, color: lit(colors[i % colors.length], 0.9 + Math.random() * 0.2), floor, bounce, lasts: lasts * (0.8 + Math.random() * 0.4) })
    }
  }
  /** Each in its own way. */
  const shatter = (b: Broken, over: Overlay, floor: number) => {
    const r = Math.random
    switch (b.kind) {
      case 'crate':
        bits(b, floor, 15, i => (i % 3 ? [0.34 + r() * 0.2, 0.025, 0.1] : [0.09, 0.03, 0.2]), [WOOD, lit(WOOD, 0.7), lit(WOOD, 1.15)]); bits(b, floor, 12, () => [0.16, 0.01, 0.014], [hex('#e8cf8a')], { fast: 1.2, up: 3.6, along: 0.6 })
        over.burst(b.x, b.y, 7, hex('#cdb48c'), 1.8, 1.1, 6, 0.2); break
      case 'barrel': {
        if (b.sunk) { over.ripple(b.x, b.y, 1.5); over.ripple(b.x, b.y, 0.9); over.burst(b.x, b.y, 14, hex('#dff2ff'), 1.7, 3.4, 5, SURFACE); break }
        bits(b, floor, 12, () => [0.09, 0.03, 0.5], [hex('#a5703c'), hex('#8a5f48'), hex('#c08a50')], { fast: 2.6 }); bits(b, floor, 5, () => [0.22, 0.045, 0.03], [hex('#5a5a70')], { fast: 3, up: 4, bounce: 0.6 })
        over.burst(b.x, b.y, 8, hex('#cdb48c'), 2.2, 1.4, 6, 0.3); break
      }
      case 'pumpkin':
        bits(b, floor, 11, () => [0.2, 0.05, 0.15], [PUMPKIN, lit(PUMPKIN, 0.85), hex('#ffc46a')], { fast: 2.4 }); bits(b, floor, 10, () => [0.05, 0.02, 0.035], [hex('#fff0c8')], { fast: 2.8, up: 3.8 }); bits(b, floor, 1, () => [0.05, 0.14, 0.05], [hex('#6a7a3a')], { up: 6, fast: 0.6 })
        over.burst(b.x, b.y, 12, hex('#ffa84a'), 2.2, 2, 6, 0.2); break
      case 'pot': {
        const c = CLAY[variantOf(b)]
        bits(b, floor, 13, () => [0.15 + r() * 0.07, 0.025, 0.12], [c, lit(c, 0.8), lit(c, 1.15)], { fast: 2, bounce: 0.25 }); bits(b, floor, 3, () => [0.06, 0.03, 0.1], [hex('#f0d8a8')], {})
        over.burst(b.x, b.y, 9, hex('#a99a92'), 1.4, 0.9, 7, 0.2); break
      }
      case 'puffball':
        for (let i = 0; i < 8; i++) clouds.push({ x: b.x + (r() - 0.5) * 0.7, y: b.y + (r() - 0.5) * 0.5, at: b.at + i * 0.025, color: ['#f3e3c0', '#e2c79a', '#fff4da'][i % 3], v: r() })
        bits(b, floor, 6, () => [0.12, 0.02, 0.1], [hex('#f7ecd8'), hex('#d8bf9c')], { fast: 1, up: 1.8, along: 0.2 }); break
      case 'chime': {
        const c = chimeColor(b.nth, b.region)
        bits(b, floor, 12, () => [0.06, 0.24 * (0.5 + r()), 0.05], [c, lit(c, 1.3), hex('#ffffff')], { fast: 2.6, up: 3.6, high: 0.7, bounce: 0.5 })
        over.burst(b.x, b.y, 18, lit(c, 1.3), 2.6, 3, 4, 0.5); break
      }
      case 'snowman':
        bits(b, floor, 20, () => { const s = 0.09 + r() * 0.13; return [s, s, s] }, [SNOW, lit(SNOW, 0.93), hex('#dfeaff')], { fast: 1.7, up: 2.4, high: 0.7, bounce: 0.1 }); bits(b, floor, 2, () => [0.02, 0.02, 0.34], [hex('#6b4a32')], { up: 4 })
        over.burst(b.x, b.y, 18, hex('#ffffff'), 1.8, 1.6, 6, 0.4); break
      case 'egg':
        bits(b, floor, 9, i => (i % 2 ? [0.12, 0.03, 0.12] : [0.05, 0.05, 0.05]), [hex('#d8a648'), hex('#8a5f2c'), hex('#fff0b8')], { fast: 2.6, up: 4, bounce: 0.65 }); bits(b, floor, 1, () => [0.02, 0.34, 0.02], [hex('#b8b8c8')], { up: 6.5, bounce: 0.8 })
        over.burst(b.x, b.y, 8, hex('#e8e4ff'), 0.8, 2.6, 6, 0.4); break
      case 'hive':
        bits(b, floor, 10, () => [0.15, 0.05, 0.12], [hex('#dba74a'), hex('#b8842f'), hex('#f7cf6a')], { fast: 1.6, up: 1.6 }); over.burst(b.x, b.y, 14, hex('#ffc93a'), 1.4, 1.2, 6, 0.8); break
    }
  }

  return {
    name: 'smash',
    load(area, kit) { free = new Map(); out = new Map(); heads.length = 0; clouds.length = 0; shards = area.region.length > 40000 ? new Shards(kit) : null },
    frame(sim, kit, _clock, dt) {
      if (!shards || sim.area !== sim.world) return
      const me = smashOn(sim), there = new Set<number>()
      for (const t of me.near) {
        if (t.gone !== null) continue
        there.add(t.id)
        let o = out.get(t.id)
        if (!o) out.set(t.id, (o = take(kit, t)))
        const { group, body } = o.it, age = sim.time - t.hitAt, high = groundAt(sim.area, t.x, t.y) * STEP - kit.group.position.y + t.z, { off = 0 } = SMASHABLE[t.kind]
        group.position.set(t.x, high + off, t.y)
        group.rotation.set(0, t.kind === 'crate' || t.kind === 'pot' ? (t.v - 0.5) * 0.7 : t.kind === 'pumpkin' ? (t.v - 0.5) * 0.4 : 0, 0)
        group.scale.set(1, 1, 1)
        body.forEach((b, i) => { b.visible = i === 0 })
        if (t.kind === 'barrel' && (t.going || t.lies !== null)) {
          // On its side, square to the way it goes, and turning as far as it has rolled.
          const way = t.going ? Math.atan2(t.going.vy, t.going.vx) : t.lies!, far = t.going?.far ?? 0, b = body[0]
          group.rotation.set(0, -way, 0)
          group.position.y += 0.27
          b.rotation.set(Math.PI / 2, 0, 0); b.rotation.order = 'ZXY'; b.rotation.z = -far / 0.27; b.position.set(0, 0, 0)
          b.position.copy(new THREE.Vector3(0, -0.3, 0).applyEuler(b.rotation))
        } else if (t.kind === 'barrel') { body[0].rotation.set(0, 0, 0); body[0].position.set(0, 0, 0) }
        if (t.kind === 'egg' && t.going) {
          const b = Math.floor(t.going.far * 4) % 2
          body.forEach((o, i) => { o.visible = i === 1 + b })
          group.rotation.y = Math.PI / 2 - Math.atan2(t.going.vy, t.going.vx)
          group.position.y += Math.abs(Math.sin(t.going.far * 4 * Math.PI)) * 0.05
        } else if (t.kind === 'egg') group.rotation.z = Math.sin(sim.time * 7 + t.v * 9) * (Math.sin(sim.time * 0.7 + t.v * 9) > 0.8 ? 0.05 : 0)
        if (t.kind === 'snowman' && t.hits) { body[0].visible = false; body[1].visible = true }
        // A crystal shivers, long and small, and whoever is at home hops.
        if (t.kind === 'chime' && age < 0.8) group.rotation.z = Math.sin(age * 52) * 0.07 * (1 - age / 0.8)
        else if (t.kind === 'snowman' && age < 0.5) group.rotation.z = Math.sin(age * 26) * 0.09 * (1 - age / 0.5)
        else if (t.hits && OCCUPIED[t.kind] && age < 0.42 && !t.going) { const u = age / 0.42; group.position.y += Math.sin(u * Math.PI) * 0.5; group.position.x -= Math.cos(t.way) * (1 - u) * 1.05; group.position.z -= Math.sin(t.way) * (1 - u) * 1.05; group.rotation.z = Math.sin(u * 9) * 0.12 }
        if (t.kind === 'hive') group.rotation.z = Math.sin(sim.time * 1.7 + t.v * 6) * 0.04
      }
      for (const [id, o] of out) if (!there.has(id)) { give(o); out.delete(id) }
      // A head that was knocked off flies, hat and all, and rolls a little.
      for (const h of heads) {
        h.vz -= 14 * dt; h.x += h.vx * dt; h.y += h.vy * dt; h.z += h.vz * dt; h.turn += Math.hypot(h.vx, h.vy) * dt * 3
        if (h.z < h.floor) { h.z = h.floor; h.vz = h.vz < -1 ? -h.vz * 0.3 : 0; h.vx *= 1 - 2.2 * dt * (h.vz ? 6 : 1); h.vy *= 1 - 2.2 * dt * (h.vz ? 6 : 1) }
        h.it.group.position.set(h.x, h.z - kit.group.position.y + 0.08, h.y)
        h.it.group.rotation.set(0, 0, -Math.sign(h.vx || 1) * h.turn)
        const t = me.things.find(o => o.id === h.id)
        if (!t || (t.gone === null && t.hits === 0) || Math.hypot(h.x - sim.player.x, h.y - sim.player.y) > 32) { h.it.group.visible = false; heads.splice(heads.indexOf(h), 1); break }
      }
      for (const t of me.near) if (t.kind === 'snowman' && t.hits === 1 && t.gone === null && sim.time - t.hitAt < 0.3 && !heads.some(o => o.id === t.id)) {
        const group = new THREE.Group(), floor = groundAt(sim.area, t.x, t.y) * STEP
        kit.add(thingModel('snowman', 0, 0, 2), group); kit.group.add(group)
        heads.push({ x: t.x, y: t.y, z: floor + 0.8, vx: Math.cos(t.way) * 1.9, vy: Math.sin(t.way) * 1.6, vz: 5.2, turn: 0, floor, it: { group, body: [] }, id: t.id })
      }
      shards.frame(dt)
    },
    happened(h, over, sim) {
      const says = (of: readonly string[], up = 0.9) => over.cry(of[Math.floor(h.force) % of.length], h.x, h.y, { up, size: 19, color: '#fff1c9' })
      if (h.kind === 'occupied') { const t = smashOn(sim).near.find(o => o.x === h.x && o.y === h.y); says(OCCUPIED[t?.kind ?? 'crate']!); over.burst(h.x, h.y, 5, hex('#cdb48c'), 1.4, 0.8, 5) }
      if (h.kind === 'evicted') says(LEAVES, 1.1)
      if (h.kind === 'coldhands') { says(COLD, 1.7); over.burst(h.x, h.y, 10, hex('#ffffff'), 1.6, 2.4, 5, 0.9) }
      if (h.kind === 'atchoo') over.cry('Atchoo!', h.x, h.y, { up: 1.2, size: 20, color: '#e8dcff' })
      if (h.kind === 'chime') over.burst(h.x, h.y, 6, lit(chimeColor(h.force, h.region), 1.2), 1.4, 2.2, 4, 0.5)
      if (h.kind === 'trundle') over.burst(h.x, h.y, 2, hex('#cdb48c'), 0.7, 0.7, 5, 0.05)
      if (h.kind === 'hatches') { over.cry('!', h.x, h.y, { up: 0.9, size: 26, color: '#ffd76a' }); over.burst(h.x, h.y, 5, hex('#d8a648'), 1.6, 2.6, 4, 0.5) }
      if (h.kind === 'button-out') over.cry('A button.', h.x, h.y, { up: 0.7, size: 17, color: '#e8dcff' })
    },
    overlay(sim, over, view) {
      const me = smashOn(sim), { g } = over, now = sim.time
      if (first) { last = me.broken.at(-1)?.n ?? -1; spilt = me.spills.at(-1)?.n ?? -1; first = false }
      for (const b of me.broken) if (b.n > last) { last = b.n; if (shards) shatter(b, over, groundAt(sim.world, b.x, b.y) * STEP) }
      if (sim.area !== sim.world) return
      for (const [k, m] of me.mown) {
        const age = now - m.at
        // Down at once, and then up again a little at a time, as if nobody would notice.
        view.mow(k, age < SHORT ? 0.24 : Math.min(1, 0.24 + (Math.floor(((age - SHORT) / GROWS) * 9) / 9) * 0.76))
        if (age < 0.02 + 1 / 30 && age >= 0) over.burst(m.x, m.y, 6, hex(({ wheat: '#e8c04a', heather: '#b06ac0', flowers: '#f2a0c0', reeds: '#a8b060' } as Record<string, string>)[m.type] ?? '#8fbf4f'), 1.7, 2.6, 4, 0.35)
      }
      // The dust of a puffball swells, rises and thins out, in whole squares.
      for (const c of [...clouds]) {
        const age = now - c.at
        if (age > 2.1 || age < -1) { clouds.splice(clouds.indexOf(c), 1); continue }
        if (age < 0) continue
        const p = view.project(c.x + Math.sin(c.v * 40) * age * 0.35, c.y + Math.cos(c.v * 30) * age * 0.2, 0.25 + age * (0.35 + c.v * 0.35)), r = Math.round((12 + c.v * 16) * (1 - (1 - Math.min(1, age * 2.6)) ** 2)) + 5
        if (!p) continue
        g.globalAlpha = 0.6 * (1 - age / 2.1); g.fillStyle = c.color
        for (let y = -r; y < r; y += 5) { const w = Math.round(Math.sqrt(Math.max(0, r * r - (y + 2.5) ** 2)) / 5) * 5; g.fillRect(Math.round(p.x / 5) * 5 - w, Math.round(p.y / 5) * 5 + y, w * 2, 5) }
        g.globalAlpha = 1
      }
      // What was in it comes up out of it, and a card stays in the air for a moment to be looked at.
      for (const s of me.spills) {
        const age = now - s.at
        if (s.n > spilt) { spilt = s.n; if (s.it.what === 'card' || s.it.what === 'splendid') over.burst(s.x, s.y, 20, hex('#fff2a8'), 2, 3.6, 5, 0.5) }
        if (age > 2.4 || s.it.what === 'nothing') continue
        const many = s.it.what === 'coins' ? Math.min(5, s.it.coins) : 1
        for (let i = 0; i < many; i++) {
          const out = s.it.what === 'coins' ? 0.3 : 0, a = i * 2.4 + s.n, u = Math.min(1, age / 0.55), p = view.project(s.x + Math.cos(a) * out * u, s.y + Math.sin(a) * out * u, s.it.what === 'coins' ? 0.1 + Math.sin(Math.min(1, age / 0.5) * Math.PI) * (0.8 + i * 0.1) : 0.35 + Math.min(1, age * 2.5) * 0.65)
          if (!p || (s.it.what === 'coins' && age > 1.3 + i * 0.1)) continue
          const x = Math.round(p.x), y = Math.round(p.y)
          if (s.it.what === 'coins') { const w = Math.max(2, Math.round(Math.abs(Math.cos(age * 9 + i)) * 9)); g.fillStyle = '#7a4a1c'; g.fillRect(x - w - 1, y - 10, w * 2 + 2, 20); g.fillStyle = '#ffd24a'; g.fillRect(x - w, y - 9, w * 2, 18); g.fillStyle = '#fff2b0'; g.fillRect(x - w, y - 9, Math.max(2, w >> 1), 18) }
          else if (s.it.what === 'junk') { g.fillStyle = '#1d1426'; g.fillRect(x - 8, y - 8, 16, 16); g.fillStyle = '#d86a8a'; g.fillRect(x - 6, y - 6, 12, 12); g.fillStyle = '#1d1426'; for (const [u, v] of [[-3, -3], [1, -3], [-3, 1], [1, 1]]) g.fillRect(x + u, y + v, 2, 2) }
          else { const w = Math.max(3, Math.round(Math.abs(Math.cos(Math.min(1, age / 0.9) * Math.PI * 2)) * 17)); g.fillStyle = '#1d1426'; g.fillRect(x - w - 2, y - 26, w * 2 + 4, 52); g.fillStyle = '#7a4a2c'; g.fillRect(x - w, y - 24, w * 2, 48); g.fillStyle = '#e0b468'; g.fillRect(x - Math.round(w * 0.6), y - 15, Math.round(w * 1.2), 30); if (s.it.what === 'splendid') for (let k = 0; k < 6; k++) star(g, x + Math.cos(k * 1.05 + now) * 34, y + Math.sin(k * 1.05 + now) * 34, Math.abs(Math.sin(now * 3 + k)) * 9, ['#ffffff', '#fff2a8', '#ffc7ee', '#b8f4ff'][k % 4]) }
        }
      }
    },
  }
}
