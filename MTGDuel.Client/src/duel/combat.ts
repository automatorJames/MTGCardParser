import type { BlockOption, ObjectView } from './types'

/** What the blocks as assigned would do: the defender's life after combat, and the damage each creature in a fight, and each planeswalker or battle attacked, takes. */
export interface BlockPreview {
  lifeAfter: number
  damage: Map<number, number>
}

const has = (o: ObjectView, keyword: string) => o.keywords?.some((k) => k.replace(/\s+/g, '').toLowerCase() === keyword) ?? false
const power = (o: ObjectView) => Math.max(0, o.power ?? 0)
const strikes = (o: ObjectView) => (has(o, 'doublestrike') ? 2 : 1)
/** Damage still needed to destroy it: its toughness less what's marked (1 from a deathtouch source). */
const lethal = (o: ObjectView, from: ObjectView) => (has(from, 'deathtouch') ? 1 : Math.max(0, (o.toughness ?? 0) - (o.damage ?? 0)))

/**
 * What the planeswalkers and battles attacked would lose as combat stands, with the blocks already declared: shown
 * whoever attacks, and where there's nothing to block with. None once damage is dealt.
 */
export function previewAttacked(objects: ObjectView[], step: string, life: number): BlockPreview | null {
  if (step !== 'DeclareAttackers' && step !== 'DeclareBlockers') return null
  const attacked = new Set(objects.filter((o) => o.attacking).map((o) => o.attackTarget?.object).filter((id) => id != null))
  if (attacked.size === 0) return null
  const blocks = objects.flatMap((o) => (o.blocking ?? []).map((attacker) => ({ blocker: o.id, attacker })))
  const { damage } = previewBlocks(objects, blocks, life)
  return { lifeAfter: life, damage: new Map([...damage].filter(([id]) => attacked.has(id))) }
}

/**
 * A preview, not the rules: each attacker deals its power (twice with double strike) to the defender if unblocked, or
 * (or to the planeswalker or battle it attacks), or to its blockers in the order they were assigned, lethal damage to each before the next, the rest to the defender
 * with trample (or to the last blocker without it); each blocker deals its power to the attacker it blocks. First
 * strike killing a creature before it deals damage, prevention and damage-changing effects aren't counted.
 */
export function previewBlocks(objects: ObjectView[], blocks: BlockOption[], defenderLife: number): BlockPreview {
  const byId = new Map(objects.map((o) => [o.id, o]))
  const damage = new Map<number, number>()
  const add = (id: number, n: number) => { if (n > 0) damage.set(id, (damage.get(id) ?? 0) + n) }
  let life = defenderLife
  for (const attacker of objects.filter((o) => o.attacking)) {
    let left = power(attacker) * strikes(attacker)
    const past = (n: number) => { if (attacker.attackTarget?.object != null) add(attacker.attackTarget.object, n); else life -= n }
    const blockers = blocks.filter((b) => b.attacker === attacker.id).map((b) => byId.get(b.blocker)).filter((b): b is ObjectView => !!b)
    if (blockers.length === 0) {
      past(left)
      continue
    }
    blockers.forEach((blocker, i) => {
      const last = i === blockers.length - 1
      const dealt = last && !has(attacker, 'trample') ? left : Math.min(left, lethal(blocker, attacker))
      add(blocker.id, dealt)
      left -= dealt
      add(attacker.id, power(blocker) * strikes(blocker))
    })
    if (has(attacker, 'trample')) past(left)
  }
  return { lifeAfter: life, damage }
}
