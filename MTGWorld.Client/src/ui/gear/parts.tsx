import { useMemo } from 'react'
import { gearArt } from '../../art/gear.ts'
import { usePlayer } from '../../cards/world.ts'
import { doing, type Goods, gearOf, TIERS, wornBy } from '../../world/gear/goods.ts'
import { Sprite } from '../small/Sprite.tsx'
import './gear.css'

/** A piece of equipment, at so many to one; as a shadow, if the player hasn't got it. */
export function GearPicture({ of, k = 3, dark = false, label }: { of: string; k?: number; dark?: boolean; label?: string }) {
  const p = useMemo(() => { const p = gearArt(of); return dark ? p.shadow() : p }, [of, dark])
  return <Sprite of={p} k={k} label={label} />
}

/** What a piece does, a line to each thing. */
export const Doing = ({ of }: { of: Goods }) => <ul className="doing">{doing(of.does).map(d => <li key={d.text}>{d.text}</li>)}</ul>

/** A piece in full: its picture, its name, how rare it is and what it does. */
export function Card({ of, k = 5, dark = false }: { of: Goods; k?: number; dark?: boolean }) {
  return (
    <div className={`piece t${of.tier}`}>
      <GearPicture of={of.key} k={k} dark={dark} />
      <h3>{of.name}</h3>
      <small className="tier">{TIERS[of.tier]}</small>
      <Doing of={of} />
      <p className="says">{of.says}</p>
    </div>
  )
}

/** What of the player's equipment is of use in the duel about to begin. */
export function Worn({ keys }: { keys: readonly string[] }) {
  const all = keys.flatMap(k => { const g = gearOf(k), does = g ? doing(g.does).filter(d => d.duel) : []; return g && does.length ? [{ g, does }] : [] })
  if (!all.length) return null
  return <ul className="gear-worn" aria-label="Your equipment">{all.map(({ g, does }) => <li key={g.key}><GearPicture of={g.key} k={1} /><span><b>{g.name}.</b> {does.map(d => d.text).join(' ')}</span></li>)}</ul>
}

/** Where a piece one hasn't got is to be looked for. */
export const whereabouts = (g: Goods): string => g.tier === 4 ? 'You haven\u2019t found this one yet. A guardian or a castle may have it.' : g.tier === 3 ? 'You haven\u2019t found this one yet. Try guardians, castles and dungeons. Now and then an outfitter has one.' : 'You haven\u2019t found this one yet. An outfitter may have it, or a dungeon, a chest, or somebody you beat.'

export const useWorn = (): (string | null)[] => { const player = usePlayer(); return useMemo(() => wornBy(player), [player]) }
