import { type Area, Black, Blue, Colorless, Green, GROWTH, Hurdle, type Prop, type PropType, Red, White } from '../area.ts'

// A patch that has changed hands: the same ground, with other colors on it and other things growing there, each where something as much in the way grew before.

const GROWS: Record<number, { tall: PropType[]; low: PropType[]; soft: PropType[] }> = {
  [White]: { tall: ['oak', 'oak', 'oak', 'rock'], low: ['bush', 'bush', 'stone'], soft: ['wheat', 'flowers', 'tuft', 'tuft'] },
  [Blue]: { tall: ['palm', 'palm', 'palm', 'rock'], low: ['stone'], soft: ['reeds', 'reeds', 'flowers'] },
  [Black]: { tall: ['dead'], low: ['grave', 'grave', 'stump'], soft: ['reeds', 'reeds', 'mushroom'] },
  [Red]: { tall: ['rock', 'peak', 'peak', 'dead'], low: ['stone'], soft: ['tuft'] },
  [Green]: { tall: ['pine', 'pine', 'oak'], low: ['bush', 'stump', 'stone'], soft: ['tuft', 'tuft', 'flowers', 'mushroom'] },
  [Colorless]: { tall: ['mast', 'mast', 'crystal', 'husk'], low: ['nut'], soft: ['wires'] },
}

/** A copy of a world with its patches in the hands of others: owners gives a color by a territory's id. What can be walked on, and where everything stands, is as it was. */
export function painted(a: Area, owners: Readonly<Record<number, number>>): Area {
  const { w, territory } = a, list = a.territories!.map(t => ({ ...t, owner: t.heart ? t.owner : (owners[t.id] ?? t.owner) }))
  const changed = new Set(list.filter(t => t.owner !== t.native).map(t => t.id)), region = a.region.slice()
  if (changed.size) for (let k = 0; k < region.length; k++) if (changed.has(territory![k])) region[k] = list[territory![k] - 1].owner
  const props = !changed.size ? a.props.slice() : a.props.map((p): Prop => {
    const k = Math.floor(p.y) * w + Math.floor(p.x), id = territory![k]
    if (!changed.has(id)) return p
    const { owner } = list[id - 1], of = GROWS[owner], kinds = a.blocked[k] === GROWTH ? of.tall : a.hurdle[k] === Hurdle.Low ? of.low : of.soft
    return { ...p, region: owner, type: kinds[Math.floor(((p.v * 71) % 1) * kinds.length)] }
  })
  return {
    ...a, region, props, territories: list, blocked: a.blocked.slice(), hurdle: a.hurdle.slice(), ground: a.ground.slice(), level: a.level.slice(),
    sites: a.sites.map(s => (s.pass ? { ...s, pass: { ...s.pass } } : { ...s })),
  }
}
