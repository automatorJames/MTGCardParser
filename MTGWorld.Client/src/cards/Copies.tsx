import type { Pool } from '@duel/decks/pool'
import { SWAG } from '../art/swag/index.ts'
import { scarsOf } from './copies/Worn.tsx'
import './copies.css'
import { Coins } from './PixelCard.tsx'
import type { Copy } from './world.ts'

// Each card is a thing of its own: what shape it is in, whether it is a foil (none is, for now: Condition.Foils on the server), and what it has been through.

const SHORT: Record<string, string> = { Mint: 'MT', 'Near Mint': 'NM', 'Lightly Played': 'LP', 'Moderately Played': 'MP', 'Heavily Played': 'HP', Damaged: 'D' }
type Shape = Pick<Copy, 'grade' | 'foil'>

/** The copy one shows people: the one worth most. */
export const best = (copies: Copy[]): Copy | undefined => copies.reduce<Copy | undefined>((a, b) => (a && a.worth >= b.worth ? a : b), undefined)

/** Laid over a card: a corner tab with its grade, and a shimmer if it is a foil. */
export const Mark = ({ of }: { of: Shape | undefined }) => of ? (
  <>
    {of.foil ? <span className="foil" aria-hidden="true" /> : null}
    <span className={`grade g-${SHORT[of.grade]}`} title={`${of.grade}${of.foil ? ', foil' : ''}`}>{SHORT[of.grade]}{of.foil ? ' ✦' : ''}</span>
  </>
) : null

export const setName = (pool: Pool | null, code: string): string => (code === 'lea' ? 'Alpha' : pool?.setsByCode.get(code)?.name ?? code.toUpperCase())

function came({ how, from }: Copy): string {
  if (how === 'starter') return 'Came with your first deck'
  if (how === 'found') return !from ? 'Found on the way' : from === 'a courier' ? 'Dropped by a courier' : `Found in ${from}`
  if (how === 'pocket') return `Dropped by ${from ?? 'somebody you beat'}`
  if (how === 'won') return `Won${from ? ` from ${from}` : ' in a duel'}`
  if (how === 'bought') return `Bought${from ? ` at ${from}` : ' in a shop'}`
  if (how === 'prize') return `A prize from ${from}`
  if (how === 'swapped') return `Got in a swap${from ? ` with ${from}` : ''}`
  if (how === 'gift') return `A gift${from ? ` from ${from}` : ''}`
  if (how === 'forged') return 'Made by you, by candlelight,'
  if (how === 'pack') return `Out of a pack${from ? ` of ${from}` : ''}`
  if (how === 'loose') return `One of three loose cards${from ? ` of ${from}` : ''}, bought`
  if (how === 'kept') return `Kept from a draft${from ? ` at ${from}` : ''}`
  if (how === 'drafted') return `Drafted${from ? ` at ${from}` : ''}`
  if (how === 'cup') return `First prize in the tournament${from ? ` at ${from}` : ''}, handed over`
  if (how === 'counter') return 'Bought across your own counter'
  if (how === 'bounty') return `For a bounty${from ? ` of ${from.split(',')[0]}\u2019s` : ''}`
  return `${how[0].toUpperCase()}${how.slice(1)}${from ? `, ${from}` : ''}`
}

/** What a sleeve is called, by its kind. */
export const sleeveName = (kind: number): string => (kind > 3 ? `sleeve of “${SWAG.sleeves[kind - 4]?.name}”` : ['', 'penny sleeve', 'good sleeve', 'fine sleeve'][kind])
const DONE: Record<string, string> = { crease: 'Folded in half', ring: 'Used as a coaster', scorch: 'Breathed on', bite: 'Bitten' }

/** What a copy would tell if it could. */
export function Story({ of, pool }: { of: Copy; pool: Pool | null }) {
  const duels = (n: number) => `${n} ${n === 1 ? 'duel' : 'duels'}`
  return (
    <div className="story">
      <p><b>{of.grade}{of.foil ? ' foil' : ''}</b> · {setName(pool, of.set)} · <Coins n={of.worth} /></p>
      <p>{came(of)} on {new Date(of.got).toLocaleDateString('en-US', { month: 'long', day: 'numeric' })}. {of.played ? `Played in ${duels(of.played)}, ${of.won || 'none'} won.` : 'Never played.'}</p>
      {of.sleeve ? <p>In a {sleeveName(of.sleeve)}, good for {duels(of.sleeveLeft)} more.</p> : of.wear >= 50 ? <p className="ragged">Too worn to play without a sleeve.</p> : null}
      {scarsOf(of.id).map((s, i) => <p key={i} className="ragged">{DONE[s.kind] ?? 'Hurt'}{s.by ? ` by ${s.by[0].toLowerCase()}${s.by.slice(1)}` : ''}.</p>)}
      {of.stored ? <p>For sale, on a shelf in your shop.</p> : null}
    </div>
  )
}

/** The copies of one card side by side, to pick one from. Only where there is more than one. */
export function Chooser({ copies, chosen, onChoose }: { copies: Copy[]; chosen: number | undefined; onChoose: (id: number) => void }) {
  return copies.length > 1 ? (
    <div className="chooser" role="group" aria-label="Your copies">
      {copies.map(c => <button key={c.id} aria-pressed={c.id === chosen} title={`${c.grade}${c.foil ? ', foil' : ''}`} onClick={() => onChoose(c.id)}>{SHORT[c.grade]}{c.foil ? ' ✦' : ''}<small>{c.set}</small></button>)}
    </div>
  ) : null
}
