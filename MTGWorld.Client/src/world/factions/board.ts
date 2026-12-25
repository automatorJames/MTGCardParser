import { Colorless, LANDS, type Territory } from '../area.ts'
import type { Rng } from '../rng.ts'

// The six lands as a board game that plays itself: who holds which patch, how each side is pushing, and what the player's
// hunting does to that. All of it moves at dawn. Nothing here knows of a world that is walked in or drawn.

/** A side that has set its eyes on a patch: when it comes for it, and how many more of its creatures must be beaten before it thinks better of it. */
export interface Campaign { by: number; at: number; due: number; left: number }

export interface Board {
  day: number
  /** Who has each patch, by its id, and on which day it last changed hands. */
  owners: Record<number, number>
  since: Record<number, number>
  /** How strongly each side is pushing, in the order of LANDS. */
  push: number[]
  /** How many were beaten lately in each territory; and until what day those hunted out stay empty. */
  hunted: Record<number, number>
  quiet: Record<number, number>
  /** Whose creatures, and stronger ones, have moved into what was hunted out, and until when. */
  guests: Record<number, { of: number; until: number }>
  /** Patches whose castle has fallen, which are for the taking at the next dawn. */
  shaken: Record<number, boolean>
  campaign: Campaign | null
}

/** Something to tell of: which side did it, where, and to whom. */
export type Tiding =
  | { kind: 'muster'; by: number; at: number; left: number }
  | { kind: 'taken'; by: number; from: number; at: number; how: 'campaign' | 'hunted' | 'castle' }
  | { kind: 'foiled'; by: number; at: number }
  | { kind: 'wary' | 'quiet' | 'back' | 'shaken'; at: number }
  | { kind: 'guests'; by: number; at: number }

/** Days: how long a patch is left alone once taken, how long a side makes ready, how long hunted-out ground is empty, and how long whoever moves in is stronger. */
const SETTLED = 4, READY = 2, EMPTY = 2, STAY = 4
/** The most patches a color may have, and the machines; and what a side can push at the most. */
const MOST = 5, MOST_MACHINES = 2, FULL = 9
/** How many have to be beaten to turn a campaign back. */
export const TURN_BACK = 3

const slot = (side: number) => LANDS.indexOf(side as (typeof LANDS)[number])

export function opening(list: readonly Territory[]): Board {
  const patches = list.filter(t => !t.heart)
  return {
    day: 0, owners: Object.fromEntries(patches.map(t => [t.id, t.native])), since: Object.fromEntries(patches.map(t => [t.id, -1])),
    push: LANDS.map(l => (l === Colorless ? 0.5 : 2)), hunted: {}, quiet: {}, guests: {}, shaken: {}, campaign: null,
  }
}

/** Whose a territory is now. */
export const holder = (b: Board, t: Territory): number => (t.heart ? t.land : (b.owners[t.id] ?? t.native))
/** How many patches a side has. */
export const held = (b: Board, side: number): number => Object.values(b.owners).filter(o => o === side).length
export const pushOf = (b: Board, side: number): number => b.push[slot(side)] / FULL

const roads = new WeakMap<readonly Territory[], number[][]>()
/** From where a territory can be come at, by its id: what borders on it, for a patch the heart of the land it takes after, which lies on that side, and the patches nearest to it. */
export function reach(list: readonly Territory[], id: number): readonly number[] {
  let all = roads.get(list)
  if (!all) {
    const near: Set<number>[] = list.map(t => new Set(t.neighbors)), join = (a: number, b: number) => { near[a - 1].add(b); near[b - 1].add(a) }
    const patches = list.filter(t => !t.heart), gap = (a: Territory, b: Territory) => Math.hypot(a.x - b.x, a.y - b.y)
    for (const t of patches) {
      join(t.id, LANDS.indexOf(t.native as (typeof LANDS)[number]) + 1)
      for (const o of patches.filter(o => o !== t).sort((p, q) => gap(p, t) - gap(q, t)).slice(0, 2)) join(t.id, o.id)
    }
    roads.set(list, (all = near.map(n => [...n])))
  }
  return all[id - 1]
}

/** How much of what lies about a territory is a side's: a heart is worth two patches. */
const support = (b: Board, list: readonly Territory[], id: number, side: number): number =>
  reach(list, id).reduce((n, o) => n + (holder(b, list[o - 1]) === side ? (list[o - 1].heart ? 2 : 1) : 0), 0)

/** Whether a side may take a patch: it can be come at from what it has, and leaves nobody with nothing nor makes itself master of all. */
export function mayTake(b: Board, list: readonly Territory[], id: number, by: number): boolean {
  const t = list[id - 1], from = holder(b, t)
  return !t.heart && from !== by && (from === Colorless || held(b, from) > 1) && held(b, by) < (by === Colorless ? MOST_MACHINES : MOST) && support(b, list, id, by) > 0
}

const might = (b: Board, list: readonly Territory[], id: number, by: number) => b.push[slot(by)] + 0.8 * support(b, list, id, by)
/** The strongest of a territory's neighbors, of those that fit. */
function strongest(b: Board, list: readonly Territory[], id: number, fits: (side: number) => boolean): number | null {
  const own = holder(b, list[id - 1]), sides = LANDS.filter(s => s !== own && support(b, list, id, s) > 0 && fits(s))
  return sides.length ? sides.reduce((p, s) => (might(b, list, id, s) > might(b, list, id, p) ? s : p)) : null
}

