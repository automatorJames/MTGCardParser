import type { ObjectView } from './types'

/** The permanents a player's side of the table shows: those whose host (what they're attached to, all the way down) that player controls. */
export function sideOf(objects: ObjectView[], player: number) {
  const field = objects.filter((o) => o.zone === 'Battlefield' && !o.phasedOut)
  const byId = new Map(field.map((o) => [o.id, o]))
  const host = (o: ObjectView) => {
    let at = o
    for (let depth = 0; depth < 8 && at.attachedTo != null && byId.has(at.attachedTo); depth++) at = byId.get(at.attachedTo)!
    return at
  }
  return field.filter((o) => host(o).controller === player)
}
