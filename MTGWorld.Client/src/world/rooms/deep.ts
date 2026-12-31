import type { Site } from '../area.ts'
import { type Deep, freeLink, passed, type Turnkey, unlock } from '../dungeons/deep.ts'
import { heldBy } from '../guardians/index.ts'
import { type Way, kindOf, lordOf, makeDeep, reveal, wayInto } from '../dungeons/index.ts'
import { hunting, rollMob, type Rolled, ROSTER } from '../mobs.ts'
import { rng, type Rng } from '../rng.ts'
import { unique } from '../bounties/causes.ts'
import { actor } from '../sim/people.ts'
import { chestPrompt } from '../places/thing.ts'
import { EMPTIED, say } from '../sim/places.ts'
import type { Actor } from '../sim/types.ts'
import type { Deeps } from '../systems/deep.ts'
import { lodger, lord as onDais } from '../systems/guardians.ts'
import { meet } from '../sim/meeting.ts'
import type { Plan } from './plan.ts'

/** What is kept of it: which doors stand open and which chests, whether the fountain has been drunk from, and the hidden room found, and whatever its kind keeps. */
export interface Kept { key: string; links: boolean[]; boxes: boolean[]; drunk: boolean; found: boolean; trick?: unknown; bolts?: boolean[] }

/** What is still kept of a keep one has left before its lord was beaten: the chests, and that the hidden room has been found. All else is as it was. */
export const leftOf = ({ key, boxes, secret }: Deep): Kept => ({ key, links: [], boxes: boxes.map(b => b.open), drunk: false, found: secret.found })

/** Where whoever has the key to a gate is to be found, as told at its lock. */
function whereIs(d: Deep, t: Turnkey): string {
  const link = t.link!, room = d.rooms[t.room]
  if (t.room === link.from) return 'standing in front of it'
  if (!d.keep) return `in a room to the side${room.step < d.rooms[link.from].step ? ', further back' : ''}`
  const u = room.x - link.x, v = room.y - link.y, way = `${Math.abs(v) > 6 ? (v < 0 ? 'north' : 'south') : ''}${Math.abs(u) > 6 ? (u < 0 ? 'west' : 'east') : ''}`
  return `in a room ${way ? `to the ${way}` : 'close by'}`
}