/** How many must be beaten in a territory, about as fast as they come, before it is hunted out. */
export const limitOf = (t: Territory): number => Math.max(6, Math.min(14, Math.round(t.size / 260)))
const ease = (b: Board, side: number, by: number) => { const i = slot(side); if (i >= 0) b.push[i] = Math.max(0, b.push[i] - by) }

/** The player has beaten a creature of a side, in a territory or, with 0, in nobody's. */
export function beat(b: Board, list: readonly Territory[], side: number, at: number): Tiding[] {
  const told: Tiding[] = [], c = b.campaign
  ease(b, side, 0.3)
  if (c?.by === side && --c.left <= 0) {
    b.campaign = null
    ease(b, side, 2)
    told.push({ kind: 'foiled', by: side, at: c.at })
  }
  const t = list[at - 1]
  if (!t || b.quiet[at] || b.guests[at]) return told
  const n = (b.hunted[at] = (b.hunted[at] ?? 0) + 1), most = limitOf(t), wary = Math.ceil(most * 0.65)
  if (n >= most) { b.quiet[at] = b.day + EMPTY; b.hunted[at] = 0; told.push({ kind: 'quiet', at }) }
  else if (n >= wary && n - 1 < wary) told.push({ kind: 'wary', at })
  return told
}

/** The lord of a patch's castle has been beaten: whoever held it is a good deal weaker, and the patch is up for grabs. */
export function fell(b: Board, list: readonly Territory[], id: number): Tiding[] {
  if (list[id - 1]?.heart !== false) return []
  ease(b, holder(b, list[id - 1]), 4)
  b.shaken[id] = true
  return [{ kind: 'shaken', at: id }]
}

/** Another day. At most one patch changes hands. */
export function dawn(b: Board, list: readonly Territory[], day: number, r: Rng): Tiding[] {
  const told: Tiding[] = []
  let changed = false
  b.day = day
  // Whoever has little is hungrier.
  LANDS.forEach((s, i) => { b.push[i] = Math.max(0, Math.min(FULL, b.push[i] + (s === Colorless ? 0.35 + r() * 0.3 : 0.45 + r() * 0.5 + 0.35 * (2 - held(b, s))))) })
  for (const id of Object.keys(b.hunted).map(Number)) if ((b.hunted[id] *= 0.6) < 0.5) delete b.hunted[id]

  const take = (id: number, by: number, how: 'campaign' | 'hunted' | 'castle') => {
    told.push({ kind: 'taken', by, from: holder(b, list[id - 1]), at: id, how })
    b.owners[id] = by
    b.since[id] = day
    delete b.shaken[id]
    if (b.campaign?.at === id) b.campaign = null
    changed = true
  }
  for (const id of Object.keys(b.guests).map(Number)) if (b.guests[id].until <= day) {
    const own = b.guests[id].of === holder(b, list[id - 1])
    delete b.guests[id]
    if (!own) told.push({ kind: 'back', at: id })
  }
  for (const id of Object.keys(b.quiet).map(Number)) {
    if (b.quiet[id] > day) continue
    delete b.quiet[id]
    const heir = changed ? null : strongest(b, list, id, s => mayTake(b, list, id, s)), by = heir ?? strongest(b, list, id, () => true)
    if (by === null) continue
    if (heir !== null) take(id, heir, 'hunted')
    else told.push({ kind: 'guests', by, at: id })
    b.guests[id] = { of: by, until: day + STAY }
  }
  for (const id of Object.keys(b.shaken).map(Number)) {
    if (changed) break
    const by = strongest(b, list, id, s => mayTake(b, list, id, s))
    if (by === null) delete b.shaken[id]
    else take(id, by, 'castle')
  }
  const c = b.campaign
  if (c && !mayTake(b, list, c.at, c.by)) b.campaign = null
  else if (c && c.due <= day && !changed) { take(c.at, c.by, 'campaign'); ease(b, c.by, 3) }
  // Now and then, and not on the heels of the last.
  if (!b.campaign && !changed && r() < 0.6) muster()
  return told

  /** The one with the best chance makes ready, if any chance is good enough. */
  function muster() {
    let best = 3.2, by = -1, at = 0
    for (const t of list) {
      if (t.heart || day - b.since[t.id] < SETTLED || b.quiet[t.id] || b.shaken[t.id]) continue
      const own = holder(b, t), stand = 0.4 * (b.push[slot(own)] ?? 0) + 0.5 * support(b, list, t.id, own)
      for (const s of LANDS) {
        if (!mayTake(b, list, t.id, s)) continue
        const chance = might(b, list, t.id, s) - stand + (t.native === s ? 1 : 0) + r() * 2.2
        if (chance > best) { best = chance; by = s; at = t.id }
      }
    }
    if (!at) return
    b.campaign = { by, at, due: day + READY, left: TURN_BACK }
    told.push({ kind: 'muster', by, at, left: TURN_BACK })
  }
}
