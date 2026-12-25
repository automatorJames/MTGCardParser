import { createElement } from 'react'
import { pictures, type SignalRTransport } from '@duel/duel'
import { Worn } from '../../cards/copies/Worn.tsx'
import type { Copy, Duel } from '../../cards/world.ts'
import { carried, myDress, theirDress } from './swag.ts'

/** Lays out both sides of a duel's table: mats, backs and what stands on them, and over the player's cards all that their copies have been through. Gives back how to clear it away. */
export function seated(duel: Partial<Duel>, transport: SignalRTransport): () => void {
  // Which player the viewer is depends on who goes first, and only the table itself knows it.
  let viewer = -1
  const connect = transport.connect.bind(transport)
  transport.connect = events => connect({ ...events, view: v => { viewer = v.viewer; events.view?.(v) } })
  // An object is the same card for as long as the game lasts; which of several alike it is, nobody can say. One that somebody might call the judge for is seen first, as that is the one they have seen.
  const left = new Map((duel.id === undefined ? [] : [...carried()]).map(([name, copies]) => [name, [...copies].sort((a, b) => Number(!!b.flaw) - Number(!!a.flaw))])), known = new Map<number, Copy>()
  const mine = myDress(), theirs = duel.foe ? theirDress(duel.foe) : {}, dressed = Object.values(mine).some(Boolean) || Object.values(theirs).some(Boolean)
  pictures.dress = side => (dressed ? (side ? mine : theirs) : undefined)
  pictures.over = o => {
    if (o.hidden || o.token || o.owner !== viewer || !o.cardName) return null
    let copy = known.get(o.id)
    if (!copy && (copy = left.get(o.cardName)?.shift())) known.set(o.id, copy)
    return copy && !o.faceDown ? createElement(Worn, { of: copy, name: o.cardName }) : null
  }
  return () => { pictures.dress = undefined; pictures.over = undefined }
}