/** A dungeon laid out by chance, or a castle, which is a small one, or a keep, which is a large one drawn by hand (world/dungeons). What goes on in it is in systems/deep.ts. */
export const deep: Plan = {
  name: 'deep',
  make(sim, door) {
    const way: Way = wayInto(sim, door)!, area = makeDeep(way, door.name, sim.world.seed * 4099 + door.id * 131 + way.land), d = area.deep!, lord = lordOf(way)
    const boss = () => (d.keep ? !sim.beaten.has(d.end) : sim.actors.some(a => a.post === d.end))
    for (const b of d.boxes) {
      b.site.prompt = () => chestPrompt(b.site, b.open)
      b.site.act = (_, s: Site) => {
        if (b.n === 3 && boss()) { say(sim, s, `This chest is locked until you beat ${lord.name}.`); return }
        const key = d.turnkeys[b.n - 4]
        if (key && !passed(sim, d, key)) { say(sim, s, `This chest is locked until you beat the ${key.name}.`); return }
        if (d.keep && b.n >= 7 && b.n < 10 && !sim.beaten.has(d.keep.lodger.post)) { say(sim, s, `This is ${heldBy(d.keep.lodger.post)!.name}\u2019s. Beat them, and it is yours.`); return }
        if (b.open) { say(sim, s, EMPTIED); return }
        b.open = true
        sim.happenAt('chest', s)
        say(sim, s, 'There is something in the chest!')
        sim.wants.push({ kind: 'ask', ask: 'deep-box', with: { key: way.key, box: b.n } })
      }
    }
    for (const t of d.turnkeys) if (t.lock) {
      t.lock.prompt = () => 'Look at the lock'
      t.lock.act = (_, s) => say(sim, s, `This gate is locked. The ${t.name} has the key, and is ${whereIs(d, t)}. Win a duel against them to open it.`)
    }
    if (d.keep) {
      const { keep } = d, dais = area.sites.find(s => s.piece === 'dais')!, door = area.sites.find(s => s.piece === 'trovedoor')!, owner = heldBy(keep.lodger.post)!
      dais.name = lord.name
      dais.prompt = () => `Speak to ${lord.name}`
      dais.act = () => { const it = sim.actors.find(a => a.post === d.end); if (it) meet(sim, it, 'challenge') }
      door.prompt = () => 'Look at the door'
      door.act = (_, s) => say(sim, s, `${owner.name}\u2019s trove is behind this door. It opens when you win a duel against them. You don\u2019t have to: this isn\u2019t the way to ${lord.name}.`)
      for (const o of keep.bolts) {
        // It is drawn on the side of the second room; from the other one hears only that it is there.
        const inner = () => { const p = sim.player, { link: l } = o, far = d.rooms[l.to]; return l.ns ? (p.y < l.y) === (far.y < l.y) : (p.x < l.x) === (far.x < l.x) }
        o.site.prompt = () => (inner() ? 'Draw the bolt' : 'Try the door')
        o.site.act = (_, s) => {
          if (!inner()) { say(sim, s, 'This door is bolted on the other side. There must be another way round.'); return }
          freeLink(area, o.link)
          area.sites = area.sites.filter(x => x !== o.site)
          sim.happenAt('unbar', { x: o.link.x, y: o.link.y, region: way.land })
          sim.notice = 'You drew the bolt. This is a short way back now.'
        }
      }
    }
    d.fountain.site.prompt = () => (d.fountain.drunk ? undefined : 'Drink from the fountain')
    d.fountain.site.act = (_, s) => {
      if (d.fountain.drunk) { say(sim, s, 'You have drunk from this fountain already. There is only a drop left.'); return }
      if (sim.system<Deeps>('deep').well) { say(sim, s, 'You have all your life already. Drink from the fountain when you have lost some.'); return }
      d.fountain.drunk = true
      sim.happenAt('drink', s)
      say(sim, s, 'You drink from the fountain. It is cold and tastes of pennies, and you get some of your life back.')
      sim.wants.push({ kind: 'ask', ask: 'deep-drink', with: { key: way.key } })
    }
    return area
  },
  people(sim, area, door) {
    const d = area.deep!, all: Actor[] = [], lord = lordOf(d)
    if (d.keep) {
      all.push(onDais(sim, area, area.sites.find(s => s.piece === 'dais')!))
      if (!sim.beaten.has(d.keep.lodger.post)) all.push(lodger(sim, area))
    }
    if (sim.beaten.has(d.end)) return all
    // The same ones however often one comes back, until there are others about.
    const one = ROSTER.find(k => k.name === kindOf(d.kind).brood), chance = (n: number) => rng(sim.world.seed * 6151 + door.id * 97 + n)
    const roll = (strength: number, r: Rng): Rolled => ({ ...rollMob('roam', d.land, Math.min(5, strength), r, 0, sim.released), ...(one && { look: one.look, name: one.name, deck: one.name, strength: one.strength, girth: one.girth, set: one.set, size: 0.92 }) })
    const post = (at: string, t: Rolled, x: number, y: number) => { if (!sim.beaten.has(at)) all.push(Object.assign(actor(sim, t.look, d.land, t.name, t, x, y), { post: at })) }
    d.foes.forEach(([x, y], i) => post(`${d.key}/${i}`, hunting(roll(d.depth + (i % 2), chance(i))), x, y))
    // Those who go about (systems/deep.ts), who can't be of a kind that never stirs.
    d.wanderers.forEach(([x, y], i) => post(`${d.key}/w${i}`, { ...hunting(roll(d.depth + (i % 2), chance(40 + i))), still: false }, x, y))
    for (const k of d.turnkeys) {
      const r = chance(70 + k.n)
      // There are many more duels in a keep than in a dungeon, so nobody there is quite as strong (tools/world/scales --hold).
      const strong = d.depth + (d.keep ? 1 : 2)
      let t = roll(strong, r)
      // Nobody of whom there is only one.
      for (let n = 0; n < 40 && (unique(t.deck!) || t.name.includes(', ')); n++) t = roll(strong, r)
      k.name = `Turnkey ${t.name}`
      post(k.post, { ...t, name: k.name, behavior: 'guard', strength: Math.min(5, Math.max(t.strength, 2 + (d.depth >> 1))), life: t.life + 6, size: t.size * 1.3, sight: 8, poise: 1 }, k.x, k.y)
    }
    if (d.keep) return all
    const t = { ...rollMob('guard', d.land, 5, sim.random, 0, sim.released), look: lord.look, name: lord.name, life: lord.life, girth: lord.girth, strength: Math.min(5, 3 + (d.depth >> 1)), deck: lord.name, size: lord.size, sight: 9 }
    all.push(Object.assign(actor(sim, t.look, d.land, t.name, t, ...d.boss), { post: `${d.key}/boss`, facing: Math.PI / 2 }))
    return all
  },
  save({ deep: d }): Kept {
    return { key: d!.key, links: d!.links.map(l => l.open), boxes: d!.boxes.map(b => b.open), drunk: d!.fountain.drunk, found: d!.secret.found, trick: kindOf(d!.kind).save?.(d!), ...(d!.keep && { bolts: d!.keep.bolts.map(o => o.link.open) }) }
  },
  load(sim, area, _, saved) {
    const d = area.deep!, kept = saved as Kept
    // A castle that has changed hands meanwhile is another castle.
    if (kept.key !== d.key) return
    if (kept.found) reveal(area)
    for (const t of d.turnkeys) if (passed(sim, d, t)) unlock(area, t)
    d.boxes.forEach((b, i) => { b.open = !!kept.boxes[i] })
    d.fountain.drunk = kept.drunk
    d.keep?.bolts.forEach((o, i) => { if (kept.bolts?.[i]) { freeLink(area, o.link); area.sites = area.sites.filter(s => s !== o.site) } })
    if (d.kind === 'crypt') d.links.forEach((l, i) => { if (kept.links[i] && !d.turnkeys.some(t => t.link === l)) freeLink(area, l) })
    if (kept.trick !== undefined) kindOf(d.kind).load?.(d, area, kept.trick)
  },
}
